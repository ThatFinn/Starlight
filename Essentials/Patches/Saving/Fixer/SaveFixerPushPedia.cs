using Il2CppMonomiPark.SlimeRancher;
using Il2CppMonomiPark.SlimeRancher.Persist;

namespace Starlight.Patches.Saving.Fixer;

/// <summary>
/// Takes Pedia entries that no longer exist out of a save
/// </summary>
[HarmonyPatch(typeof(GameModelPushHelpers), nameof(GameModelPushHelpers.PushGame))]
internal static class SaveFixerPushPedia
{
    private static bool Unknown(string id, ILoadReferenceTranslation r)
    {
        try { return r.IsUnknownPediaEntryId(id) || r.GetPediaEntry(id) == null; }
        catch (Exception) { return true; }
    }

    [HarmonyPriority(-99999999)]
    internal static void Prefix(ISaveReferenceTranslation saveReferenceTranslation, GameV11 gameState)
    {
        var ids = gameState?.Pedia?.UnlockedIds;

        if (StarlightEntryPoint.disableFixSaves || ids == null) return;

        var removed = 0;

        try
        {
            var lookups = saveReferenceTranslation.ToNonIVariant().CreateLoadReferenceTranslation(gameState);

            for (var i = ids.Count - 1; i >= 0; i--)
            {
                if (!Unknown(ids[i], lookups)) continue;

                ids.RemoveAt(i);
                removed++;
            }
        }
        catch (Exception e) { LogError(e); }

        if (removed > 0) Log($"Removed {removed} Pedia entries that don't exist anymore");
    }
}