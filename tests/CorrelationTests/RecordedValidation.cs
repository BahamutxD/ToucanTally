using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ToucanTally.Events;

/// <summary>Offline output-level replay and normalized reference comparison, not native packet replay.</summary>
internal static class RecordedValidation
{
    private readonly record struct Key(EventCategory Category, string Skill);
    private sealed class Totals
    {
        public long Hits, Amount, Overheal, Estimates;
        public void Add(long hits, long amount, long overheal, bool estimated = false)
        {
            checked { Hits += hits; Amount += amount; Overheal += overheal; }
            if (estimated) Estimates++;
        }
    }

    private static bool Comparable(EventCategory category)
        => category is EventCategory.OutgoingDamage or EventCategory.OutgoingHeal;

    private static string SkillName(string skill) => skill.StartsWith("~", StringComparison.Ordinal)
        ? skill[1..].TrimStart() : skill;

    private static List<CapturedCombat> ReadBuilt(IEnumerable<string> lines)
    {
        var records = new List<CapturedCombat>();
        foreach (var line in lines)
        {
            var record = CombatCapture.DecodeLine(line);
            if (record != null && !record.Displayed && Comparable(record.Category))
                records.Add(record);
        }
        if (records.Count == 0) throw new InvalidDataException("No comparable built outgoing records.");
        return records;
    }

    // Overlay directions describe the recipient, whereas a player's parser totals
    // normally include heals to themselves. Normalize only supported ownership evidence.
    private sealed record ReferenceInput(List<CapturedCombat> Records, int SelfHeals, int SummonSelfHeals,
        int UnresolvedIncoming, long UnresolvedEffective, int OtherIncoming);

    private static ReferenceInput NormalizeReferenceInput(IEnumerable<CapturedCombat> input)
    {
        var built = input.Where(r => !r.Displayed).ToArray();
        var localTargets = built.Where(r => r.Category is EventCategory.IncomingDamage
            or EventCategory.IncomingHeal or EventCategory.IncomingShield)
            .Select(r => r.TargetId).Where(id => id != 0).Distinct().ToArray();
        if (localTargets.Length > 1)
            throw new InvalidDataException("Multiple incoming recipient IDs: compare one player and encounter at a time.");
        var local = localTargets.Length == 1 ? localTargets[0] : 0u;

        // An outgoing action identifies an owned source for that execution, not for
        // all future uses of that entity ID. Do not infer ownership by name or amount.
        var ownedExecutions = built.Where(r => r.Category is EventCategory.OutgoingDamage
            or EventCategory.OutgoingHeal or EventCategory.OutgoingShield)
            .Where(r => r.SourceId != 0 && r.ActionId != 0 && r.ExecutionId > 0)
            .Select(r => (r.SourceId, r.ActionId, r.ExecutionId)).ToHashSet();
        var records = new List<CapturedCombat>();
        int self = 0, summon = 0, unresolved = 0, other = 0;
        long unresolvedEffective = 0;
        foreach (var record in built)
        {
            if (Comparable(record.Category))
            {
                records.Add(record);
                continue;
            }
            if (record.Category != EventCategory.IncomingHeal) continue;
            var localRecipient = local != 0 && record.TargetId == local;
            // Direct screen-log heals can identify the recipient as their apparent
            // source (observed with Panhaima). Require an actual cast correlation.
            // Tick sources are taken from the matched tick message instead.
            var selfSource = localRecipient && record.SourceId == local;
            var directEvidence = record.ActionId != 0 && record.ExecutionId > 0;
            if (selfSource && (record.IsTick || directEvidence))
            {
                self++;
                records.Add(record with { Category = EventCategory.OutgoingHeal });
            }
            else if (localRecipient && record.SourceId != 0 && record.SourceId != local && directEvidence
                && ownedExecutions.Contains((record.SourceId, record.ActionId, record.ExecutionId)))
            {
                summon++;
                records.Add(record with { Category = EventCategory.OutgoingHeal });
            }
            else if (!localRecipient || selfSource || record.SourceId == 0)
            {
                unresolved++;
                unresolvedEffective += (long)record.Amount - record.Overheal;
            }
            else other++; // Other-source heals without matching owned-execution evidence.
        }
        if (records.Count == 0) throw new InvalidDataException("No comparable built player records.");
        return new(records, self, summon, unresolved, unresolvedEffective, other);
    }

    private static Dictionary<Key, Totals> CaptureTotals(IEnumerable<CapturedCombat> records)
    {
        var totals = new Dictionary<Key, Totals>();
        foreach (var record in records)
        {
            var key = new Key(record.Category, SkillName(record.Skill));
            if (!totals.TryGetValue(key, out var sum)) totals.Add(key, sum = new Totals());
            sum.Add(record.Hits, record.Amount, record.Overheal, record.EstimatedLabel);
        }
        return totals;
    }

    private static Dictionary<Key, Totals> ReferenceTotals(IEnumerable<string> lines)
    {
        using var rows = lines.GetEnumerator();
        if (!rows.MoveNext() || rows.Current != "Category\tSkill\tHits\tAmount\tOverheal")
            throw new InvalidDataException("Expected TSV header: Category, Skill, Hits, Amount, Overheal");
        var result = new Dictionary<Key, Totals>();
        var row = 1;
        while (rows.MoveNext())
        {
            row++;
            if (string.IsNullOrWhiteSpace(rows.Current)) continue;
            var fields = rows.Current.Split('\t');
            if (fields.Length != 5 || !Enum.TryParse<EventCategory>(fields[0], out var category)
                || !Comparable(category) || string.IsNullOrWhiteSpace(fields[1])
                || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var hits)
                || !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
                || !long.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var overheal)
                || overheal > amount || (category == EventCategory.OutgoingDamage && overheal != 0))
                throw new InvalidDataException($"Invalid normalized reference row {row}");
            var key = new Key(category, fields[1]);
            if (!result.TryGetValue(key, out var total)) result.Add(key, total = new Totals());
            total.Add(hits, amount, overheal);
        }
        if (result.Count == 0) throw new InvalidDataException("Reference has no comparable rows.");
        return result;
    }

    public static void Compare(string capture, string reference)
    {
        var input = NormalizeReferenceInput(File.ReadLines(capture)
            .Select(CombatCapture.DecodeLine).OfType<CapturedCombat>());
        var actual = CaptureTotals(input.Records);
        var expected = ReferenceTotals(File.ReadLines(reference));
        Console.WriteLine("Built player totals, including evidence-supported self-heals; positive deltas mean ToucanTally is higher.");
        Console.WriteLine($"Included self heals: {input.SelfHeals}; same-execution owned-source self heals: {input.SummonSelfHeals}.");
        Console.WriteLine($"Unresolved incoming heals excluded: {input.UnresolvedIncoming} ({input.UnresolvedEffective} effective); other-source incoming heals without owned-execution evidence excluded: {input.OtherIncoming}.");
        Console.WriteLine("Excluded records may include unattributed owned effects. Differences are diagnostic, not proof of parser error.");
        Console.WriteLine("Category | Skill | Present in | Hits delta | Raw delta | Effective delta | Overheal delta | Estimated records");
        foreach (var key in actual.Keys.Union(expected.Keys).OrderBy(k => k.Category).ThenBy(k => k.Skill, StringComparer.Ordinal))
        {
            var hasActual = actual.TryGetValue(key, out var a);
            var hasExpected = expected.TryGetValue(key, out var b);
            a ??= new Totals();
            b ??= new Totals();
            Console.WriteLine($"{key.Category} | {key.Skill} | {(hasActual && hasExpected ? "both" : hasActual ? "capture only" : "reference only")} | {a.Hits - b.Hits} | {a.Amount - b.Amount} | {(a.Amount - a.Overheal) - (b.Amount - b.Overheal)} | {a.Overheal - b.Overheal} | {a.Estimates}");
        }
    }

    private static List<CombatEvent> ReplayRecords(IEnumerable<CapturedCombat> input)
    {
        var aggregator = new Aggregator();
        var output = new List<CombatEvent>();
        long? previous = null;
        foreach (var record in input.OrderBy(r => r.AtMs))
        {
            if (previous.HasValue)
                aggregator.Tick((float)Math.Min(5.0, Math.Max(0.0, ((double)record.AtMs - previous.Value) / 1000)), output);
            previous = record.AtMs;
            aggregator.Add(new CombatEvent
            {
                Category = record.Category, Label = record.Skill,
                SourceId = record.SourceId, TargetId = record.TargetId, ActionId = record.ActionId,
                ExecutionId = record.ExecutionId, ExpectedHits = record.ExpectedHits,
                Amount = record.Amount, Overheal = record.Overheal, ShieldAmount = record.ShieldAmount,
                IsTick = record.IsTick, IsAutoAttack = record.AutoAttack, Modifier = record.Modifier,
            }, 0, output, automatic: true);
        }
        aggregator.Tick(5f, output);
        return output;
    }

    public static void Replay(string path)
    {
        var records = ReadBuilt(File.ReadLines(path));
        if (records.Any(r => r.Hits != 1))
            throw new InvalidDataException("Replay expects individual built impacts, not pre-merged records.");
        var output = ReplayRecords(records);
        foreach (var category in records.Select(r => r.Category).Distinct())
        {
            var input = records.Where(r => r.Category == category).ToArray();
            var emitted = output.Where(r => r.Category == category).ToArray();
            long inputAmount = input.Sum(r => (long)r.Amount), outputAmount = emitted.Sum(r => (long)r.Amount);
            long inputOverheal = input.Sum(r => (long)r.Overheal), outputOverheal = emitted.Sum(r => (long)r.Overheal);
            long inputShield = input.Sum(r => (long)r.ShieldAmount), outputShield = emitted.Sum(r => (long)r.ShieldAmount);
            if (inputAmount != outputAmount || inputOverheal != outputOverheal || inputShield != outputShield
                || input.Length != emitted.Sum(r => (long)r.Hits))
                throw new InvalidDataException($"Replay failed to conserve {category} totals.");
            Console.WriteLine($"{category}: {input.Length} impacts -> {emitted.Length} lines; amount {outputAmount}, overheal {outputOverheal}, shield {outputShield} conserved");
        }
        Console.WriteLine("Output replay passed. Automatic merging only, no filters or shield pairing; not a replay of native packets.");
    }

    public static void Test()
    {
        CapturedCombat Record(long at, uint amount, bool displayed = false)
            => new(CombatCapture.Version, at, displayed, EventCategory.OutgoingDamage, "~ Test", 1, 2, 3, 10, 2,
                amount, 0, 0, 1, false, false, true, null);
        var first = Record(100, 100);
        var second = Record(800, 200);
        var totals = CaptureTotals(new[] { first, second });
        var reference = ReferenceTotals(new[] { "Category\tSkill\tHits\tAmount\tOverheal",
            "OutgoingDamage\tTest\t1\t100\t0", "OutgoingDamage\tTest\t1\t200\t0",
            "OutgoingHeal\tOther\t1\t50\t10" });
        var key = new Key(EventCategory.OutgoingDamage, "Test");
        if (totals[key].Amount != 300 || totals[key].Hits != 2 || totals[key].Estimates != 2
            || reference[key].Amount != 300 || reference.Count != 2 || totals.Count != 1)
            throw new Exception("Normalized reference comparison failed");
        var replay = ReplayRecords(new[] { second, first });
        if (replay.Count != 1 || replay[0].Amount != 300 || replay[0].Hits != 2 || replay[0].ExecutionId != 10)
            throw new Exception("Recorded output replay failed");
        var late = ReplayRecords(new[] { first, Record(3100, 200) });
        if (late.Count != 2 || late.Sum(r => (long)r.Amount) != 300 || late.Sum(r => r.Hits) != 2)
            throw new Exception("Late recorded impacts must conserve totals");
        try
        {
            ReferenceTotals(new[] { "Category\tSkill\tHits\tAmount\tOverheal", "OutgoingHeal\tTest\t1\t100\t101" });
            throw new Exception("Invalid reference accepted");
        }
        catch (InvalidDataException) { }
        // Synthetic fixture based on live findings; no original actor IDs or capture retained.
        CapturedCombat Heal(EventCategory category, uint source, uint target, long id, uint action = 20, bool tick = false)
            => new(CombatCapture.Version, 100, false, category, "Heal", source, target, action, id, 1,
                100, 25, 0, 1, tick, false, false, null);
        var direct = Heal(EventCategory.IncomingHeal, 1, 1, 4);
        var ownTick = Heal(EventCategory.IncomingHeal, 1, 1, 0, 0, true);
        var summonedOther = Heal(EventCategory.OutgoingHeal, 2, 3, 5);
        var summonedSelf = Heal(EventCategory.IncomingHeal, 2, 1, 5);
        var uncorrelatedSelf = Heal(EventCategory.IncomingHeal, 1, 1, 0, 99);
        var unknownSource = Heal(EventCategory.IncomingHeal, 0, 1, 0);
        var unrelatedOther = Heal(EventCategory.IncomingHeal, 2, 1, 6);
        var wrongAction = Heal(EventCategory.IncomingHeal, 2, 1, 5, 21);
        var normalized = NormalizeReferenceInput(new[] { direct, ownTick, summonedOther, summonedSelf,
            uncorrelatedSelf, unknownSource, unrelatedOther, wrongAction, direct with { Displayed = true } });
        var healKey = new Key(EventCategory.OutgoingHeal, "Heal");
        var normalizedTotals = CaptureTotals(normalized.Records)[healKey];
        if (normalized.SelfHeals != 2 || normalized.SummonSelfHeals != 1 || normalized.UnresolvedIncoming != 2
            || normalized.OtherIncoming != 2 || normalized.UnresolvedEffective != 150
            || normalizedTotals.Hits != 4 || normalizedTotals.Amount != 400 || normalizedTotals.Overheal != 100)
            throw new Exception("Reference normalization must include supported self-heals only, without double counting.");
        try
        {
            NormalizeReferenceInput(new[] { direct, direct with { TargetId = 99 } });
            throw new Exception("Mixed local recipients accepted");
        }
        catch (InvalidDataException) { }
        Console.WriteLine("Normalized reference, self-heal attribution and output replay tests passed.");
    }
}
