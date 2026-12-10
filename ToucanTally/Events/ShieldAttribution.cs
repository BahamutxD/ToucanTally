namespace ToucanTally.Events;

/// <summary>Attribution of a pending net shield gain. Separate executions cannot safely share one gauge baseline.</summary>
internal struct ShieldAttribution
{
    public readonly uint Source;
    public readonly uint Action;
    public readonly long ExecutionId;
    private readonly bool own;
    internal bool Owned => own && !Ambiguous;
    public bool HasHeal { get; private set; }
    public bool Ambiguous { get; private set; }

    public ShieldAttribution(uint source, uint action, long executionId, bool own, bool hasHeal)
    {
        Source = source;
        Action = action;
        ExecutionId = executionId;
        this.own = own;
        HasHeal = hasHeal;
        Ambiguous = false;
    }

    public void Merge(uint source, uint action, long executionId, bool own, bool hasHeal)
    {
        if (Source != source || Action != action || ExecutionId != executionId || this.own != own)
            Ambiguous = true;
        HasHeal |= hasHeal;
    }

    public bool CanDisplay(uint local, uint target) => local != 0 && !Ambiguous && (own || target == local);

    public static bool IsCurrent(long at, long now) => now >= at && now - at <= 3000;

    public static uint EstimateGain(uint maxHp, int baseline, int current)
        => current > baseline ? (uint)((ulong)maxHp * (uint)(current - baseline) / 100) : 0u;
}
