using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ToucanTally.Events;

internal static class CaptureReport
{
    private sealed class Totals
    {
        public long Records, Hits, Amount, Overheal, Shield, Estimated;
    }

    private static Dictionary<(bool Displayed, EventCategory Category, string Skill), Totals> Read(IEnumerable<string> lines)
    {
        var result = new Dictionary<(bool, EventCategory, string), Totals>();
        foreach (var line in lines)
        {
            var record = CombatCapture.DecodeLine(line);
            if (record == null) continue;
            var key = (record.Displayed, record.Category, record.Skill);
            if (!result.TryGetValue(key, out var total)) result.Add(key, total = new Totals());
            total.Records++;
            total.Hits += record.Hits;
            total.Amount += record.Amount;
            total.Overheal += record.Overheal;
            total.Shield += record.ShieldAmount;
            if (record.EstimatedLabel) total.Estimated++;
        }
        return result;
    }

    public static void Print(string path)
    {
        var report = Read(File.ReadLines(path));
        if (report.Count == 0) throw new InvalidDataException("No CombatCapture records found.");
        Console.WriteLine("Captured output totals (built and displayed are separate stages; never add them together).");
        Console.WriteLine("Stage | Category | Skill | Records | Hits | Amount | Overheal | Attached shield | Estimated records");
        foreach (var (key, total) in report.OrderBy(x => x.Key.Displayed).ThenBy(x => x.Key.Category).ThenBy(x => x.Key.Skill, StringComparer.Ordinal))
            Console.WriteLine($"{(key.Displayed ? "displayed" : "built")} | {key.Category} | {key.Skill} | {total.Records} | {total.Hits} | {total.Amount} | {total.Overheal} | {total.Shield} | {total.Estimated}");
    }

    public static void Test()
    {
        var combat = new CombatEvent
        {
            Category = EventCategory.OutgoingHeal, Label = "~ Regen", Actor = "Do not capture this actor name",
            Amount = 100, Overheal = 25, ShieldAmount = 30, Hits = 2,
            SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 4, ExpectedHits = 2, IsTick = true,
        };
        var line = "00:00:00.000 [CombatCapture] " + CombatCapture.Encode(combat, false, 42);
        var decoded = CombatCapture.DecodeLine(line);
        if (decoded == null || decoded.AtMs != 42 || decoded.Displayed || decoded.Amount != 100
            || decoded.Overheal != 25 || decoded.ShieldAmount != 30 || decoded.Hits != 2
            || decoded.SourceId != 1 || decoded.TargetId != 2 || decoded.ActionId != 3 || decoded.ExecutionId != 4
            || decoded.ExpectedHits != 2 || !decoded.IsTick || !decoded.EstimatedLabel
            || line.Contains(combat.Actor, StringComparison.Ordinal))
            throw new Exception("Combat capture round-trip failed");
        var result = Read(new[] { "Unrelated debug line", line, line,
            "[CombatCapture] " + CombatCapture.Encode(combat, true, 43) });
        var built = result[(false, EventCategory.OutgoingHeal, "~ Regen")];
        var displayed = result[(true, EventCategory.OutgoingHeal, "~ Regen")];
        if (result.Count != 2 || built.Amount != 200 || built.Hits != 4 || built.Overheal != 50
            || built.Shield != 60 || built.Estimated != 2 || displayed.Amount != 100 || displayed.Records != 1)
            throw new Exception("Combat capture report must preserve stages and sums");
        try
        {
            CombatCapture.DecodeLine("[CombatCapture] {\"Version\":999}");
            throw new Exception("Unsupported capture version accepted");
        }
        catch (FormatException) { }
        var old = CombatCapture.DecodeLine(line.Replace("\"Version\":2", "\"Version\":1", StringComparison.Ordinal));
        if (old == null || old.Version != 1 || old.Amount != 100)
            throw new Exception("Historical v1 damage/healing recordings must remain readable.");
        var notification = new CombatEvent
        {
            Category = EventCategory.OwnCast, Label = "Chain Stratagem", ActionId = 99,
        };
        var castLine = "[CombatCapture] " + CombatCapture.Encode(notification, false, 44);
        var cast = CombatCapture.DecodeLine(castLine);
        if (cast == null || cast.Category != EventCategory.OwnCast || cast.ActionId != 99
            || cast.Skill != "Chain Stratagem" || cast.Amount != 0 || cast.Displayed)
            throw new Exception("Zero-amount cast notification round-trip failed.");
        var castReport = Read(new[] { castLine, "[CombatCapture] " + CombatCapture.Encode(notification, true, 45) });
        if (castReport.Count != 2 || castReport[(false, EventCategory.OwnCast, "Chain Stratagem")].Hits != 1
            || castReport[(true, EventCategory.OwnCast, "Chain Stratagem")].Hits != 1)
            throw new Exception("Notification report must retain built and routed stages.");
        var spellNotification = new CombatEvent { Category = EventCategory.OwnSpellCast, Label = "Malefic", ActionId = 100 };
        var spell = CombatCapture.DecodeLine("[CombatCapture] " + CombatCapture.Encode(spellNotification, true, 46));
        if (spell == null || spell.Category != EventCategory.OwnSpellCast || !spell.Displayed)
            throw new Exception("Spell cast notification round-trip failed.");
        foreach (var category in new[] { EventCategory.BuffGain, EventCategory.BuffFade,
            EventCategory.DebuffGain, EventCategory.DebuffFade })
        {
            var status = CombatCapture.DecodeLine("[CombatCapture] " + CombatCapture.Encode(
                new CombatEvent { Category = category, Label = "+ Status", Name = "Status" }, false, 46));
            if (status == null || status.Category != category || status.Skill != "Status")
                throw new Exception("Status notification capture failed.");
        }
        try
        {
            CombatCapture.DecodeLine(castLine.Replace("\"Version\":2", "\"Version\":1", StringComparison.Ordinal));
            throw new Exception("Notification cannot claim the original v1 schema.");
        }
        catch (FormatException) { }
        Console.WriteLine("Combat capture codec, notifications and report tests passed.");
    }
}
