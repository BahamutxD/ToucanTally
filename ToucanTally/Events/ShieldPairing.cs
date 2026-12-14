namespace ToucanTally.Events;

/// <summary>Pair a shield and a heal only with positive, matching packet execution evidence.</summary>
internal static class ShieldPairing
{
    public static bool SameExecution(CombatEvent first, CombatEvent second)
        => first.ExecutionId != 0 && first.ExecutionId == second.ExecutionId
            && first.SourceId != 0 && first.SourceId == second.SourceId
            && first.TargetId != 0 && first.TargetId == second.TargetId
            && first.ActionId != 0 && first.ActionId == second.ActionId;
    // Keep the observed shield, not the hidden healing or overheal, in the cast total.
    public static CombatEvent ShieldOnlyContribution(CombatEvent heal) => new()
    {
        Category = heal.Category, Label = heal.Label, Name = heal.Name, LabelIsSkill = heal.LabelIsSkill,
        Actor = heal.Actor, ActorRole = heal.ActorRole, SourceId = heal.SourceId, TargetId = heal.TargetId,
        ActionId = heal.ActionId, ExecutionId = heal.ExecutionId, ExpectedHits = heal.ExpectedHits,
        CombinedHealHits = heal.CombinedHealHits, IconId = heal.IconId, ShieldAmount = heal.ShieldAmount,
    };
}
