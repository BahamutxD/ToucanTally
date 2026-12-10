using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ToucanTally.Events;

internal static class CorrelationReplay
{
    private static int Replay(IEnumerable<string> lines)
    {
        long now = 0, sequence = 0;
        var session = Guid.Empty;
        var ended = false;
        var operations = 0;
        var casts = new CastMemory(() => now);
        var ticks = new TickMemory(() => now);
        var heals = new HealMemory(() => now);

        foreach (var line in lines)
        {
            var record = CorrelationCapture.DecodeLine(line);
            if (record == null) continue;
            var step = record.Step;
            if (sequence == 0)
            {
                if (record.Sequence != 1 || step.Operation != CorrelationOperation.Start)
                    throw new InvalidDataException("Missing session start.");
                session = record.Session;
                sequence = 1;
                now = step.AtMs;
                continue;
            }
            if (ended || record.Session != session || record.Sequence != sequence + 1 || step.AtMs < now)
                throw new InvalidDataException($"Incomplete, out-of-order or mixed session at sequence {record.Sequence}.");
            sequence = record.Sequence;
            now = step.AtMs;
            if (step.Operation == CorrelationOperation.End)
            {
                ended = true;
                continue;
            }
            CorrelationResult actual = default;
            switch (step.Operation)
            {
                case CorrelationOperation.CastRemember:
                    casts.Remember(step.Id, step.Source, step.Target, step.Action, step.Amount, step.Heal, step.Count, step.FromPlayer, step.CombinedHealHits);
                    break;
                case CorrelationOperation.CastTake:
                    var cast = casts.Take(step.Source, step.Target, step.Action, step.Amount, step.Heal, out var combinedHits);
                    actual = new() { Found = cast.Id != 0, Id = cast.Id, Count = cast.Count, CombinedHealHits = combinedHits };
                    break;
                case CorrelationOperation.CastRecover:
                    var recovery = casts.TakeMissingSource(step.Target, step.Action, step.Amount, step.Heal, out var recoveredCombinedHits);
                    actual = new() { Found = recovery.Id != 0, Id = recovery.Id, Count = recovery.Count,
                        Source = recovery.Source, FromPlayer = recovery.FromPlayer, CombinedHealHits = recoveredCombinedHits };
                    break;
                case CorrelationOperation.TickRemember:
                    ticks.Remember(step.Kind, step.Target, step.Amount, step.Source, step.Status, step.Share?.ToTuple(),
                        step.MissingHp, step.NamedOwner, step.SourceOwner);
                    break;
                case CorrelationOperation.TickHasMatch:
                    actual = new() { Found = ticks.HasMatch(step.Kind, step.Target, step.Amount) };
                    break;
                case CorrelationOperation.TickTake:
                    var tickFound = ticks.TryTake(step.Kind, step.Target, step.Amount, out var source, out var status,
                        out var share, out var missingHp, out var namedOwner, out var sourceOwner);
                    actual = new() { Found = tickFound, Source = source, Status = status, Share = CorrelationShare.From(share),
                        MissingHp = missingHp, NamedOwner = namedOwner, SourceOwner = sourceOwner };
                    break;
                case CorrelationOperation.HealRemember:
                    heals.Remember(step.Source, step.Target, step.Action, step.Amount, step.Overheal, step.FromPlayer);
                    break;
                case CorrelationOperation.HealHasMatch:
                    actual = new() { Found = heals.HasMatch(step.Source, step.Target, step.Amount) };
                    break;
                case CorrelationOperation.HealTake:
                    var healFound = heals.TryTake(step.Source, step.Target, step.Action, step.Amount, out var heal, step.ExactSource);
                    actual = new() { Found = healFound, Action = heal.Action, Overheal = heal.Overheal, FromPlayer = heal.FromPlayer };
                    break;
                default:
                    throw new InvalidDataException($"Unexpected operation at sequence {sequence}.");
            }
            if (JsonSerializer.Serialize(actual) != JsonSerializer.Serialize(step.Result))
                throw new InvalidDataException($"Correlation mismatch at sequence {sequence} ({step.Operation}): expected {JsonSerializer.Serialize(step.Result)}, got {JsonSerializer.Serialize(actual)}.");
            operations++;
        }

        if (!ended || operations == 0) throw new InvalidDataException("Missing end marker or no cache operations.");
        return operations;
    }

    public static void RunFile(string path)
    {
        var operations = Replay(File.ReadLines(path));
        Console.WriteLine($"Correlation replay passed: {operations} cache operations reproduced. This is not native packet replay.");
    }

    public static void Test()
    {
        long now = 100, sequence = 0;
        var session = Guid.Parse("73a6c837-9389-4c64-bc00-25752e557f10");
        var lines = new List<string>();
        void Observe(CorrelationStep step) => lines.Add("00:00:00.000 [CorrelationCapture] " +
            CorrelationCapture.Encode(new CorrelationRecord(CorrelationCapture.Version, session, ++sequence, step)));
        var casts = new CastMemory(() => now) { Capture = Observe };
        var ticks = new TickMemory(() => now) { Capture = Observe };
        var heals = new HealMemory(() => now) { Capture = Observe };
        Observe(new() { Operation = CorrelationOperation.Start, AtMs = now });

        casts.Remember(1, 1, 10, 20, 100, false, 1, true);
        casts.Remember(2, 2, 10, 20, 100, false, 1, false);
        if (casts.TakeMissingSource(10, 20, 100, false).Id != 0) throw new Exception("Fixture ambiguity");
        if (casts.Take(2, 10, 20, 100, false).Id != 2) throw new Exception("Fixture exact match");
        if (casts.TakeMissingSource(10, 20, 100, false).Id != 0) throw new Exception("Fixture blocked inference");
        if (casts.Take(1, 10, 20, 100, false).Id != 1) throw new Exception("Fixture retained own candidate");
        casts.Remember(3, 1, 10, 21, 200, false, 1, true);
        if (!casts.TakeIndirectDamage(10, 21, 200).FromPlayer) throw new Exception("Fixture indirect recovery");

        ticks.Remember(TickKind.Hot, 10, 200, 0, 0, (2, 3, 0, 2.0 / 3, new uint[] { 40, 41 }),
            150, PeriodicOwner.Ambiguous, null);
        ticks.Remember(TickKind.Hot, 10, 200, 2, 40, sourceOwner: PeriodicOwner.NotYours);
        if (!ticks.HasMatch(TickKind.Hot, 10, 200)) throw new Exception("Fixture tick lookup");
        if (!ticks.TryTake(TickKind.Hot, 10, 200, out _, out _, out var share) || share?.Own != 2)
            throw new Exception("Fixture tick snapshot");
        if (!ticks.TryTake(TickKind.Hot, 10, 200, out var source) || source != 2) throw new Exception("Fixture FIFO");
        heals.Remember(1, 10, 20, 200, 25, true);
        heals.Remember(2, 10, 20, 200, 50, false);
        if (!heals.HasMatch(0, 10, 200)) throw new Exception("Fixture heal lookup");
        if (heals.TryTake(0, 10, 0, 200, out _)) throw new Exception("Fixture heal ambiguity");
        if (!heals.TryTake(1, 10, 20, 200, out var heal, true) || heal.Overheal != 25) throw new Exception("Fixture exact heal");
        now += 5001;
        if (heals.TryTake(2, 10, 20, 200, out _)) throw new Exception("Fixture expiry");
        Observe(new() { Operation = CorrelationOperation.End, AtMs = now });
        if (Replay(lines) != lines.Count - 2) throw new Exception("Correlation replay operation count");

        void Reject(IEnumerable<string> invalid)
        {
            try { Replay(invalid); }
            catch (InvalidDataException) { return; }
            throw new Exception("Incomplete or corrupt correlation capture was accepted");
        }
        Reject(lines.Skip(1));
        Reject(lines.Take(lines.Count - 1));
        Reject(lines.Where((_, i) => i != 3));
        Reject(lines.Concat(new[] { lines[0] }));
        var altered = lines.ToArray();
        var original = CorrelationCapture.DecodeLine(altered[3])!;
        altered[3] = "[CorrelationCapture] " + CorrelationCapture.Encode(original with
        { Step = original.Step with { Result = new CorrelationResult { Found = true, Id = 999 } } });
        Reject(altered);
        Console.WriteLine("Correlation journal codec, replay, ambiguity, expiry and incomplete-session tests passed.");
    }
}
