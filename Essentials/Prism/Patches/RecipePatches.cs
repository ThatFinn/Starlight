using Il2CppMonomiPark.SlimeRancher.UI.Fabricator;
using Il2CppMonomiPark.SlimeRancher.UI.Gadget;
using Starlight.Prism.Creators;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

/// <summary>
/// Stores the item instead of the recipe that was crafted
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GadgetDirector), nameof(GadgetDirector.AddItem), typeof(IdentifiableType), typeof(int))]
internal static class RecipeCraftedPatch
{
    public static bool Prefix(GadgetDirector __instance, IdentifiableType id, int count, ref int __result)
    {
        if (PrismRecipeCreatorV02.Store(__instance, id, count) is not { } stored) return true;

        __result = stored;
        return false;
    }
}

/// <summary>
/// Shows how many of the item there are on its recipe
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GadgetDirector), nameof(GadgetDirector.GetItemCount))]
internal static class RecipeCountPatch
{
    public static bool Prefix(GadgetDirector __instance, IdentifiableType id, ref int __result)
    {
        if (PrismRecipeCreatorV02.ItemOf(id) is not { } item) return true;

        __result = __instance.GetItemCount(item);
        return false;
    }
}

/// <summary>
/// Blocks a recipe while the refinery has no room for the item
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GadgetDirector), nameof(GadgetDirector.CanAddGadget))]
internal static class RecipeRoomPatch
{
    public static bool Prefix(GadgetDirector __instance, GadgetDefinition gadgetDefinition, int countToAdd, ref bool __result)
    {
        if (PrismRecipeCreatorV02.HasRoom(__instance, gadgetDefinition, countToAdd) is not { } fits) return true;

        __result = fits;
        return false;
    }
}

/// <summary>
/// Unlocks the recipes that need no blueprint
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GadgetDirector), nameof(GadgetDirector.HasBlueprint))]
internal static class RecipeBlueprintPatch
{
    public static void Postfix(GadgetDefinition blueprint, ref bool __result)
    {
        if (!__result && PrismRecipeCreatorV02.StartsUnlocked(blueprint)) __result = true;
    }
}

/// <summary>
/// Shows an unlocked recipe even if the item's Slimepedia page is still locked
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GadgetFabricatableItem), nameof(GadgetFabricatableItem.ShouldShowPlaceholder), MethodType.Getter)]
internal static class RecipePlaceholderPatch
{
    public static void Postfix(GadgetFabricatableItem __instance, ref bool __result)
    {
        if (__result && PrismRecipeCreatorV02.IsRecipe(__instance.Definition) && !__instance.IsMissingBlueprint) __result = false;
    }
}

/// <summary>
/// Keeps recipes out of the gadget menu, as they can't be placed
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GadgetCategory), nameof(GadgetCategory.GetItems))]
internal static class RecipeGadgetMenuPatch
{
    public static void Postfix(Il2CppSystem.Collections.Generic.List<GadgetItemData> __result)
    {
        if (__result == null) return;

        for (var i = __result.Count - 1; i >= 0; i--)
            if (PrismRecipeCreatorV02.IsRecipe(__result[i]?.Definition)) __result.RemoveAt(i);
    }
}