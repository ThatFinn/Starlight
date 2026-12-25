using Il2CppMonomiPark.SlimeRancher.Drone;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

[PrismPatch]
[HarmonyPatch(typeof(LandPlot), nameof(LandPlot.SetModel))]
internal static class LandPlotSetupPatch
{
    public static void Postfix(LandPlot __instance)
    {
        try
        {
            PrismLibPlots.Setup(__instance);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to set up a created landplot", ex);
        }
    }
}

[PrismPatch]
[HarmonyPatch(typeof(LandPlotLocation), nameof(LandPlotLocation.Replace))]
internal static class LandPlotBoughtPatch
{
    public static void Postfix(LandPlotLocation __instance, GameObject replacementPrefab)
    {
        try
        {
            PrismLibPlots.NotifyBuilt(__instance, replacementPrefab);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to tell that a created landplot was bought", ex);
        }
    }
}

/// <summary>
/// Lets ranch drones collect from created plots like from the plot they were copied from
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(RanchDroneSourceProgramLandPlot), nameof(RanchDroneSourceProgramLandPlot.SourcePredicate),
    typeof(RanchMetadata.LandPlotMetadata), typeof(GameObject))]
internal static class LandPlotDronePatch
{
    public static void Prefix(RanchMetadata.LandPlotMetadata metadata, out LandPlot.Id __state)
    {
        __state = LandPlot.Id.NONE;

        var plot = PrismLibPlots.HasCreatedPlots ? metadata?.plot : null;
        if (!plot || PrismLibPlots.CreatedId(plot.TypeId) == null) return;

        __state     = plot.TypeId;
        plot.TypeId = PrismLibPlots.KindOf(__state);
    }

    public static void Finalizer(RanchMetadata.LandPlotMetadata metadata, LandPlot.Id __state)
    {
        if (__state != LandPlot.Id.NONE) metadata.plot.TypeId = __state;
    }
}