using System;
using System.Linq;
using UObject = UnityEngine.Object;
using Il2CppMonomiPark.SlimeRancher.UI;
using UnityEngine.UI;

namespace Starlight.Prism.Data.Market;

/// <summary>
/// Adds a second market price screen UI
/// </summary>
public static class PlortMarketScreenUi
{
    private const string CopySuffix = " (upper)";

    private static GameObject? copy;

    public static bool IsCopy(MarketUI board) =>
        board != null && board.gameObject.name.EndsWith(CopySuffix, StringComparison.Ordinal);

    /// <summary>
    /// Cuts the original screen down to what fits and shows the rest on a second screen,
    /// which only gets built if there is a rest
    /// </summary>
    public static void Place(MarketUI board)
    {
        if (board == null || IsCopy(board) || board._config == null || board.pricesPanels == null) return;

        var capacity = PlortMarketListing.CapacityOf(board);
        var all = board._config._plorts;
        if (capacity <= 0 || all == null || all.Length <= capacity) return;

        board._config._plorts = all.Take(capacity).ToArray();

        var overflow = all.Skip(capacity).Take(capacity).ToArray();

        if (!StarlightEntryPoint.prismSecondMarketScreen || copy != null) return;
        if (overflow.All(entry => entry?.IdentType == null)) return;
        if (!PlortMarketScreenObject.Apply() || PlortMarketScreenObject.UpperScreenOffset is not { } offset) return;

        try
        {
            var source = board.gameObject;
            var created = UObject.Instantiate(source, source.transform.parent);
            created.name = source.name + CopySuffix;

            if (created.transform.parent?.GetComponent<LayoutGroup>() != null)
                (created.GetComponent<LayoutElement>() ?? created.AddComponent<LayoutElement>()).ignoreLayout = true;

            created.transform.position   = source.transform.position + offset;
            created.transform.rotation   = source.transform.rotation;
            created.transform.localScale = source.transform.localScale;

            DisplayOtherPlorts(created, overflow);

            created.SetActive(true);
            copy = created;
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to place the second market screen UI", ex);
        }
    }

    /// <summary>
    /// Changes the visibility of the second market screen UI
    /// </summary>
    public static void SetVisible(bool visible)
    {
        if (copy != null) copy.SetActive(visible);
    }

    private static void DisplayOtherPlorts(GameObject created, PlortEntry[] plorts)
    {
        var display = created.GetComponent<MarketUI>();
        if (display == null) return;

        var cfg = ScriptableObject.CreateInstance<MarketUIConfiguration>();
        cfg.hideFlags = HideFlags.DontUnloadUnusedAsset;
        cfg._plorts = plorts;

        PlortMarketListing.Exclude(cfg);
        display._config = cfg;
    }
}

[HarmonyPatch(typeof(MarketUI), nameof(MarketUI.Start))]
internal static class PlortMarketScreenUiPatch
{
    [HarmonyPriority(-99999998)]
    public static void Prefix(MarketUI __instance)
    {
        try
        {
            PlortMarketScreenUi.Place(__instance);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to place the second market screen UI", ex);
        }
    }
}