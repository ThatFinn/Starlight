using System;
using System.Linq;
using UObject = UnityEngine.Object;
using Starlight.Gadgets;
using Starlight.Prism.Data.Native;
using Starlight.Prism.Lib;
using Starlight.Prism.Patches;
using UnityEngine.Localization;

namespace Starlight.Prism.Creators;

/// <summary>
/// A request to make an item craftable in the Fabricator
/// </summary>
public record RecipeRequest
{
    /// <summary>
    /// The item it makes, native or custom
    /// </summary>
    public required IdentifiableType Item { get; init; }

    /// <summary>
    /// What crafting it costs
    /// </summary>
    public required GadgetCost Cost { get; init; }

    /// <summary>
    /// How many one craft gives
    /// </summary>
    public int Amount { get; init; } = 1;

    /// <summary>
    /// The internal name
    /// </summary>
    /// <remarks> Null = the item's name </remarks>
    public string? Name { get; init; }

    /// <summary>
    /// The description in the Fabricator
    /// </summary>
    /// <remarks> Null = the description of the item's Slimepedia page </remarks>
    public LocalizedString? Description { get; init; }

    /// <summary>
    /// Name of the Fabricator tab to list it under
    /// </summary>
    /// <remarks> Overwritten by <see cref="NewCategory"/> </remarks>
    public string? Category { get; init; }

    /// <summary>
    /// A new Fabricator tab it is listed under
    /// </summary>
    /// <remarks> Recipes and gadgets with the same tab name share the tab </remarks>
    public GadgetCategorySpec? NewCategory { get; init; }

    /// <summary>
    /// The recipe or gadget of the same tab it comes right after
    /// </summary>
    /// <remarks> Null = the end of the tab </remarks>
    public GadgetDefinition? After { get; init; }

    /// <summary>
    /// Whether it can be crafted without getting a blueprint first
    /// </summary>
    /// <remarks> Otherwise give the player the blueprint of <see cref="CreatedRecipe.Definition"/> </remarks>
    public bool StartsUnlocked { get; init; } = true;

    /// <summary>
    /// What unlocking the blueprint costs
    /// </summary>
    public int BlueprintCost { get; init; }
}

/// <summary>
/// A recipe created by Prism
/// </summary>
/// <param name="Definition"> What the Fabricator lists; the game can only craft gadgets, so technically it is one </param>
/// <param name="Item"> The item it makes </param>
/// <param name="ReferenceId"> Its persistence id </param>
/// <param name="ObjectName"> Its object name </param>
public record CreatedRecipe(GadgetDefinition Definition, IdentifiableType Item, string ReferenceId, string ObjectName);

/// <summary>
/// The recipe creator, used to craft items in the Fabricator
/// </summary>
/// <example>
/// <code>
/// PrismRecipeCreatorV02.Create(new RecipeRequest
/// {
///     Item        = singularity.Type,
///     Cost        = new GadgetCost { Newbucks = 500, Items = new[] { (NativeItem.StrangeDiamondCraft.Find(), 5) } },
///     NewCategory = new GadgetCategorySpec { Name = "ScienceMaterials", Title = title, Icon = icon }
/// });
/// </code>
/// </example>
public static class PrismRecipeCreatorV02
{
    private const string Kind = "Recipe";

    private const string RefineryGroup = "RefineryGroup";

    private sealed record Recipe(GadgetDefinition Definition, IdentifiableType Item, int Amount, bool StartsUnlocked);

    private static readonly Dictionary<IntPtr, Recipe> Recipes = new();

    /// <summary>
    /// The tab each listed recipe is under
    /// </summary>
    private static readonly List<(GadgetDefinition Recipe, IdentifiableTypeGroup Group)> Listed = new();

    /// <summary>
    /// Recipes waiting for the Fabricator to load, for one of its own tabs
    /// </summary>
    private static readonly List<(GadgetDefinition Recipe, string Tab)> Pending = new();

    /// <summary>
    /// Whether the gadget is only a recipe for an item
    /// </summary>
    public static bool IsRecipe(IdentifiableType? type) => type != null && Recipes.ContainsKey(type.Pointer);

    /// <summary>
    /// The item a recipe makes, or null if it isn't a recipe
    /// </summary>
    public static IdentifiableType? ItemOf(IdentifiableType? type) =>
        type != null && Recipes.TryGetValue(type.Pointer, out var recipe) ? recipe.Item : null;

    /// <summary>
    /// Creates a recipe from a <see cref="RecipeRequest"/>
    /// </summary>
    /// <returns> The recipe, or null if it couldn't be made </returns>
    public static CreatedRecipe? Create(RecipeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var item = request.Item;
        var name = request.Name ?? (item == null ? string.Empty : item.name);

        if (!IsGameReady)
        {
            LogError($"Prism: Can't create recipe '{name}': the game isn't ready");
            return null;
        }

        if (Problem(request) is { } problem)
        {
            LogError($"Prism: Can't create recipe '{name}': {problem}");
            return null;
        }

        var template = Template();
        if (template == null)
        {
            LogError($"Prism: Can't create recipe '{name}': the game has no gadget to copy");
            return null;
        }

        var stableName  = ContentNames.StableName(name, Kind);
        var uniqueName  = ContentNames.Unique(ContentNames.WithoutKindSuffix(name, Kind), Kind);
        var objectName  = uniqueName + Kind;
        var referenceId = ContentNames.ReferenceId("GadgetDefinition", stableName, Kind);

        var gadget = UObject.Instantiate(template);

        gadget.hideFlags             = HideFlags.DontUnloadUnusedAsset;
        gadget.name                  = objectName;
        gadget.localizedName         = item!.localizedName;
        gadget.icon                  = item.icon;
        gadget.color                 = item.color;
        gadget.CraftingCosts         = PrismGadgetCreatorV02.BuildCost(request.Cost, objectName);
        gadget.BlueprintCost         = request.BlueprintCost;
        gadget.BuyCountLimit         = 0;
        gadget.CountLimit            = 0;
        gadget.CountOtherDefinitions = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<GadgetDefinition>(0);

        PageArt.ClearFullArt(gadget);
        PageArt.KeepFullArtFrom(gadget, item);
        PediaSaveIds.SetSuffix(gadget, stableName, uniqueName, "recipe");

        gadget.prefab = Prefabs.Create(objectName + "Prefab", template.prefab);
        Prefabs.Retarget(gadget.prefab, template, gadget);

        if (!SaveRegistry.Register(gadget, referenceId))
        {
            try
            {
                if (gadget.prefab != null) UObject.Destroy(gadget.prefab);
                UObject.Destroy(gadget);
            }
            catch { }

            return null;
        }

        Recipes[gadget.Pointer] = new Recipe(gadget, item, request.Amount, request.StartsUnlocked);

        Document(gadget, item, request.Description);

        Groups.Add(gadget, Groups.Names.AllIdentifiableTypes);
        Groups.Add(gadget, Groups.Names.GadgetGroupName);
        if (request.After != null) Groups.MoveAfter(gadget, request.After);

        if (request.NewCategory != null)
        {
            var group = PrismGadgetCreatorV02.EnsureFabricatorCategory(request.NewCategory);
            if (group != null) List(gadget, group);
        }
        else
        {
            Pending.Add((gadget, request.Category!));
            ListPending();
        }

        return new CreatedRecipe(gadget, item, referenceId, objectName);
    }

    /// <summary>
    /// What is wrong with a request, or null
    /// </summary>
    private static string? Problem(RecipeRequest request)
    {
        if (request.Item == null) return "it has no item to make";
        if (request.Item.TryCast<GadgetDefinition>() != null) return "it makes a gadget, use the Cost of the gadget instead";
        if (request.Amount < 1 || request.Amount > GadgetDirector.REFINERY_MAX) return $"it can't make {request.Amount} at once";

        if (request.Cost == null || !request.Cost.Items.Any(cost => cost.Item != null && cost.Amount > 0))
            return "it needs at least one item as an ingredient, the Fabricator refuses recipes without one";

        if (request.NewCategory == null && string.IsNullOrEmpty(request.Category)) return "it needs a Category or a NewCategory";

        var refinery = Groups.Find(RefineryGroup);
        if (refinery != null && Groups.Found(refinery, request.Item) == 0)
            return $"the refinery can't store '{request.Item.name}', add it to Groups.Names.Craft first";

        return null;
    }

    /// <summary>
    /// The plainest gadget there is to copy
    /// </summary>
    private static GadgetDefinition? Template() =>
        NativeGadgets.All
            .Where(gadget => gadget.prefab != null && !gadget.IsVariant && !gadget.BuyInPairs && !gadget.IsSecondary && gadget.LinkedDefinition == null)
            .OrderBy(gadget => gadget.Type != GadgetDefinition.Types.DEFAULT)
            .FirstOrDefault();

    /// <summary>
    /// Links to the item's page and sets the description
    /// </summary>
    private static void Document(GadgetDefinition gadget, IdentifiableType item, LocalizedString? description)
    {
        var entry = PrismPediaCreatorV02.EntryFor(item) ?? NativeEntryFor(item);

        entry ??= PrismPediaCreatorV02.CreateFor(gadget, new PediaInfo { Description = description }, PediaCategoryKind.Blueprints, PediaFactSetKind.None);

        if (entry != null) gadget._pediaLink = entry;

        var text = description ?? entry?.Description;
        if (text != null) gadget._localizedDescription = text;
    }

    private static Il2CppMonomiPark.SlimeRancher.Pedia.PediaEntry? NativeEntryFor(IdentifiableType item) =>
        GetAll<Il2CppMonomiPark.SlimeRancher.Pedia.IdentifiablePediaEntry>()
            .FirstOrDefault(entry => entry != null && entry.IdentifiableType != null && entry.IdentifiableType.Pointer == item.Pointer);

    private static void List(GadgetDefinition gadget, IdentifiableTypeGroup group)
    {
        Listed.Add((gadget, group));

        Groups.Add(gadget, group);
        Groups.Reorder(group, gadget);
    }

    /// <summary>
    /// Lists the recipes that wait for one of the Fabricator's own tabs
    /// </summary>
    internal static void ListPending()
    {
        if (Pending.Count == 0 || !GadgetCategories.FabricatorReady) return;

        foreach (var (recipe, tab) in Pending.ToList())
        {
            Pending.Remove((recipe, tab));

            var group = GadgetCategories.FabricatorGroup(tab);
            if (group == null)
            {
                LogWarning($"Prism: '{recipe.name}' wasn't listed: the Fabricator has no tab '{tab}'");
                continue;
            }

            List(recipe, group);
        }
    }

    /// <summary>
    /// Puts every recipe back into its groups
    /// </summary>
    internal static void JoinGroups()
    {
        foreach (var recipe in Recipes.Values)
            if (recipe.Definition != null) Groups.Add(recipe.Definition, Groups.Names.GadgetGroupName);

        foreach (var (recipe, group) in Listed)
        {
            if (recipe == null || group == null) continue;

            Groups.Add(recipe, group);
            Groups.Reorder(group, recipe);
        }
    }

    /// <summary>
    /// Whether the recipe needs no blueprint
    /// </summary>
    internal static bool StartsUnlocked(GadgetDefinition? gadget) =>
        gadget != null && Recipes.TryGetValue(gadget.Pointer, out var recipe) && recipe.StartsUnlocked;

    /// <summary>
    /// Whether the refinery has room for what a recipe makes
    /// </summary>
    /// <returns> Null if it isn't a recipe </returns>
    internal static bool? HasRoom(GadgetDirector director, GadgetDefinition? gadget, int crafts)
    {
        if (gadget == null || !Recipes.TryGetValue(gadget.Pointer, out var recipe)) return null;

        return director.GetItemCount(recipe.Item) + (long)crafts * recipe.Amount <= GadgetDirector.REFINERY_MAX;
    }

    /// <summary>
    /// Stores what a recipe makes
    /// </summary>
    /// <returns> How many were stored, or null if it isn't a recipe </returns>
    internal static int? Store(GadgetDirector director, IdentifiableType? type, int crafts)
    {
        if (type == null || !Recipes.TryGetValue(type.Pointer, out var recipe)) return null;

        return director.AddItem(recipe.Item, crafts * recipe.Amount);
    }
}