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

    public string Resist => AddonText(AddonResist, "Resist");
    public string Miss => AddonText(AddonMiss, "Miss");
    public string Dodge => AddonText(AddonDodge, "Dodge");
    public string Invulnerable => AddonText(AddonInvulnerable, "Invulnerable");
    public string Mp => AddonText(AddonMp, "MP");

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

    private string AddonText(uint row, string fallback)
    {
        var text = addon?.GetRowOrDefault(row)?.Text.ExtractText();
        return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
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

    public string Action(ActionType kind, uint id)
    {
        return $"{ActionName(kind, id)}#{id} icon={ActionIcon(kind, id)}";
    }

    public string Status(uint id)
    {
        return $"{StatusName(id)}#{id} icon={StatusIcon(id)}";
    }
}
