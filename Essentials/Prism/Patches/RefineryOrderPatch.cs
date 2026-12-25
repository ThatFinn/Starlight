using Il2CppMonomiPark.SlimeRancher.UI.Refinery;
using Starlight.Patches.InGame;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

/// <summary>
/// Applies the requested order to the refinery
/// </summary>
[PrismPatch()]
[HarmonyPatch(typeof(RefineryConfiguration), nameof(RefineryConfiguration.GetItems))]
internal static class RefineryOrderPatch
{
    internal static void Postfix(Il2CppSystem.Collections.Generic.List<IdentifiableType> __result)
    {
        if (UIDisplayInteractableOnInteractPatch.takeOverNextUI || __result == null) return;

        Groups.ApplyOrder(__result);
    }
}