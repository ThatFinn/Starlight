using Il2CppMonomiPark.SlimeRancher.Pedia;
using Starlight.Prism.Creators;
using Starlight.Prism.Lib;

namespace Starlight.Prism.Patches;

/// <summary>
/// Adds created pedia entries to their category
/// </summary>
[HarmonyPatch(typeof(PediaCategory), nameof(PediaCategory.GetTypedRuntimeCategory))]
internal static class PediaCategoryPatch
{
    public static void Postfix(PediaCategory __instance, ref PediaRuntimeCategory __result)
    {
        try
        {
            var kind = PrismPediaCreatorV02.CategoryFromName(__instance.name);
            if (kind == null) return;

            if (!PrismPediaCreatorV02.PendingEntries.TryGetValue(kind.Value, out var entries)) return;

            foreach (var entry in entries) PrismLibPedia.Place(__instance, __result, entry);
        }
        catch (Exception ex)
        {
            LogError($"Prism: Failed to add pedia entries to '{__instance.name}'", ex);
        }
    }
}