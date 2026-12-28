namespace ToucanTally.Events;

/// <summary>
/// This is the event class for received combat events.
/// This is built on the game thread, consumed on the UI thread, never mutated.
/// </summary>
internal sealed class CombatEvent
{
    public required EventCategory Category { get; init; }

    /// <summary>Action or status name. Empty for lines that are only an amount.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>
    /// False when the label is a word such as "MP" or "Regen" rather than a skill or status name, so the
    /// "Hide skill names" option leaves it alone.
    /// </summary>
    public bool LabelIsSkill { get; init; } = true;

    /// <summary>True for a weapon auto-attack (not a damage-over-time tick).</summary>
    public bool IsAutoAttack { get; init; }

    /// <summary>
    /// The plain action or status name when the label puts a word or sign in front of it, such as a miss or a buff.
    /// The Filters page matches on this. Null when the label is the plain name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The other actor's name: 
    /// - the healer on incoming heals;
    /// - the enemy on incoming damage;
    /// - the target on outgoings heals.
    /// </summary>
    public string Actor { get; init; } = string.Empty;

    public Role ActorRole { get; init; }
    public long ExecutionId { get; init; }
    public int ExpectedHits { get; init; }
    // Positive only for a matched owned heal execution with self and other recipients.
    public int CombinedHealHits { get; init; }
    // Presentation-only identity from an already-attributed owned shield or named grouped HoT.
    // An estimated HoT keeps its public SourceId=0; this is not new packet source evidence.
    internal uint SupportMergeSource { get; init; }
    internal uint SupportMergeStatus { get; init; }
    internal long SupportObservedAt { get; init; }
    public uint Amount { get; init; }
    public uint ShieldAmount { get; set; }
    public bool PureShield { get; init; }
    public uint SourceId { get; init; }
    public uint TargetId { get; init; }
    public uint ActionId { get; init; }
    public uint Overheal { get; init; }
    public uint IconId { get; init; }
    /// <summary>Presentation provenance: the notification uses the game status icon, not an action icon.</summary>
    public bool IconIsStatus { get; init; }
    public uint[]? PeriodicIcons { get; init; }
    public Modifier? Modifier { get; init; }

    /// <summary>
    /// How many hits were merged into this one text, for example 5 for "(5 hits)". 1 when nothing was merged.
    /// </summary>
    public int Hits { get; init; } = 1;
    public int Crits { get; init; }

    /// <summary>True for a damage-over-time or heal-over-time tick (no action of its own, just a status ticking).</summary>
    public bool IsTick { get; init; }

    public bool IsCrit => Modifier is Events.Modifier.Crit or Events.Modifier.CritDirectHit;
}
