using System;
using System.Collections.Generic;

namespace ToucanTally.Events;

/// <summary>Presentation-only candidates from the current client sheets. Ambiguous tiers never
/// guess a weaker match. Duplicate rows sharing an icon are not ambiguous.</summary>
internal sealed class StatusIconIndex
{
    private struct UniqueIcon
    {
        public uint Icon;
        public bool Ambiguous;
        public int Rank;

        public void Add(uint icon, int rank)
        {
            if (icon == 0 || icon is 405 or 784 || rank < Rank) return;
            if (Icon == 0 || rank > Rank)
            {
                Icon = icon;
                Rank = rank;
                Ambiguous = false;
            }
            else if (Icon != icon) Ambiguous = true;
        }

        public readonly uint Result => Ambiguous ? 0u : Icon;
    }

    private readonly Dictionary<string, UniqueIcon> generalByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<uint, UniqueIcon> generalByAction = new();
    private readonly Dictionary<uint, UniqueIcon> linkedByStatus = new();
    private readonly Dictionary<uint, Dictionary<string, UniqueIcon>> linkedByName = new();
    private readonly Dictionary<uint, UniqueIcon> procByStatus = new();
    private readonly Dictionary<string, UniqueIcon> playerByName = new(StringComparer.OrdinalIgnoreCase);

    private static void Add<TKey>(Dictionary<TKey, UniqueIcon> map, TKey key, uint icon, int rank = 1) where TKey : notnull
    {
        if (icon == 0 || icon is 405 or 784) return;
        map.TryGetValue(key, out var value);
        value.Add(icon, rank);
        map[key] = value;
    }

    public void AddPlayerAction(string name, uint selfStatus, uint icon, uint procStatus = 0, bool learned = true)
    {
        // Learned and role actions beat internal variants with the same name/link.
        var rank = learned ? 2 : 1;
        if (!string.IsNullOrWhiteSpace(name)) Add(playerByName, name, icon, rank);
        if (selfStatus != 0)
        {
            Add(linkedByStatus, selfStatus, icon, rank);
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (!linkedByName.TryGetValue(selfStatus, out var names))
                    linkedByName[selfStatus] = names = new(StringComparer.OrdinalIgnoreCase);
                Add(names, name, icon, rank);
            }
        }
        if (procStatus != 0) Add(procByStatus, procStatus, icon);
    }

    public void AddGeneralAction(string name, uint action, uint icon)
    {
        if (action == 0 || string.IsNullOrWhiteSpace(name)) return;
        Add(generalByName, name, icon);
        Add(generalByAction, action, icon);
    }

    public uint GeneralIconForAction(uint action) => generalByAction.TryGetValue(action, out var value) ? value.Result : 0u;

    public uint ProcIconForStatus(uint status) => procByStatus.TryGetValue(status, out var value) ? value.Result : 0u;

    public uint PlayerIconForName(string name) => playerByName.TryGetValue(name, out var value) ? value.Result : 0u;

    public uint LearnedIconForName(string name) => playerByName.TryGetValue(name, out var value) && value.Rank == 2 ? value.Result : 0u;

    public (uint Icon, string Origin) Resolve(uint status, string name)
    {
        if (generalByName.TryGetValue(name, out var general))
            return (general.Result, general.Ambiguous ? "ambiguous general action" : "general action");
        var hasName = playerByName.TryGetValue(name, out var named);
        if (linkedByStatus.TryGetValue(status, out var linked))
        {
            if (hasName && named.Rank > linked.Rank && named.Result != 0)
                return (named.Result, "learned action name");
            if (linked.Ambiguous && linkedByName.TryGetValue(status, out var names) &&
                names.TryGetValue(name, out var exact) && exact.Rank == linked.Rank && exact.Result != 0)
                return (exact.Result, "named status link");
            return (linked.Result, linked.Ambiguous ? "ambiguous status link" : "status link");
        }
        if (hasName)
            return (named.Result, named.Ambiguous ? "ambiguous player action" : "player action name");
        return (0, "no action mapping");
    }
}
