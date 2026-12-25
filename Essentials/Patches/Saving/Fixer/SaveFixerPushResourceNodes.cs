using Il2CppMonomiPark.SlimeRancher;
using Il2CppMonomiPark.SlimeRancher.Persist;

namespace Starlight.Patches.Saving.Fixer;

/// <summary>
/// Takes items that no longer exist out of saved resource nodes
/// </summary>
[HarmonyPatch(typeof(GameModelPushHelpers), nameof(GameModelPushHelpers.PushResourceNodes))]
internal static class SaveFixerPushResourceNodes
{
    private static bool NeedsRemoving(int integer, ILoadReferenceTranslation r)
    {
        try { return r.GetIdentifiableType(integer) == null; }
        catch (Exception) { return true; }
    }

    [HarmonyPriority(-99999999)]
    internal static void Prefix(Il2CppSystem.Collections.Generic.Dictionary<string, ResourceNodeV01> worldResourceNodes, ILoadReferenceTranslation loadReferenceTranslation)
    {
        if (StarlightEntryPoint.disableFixSaves || worldResourceNodes == null) return;

        try
        {
            foreach (var pair in worldResourceNodes)
            {
                var resources = pair.Value?.ResourcesToSpawn;
                if (resources == null) continue;

                for (var i = resources.Count - 1; i >= 0; i--)
                {
                    if (NeedsRemoving(resources[i], loadReferenceTranslation))
                        resources.RemoveAt(i);
                }
            }
        }
        catch (Exception e) { LogError(e); }
    }
}