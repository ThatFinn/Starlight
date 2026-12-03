using Starlight.Prism.Data.Spawning;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

[PrismPatch]
[HarmonyPatch(typeof(SpawnResource), nameof(SpawnResource.GetSpawnMetadatas))]
internal static class ResourceSpawnBeginPatch
{
    public static void Prefix(SpawnResource __instance)
    {
        if (!StarlightEntryPoint.prismEnableSpawning) return;

        ResourceSpawnRegistry.Begin(__instance);
    }
}

[PrismPatch]
[HarmonyPatch(typeof(ResourceNodeSpawner), nameof(ResourceNodeSpawner.SpawnNode))]
internal static class ResourceNodeBeginPatch
{
    public static void Prefix(ResourceNodeSpawner __instance, ResourceNodeDefinition nodeDefinition)
    {
        if (!StarlightEntryPoint.prismEnableSpawning) return;

        ResourceSpawnRegistry.Begin(__instance, nodeDefinition);
    }
}

[PrismPatch]
[HarmonyPatch(typeof(ResourceSpawnerDefinition), nameof(ResourceSpawnerDefinition.GetResourcesToSpawn))]
internal static class ResourceSpawnPickPatch
{
    public static void Postfix(ResourceSpawnerDefinition __instance, Il2CppSystem.Collections.Generic.List<IdentifiableType> __result)
    {
        try
        {
            ResourceSpawnRegistry.Mix(__instance, __result);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to add created content to a wild plant", ex);
        }
    }
}