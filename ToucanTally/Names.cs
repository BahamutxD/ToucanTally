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
    private static readonly Dictionary<uint, uint> IconAliases = new()
    {
        [7440] = 7439,
        [7441] = 7439,
        [8324] = 7439,
        [44402] = 7439,
        [44403] = 7439,
        [44404] = 7439,
        [18990] = 36923,
    };

    // Internal elemental summon attacks can borrow their corresponding hotbar icon.
    private readonly Dictionary<uint, uint> summonAttackIcons = new();

    private uint SummonAttackIcon(uint id)
    {
        var pair = id switch
        {
            0x64F3u => ("Glittering Ruby", "Summon Ruby"),
            0x64F4u => ("Glittering Topaz", "Summon Topaz"),
            0x64F5u => ("Glittering Emerald", "Summon Emerald"),
            0x64F6u => ("Burning Strike", "Summon Ifrit"),
            0x64F7u => ("Rock Buster", "Summon Titan"),
            0x64F8u => ("Aerial Slash", "Summon Garuda"),
            0x64F9u => ("Inferno", "Summon Ifrit"),
            0x64FAu => ("Earthen Fury", "Summon Titan"),
            0x64FBu => ("Aerial Blast", "Summon Garuda"),
            0x64FCu => ("Inferno II", "Summon Ifrit II"),
            0x64FDu => ("Earthen Fury II", "Summon Titan II"),
            0x64FEu => ("Aerial Blast II", "Summon Garuda II"),
            _ => (string.Empty, string.Empty),
        };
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

                if (IconAliases.TryGetValue(id, out var aliasId))
                {
                    uint aliasIcon = actions?.GetRowOrDefault(aliasId)?.Icon ?? 0;
                    return PlaceholderIcons.Contains(aliasIcon) ? 0u : aliasIcon;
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

    public bool IsAbility(uint actionId)
    {
        return actions?.GetRowOrDefault(actionId)?.ActionCategory.RowId == AbilityCategory;
    }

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
        var text = description.ToLowerInvariant();
        return periodicKinds[(id, healing)] = healing
            ? text.Contains("regenerating hp") || text.Contains("restoring hp over time") || text.Contains("hp is gradually restored") || text.Contains("healing over time")
            : text.Contains("damage over time") || text.Contains("sustained damage") || (text.Contains("sustained") && text.Contains("damage"));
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
        var explicitAction = name switch
        {
            "Wrathful" => 36924u,
            "Primal Ruination Ready" => 36925u,
            _ => 0u,
        };
        if (explicitAction != 0)
        {
            var direct = ActionIcon(ActionType.Action, explicitAction);
            if (direct != 0) return procIcons[statusId] = direct;
        }
        var actionName = name switch
        {
            "Firestarter" => "Fire III",
            "Thunderhead" => "Thunder",
            "Wrathful" => "Primal Wrath",
            "Dive Ready" => "Mirage Dive",
            "Silken Symmetry" => "Reverse Cascade",
            "Silken Flow" => "Fountainfall",
            _ => name.EndsWith(" Ready", System.StringComparison.OrdinalIgnoreCase)
                ? name[..^6] : string.Empty,
        };
        var icons = new HashSet<uint>();
        var sheet = Plugin.DataManager.GetExcelSheet<Action>(ClientLanguage.English);
        if (actionName.Length != 0 && sheet != null)
        {
            foreach (var action in sheet)
            {
                if (action.IsPvP ||
                    !string.Equals(action.Name.ExtractText(), actionName, System.StringComparison.OrdinalIgnoreCase)) continue;
                var icon = ActionIcon(ActionType.Action, action.RowId);
                if (icon != 0) icons.Add(icon);
            }
        }
        uint result = 0;
        if (icons.Count == 1) foreach (var icon in icons) result = icon;
        return procIcons[statusId] = result;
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
