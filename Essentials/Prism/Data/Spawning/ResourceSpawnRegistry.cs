using System;
using Starlight.Prism.Lib;
using Random = UnityEngine.Random;

namespace Starlight.Prism.Data.Spawning;

/// <summary>
/// A rule to grow something somewhere
/// </summary>
/// <param name="Type"> What should spawn </param>
/// <param name="Weight"> How often it is picked next to what the spawner holds anyway </param>
/// <param name="Locations"> Which regions and cells, empty for everywhere </param>
/// <param name="Plants"> Which kind of plant, or null for resource nodes </param>
internal readonly record struct ResourceSpawnRule(
    IdentifiableType Type,
    float Weight,
    PrismSpawnLocations[] Locations,
    PrismWildPlants? Plants);

/// <summary>
/// Swaps some of what a wild plant or resource node distribute for created content
/// </summary>
internal static class ResourceSpawnRegistry
{
    private static readonly List<ResourceSpawnRule> Rules = new();
    
    private static SpawnResource? plant;
    private static ResourceNodeSpawner? node;
    private static ResourceSpawnerDefinition? nodeDefinition;

    internal static void Add(ResourceSpawnRule rule)
    {
        Rules.RemoveAll(existing => existing.Type.Pointer == rule.Type.Pointer && existing.Plants == rule.Plants);
        Rules.Add(rule);
    }

    internal static void Begin(SpawnResource spawner) => plant = spawner;

    internal static void Begin(ResourceNodeSpawner spawner, ResourceNodeDefinition definition)
    {
        node = spawner;
        nodeDefinition = definition;
    }

    /// <summary>
    /// Mixes content into the resources a definition picked
    /// </summary>
    internal static void Mix(ResourceSpawnerDefinition definition, Il2CppSystem.Collections.Generic.List<IdentifiableType> picked)
    {
        var fromPlant = plant;
        var fromNode = node;
        var fromNodeDefinition = nodeDefinition;
        plant = null;
        node = null;
        nodeDefinition = null;

        if (definition == null || picked == null || Rules.Count == 0) return;

        List<ResourceSpawnRule> applicable;

        if (fromPlant != null && fromPlant._resourceGrowerDefinition != null && fromPlant._resourceGrowerDefinition.Pointer == definition.Pointer)
        {
            if (fromPlant.GetComponentInParent<LandPlot>(true) != null) return;

            var primary = fromPlant._resourceGrowerDefinition._primaryResourceType;
            applicable = Applicable(fromPlant, rule => rule.Plants is { } plants && Grows(primary, rule.Type, plants));
        }
        else if (fromNode != null && fromNodeDefinition != null && fromNodeDefinition.Pointer == definition.Pointer)
        {
            applicable = Applicable(fromNode, rule => rule.Plants == null);
        }
        else
        {
            return;
        }

        if (applicable.Count != 0) Roll(definition, picked, applicable);
    }

    /// <summary>
    /// Replaces each picked resource with created content by the chance its weight gives it
    /// </summary>
    private static void Roll(ResourceSpawnerDefinition definition, Il2CppSystem.Collections.Generic.List<IdentifiableType> picked, List<ResourceSpawnRule> applicable)
    {
        var nativeWeight = 0f;
        var guaranteed = 0;

        foreach (var entry in definition._resources)
        {
            if (entry == null) continue;
            nativeWeight += entry.Weight;
            guaranteed += Math.Max(0, entry.MinimumAmount);
        }

        var total = nativeWeight;

        foreach (var rule in applicable)
            total += rule.Weight;

        for (var i = Math.Min(guaranteed, picked.Count); i < picked.Count; i++)
        {
            var roll = (Random.value * total) - nativeWeight;
            if (roll < 0f) continue;

            foreach (var rule in applicable)
            {
                roll -= rule.Weight;
                if (roll > 0f) continue;

                picked[i] = rule.Type;
                break;
            }
        }
    }

    private static List<ResourceSpawnRule> Applicable(Component spawner, Func<ResourceSpawnRule, bool> fits)
    {
        var applicable = new List<ResourceSpawnRule>();

        foreach (var rule in Rules)
        {
            if (rule.Type == null || rule.Type.prefab == null) continue;
            if (rule.Locations.Length != 0 && !SpawnLocations.Matches(spawner, rule.Locations)) continue;
            if (!fits(rule)) continue;

            applicable.Add(rule);
        }

        return applicable;
    }

    private static bool Grows(IdentifiableType? primary, IdentifiableType type, PrismWildPlants plants) => plants switch
    {
        PrismWildPlants.All => true,
        PrismWildPlants.FruitTrees => IsIn(primary, Groups.Names.Fruit),
        PrismWildPlants.VeggiePatches => IsIn(primary, Groups.Names.Veggie),
        _ when IsIn(type, Groups.Names.Fruit) => IsIn(primary, Groups.Names.Fruit),
        _ when IsIn(type, Groups.Names.Veggie) => IsIn(primary, Groups.Names.Veggie),
        _ => true
    };

    private static bool IsIn(IdentifiableType? type, string groupName)
    {
        if (type == null) return false;

        var group = Groups.Find(groupName);
        return group != null && group.IsMember(type);
    }
}