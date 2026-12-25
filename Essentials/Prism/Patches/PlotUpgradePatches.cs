using Il2CppMonomiPark.SlimeRancher.UI.Plot;
using Il2CppMonomiPark.SlimeRancher.UI.Purchase;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

/// <summary>
/// Applies the custom upgrades of a plot that was loaded or built with them
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(LandPlot), nameof(LandPlot.ApplyUpgrades))]
internal static class PlotUpgradesLoadedPatch
{
    public static void Postfix(LandPlot __instance, Il2CppSystem.Collections.Generic.IEnumerable<LandPlot.Upgrade> upgrades, bool isInitialPurchase)
    {
        if (isInitialPurchase) return;

        try
        {
            PrismLibPlots.ApplyLoaded(__instance, upgrades);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to apply the custom upgrades of a plot", ex);
        }
    }
}

/// <summary>
/// Applies a custom upgrade that was bought
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(LandPlot), nameof(LandPlot.AddUpgrade))]
internal static class PlotUpgradeBoughtPatch
{
    public static void Postfix(LandPlot __instance, LandPlot.Upgrade upgrade)
    {
        try
        {
            PrismLibPlots.ApplyBought(__instance, upgrade);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to apply a bought custom plot upgrade", ex);
        }
    }
}

/// <summary>
/// Hides (custom) upgrades from the plot menu until they can be bought
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(PlotUpgradePurchaseItemModel), nameof(PlotUpgradePurchaseItemModel.UpdateHidden))]
internal static class PlotUpgradeHiddenPatch
{
    public static void Postfix(PlotUpgradePurchaseItemModel __instance, IPlotInfoProvider plotInfoProvider)
    {
        try
        {
            PrismLibPlots.UpdateHidden(__instance, plotInfoProvider);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to update whether a (custom) plot upgrade is hidden", ex);
        }
    }
}

/// <summary>
/// Remembers which menu entry the shown details belong to
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(PlotPurchaseMenuMapper), nameof(PlotPurchaseMenuMapper.GetDetailsViewModel))]
internal static class PlotDetailsPatch
{
    public static void Postfix(PlotPurchaseItemModel data, PurchaseItemDetailsViewModel __result)
    {
        try
        {
            PrismLibPlots.RememberDetails(__result?.PurchaseItemDetailsContentViewModel, data);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to read the item cost of a plot or plot upgrade", ex);
        }
    }
}

/// <summary>
/// Shows the items a plot or plot upgrade costs, the game only shows newbucks
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(PurchaseItemDetailsContentView), nameof(PurchaseItemDetailsContentView.BindData))]
internal static class PlotItemCostPatch
{
    public static void Postfix(PurchaseItemDetailsContentView __instance, PurchaseItemDetailsContentViewModel data)
    {
        try
        {
            PrismLibPlots.ShowItemCosts(__instance, data);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to show the item cost of a plot or plot upgrade", ex);
        }
    }
}

/// <summary>
/// Says that resources are missing, the game says newbucks whatever it is
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(LandPlotUIRoot), nameof(LandPlotUIRoot.OnAction))]
internal static class PlotMissingItemsPatch
{
    public static void Prefix(PlotPurchaseItemModel plotPurchaseItemModel, out bool __state)
    {
        __state = false;

        try
        {
            __state = PrismLibPlots.IsMissingItems(plotPurchaseItemModel);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to check the items for a plot or plot upgrade", ex);
        }
    }

    public static void Postfix(LandPlotUIRoot __instance, bool __state)
    {
        if (!__state) return;

        try
        {
            __instance.Error(gameContext.UITemplates.errorInsufCraftMessage);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to tell that items are missing for a plot or plot upgrade", ex);
        }
    }
}