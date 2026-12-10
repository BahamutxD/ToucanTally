using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ToucanTally.Events;

internal static class PeriodicObservationReport
{
    private static PeriodicObservation[] Read(IEnumerable<string> lines)
    {
        var items = lines.Select(PeriodicObservation.Decode).Where(x => x.HasValue).Select(x => x!.Value).ToArray();
        if (items.Length < 2 || items[0].Stage != ObservationStage.Start || items[^1].Stage != ObservationStage.End
            || items.Skip(1).SkipLast(1).Any(x => x.Stage is ObservationStage.Start or ObservationStage.End))
            throw new InvalidDataException("Expected one complete periodic observation session.");
        return items;
    }

    private static (int Network, int Native, int Screen, int Built) Counts(IEnumerable<PeriodicObservation> rows)
        => (rows.Count(x => x.Stage == ObservationStage.Network), rows.Count(x => x.Stage == ObservationStage.Native),
            rows.Count(x => x.Stage == ObservationStage.Screen && x.Eligible),
            rows.Count(x => x.Stage == ObservationStage.Screen && x.Eligible && x.BuiltTick == true));

    public static void Print(string path)
    {
        var items = Read(File.ReadLines(path));
        var dots = items.Where(x => x.Mode == 3 && x.Stage is ObservationStage.Network or ObservationStage.Native or ObservationStage.Screen).ToArray();
        var counts = Counts(dots);
        Console.WriteLine($"Grouped mode on/off/unrecorded at eligible callbacks: {dots.Count(x => x.Stage == ObservationStage.Screen && x.Eligible && x.GroupedEnabled == true)}/{dots.Count(x => x.Stage == ObservationStage.Screen && x.Eligible && x.GroupedEnabled == false)}/{dots.Count(x => x.Stage == ObservationStage.Screen && x.Eligible && !x.GroupedEnabled.HasValue)}");
        Console.WriteLine($"Mode-3/network DoT observations: {counts.Network}; native mode 3: {counts.Native}; eligible screen: {counts.Screen}; built ticks: {counts.Built}");
        Console.WriteLine($"Screen near misses: {dots.Count(x => x.Stage == ObservationStage.Screen && !x.Eligible)}; native modes other than 3/4: {items.Count(x => x.Stage == ObservationStage.Native && x.Mode != 3 && x.Mode != 4)}");
        var eligible = dots.Where(x => x.Stage == ObservationStage.Screen && x.Eligible).ToArray();
        Console.WriteLine($"Experimental setting on/off/unrecorded at eligible callbacks: {eligible.Count(x => x.CrowdedEstimateEnabled == true)}/{eligible.Count(x => x.CrowdedEstimateEnabled == false)}/{eligible.Count(x => !x.CrowdedEstimateEnabled.HasValue)}");
        var delayed = dots.Where(x => x.Stage == ObservationStage.Native && PeriodicEvidence.IsDelayedDamage(x.Status)).ToArray();
        Console.WriteLine($"Known delayed-damage native observations: {delayed.Length}; without grouped window: {delayed.Count(x => !x.WindowId.HasValue)} (includes legacy mode).");
        var groups = items.Where(x => x.Stage == ObservationStage.Group && x.Mode == 3).ToArray();
        var hotGroups = items.Where(x => x.Stage == ObservationStage.Group && x.Mode == 4).ToArray();
        var triggered = items.Where(x => x.Stage == ObservationStage.Native && x.Mode == 4
            && PeriodicEvidence.IsTriggeredHeal(x.Status)).ToArray();
        Console.WriteLine($"Known triggered-heal native observations: {triggered.Length}; without grouped window: {triggered.Count(x => !x.WindowId.HasValue)}.");
        if (triggered.Any(x => x.Version >= 3 && x.WindowId.HasValue))
            throw new InvalidDataException("Triggered healing must not enter grouped authority.");
        long raw = 0, allocated = 0, owned = 0, output = 0;
        foreach (var group in groups)
        {
            if (group.Target == 0 || !group.WindowId.HasValue || group.GroupedTicks == null
                || group.Allocations == null || !group.GroupedOutput.HasValue)
                throw new InvalidDataException("Incomplete grouped window.");
            var replay = GroupedPeriodicAttribution.Resolve(group.GroupedTicks, group.Effects, legacyMissingSourceVeto: group.Version == 1);
            if (!replay.SequenceEqual(group.Allocations))
                throw new InvalidDataException("Grouped window differs from production resolver replay.");
            var input = group.GroupedTicks.Sum(x => (long)x.Amount);
            var sum = replay.Sum(x => x.Amount);
            var yours = replay.Where(x => x.Owner == PeriodicOwner.Yours).Sum(x => x.Amount);
            if (input != sum || yours != group.GroupedOutput.Value)
                throw new InvalidDataException("Grouped window failed conservation or emitted amount comparison.");
            raw += input; allocated += sum; owned += yours; output += group.GroupedOutput.Value;
        }
        Console.WriteLine($"Grouped windows: {groups.Length}; input/allocated: {raw}/{allocated}; own/queued: {owned}/{output}; recent status recovery: {groups.Count(x => x.Recovered)}.");
        var local = items[0].Source;
        long hotRaw = 0, hotOutput = 0, hotOver = 0;
        foreach (var group in hotGroups)
        {
            if (group.Target == 0 || !group.WindowId.HasValue || group.GroupedTicks == null
                || group.Allocations == null || !group.GroupedOutput.HasValue || !group.GroupedOverhealOutput.HasValue)
                throw new InvalidDataException("Incomplete grouped HoT window.");
            if (group.Version >= 3 && (group.GroupedTicks.Any(t => PeriodicEvidence.IsTriggeredHeal(t.Status))
                || (group.Effects?.Any(e => PeriodicEvidence.IsTriggeredHeal(e.Status)) ?? false)))
                throw new InvalidDataException("Triggered healing contaminated grouped HoT input or snapshot.");
            var replay = GroupedHotAttribution.Resolve(group.GroupedTicks, group.Effects,
                legacyNamedRemainder: group.Version < 3);
            var over = GroupedHotAttribution.Overheals(replay, group.MissingHp);
            var visible = replay.Select((a, i) => (a, i)).Where(x =>
                GroupedHotAttribution.Visible(x.a, local != 0 && group.Target == local)).ToArray();
            var input = group.GroupedTicks.Sum(t => (long)t.Amount);
            if (!replay.SequenceEqual(group.Allocations) || input != replay.Sum(a => a.Amount)
                || visible.Sum(x => x.a.Amount) != group.GroupedOutput.Value
                || visible.Sum(x => over[x.i]) != group.GroupedOverhealOutput.Value)
                throw new InvalidDataException("Grouped HoT replay failed conservation or emitted amount comparison.");
            hotRaw += input;
            hotOutput += group.GroupedOutput.Value;
            hotOver += group.GroupedOverhealOutput.Value;
        }
        var hotCounts = Counts(items.Where(x => x.Mode == 4 && x.Stage is ObservationStage.Network or ObservationStage.Native or ObservationStage.Screen));
        Console.WriteLine($"Mode-4 observations: network {hotCounts.Network}, native {hotCounts.Native}, eligible screen {hotCounts.Screen}, built legacy ticks {hotCounts.Built}.");
        Console.WriteLine($"Grouped HoT windows: {hotGroups.Length}; raw: {hotRaw}; visible queued: {hotOutput}; estimated overheal: {hotOver}.");
        Console.WriteLine("Target | raw amount | network | native | eligible screen | built ticks");
        foreach (var group in dots.GroupBy(x => (x.Target, x.Amount)).OrderBy(g => g.Key.Target).ThenBy(g => g.Key.Amount))
        {
            var n = Counts(group);
            if (n.Network != n.Native || n.Native != n.Screen || n.Screen != n.Built)
                Console.WriteLine($"{group.Key.Target:X} | {group.Key.Amount} | {n.Network} | {n.Native} | {n.Screen} | {n.Built}");
        }
        Console.WriteLine("Count comparison only: equal target/amount is not unique identity; modes, session edges and delays require inspection.");
    }

    public static void Test()
    {
        var start = new PeriodicObservation { Stage = ObservationStage.Start, Source = 1 };
        var net = new PeriodicObservation { Stage = ObservationStage.Network, Target = 2, Amount = 100, Mode = 3, Own = 1, Total = 2 };
        var native = net with { Stage = ObservationStage.Native };
        var screen = net with { Stage = ObservationStage.Screen, Eligible = true, BuiltTick = true, BuiltAmount = 50, CrowdedEstimateEnabled = true };
        var end = new PeriodicObservation { Stage = ObservationStage.End };
        string Line(PeriodicObservation x) => "[" + PeriodicObservation.LogCategory + "] " + x.Encode();
        var buffer = new StructuredCaptureBuffer();
        buffer.Start();
        foreach (var x in new[] { start, net, net, native, native, screen, end })
            buffer.Append(PeriodicObservation.LogCategory, x.Encode());
        buffer.Stop();
        var rows = Read(buffer.Dump().Split('\n'));
        if (rows.Length != 7 || rows[1].Own != 1 || rows[5].CrowdedEstimateEnabled != true || Counts(rows) != (2, 2, 1, 1))
            throw new Exception("Periodic observer must preserve repeated equal values and independent stage counts.");
        if (rows.Any(x => x.Version != 3) || PeriodicObservation.Decode(Line(net).Replace("\"Version\":3", "\"Version\":2"))?.Version != 2
            || PeriodicObservation.Decode(Line(net).Replace("\"Version\":3", "\"Version\":1"))?.Version != 1)
            throw new Exception("Periodic observation v3 and historical codecs must remain readable.");
        try { Read(new[] { Line(start), Line(net) }); throw new Exception("Accepted partial observation"); }
        catch (InvalidDataException) { }
        try { Read(new[] { StructuredCaptureBuffer.IncompleteMarker, Line(start), Line(end) }); throw new Exception("Accepted incomplete observation"); }
        catch (FormatException) { }
        Console.WriteLine("Periodic observation codec and count regression tests passed.");
    }
}
