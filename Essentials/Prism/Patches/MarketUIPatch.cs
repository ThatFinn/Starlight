using System.Linq;
using Il2CppMonomiPark.SlimeRancher.UI;
using Starlight.Prism.Data.Market;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

[PrismPatch()]
[HarmonyPriority(-9999999),HarmonyPatch(typeof(MarketUI))]
internal static class MarketUIPatch
{
    [HarmonyPrefix,HarmonyPriority(-9999999),HarmonyPatch(nameof(MarketUI.Start))]
    public static void Prefix(MarketUI __instance)
    {
        if (PlortMarketScreenUi.IsCopy(__instance)) return;

        var plortEntries = new List<PlortEntry>(__instance._config._plorts);
        foreach (var entry in __instance._config._plorts)
            foreach (var type in PrismShortcuts.RemoveMarketPlortEntries)
                if (entry.IdentType.ReferenceId == type.ReferenceId)
                {
                    plortEntries.Remove(entry);
                    break;
                }
        foreach (var pair in PrismShortcuts.MarketPlortEntries)
            if (!pair.Value && plortEntries.All(entry => entry?.IdentType != pair.Key.IdentType))
                plortEntries.Add(pair.Key);

        __instance._config._plorts = plortEntries.ToArray();
        
        PrismLibMarket.TryRefreshMarketData();
    }
}