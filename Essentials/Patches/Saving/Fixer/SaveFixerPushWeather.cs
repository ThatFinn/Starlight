using Il2CppMonomiPark.SlimeRancher;
using Il2CppMonomiPark.SlimeRancher.DataModel;
using Il2CppMonomiPark.SlimeRancher.Persist;

namespace Starlight.Patches.Saving.Fixer;

/// <summary>
/// Takes weather that no longer exists out of a save
/// </summary>
[HarmonyPriority(-99999999)]
[HarmonyPatch(typeof(GameModelPushHelpers), nameof(GameModelPushHelpers.PushWeather))]
internal static class SaveFixerPushWeather
{
    private static bool UnknownPattern(int id, ILoadReferenceTranslation r)
    {
        try { return r.GetWeatherPattern(id) == null; }
        catch (Exception) { return true; }
    }

    private static bool UnknownState(int id, ILoadReferenceTranslation r)
    {
        try { return r.GetWeatherState(id) == null; }
        catch (Exception) { return true; }
    }

    internal static void Prefix(GameModel gameModel, WeatherV01 persistence, ILoadReferenceTranslation loadReferenceTranslation)
    {
        if (StarlightEntryPoint.disableFixSaves || persistence?.Entries == null) return;

        var removed = 0;

        try
        {
            foreach (var zone in persistence.Entries)
            {
                if (zone == null) continue;

                var forecast = zone.Forecast;

                if (forecast != null)
                {
                    for (var i = forecast.Count - 1; i >= 0; i--)
                    {
                        var entry = forecast[i];

                        if (entry != null && !UnknownPattern(entry.PatternID, loadReferenceTranslation) &&
                            !UnknownState(entry.StateID, loadReferenceTranslation))
                            continue;

                        forecast.RemoveAt(i);
                        removed++;
                    }
                }

                removed += RemovePairs(zone.StateCompletionTimeIDs, zone.StateCompletionTimes, id => UnknownState(id, loadReferenceTranslation));
                removed += RemovePairs(zone.PatternCompletionTimeIDs, zone.PatternCompletionTimes, id => UnknownPattern(id, loadReferenceTranslation));
            }
        }
        catch (Exception e) { LogError(e); }

        if (removed > 0) Log($"Removed {removed} weather entries of weather that doesn't exist anymore from the save");
    }

    private static int RemovePairs(Il2CppSystem.Collections.Generic.List<int>? ids, Il2CppSystem.Collections.Generic.List<double>? times, System.Func<int, bool> unknown)
    {
        if (ids == null) return 0;

        var removed = 0;

        for (var i = ids.Count - 1; i >= 0; i--)
        {
            if (!unknown(ids[i])) continue;

            ids.RemoveAt(i);
            if (times != null && i < times.Count) times.RemoveAt(i);
            removed++;
        }

        return removed;
    }
}