using Dalamud.Game;
using ActionType = FFXIVClientStructs.FFXIV.Client.Game.ActionType;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace ToucanTally;

/// <summary>Looks up the name and icon of a skill, status or item by its number in the game's data.</summary>
internal sealed class Names
{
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

    public string ActionName(ActionType kind, uint id)
    {
        return kind switch
        {
            ActionType.Action or ActionType.PvPAction => actions?.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty,
            ActionType.Item => items?.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty,
            _ => string.Empty,
        };
    }

    public uint ActionIcon(ActionType kind, uint id)
    {
        return kind switch
        {
            ActionType.Action or ActionType.PvPAction => actions?.GetRowOrDefault(id)?.Icon ?? 0,
            ActionType.Item => items?.GetRowOrDefault(id)?.Icon ?? 0,
            _ => 0,
        };
    }

    public bool IsAbility(uint actionId)
    {
        return actions?.GetRowOrDefault(actionId)?.ActionCategory.RowId == AbilityCategory;
    }

    public string StatusName(uint id)
    {
        return statuses?.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty;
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
