using Il2CppMonomiPark.SlimeRancher.UI.Plot;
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