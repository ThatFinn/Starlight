using Il2CppMonomiPark.SlimeRancher.DataModel;
using Il2CppMonomiPark.SlimeRancher.UI.Fabricator;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

/// <summary>
/// Applies the custom player upgrades of a world
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(UpgradeModel), nameof(UpgradeModel.NotifyParticipants))]
internal static class PlayerUpgradesLoadedPatch
{
    public static void Postfix(UpgradeModel __instance)
    {
        try
        {
            PrismLibUpgrades.ApplyLevels(__instance);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to apply the custom player upgrades of a world", ex);
        }
    }
}

/// <summary>
/// Applies the custom player upgrades to the player
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(SceneContext), nameof(SceneContext.Player), MethodType.Setter)]
internal static class PlayerUpgradesPlayerPatch
{
    public static void Postfix()
    {
        try
        {
            PrismLibUpgrades.ApplyLevels();
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to apply the custom player upgrades to the player", ex);
        }
    }
}

/// <summary>
/// Applies a custom player upgrade whose level changed
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(UpgradeModel), nameof(UpgradeModel.SetUpgradeLevel))]
internal static class PlayerUpgradeLevelPatch
{
    public static void Postfix(UpgradeModel __instance)
    {
        try
        {
            PrismLibUpgrades.ApplyLevels(__instance);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to apply the level of a custom player upgrade", ex);
        }
    }
}

/// <summary>
/// Notices when a custom player upgrade is bought
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(UpgradeModel), nameof(UpgradeModel.IncrementUpgradeLevel))]
internal static class PlayerUpgradeBoughtPatch
{
    public static void Prefix(UpgradeDefinition definition)
    {
        try
        {
            PrismLibUpgrades.BeginPurchase(definition);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to read which player upgrade is bought", ex);
        }
    }

    public static void Postfix(UpgradeModel __instance, bool __result)
    {
        try
        {
            PrismLibUpgrades.EndPurchase(__instance, __result);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to handle a bought custom player upgrade", ex);
        }
    }
}

/// <summary>
/// Adds the custom player upgrades to the Fabricator
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(FabricatorCategoryList), nameof(FabricatorCategoryList.FindCategoriesToShow))]
internal static class PlayerUpgradeListPatch
{
    public static void Prefix()
    {
        try
        {
            PrismLibUpgrades.AddToFabricator();
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to add the custom player upgrades to the Fabricator", ex);
        }
    }
}

/// <summary>
/// Lets the Fabricator show upgrades that have more levels than it has room for
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(UpgradeChain), nameof(UpgradeChain.Show))]
internal static class PlayerUpgradeChainPatch
{
    public static void Prefix(UpgradeChain __instance, ref int currentLevel, ref int numberOfLevels)
    {
        try
        {
            PrismLibUpgrades.FitLevels(__instance._levels?.Length ?? 0, ref currentLevel, ref numberOfLevels);
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to fit the levels of a player upgrade in the Fabricator", ex);
        }
    }
}