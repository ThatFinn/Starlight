using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

[PrismPatch()]
[HarmonyPatch(typeof(PediaEntry),nameof(PediaEntry.Highlights))]
internal class PediaHightlightPatch
{
    public static void Postfix(PediaEntry __instance, ref Il2CppReferenceArray<PediaEntryHighlight> __result)
    {
        
        if (__instance == null) return;
        ApplyDiet(__instance, ref __result);
        if (!PrismLibPedia.AdditionalFactsMap.ContainsKey(__instance)) return;
        var modifiedResult = __result.ToList();
        foreach (var additionalFact in PrismLibPedia.AdditionalFactsMap[__instance])
        {
            var native = additionalFact.ConvertToNativeType();
            native.Label ??= PrismShortcuts.EmptyTranslation;
            native.Description ??= PrismShortcuts.EmptyTranslation;
            native.Icon ??= PrismShortcuts.UnavailableIcon;
            modifiedResult.Add(native);
        }
        __result=modifiedResult.ToArray();
    }

    private static void ApplyDiet(PediaEntry entry, ref Il2CppReferenceArray<PediaEntryHighlight> result)
    {
        var diet = PrismLibPedia.PediaDietOf(entry);
        var highlights = entry._highlightSet?._highlights;
        if (diet == null || highlights == null || result == null) return;

        var facts = result.ToList();

        foreach (var highlight in highlights)
        {
            if (highlight == null) continue;

            var line = highlight.TryCast<DietGroupHighlight>() != null ? diet.Eats
                : highlight.TryCast<FavoriteFoodHighlight>() != null ? diet.Favourite
                : null;
            if (line == null || highlight.Label == null) continue;

            for (var i = 0; i < facts.Count; i++)
            {
                if (facts[i].Label?.Pointer != highlight.Label.Pointer) continue;

                facts[i] = new PediaEntryHighlight
                {
                    Label       = facts[i].Label,
                    Description = line.Text ?? facts[i].Description ?? PrismShortcuts.EmptyTranslation,
                    Icon        = line.Icon ?? facts[i].Icon ?? PrismShortcuts.UnavailableIcon
                };
            }
        }

        result = facts.ToArray();
    }
}