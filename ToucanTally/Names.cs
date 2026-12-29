using System.Collections.Generic;
using Dalamud.Game;
using ActionType = FFXIVClientStructs.FFXIV.Client.Game.ActionType;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace ToucanTally;

/// <summary>Looks up the name and icon of a skill, status or item by its number in the game's data.</summary>
internal sealed class Names
{
    private const uint SpellCategory = 2;
    private const uint WeaponskillCategory = 3;
    private const uint AbilityCategory = 4;

    private const uint AddonResist = 719;
    private const uint AddonMiss = 723;
    private const uint AddonDodge = 726;
    private const uint AddonInvulnerable = 731;
    private const uint AddonMp = 233;

    private readonly ExcelSheet<Action>? actions = Plugin.DataManager.GetExcelSheet<Action>();
    private readonly ExcelSheet<Status>? statuses = Plugin.DataManager.GetExcelSheet<Status>();
    private readonly ExcelSheet<Item>? items = Plugin.DataManager.GetExcelSheet<Item>();
    private readonly ExcelSheet<Addon>? addon = Plugin.DataManager.GetExcelSheet<Addon>();
    private readonly ExcelSheet<Addon>? addonEnglish = Plugin.DataManager.GetExcelSheet<Addon>(ClientLanguage.English);

    public Names()
    {
        Resist = AddonText(AddonResist, "Resist");
        Miss = AddonText(AddonMiss, "Miss");
        Dodge = AddonText(AddonDodge, "Dodge");
        Invulnerable = AddonText(AddonInvulnerable, "Invulnerable");
        Mp = AddonText(AddonMp, "MP");
    }

    public string Resist { get; }
    public string Miss { get; }
    public string Dodge { get; }
    public string Invulnerable { get; }
    public string Mp { get; }

    /// <summary>
    /// The game data has no general word for a heal-over-time tick or for a killing blow, so these are not
    /// available in the Addon sheet. Manual translations are offered for every client language instead.
    /// </summary>
    public string Regen => Plugin.DataManager.Language switch
    {
        ClientLanguage.Japanese => "リジェネ",
        ClientLanguage.German => "Regeneration",
        ClientLanguage.French => "Récupération",
        _ => "Regen",
    };

    /// <inheritdoc cref="Regen"/>
    public string KillingBlow => Plugin.DataManager.Language switch
    {
        ClientLanguage.Japanese => "とどめ",
        ClientLanguage.German => "Todesstoß",
        ClientLanguage.French => "Coup fatal",
        _ => "Killing blow",
    };

    /// <summary>
    /// Reads an Addon row in the client language. The row is first checked against its English text, so a row
    /// that moved in a patch is logged and shows the English word instead of an unrelated text.
    /// </summary>
    private string AddonText(uint row, string english)
    {
        var check = addonEnglish?.GetRowOrDefault(row)?.Text.ExtractText().Trim();
        if (!string.Equals(check, english, System.StringComparison.OrdinalIgnoreCase))
        {
            Plugin.Log.Verbose($"Addon row {row} reads \"{check}\" instead of \"{english}\"; using the English word.");
            return english;
        }

        var text = addon?.GetRowOrDefault(row)?.Text.ExtractText();
        return string.IsNullOrWhiteSpace(text) ? english : text.Trim();
    }

    private readonly Dictionary<(ActionType, uint), string> actionNames = new();
    private readonly Dictionary<uint, string> statusNames = new();
    private const int NameCacheLimit = 4096;

    public string ActionName(ActionType kind, uint id)
    {
        if (kind is not (ActionType.Action or ActionType.PvPAction or ActionType.Item)) return string.Empty;
        var key = (kind, id);
        if (actionNames.TryGetValue(key, out var cached)) return cached;
        var name = kind switch
        {
            ActionType.Action or ActionType.PvPAction => actions?.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty,
            ActionType.Item => items?.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty,
            _ => string.Empty,
        };
        if (actionNames.Count >= NameCacheLimit) actionNames.Clear();
        actionNames[key] = name;
        return name;
    }

    /// <summary>
    /// Icons in the game data that are only a blank placeholder: 405 is what almost every enemy attack and every
    /// triggered effect uses, and 784 is another generic one. Showing them would only draw an empty default icon.
    /// </summary>
    private static readonly HashSet<uint> PlaceholderIcons = [405, 784];

    /// <summary>
    /// Triggered or delayed effects whose own row has no icon, mapped to the action the player knows them by.
    /// Earthly Star's burst arrives as Stellar Burst / Stellar Explosion, and the Warrior's counter-attack as Retaliation.
    /// </summary>
    // Internal elemental summon attacks can borrow their corresponding hotbar icon.
    private readonly Dictionary<uint, uint> summonAttackIcons = new();

    private readonly Dictionary<uint, uint> validatedAliasIcons = new();

    private uint ValidatedActionIcon(uint id, string expected)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<Action>(ClientLanguage.English);
        if (sheet?.GetRowOrDefault(id) is not { } row ||
            !Events.GameDataRules.MatchesAction(row.Name.ExtractText(), expected, row.IsPvP))
        {
            Plugin.Log.Verbose($"Icon alias destination {id} no longer matches {expected}.");
            return 0;
        }
        uint icon = row.Icon;
        return PlaceholderIcons.Contains(icon) ? 0u : icon;
    }

    private uint SummonAttackIcon(uint id)
    {
        var pair = Events.GameDataRules.SummonAttack(id);
        if (pair.Item1.Length == 0) return 0;
        if (summonAttackIcons.TryGetValue(id, out var cached)) return cached;
        var sheet = Plugin.DataManager.GetExcelSheet<Action>(ClientLanguage.English);
        if (sheet == null || sheet.GetRowOrDefault(id) is not { } attack || attack.IsPvP ||
            !string.Equals(attack.Name.ExtractText(), pair.Item1, System.StringComparison.OrdinalIgnoreCase))
            return summonAttackIcons[id] = 0;
        var icons = new HashSet<uint>();
        foreach (var action in sheet)
        {
            if (action.IsPvP || action.ClassJob.RowId == 0 || action.ClassJobLevel == 0 ||
                !string.Equals(action.Name.ExtractText(), pair.Item2, System.StringComparison.OrdinalIgnoreCase))
                continue;
            uint icon = action.Icon;
            if (icon != 0 && !PlaceholderIcons.Contains(icon)) icons.Add(icon);
        }
        uint result = 0;
        if (icons.Count == 1) foreach (var icon in icons) result = icon;
        return summonAttackIcons[id] = result;
    }

    /// <summary>
    /// The icon of an action or item, or 0 when there is no real one, so that no icon is drawn at all. Placeholder
    /// icons count as unknown (unless the action is one of the aliases above, which borrow the icon of the action
    /// they belong to). PvP actions have real icons and are left alone.
    /// </summary>
    public uint ActionIcon(ActionType kind, uint id)
    {
        switch (kind)
        {
            case ActionType.Action or ActionType.PvPAction:
                uint icon = actions?.GetRowOrDefault(id)?.Icon ?? 0;
                if (icon != 0 && !PlaceholderIcons.Contains(icon))
                {
                    return icon;
                }

                if (kind == ActionType.Action && Events.GameDataRules.IconAliases.TryGetValue(id, out var aliasId))
                {
                    if (validatedAliasIcons.TryGetValue(id, out var cachedAlias)) return cachedAlias;
                    return validatedAliasIcons[id] = ValidatedActionIcon(aliasId, Events.GameDataRules.AliasDestinationName(aliasId));
                }

                return kind == ActionType.Action ? SummonAttackIcon(id) : 0;

            case ActionType.Item:
                return (uint)(items?.GetRowOrDefault(id)?.Icon ?? 0);

            default:
                return 0;
        }
    }

    /// <summary>
    /// True for a spell or weaponskill. Damage-over-time effects are applied by these (some with no hit of their own,
    /// such as Combust III), while pure debuffs such as Reprisal, Addle and Feint are abilities.
    /// </summary>
    public bool IsSpellOrWeaponskill(uint actionId)
    {
        var category = actions?.GetRowOrDefault(actionId)?.ActionCategory.RowId;
        return category is SpellCategory or WeaponskillCategory;
    }

    public Events.EventCategory? OwnCastCategory(uint actionId) =>
        actions?.GetRowOrDefault(actionId)?.ActionCategory.RowId switch
        {
            AbilityCategory => Events.EventCategory.OwnCast,
            SpellCategory => Events.EventCategory.OwnSpellCast,
            _ => null,
        };

    // English sheet descriptions provide a language-independent heuristic, not a potency table.
    private readonly ExcelSheet<Status>? periodicStatuses = Plugin.DataManager.GetExcelSheet<Status>(ClientLanguage.English);

    private readonly Events.PeriodicEvidence periodicEvidence = new();

    // A named tick is evidence of its kind, except for known non-repeating damage or triggered heals.
    // Validate the row first; unknown network values and combined ticks are not status evidence.
    public void ObservePeriodic(uint id, bool healing)
    {
        if (id == 0 || Events.PeriodicEvidence.IsNonRepeating(id, healing) || periodicEvidence.IsObserved(id, healing)) return;
        if (statuses?.GetRowOrDefault(id) is not null || periodicStatuses?.GetRowOrDefault(id) is not null)
            periodicEvidence.Observe(id, healing);
    }

    private readonly Dictionary<(uint, bool), bool> periodicKinds = new();
    public bool IsPeriodic(uint id, bool healing)
    {
        if (Events.PeriodicEvidence.IsNonRepeating(id, healing)) return false;
        if (periodicEvidence.IsObserved(id, healing)) return true;
        if (periodicKinds.TryGetValue((id, healing), out var cached)) return cached;
        var description = periodicStatuses?.GetRowOrDefault(id)?.Description.ExtractText() ?? string.Empty;
        return periodicKinds[(id, healing)] = Events.GameDataRules.MatchesPeriodicDescription(description, healing);
    }

    private readonly Dictionary<uint, bool> barrierKinds = new();
    public bool IsBarrier(uint id)
    {
        if (barrierKinds.TryGetValue(id, out var cached)) return cached;
        var description = periodicStatuses?.GetRowOrDefault(id)?.Description.ExtractText() ?? string.Empty;
        return barrierKinds[id] = Events.BarrierDescription.Matches(description);
    }

    private readonly Dictionary<uint, uint> periodicActionIcons = new();

    // Ground effects may report a status without a corresponding ApplyStatusTarget event.
    // Prefer a unique player PvE action icon over same-name PvP or NPC variants.
    public uint PeriodicActionIcon(uint statusId)
    {
        if (statusId == 0) return 0;
        if (periodicActionIcons.TryGetValue(statusId, out var cached)) return cached;
        var name = periodicStatuses?.GetRowOrDefault(statusId)?.Name.ExtractText();
        var englishActions = Plugin.DataManager.GetExcelSheet<Action>(ClientLanguage.English);
        // Some triggered effects use a recipient status name rather than the
        // hotbar action name (Nascent Glint -> Nascent Flash). Doton also has
        // internal helper rows. Prefer a verified player-facing action icon.
        var alias = Events.PeriodicIconAlias.Find(name);
        if (alias.ActionId != 0 && englishActions?.GetRowOrDefault(alias.ActionId) is { } actionRow
            && !actionRow.IsPvP && string.Equals(actionRow.Name.ExtractText(), alias.ActionName, System.StringComparison.Ordinal))
        {
            var aliasedIcon = ActionIcon(ActionType.Action, alias.ActionId);
            if (aliasedIcon != 0) return periodicActionIcons[statusId] = aliasedIcon;
        }
        uint icon = 0;
        var playerIcons = new HashSet<uint>();
        var allIcons = new HashSet<uint>();
        if (!string.IsNullOrWhiteSpace(name) && englishActions != null)
        {
            foreach (var action in englishActions)
            {
                if (!string.Equals(action.Name.ExtractText(), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                var candidate = ActionIcon(ActionType.Action, action.RowId);
                if (candidate == 0) continue;
                allIcons.Add(candidate);
                if (!action.IsPvP && action.ClassJob.RowId != 0 && action.ClassJobLevel > 0)
                    playerIcons.Add(candidate);
            }
        }
        var candidates = playerIcons.Count > 0 ? playerIcons : allIcons;
        if (candidates.Count == 1)
            foreach (var candidate in candidates) icon = candidate;
        periodicActionIcons[statusId] = icon;
        return icon;
    }

    // Built once from current game sheets, independently of locale and periodic attribution.
    // Lazy publishes the completed, read-only index to both the game and preview threads.
    private readonly System.Lazy<Events.StatusIconIndex> notificationIcons = new(BuildNotificationIcons);

    private static Events.StatusIconIndex BuildNotificationIcons()
    {
        var index = new Events.StatusIconIndex();
        var actionSheet = Plugin.DataManager.GetExcelSheet<Action>(ClientLanguage.English);
        var procSheet = Plugin.DataManager.GetExcelSheet<ActionProcStatus>(ClientLanguage.English);
        if (actionSheet != null)
        {
            foreach (var action in actionSheet)
            {
                if (action.IsPvP || !(action.IsPlayerAction || action.IsRoleAction ||
                    (action.ClassJob.RowId != 0 && action.ClassJobLevel > 0))) continue;
                var procStatus = action.ActionProcStatus.RowId == 0 ? 0u
                    : procSheet?.GetRowOrDefault(action.ActionProcStatus.RowId)?.Status.RowId ?? 0u;
                index.AddPlayerAction(action.Name.ExtractText(), action.StatusGainSelf.RowId, action.Icon, procStatus,
                    learned: action.IsRoleAction || (action.ClassJob.RowId != 0 && action.ClassJobLevel > 0));
            }
        }

        // General actions (including Sprint) have their own canonical hotbar icon.
        var generalSheet = Plugin.DataManager.GetExcelSheet<GeneralAction>(ClientLanguage.English);
        if (generalSheet != null && actionSheet != null)
        {
            foreach (var general in generalSheet)
            {
                var name = general.Name.ExtractText();
                var actionId = general.Action.RowId;
                if (actionId == 0 || actionSheet.GetRowOrDefault(actionId) is not { } action ||
                    !Events.GameDataRules.MatchesAction(action.Name.ExtractText(), name, action.IsPvP)) continue;
                if (general.Icon > 0) index.AddGeneralAction(name, actionId, (uint)general.Icon);
            }
        }
        return index;
    }

    internal (uint Icon, string Origin) NotificationActionIcon(uint statusId)
    {
        var name = periodicStatuses?.GetRowOrDefault(statusId)?.Name.ExtractText() ?? string.Empty;
        if (name.Length == 0) return (0, "unknown status");

        // Preserve the existing validated recipient/ground-effect exceptions.
        var alias = Events.PeriodicIconAlias.Find(name);
        if (alias.ActionId != 0)
        {
            var icon = ValidatedActionIcon(alias.ActionId, alias.ActionName);
            if (icon != 0) return (icon, "validated alias");
        }

        var mappedName = Events.GameDataRules.NotificationActionName(name);
        if (mappedName.Length != 0)
        {
            var mapped = notificationIcons.Value.LearnedIconForName(mappedName);
            if (mapped != 0) return (mapped, "validated action name");
        }
        return notificationIcons.Value.Resolve(statusId, name);
    }

    internal (uint Icon, string Origin, bool IsStatus) NotificationIcon(uint statusId, uint grantingAction,
        bool beneficial, BuffIconPreference preference)
    {
        var statusIcon = StatusIcon(statusId);
        if (preference == BuffIconPreference.OriginalStatus) return (statusIcon, "original status", true);
        if (beneficial && preference == BuffIconPreference.Smart)
        {
            var proc = ProcIcon(statusId);
            if (proc != 0) return (proc, "enabled ability", false);
        }
        if (grantingAction != 0)
        {
            var actual = notificationIcons.Value.GeneralIconForAction(grantingAction);
            if (actual != 0) return (actual, "observed general action", false);
            actual = ActionIcon(ActionType.Action, grantingAction);
            // Internal player-action variants can carry a status-sized icon. Prefer their
            // uniquely identified learned action, but never override a real learned action.
            var englishActions = Plugin.DataManager.GetExcelSheet<Action>(ClientLanguage.English);
            if (englishActions?.GetRowOrDefault(grantingAction) is { } row && !row.IsPvP &&
                !row.IsRoleAction && !(row.ClassJob.RowId != 0 && row.ClassJobLevel > 0))
            {
                var actionName = row.Name.ExtractText();
                var mappedName = Events.GameDataRules.NotificationActionName(actionName);
                var learned = notificationIcons.Value.LearnedIconForName(mappedName.Length != 0 ? mappedName : actionName);
                if (learned != 0 && learned != statusIcon) return (learned, "observed action; learned variant", false);
            }
            if (actual != 0 && actual != statusIcon) return (actual, "observed granting action", false);
        }
        var candidate = NotificationActionIcon(statusId);
        return candidate.Icon != 0 && candidate.Icon != statusIcon ? (candidate.Icon, candidate.Origin, false)
            : (statusIcon, candidate.Origin + "; status fallback", true);
    }

    private readonly Dictionary<uint, uint> procIcons = new();

    // Conservative English-name rules. Explicit aliases cover procs whose names differ
    // from the enabled action; Ready suffixes are resolved only to a unique PvE icon.
    public uint ProcIcon(uint statusId)
    {
        if (procIcons.TryGetValue(statusId, out var cached)) return cached;
        var name = periodicStatuses?.GetRowOrDefault(statusId)?.Name.ExtractText() ?? string.Empty;
        // Dualcast is a passive trait, not a castable action.
        if (name == "Dualcast")
        {
            var traits = Plugin.DataManager.GetExcelSheet<Trait>(ClientLanguage.English);
            if (traits != null)
                foreach (var trait in traits)
                    if (trait.Name.ExtractText() == "Dualcast" && trait.Icon > 0 && !PlaceholderIcons.Contains((uint)trait.Icon))
                        return procIcons[statusId] = (uint)trait.Icon;
        }
        // Follow-up actions can have no job level in the sheet. Use known action rows first.
        var explicitAction = Events.GameDataRules.ProcAction(name);
        if (explicitAction != 0)
        {
            var direct = ValidatedActionIcon(explicitAction, Events.GameDataRules.ProcActionName(name));
            if (direct != 0) return procIcons[statusId] = direct;
        }
        var linkedProc = notificationIcons.Value.ProcIconForStatus(statusId);
        if (linkedProc != 0) return procIcons[statusId] = linkedProc;
        var actionName = Events.GameDataRules.ProcName(name);
        return procIcons[statusId] = actionName.Length == 0 ? 0u
            : notificationIcons.Value.PlayerIconForName(actionName);
    }

    public string StatusName(uint id)
    {
        if (statusNames.TryGetValue(id, out var cached)) return cached;
        var name = statuses?.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty;
        if (statusNames.Count >= NameCacheLimit) statusNames.Clear();
        statusNames[id] = name;
        return name;
    }

    public uint StatusIcon(uint id)
    {
        return statuses?.GetRowOrDefault(id)?.Icon ?? 0;
    }

    /// <summary>True for a buff (a status that is good for whoever has it), false for a debuff or an unknown status.</summary>
    public bool IsBeneficial(uint statusId)
    {
        return statuses?.GetRowOrDefault(statusId)?.StatusCategory == 1;
    }

    public string Action(ActionType kind, uint id)
    {
        return $"{ActionName(kind, id)}#{id} icon={ActionIcon(kind, id)}";
    }

    public string Status(uint id)
    {
        return $"{StatusName(id)}#{id} icon={StatusIcon(id)}";
    }
}
