namespace ToucanTally.Events;

/// <summary>Pair a shield and a heal only with positive, matching packet execution evidence.</summary>
internal static class ShieldPairing
{
    public static bool SameExecution(CombatEvent first, CombatEvent second)
        => first.ExecutionId != 0 && first.ExecutionId == second.ExecutionId
            && first.SourceId != 0 && first.SourceId == second.SourceId
            && first.TargetId != 0 && first.TargetId == second.TargetId
            && first.ActionId != 0 && first.ActionId == second.ActionId;
}
