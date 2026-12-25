using System;
using System.Linq;
using CppList = Il2CppSystem.Collections.Generic;
using Il2CppMonomiPark.SlimeRancher.Slime;
using Starlight.Prism.Lib;
using Starlight.Prism.Data.Native;
using UnityEngine.Localization;

namespace Starlight.Prism.Creators;

/// <summary>
/// An entry for something a slime eats
/// </summary>
/// <param name="Food"> What is eaten </param>
/// <param name="Produces"> What is produced, normally a plort, or null if it produces nothing </param>
/// <param name="Becomes"> What the slime turns into, or null for an ordinary meal </param>
/// <param name="IsFavourite"> Whether this is a favourite, which produces extra and is highlighted in the Slimepedia </param>
/// <param name="FavouriteProductionCount"> How much a favourite produces </param>
public readonly record struct DietEntry(
    IdentifiableType Food,
    IdentifiableType? Produces,
    IdentifiableType? Becomes,
    bool IsFavourite,
    int FavouriteProductionCount);

/// <summary>
/// Many foods for a slime's diet at once, from groups or from a list
/// </summary>
/// <remarks> Types that join one of the groups later become food too </remarks>
public sealed record DietSelection
{
    /// <summary>
    /// The groups whose members are eaten
    /// </summary>
    public IReadOnlyList<IdentifiableTypeGroup> Groups { get; init; } = Array.Empty<IdentifiableTypeGroup>();

    /// <summary>
    /// Single types that are eaten as well
    /// </summary>
    public IReadOnlyList<IdentifiableType> Foods { get; init; } = Array.Empty<IdentifiableType>();

    /// <summary>
    /// The groups whose members are left out
    /// </summary>
    public IReadOnlyList<IdentifiableTypeGroup> ExceptGroups { get; init; } = Array.Empty<IdentifiableTypeGroup>();

    /// <summary>
    /// Single types that are left out
    /// </summary>
    public IReadOnlyList<IdentifiableType> Except { get; init; } = Array.Empty<IdentifiableType>();

    /// <summary>
    /// Whether the slime also eats its own kind when it is among the foods
    /// </summary>
    public bool IncludeSelf { get; init; }

    /// <summary>
    /// Whether its largos eat these too
    /// </summary>
    /// <remarks> Never the case when <see cref="Becomes"/> is set </remarks>
    public bool IncludeLargos { get; init; } = true;

    /// <summary>
    /// What eating one produces
    /// </summary>
    /// <remarks> Null produces what the slime always does, an empty list produces nothing </remarks>
    public IReadOnlyList<IdentifiableType>? Produces { get; init; }

    /// <summary>
    /// What the slime turns into, or null for an ordinary meal
    /// </summary>
    public IdentifiableType? Becomes { get; init; }

    /// <summary>
    /// Whether these are favourites, which produce extra
    /// </summary>
    public bool IsFavourite { get; init; }

    /// <summary>
    /// How much a favourite produces
    /// </summary>
    /// <remarks> 0 uses the diet's own count </remarks>
    public int FavouriteProductionCount { get; init; }
}

/// <summary>
/// The diet creator, used to modify what slimes eat
/// </summary>
public static class PrismSlimeDietCreatorV02
{
    /// <summary>
    /// Entries added by Prism, by the reference id of the slime
    /// </summary>
    private static readonly Dictionary<string, List<DietEntry>> CustomEntries = new(StringComparer.Ordinal);

    /// <summary>
    /// Creates a fresh diet to work with
    /// </summary>
    /// <remarks> Keeps the food groups of the slime it is based on, but none of its entries </remarks>
    /// <param name="basedOn"> The native slime being derived from, or null for a bare diet </param>
    public static SlimeDiet Create(SlimeDefinition? basedOn = null)
    {
        var inheritedGroups = basedOn?.Diet?.MajorFoodIdentifiableTypeGroups.AsEnumerable()
            .Where(group => group != null)
            .ToList();

        return new SlimeDiet
        {
            ProduceIdents = Array.Empty<IdentifiableType>().ToIl2CppArray(),
            FavoriteIdents = Array.Empty<IdentifiableType>().ToIl2CppArray(),
            AdditionalFoodIdents = Array.Empty<IdentifiableType>().ToIl2CppArray(),
            MajorFoodIdentifiableTypeGroups = (inheritedGroups ?? new List<IdentifiableTypeGroup>()).ToIl2CppArray(),
            EatMap = new CppList.List<SlimeDiet.EatMapEntry>(),
            FavoriteProductionCount = basedOn?.Diet?.FavoriteProductionCount ?? 2,
            BecomesOnTarrifyIdentifiableType = PrismNativeBaseSlime.Tarr.Find(),
            EdiblePlortIdentifiableTypeGroup = Groups.Find(Groups.Names.EdiblePlortFood),
            StableResourceIdentifiableTypeGroup = Groups.Find("StableResourcesGroup"),
            UnstableResourceIdentifiableTypeGroup = Groups.Find("UnstableResourcesGroup"),
            UnstablePlort = PrismNativePlort.Unstable.Find()
        };
    }

    /// <summary>
    /// Adds one food to a slime's diet
    /// </summary>
    public static void AddEntry(SlimeDefinition definition, DietEntry entry)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(entry.Food);

        var diet = definition.Diet;
        if (diet == null)
        {
            LogWarning($"Prism: Can't add '{entry.Food.name}' to '{definition.name}': it has no diet");
            return;
        }
        
        if (!diet.AdditionalFoodIdents.AsEnumerable().Contains(entry.Food))
            diet.AdditionalFoodIdents = diet.AdditionalFoodIdents.AddToNew(entry.Food);
        
        if (entry.IsFavourite && !diet.FavoriteIdents.AsEnumerable().Contains(entry.Food))
            diet.FavoriteIdents = diet.FavoriteIdents.AddToNew(entry.Food);
        
        if (entry.Produces != null && !diet.ProduceIdents.AsEnumerable().Contains(entry.Produces))
            diet.ProduceIdents = diet.ProduceIdents.AddToNew(entry.Produces);

        ApplyEntry(definition, definition, Remember(definition, entry));
    }

    /// <summary>
    /// Puts an entry into the eat map of a slime, or of a largo of it
    /// </summary>
    private static void ApplyEntry(SlimeDefinition eater, SlimeDefinition owner, DietEntry entry)
    {
        var diet     = eater.Diet;
        var isOwner  = eater.Pointer == owner.Pointer;
        var existing = EntriesFor(diet.EatMap, entry.Food);

        if (existing.Count == 0)
        {
            if (isOwner) diet.EatMap.Add(BuildEatMapEntry(entry, diet));
            return;
        }

        var transforms = existing.All(eaten => eaten.BecomesIdent != null);

        if (transforms && !isOwner) return;

        if (entry.Produces == null || entry.Becomes != null || transforms)
        {
            Merge(existing[0], entry, diet);
            return;
        }

        var produced = SetProduced(eater, owner, existing, new[] { entry.Produces }, _ => BuildEatMapEntry(entry, diet));
        if (!entry.IsFavourite) return;

        foreach (var made in produced)
        {
            made.IsFavorite              = true;
            made.FavoriteProductionCount = entry.FavouriteProductionCount > 0
                ? entry.FavouriteProductionCount
                : diet.FavoriteProductionCount;
        }
    }

    /// <summary>
    /// Makes a food produce exactly the given things, instead of everything the slime can produce
    /// </summary>
    /// <remarks> A largo keeps what its other half makes of the food, and a food that only transforms the slime stays as it is </remarks>
    /// <param name="existing"> The entries of the food, changed in place </param>
    /// <returns> The entries that produce the given things </returns>
    private static List<SlimeDiet.EatMapEntry> SetProduced(
        SlimeDefinition eater,
        SlimeDefinition owner,
        List<SlimeDiet.EatMapEntry> existing,
        IReadOnlyList<IdentifiableType> produces,
        Func<IdentifiableType?, SlimeDiet.EatMapEntry> build)
    {
        if (existing.All(entry => entry.BecomesIdent != null)) return new List<SlimeDiet.EatMapEntry>();

        var isOwner = eater.Pointer == owner.Pointer;
        var wanted  = produces.Select(type => type.Pointer).DefaultIfEmpty(IntPtr.Zero).ToList();

        var ofOwner = owner.Diet.ProduceIdents.AsEnumerable()
            .Where(type => type != null)
            .Select(type => type.Pointer)
            .Concat(wanted)
            .ToHashSet();

        var replaced = existing
            .Where(entry => entry.BecomesIdent == null && (isOwner || ofOwner.Contains(ProducedBy(entry))))
            .ToList();

        if (replaced.Select(ProducedBy).SequenceEqual(wanted)) return replaced;

        var eatMap    = eater.Diet.EatMap;
        var index     = eatMap.IndexOf(existing[0]);
        var original  = replaced.FirstOrDefault();
        var favourite = replaced.FirstOrDefault(entry => entry.IsFavorite);

        foreach (var entry in replaced)
        {
            eatMap.Remove(entry);
            existing.Remove(entry);
        }

        var added = produces.Count == 0
            ? new List<SlimeDiet.EatMapEntry> { build(null) }
            : produces.Select(build).ToList();

        for (var i = 0; i < added.Count; i++)
        {
            if (original != null)
            {
                added[i].Driver     = original.Driver;
                added[i].ExtraDrive = original.ExtraDrive;
                added[i].MinDrive   = original.MinDrive;
            }

            if (favourite != null && !added[i].IsFavorite)
            {
                added[i].IsFavorite              = true;
                added[i].FavoriteProductionCount = favourite.FavoriteProductionCount;
            }

            eatMap.Insert(index + i, added[i]);
            existing.Insert(i, added[i]);
        }

        return added;
    }

    private static IntPtr ProducedBy(SlimeDiet.EatMapEntry entry) => entry.ProducesIdent == null ? IntPtr.Zero : entry.ProducesIdent.Pointer;

    private static void Merge(SlimeDiet.EatMapEntry existing, DietEntry entry, SlimeDiet diet)
    {
        if (entry.IsFavourite && !existing.IsFavorite)
        {
            existing.IsFavorite = true;
            existing.FavoriteProductionCount = entry.FavouriteProductionCount > 0
                ? entry.FavouriteProductionCount
                : diet.FavoriteProductionCount;
        }

        if (existing.ProducesIdent == null) existing.ProducesIdent = entry.Produces;

        if (existing.BecomesIdent != null || entry.Becomes == null) return;

        existing.BecomesIdent = entry.Becomes;
        existing.MinDrive     = Mathf.Max(existing.MinDrive, MinDriveOf(entry));
    }

    /// <summary>
    /// Builds the game's eat-map entry
    /// </summary>
    private static SlimeDiet.EatMapEntry BuildEatMapEntry(DietEntry entry, SlimeDiet diet)
    {
        var favouriteCount = entry.FavouriteProductionCount > 0
            ? entry.FavouriteProductionCount
            : diet.FavoriteProductionCount;

        return new SlimeDiet.EatMapEntry
        {
            EatsIdent = entry.Food,
            ProducesIdent = entry.Produces,
            BecomesIdent = entry.Becomes,
            IsFavorite = entry.IsFavourite,
            ProductionCount = 1,
            FavoriteProductionCount = favouriteCount,
            
            Driver = SlimeEmotions.Emotion.HUNGER,
            MinDrive = MinDriveOf(entry)
        };
    }

    private static float MinDriveOf(DietEntry entry) => entry.Becomes != null ? 1f : 0f;

    /// <summary>
    /// Rebuilds a slime's eat map from its food lists and restores Prism's entries
    /// </summary>
    public static void Refresh(SlimeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        definition.Diet?.RefreshEatMap(slimeDefinitions, definition);
        ReapplyAfterRefresh(definition);
    }

    /// <summary>
    /// Re-adds Prism's recorded entries
    /// </summary>
    public static void ReapplyAfterRefresh(SlimeDefinition definition)
    {
        ReapplyEntries(definition);
        ApplySelections(definition);
    }

    private static void ReapplyEntries(SlimeDefinition definition)
    {
        if (CustomEntries.Count == 0 || definition.Diet?.EatMap == null) return;

        foreach (var (owner, entry) in CustomEntriesFor(definition))
            ApplyEntry(definition, owner, entry);
    }

    /// <summary>
    /// The entries a slime eats by, a largo also has the ones of its halves
    /// </summary>
    private static IEnumerable<(SlimeDefinition Owner, DietEntry Entry)> CustomEntriesFor(SlimeDefinition eater)
    {
        if (CustomEntries.TryGetValue(eater.ReferenceId, out var own))
            foreach (var entry in own)
                yield return (eater, entry);

        if (!eater.IsLargo || eater.BaseSlimes == null) yield break;

        foreach (var half in eater.BaseSlimes)
        {
            if (half?.Diet == null || !CustomEntries.TryGetValue(half.ReferenceId, out var inherited)) continue;

            foreach (var entry in inherited)
                if (entry.Produces != null && entry.Becomes == null)
                    yield return (half, entry);
        }
    }

    /// <summary>
    /// Whether the eat map already has an entry for this food
    /// </summary>
    private static bool ContainsEntryFor(CppList.List<SlimeDiet.EatMapEntry> eatMap, IdentifiableType food) =>
        EntriesFor(eatMap, food).Count > 0;

    /// <summary>
    /// The eat map's entries for this food
    /// </summary>
    private static List<SlimeDiet.EatMapEntry> EntriesFor(CppList.List<SlimeDiet.EatMapEntry> eatMap, IdentifiableType food)
    {
        var entries = new List<SlimeDiet.EatMapEntry>();

        foreach (var existing in eatMap)
            if (existing?.EatsIdent != null && existing.EatsIdent.Pointer == food.Pointer) entries.Add(existing);

        return entries;
    }

    /// <summary>
    /// Records an entry
    /// </summary>
    /// <returns> The entry together with what was recorded for the food before </returns>
    private static DietEntry Remember(SlimeDefinition definition, DietEntry entry)
    {
        if (!CustomEntries.TryGetValue(definition.ReferenceId, out var entries))
        {
            entries = new List<DietEntry>();
            CustomEntries[definition.ReferenceId] = entries;
        }

        var index = entries.FindIndex(recorded => recorded.Food.Pointer == entry.Food.Pointer);
        if (index < 0)
        {
            entries.Add(entry);
            return entry;
        }

        var existing = entries[index];
        return entries[index] = existing with
        {
            IsFavourite = existing.IsFavourite || entry.IsFavourite,
            FavouriteProductionCount = Math.Max(existing.FavouriteProductionCount, entry.FavouriteProductionCount),
            Produces = existing.Produces ?? entry.Produces,
            Becomes = existing.Becomes ?? entry.Becomes
        };
    }

    /// <summary>
    /// Rebuilds every slime's diet
    /// </summary>
    /// <remarks> It also restores Prism's entries </remarks>
    public static void RefreshAllSlimes()
    {
        try
        {
            slimeDefinitions.RefreshDefinitions();
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to refresh slime definitions", ex);
            return;
        }

        foreach (var referenceId in CustomEntries.Keys.ToList())
        {
            var definition = LookupEUtil.GetBaseSlimeByRefID(referenceId);
            if (definition != null) ReapplyAfterRefresh(definition);
        }
    }

    /// <summary>
    /// Selections added to each slime, by the reference id of the slime
    /// </summary>
    private static readonly Dictionary<string, (SlimeDefinition Owner, List<DietSelection> Selections)> CustomSelections = new(StringComparer.Ordinal);

    private static bool selectionsPending;

    /// <summary>
    /// Makes a slime eat every member of the groups
    /// </summary>
    /// <remarks> It doesn't eat its own kind; use a <see cref="DietSelection"/> to change that or to leave something out </remarks>
    /// <returns> The selection, to take it out again with <see cref="RemoveSelection"/> </returns>
    public static DietSelection AddGroups(SlimeDefinition definition, params string[] groupNames)
    {
        var selection = new DietSelection { Groups = Groups.FindAll(groupNames) };
        AddSelection(definition, selection);
        return selection;
    }

    /// <summary>
    /// Makes a slime eat every one of the types
    /// </summary>
    /// <remarks> The list is read once; use <see cref="AddGroups"/> for what may gain members later </remarks>
    /// <returns> The selection, to take it out again with <see cref="RemoveSelection"/> </returns>
    public static DietSelection AddFoods(SlimeDefinition definition, IEnumerable<IdentifiableType> foods, bool isFavourite = false)
    {
        ArgumentNullException.ThrowIfNull(foods);

        var selection = new DietSelection { Foods = foods.ToList(), IsFavourite = isFavourite };
        AddSelection(definition, selection);
        return selection;
    }

    /// <summary>
    /// Adds many foods to a slime's diet
    /// </summary>
    /// <returns> False if the slime has no diet </returns>
    public static bool AddSelection(SlimeDefinition definition, DietSelection selection)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(selection);

        if (definition.Diet == null)
        {
            LogWarning($"Prism: Can't add foods to '{definition.name}': it has no diet");
            return false;
        }

        if (!CustomSelections.TryGetValue(definition.ReferenceId, out var recorded))
        {
            recorded = (definition, new List<DietSelection>());
            CustomSelections[definition.ReferenceId] = recorded;
        }

        recorded.Selections.Add(selection);

        foreach (var eater in EatersOf(definition))
            ApplySelections(eater);

        return true;
    }

    /// <summary>
    /// Takes a selection out of a slime's diet again
    /// </summary>
    /// <returns> True if the slime had it </returns>
    public static bool RemoveSelection(SlimeDefinition definition, DietSelection selection)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(selection);

        if (!CustomSelections.TryGetValue(definition.ReferenceId, out var recorded)) return false;
        if (!recorded.Selections.Remove(selection)) return false;

        if (recorded.Selections.Count == 0) CustomSelections.Remove(definition.ReferenceId);

        foreach (var eater in EatersOf(definition))
            Refresh(eater);

        return true;
    }

    /// <summary>
    /// The diet texts shown when looking at a slime, by the reference id of the slime
    /// </summary>
    private static readonly Dictionary<string, (SlimeDefinition Owner, LocalizedString Text)> HoverTexts = new(StringComparer.Ordinal);

    /// <summary>
    /// Sets the diet shown under a slime's name when the player looks at it
    /// </summary>
    /// <param name="definition"> The slime or largo </param>
    /// <param name="text"> What it eats, without the "Diet:" in front, or null to show the game's text again </param>
    public static void SetHoverText(SlimeDefinition definition, LocalizedString? text)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (text == null) HoverTexts.Remove(definition.ReferenceId);
        else HoverTexts[definition.ReferenceId] = (definition, text);
    }

    /// <summary>
    /// The texts and food groups to show for a slime
    /// </summary>
    /// <returns> Null if neither it nor, for a largo, one of its halves has a text </returns>
    internal static (List<LocalizedString> Texts, List<IdentifiableTypeGroup> Groups)? HoverDietOf(SlimeDefinition definition)
    {
        if (HoverTexts.Count == 0) return null;

        var texts = new List<LocalizedString>();
        var groups = new List<IdentifiableTypeGroup>();

        if (HoverTexts.TryGetValue(definition.ReferenceId, out var own))
        {
            texts.Add(own.Text);
            return (texts, groups);
        }

        if (!definition.IsLargo || definition.BaseSlimes == null) return null;

        foreach (var half in definition.BaseSlimes)
        {
            if (half == null) continue;

            if (HoverTexts.TryGetValue(half.ReferenceId, out var inherited))
            {
                texts.Add(inherited.Text);
                continue;
            }

            foreach (var group in half.Diet?.MajorFoodIdentifiableTypeGroups.AsEnumerable() ?? Enumerable.Empty<IdentifiableTypeGroup>())
                if (group != null && groups.All(known => known.Pointer != group.Pointer)) groups.Add(group);
        }

        return texts.Count == 0 ? null : (texts, groups);
    }

    /// <summary>
    /// The slime with a text whose diet has exactly this group array
    /// </summary>
    internal static SlimeDefinition? HoverOwnerOf(IntPtr majorFoodGroups)
    {
        foreach (var (owner, _) in HoverTexts.Values)
            if (owner != null && owner.Diet?.MajorFoodIdentifiableTypeGroups?.Pointer == majorFoodGroups) return owner;

        return null;
    }

    /// <summary>
    /// Whether a slime's diet has the food
    /// </summary>
    public static bool Eats(SlimeDefinition definition, IdentifiableType food)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(food);

        ApplyPendingSelections();

        var eatMap = definition.Diet?.EatMap;
        return eatMap != null && ContainsEntryFor(eatMap, food);
    }

    /// <summary>
    /// Call after a group gained members, so the diets that use groups are filled up on the next tick
    /// </summary>
    internal static void QueueSelections()
    {
        if (selectionsPending || CustomSelections.Count == 0) return;

        selectionsPending = true;
        ExecuteInTicks(ApplyPendingSelections, 1);
    }

    private static void ApplyPendingSelections()
    {
        if (!selectionsPending) return;
        selectionsPending = false;

        foreach (var (owner, _) in CustomSelections.Values.ToList())
            foreach (var eater in EatersOf(owner))
                ApplySelections(eater);
    }

    /// <summary>
    /// The slime and every largo it is a half of
    /// </summary>
    private static List<SlimeDefinition> EatersOf(SlimeDefinition definition)
    {
        var eaters = new List<SlimeDefinition> { definition };
        if (definition.IsLargo) return eaters;

        eaters.AddRange(slimeDefinitions.Slimes.AsEnumerable().Where(slime =>
            slime != null && slime.IsLargo && slime.Diet != null &&
            slime.BaseSlimes.AsEnumerable().Any(half => half != null && half.Pointer == definition.Pointer)));

        return eaters;
    }

    /// <summary>
    /// The selections a slime eats by, a largo also has the ones of its halves
    /// </summary>
    private static IEnumerable<(SlimeDefinition Owner, DietSelection Selection)> SelectionsFor(SlimeDefinition eater)
    {
        if (CustomSelections.TryGetValue(eater.ReferenceId, out var own))
            foreach (var selection in own.Selections)
                yield return (eater, selection);

        if (!eater.IsLargo || eater.BaseSlimes == null) yield break;

        foreach (var half in eater.BaseSlimes)
        {
            if (half == null || !CustomSelections.TryGetValue(half.ReferenceId, out var inherited)) continue;

            foreach (var selection in inherited.Selections)
                if (selection.IncludeLargos && selection.Becomes == null)
                    yield return (half, selection);
        }
    }

    /// <summary>
    /// Whether a slime eats something because Prism added it to its diet
    /// </summary>
    internal static bool IsCustomFood(SlimeDefinition eater, IdentifiableType food)
    {
        if (CustomEntriesFor(eater).Any(eaten => eaten.Entry.Food.Pointer == food.Pointer)) return true;

        return SelectionsFor(eater).Any(eaten => FoodsOf(eaten.Selection, eater, eaten.Owner).Any(type => type.Pointer == food.Pointer));
    }

    /// <summary>
    /// Adds what the slime's selections name and its eat map doesn't have yet
    /// </summary>
    private static void ApplySelections(SlimeDefinition eater)
    {
        if (CustomSelections.Count == 0) return;

        var diet = eater.Diet;
        if (diet?.EatMap == null) return;

        var selections = SelectionsFor(eater).ToList();
        if (selections.Count == 0) return;

        var eaten = new Dictionary<IntPtr, List<SlimeDiet.EatMapEntry>>();
        foreach (var entry in diet.EatMap)
        {
            if (entry?.EatsIdent == null) continue;

            if (!eaten.TryGetValue(entry.EatsIdent.Pointer, out var entries))
                eaten[entry.EatsIdent.Pointer] = entries = new List<SlimeDiet.EatMapEntry>();

            entries.Add(entry);
        }

        var decided = CustomEntriesFor(eater)
            .Where(custom => custom.Entry.Produces != null)
            .Select(custom => custom.Entry.Food.Pointer)
            .ToHashSet();

        foreach (var (owner, selection) in selections)
        {
            var decides  = selection.Produces != null && selection.Becomes == null;
            var produces = (selection.Produces ?? diet.ProduceIdents.AsEnumerable()).Where(type => type != null).ToList();

            var favouriteCount = selection.FavouriteProductionCount > 0
                ? selection.FavouriteProductionCount
                : diet.FavoriteProductionCount;

            foreach (var food in FoodsOf(selection, eater, owner))
            {
                var first = decides && decided.Add(food.Pointer);

                if (eaten.TryGetValue(food.Pointer, out var existing))
                {
                    if (first)
                        SetProduced(eater, owner, existing, produces, produced => BuildSelectionEntry(food, produced, selection, favouriteCount));

                    if (!selection.IsFavourite) continue;

                    foreach (var entry in existing)
                    {
                        if (entry.IsFavorite) continue;

                        entry.IsFavorite              = true;
                        entry.FavoriteProductionCount = favouriteCount;
                    }

                    continue;
                }

                var added = produces.Count == 0
                    ? new List<SlimeDiet.EatMapEntry> { BuildSelectionEntry(food, null, selection, favouriteCount) }
                    : produces.Select(produced => BuildSelectionEntry(food, produced, selection, favouriteCount)).ToList();

                foreach (var entry in added) diet.EatMap.Add(entry);
                eaten[food.Pointer] = added;
            }
        }
    }

    private static IEnumerable<IdentifiableType> FoodsOf(DietSelection selection, SlimeDefinition eater, SlimeDefinition owner)
    {
        var left = selection.Except.Where(type => type != null).Select(type => type.Pointer).ToHashSet();

        left.UnionWith(Groups.Members(selection.ExceptGroups.ToArray()).Select(type => type.Pointer));

        if (!selection.IncludeSelf)
        {
            left.Add(eater.Pointer);
            left.Add(owner.Pointer);
        }

        return Groups.Members(selection.Groups.ToArray())
            .Concat(selection.Foods.Where(type => type != null))
            .Where(type => !left.Contains(type.Pointer));
    }

    private static SlimeDiet.EatMapEntry BuildSelectionEntry(IdentifiableType food, IdentifiableType? produced, DietSelection selection, int favouriteCount) =>
        new()
        {
            EatsIdent               = food,
            ProducesIdent           = produced,
            BecomesIdent            = selection.Becomes,
            IsFavorite              = selection.IsFavourite,
            ProductionCount         = 1,
            FavoriteProductionCount = favouriteCount,
            Driver                  = SlimeEmotions.Emotion.HUNGER,
            MinDrive                = 0f
        };
}