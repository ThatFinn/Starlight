using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher.UI;
using Starlight.Prism.Lib;

namespace Starlight.Prism.Data.Market;

/// <summary>
/// Lists created plorts on the Plort Market
/// </summary>
public static class PlortMarketListing
{
    private readonly record struct ListedPlort(IdentifiableType Plort, string Mod);

    private static readonly List<ListedPlort> Listed = new();
    
    private static readonly HashSet<IntPtr> Excluded = new();

    private static readonly List<(IdentifiableType Plort, IdentifiableType After)> Moves = new();

    /// <summary>
    /// Adds a plort to the board
    /// </summary>
    public static void Add(IdentifiableType plort) => Add(plort, null);

    /// <inheritdoc cref="Add(IdentifiableType)"/>
    /// <param name="after"> The plort it comes right after, null for the end </param>
    public static void Add(IdentifiableType plort, IdentifiableType? after)
    {
        ArgumentNullException.ThrowIfNull(plort);

        if (after != null)
        {
            Moves.RemoveAll(move => move.Plort.Pointer == plort.Pointer);
            Moves.Add((plort, after));
        }

        if (Listed.Any(listed => listed.Plort.Pointer == plort.Pointer)) return;

        Listed.Add(new ListedPlort(plort, ContentNames.SourceModId ?? string.Empty));
        Listed.Sort((first, second) =>
        {
            var byMod = string.CompareOrdinal(first.Mod, second.Mod);
            return byMod != 0 ? byMod : string.CompareOrdinal(first.Plort.ReferenceId, second.Plort.ReferenceId);
        });
    }

    /// <summary>
    /// Keeps the board from filling a configuration that something else manages
    /// </summary>
    internal static void Exclude(MarketUIConfiguration config) => Excluded.Add(config.Pointer);

    /// <summary>
    /// How many plorts one board can show
    /// </summary>
    public static int CapacityOf(MarketUI board) =>
        board.pricesPanels.AsEnumerable()
            .Where(panel => panel != null)
            .Sum(panel => panel.entryCount);

    internal static void ApplyTo(MarketUI board)
    {
        if (!StarlightEntryPoint.prismShowModdedPlorts || Listed.Count == 0) return;

        if (board == null || board._config == null || board.pricesPanels == null)
        {
            LogWarning("Prism: The market board has no configuration or panels");
            return;
        }

        if (Excluded.Contains(board._config.Pointer)) return;
        
        RestoreOriginal(board._config);

        var screens = StarlightEntryPoint.prismSecondMarketScreen ? 2 : 1;
        var room = CapacityOf(board) * screens - (board._config._plorts?.Length ?? 0);

        AddToConfiguration(board._config, Math.Max(0, room));
    }

    private static void AddToConfiguration(MarketUIConfiguration config, int room)
    {
        var added = 0;

        foreach (var (plort, _) in Listed)
        {
            if (added >= room) break;
            if (plort == null || config.FindIndex(plort) >= 0) continue;

            config._plorts = config._plorts.AddToNew(new PlortEntry { IdentType = plort });
            added++;
        }

        if (Moves.Count > 0) ApplyMoves(config);
    }

    /// <summary>
    /// The entries each configuration had at first
    /// </summary>
    private static readonly Dictionary<IntPtr, (MarketUIConfiguration Config, PlortEntry[] Entries)> Originals = new();

    /// <summary>
    /// Puts back the game's own plorts that went to the second screen, since that takes them out of the configuration
    /// </summary>
    private static void RestoreOriginal(MarketUIConfiguration config)
    {
        if (Moves.Count == 0 || config._plorts == null) return;

        if (!Originals.TryGetValue(config.Pointer, out var original))
        {
            Originals[config.Pointer] = (config, config._plorts.ToArray());
            return;
        }

        var entries = original.Entries.ToList();
        entries.AddRange(config._plorts.Where(entry => entry?.IdentType != null && !entries.Exists(known => Sells(known, entry.IdentType))).ToList());

        config._plorts = entries.ToArray();
    }

    private static void ApplyMoves(MarketUIConfiguration config)
    {
        var entries = config._plorts.ToList();

        foreach (var (plort, after) in Moves)
        {
            var entry = entries.Find(candidate => Sells(candidate, plort));
            if (entry == null || plort.Pointer == after.Pointer || !entries.Exists(candidate => Sells(candidate, after))) continue;

            entries.Remove(entry);
            entries.Insert(entries.FindIndex(candidate => Sells(candidate, after)) + 1, entry);
        }

        config._plorts = entries.ToArray();
    }

    private static bool Sells(PlortEntry? entry, IdentifiableType plort) =>
        entry?.IdentType != null && entry.IdentType.Pointer == plort.Pointer;
}

[HarmonyPatch(typeof(MarketUI), nameof(MarketUI.Start))]
internal static class PlortMarketListingPatch
{
    public static void Prefix(MarketUI __instance)
    {
        try
        {
            PlortMarketListing.ApplyTo(__instance);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to add created plorts to the market board", ex);
        }
    }
}