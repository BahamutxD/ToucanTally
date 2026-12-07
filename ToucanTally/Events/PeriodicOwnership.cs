namespace ToucanTally.Events;

/// <summary>Who a periodic tick belongs to when the server named its status but not its source.</summary>
internal enum PeriodicOwner
{
    /// <summary>No instance of the status on the target is yours.</summary>
    NotYours,

    /// <summary>Every instance of the status on the target is yours.</summary>
    Yours,

    /// <summary>Yours and someone else's share the status, so the tick cannot be told apart.</summary>
    Ambiguous,
}

internal static class PeriodicOwnership
{
    /// <summary>
    /// Counts the instances of the named status on the target: yours and anyone else's, including instances whose
    /// source is unknown. Only a status with no foreign instance can safely be shown as yours.
    /// </summary>
    public static PeriodicOwner Classify(int own, int foreign)
        => own <= 0 ? PeriodicOwner.NotYours : foreign <= 0 ? PeriodicOwner.Yours : PeriodicOwner.Ambiguous;

    /// <summary>A matched nonzero source overrides inference from active statuses. Null means no source evidence.</summary>
    public static PeriodicOwner? ClassifySource(bool matched, uint sourceId, bool isYours)
        => !matched || sourceId == 0 ? null : isYours ? PeriodicOwner.Yours : PeriodicOwner.NotYours;
}
