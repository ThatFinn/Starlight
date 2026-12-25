using System;
using System.Linq;
using Starlight.Prism.Creators;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

/// <summary>
/// Makes slimes hunt the foods in a custom diet they would normally flee from
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(FleeThreats), nameof(FleeThreats.Awake))]
internal static class FoodFearPatch
{
    private static readonly Dictionary<string, FearProfile> Profiles = new(StringComparer.Ordinal);

    public static void Postfix(FleeThreats __instance)
    {
        try
        {
            var profile = __instance.FearProfile;
            if (!profile || profile.Threats == null) return;

            var eat = __instance.GetComponent<SlimeEat>();
            if (!eat || !eat.SlimeDefinition) return;

            var foods = new List<IdentifiableType>();
            for (var i = 0; i < profile.Threats.Count; i++)
            {
                var threat = profile.Threats[i].IdentType;
                if (!threat || !PrismSlimeDietCreatorV02.IsCustomFood(eat.SlimeDefinition, threat)) continue;

                if (PrismSlimeDietCreatorV02.Eats(eat.SlimeDefinition, threat)) foods.Add(threat);
            }

            if (foods.Count > 0) __instance.FearProfile = Without(profile, foods);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to make a slime hunt its custom food", ex);
        }
    }

    private static FearProfile Without(FearProfile profile, List<IdentifiableType> foods)
    {
        var key = profile.Pointer + ":" + string.Join(",", foods.Select(food => food.Pointer));
        if (Profiles.TryGetValue(key, out var known) && known) return known;

        var changed = Object.Instantiate(profile);
        changed.name      =  profile.name;
        changed.hideFlags |= HideFlags.HideAndDontSave;

        foreach (var food in foods)
            changed._threatsLookup.Remove(food);

        return Profiles[key] = changed;
    }
}