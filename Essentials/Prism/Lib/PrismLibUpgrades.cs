using System;
using System.Linq;
using Il2CppMonomiPark.Modifiables;
using Il2CppMonomiPark.SlimeRancher.DataModel;
using Il2CppMonomiPark.SlimeRancher.Economy;
using Il2CppMonomiPark.SlimeRancher.Player.Component;
using Il2CppMonomiPark.SlimeRancher.UI.Fabricator;
using Starlight.Networking;
using Starlight.Prism.Creators;
using Starlight.Prism.Creators.Actions;
using Starlight.Prism.Patches;
using UnityEngine.AddressableAssets;
using CppCollections = Il2CppSystem.Collections.Generic;

namespace Starlight.Prism.Lib;

/// <summary>
/// The custom player upgrades, their place in the Fabricator and what they do
/// </summary>
internal static class PrismLibUpgrades
{
    private sealed record Entry(UpgradeDefinition Upgrade, string ReferenceId, UpgradeDefinition Template, UpgradeDefinition? After, PlayerUpgradeActions? Actions);

    private static readonly Dictionary<int, Entry> Created = new();

    /// <summary>
    /// The levels that were applied to the player, by the id of the upgrade
    /// </summary>
    private static readonly Dictionary<int, int> Applied = new();

    private static int appliedTo;

    /// <summary>
    /// The upgrades of the loaded world
    /// </summary>
    private static UpgradeModel? model;

    /// <summary>
    /// The created upgrade that is being bought
    /// </summary>
    private static int? buying;

    /// <summary>
    /// Every player upgrade, created ones too
    /// </summary>
    internal static IEnumerable<UpgradeDefinition> All =>
        lookupDirector._upgradeDefinitions.items.ToArray().Where(upgrade => upgrade != null);

    /// <summary>
    /// The reference id of a created upgrade, or null for the game's own
    /// </summary>
    internal static string? CreatedId(int id) => Created.GetValueOrDefault(id)?.ReferenceId;

    internal static bool IsCreated(UpgradeDefinition? upgrade) => upgrade != null && Created.ContainsKey(upgrade._uniqueId);

    /// <summary>
    /// The current player
    /// </summary>
    internal static PlayerModel? Player => sceneContext && sceneContext.PlayerState ? sceneContext.PlayerState._model : null;

    /// <summary>
    /// The upgrade level the player has, -1 for none
    /// </summary>
    internal static int LevelOf(UpgradeDefinition upgrade) =>
        Player?.upgradeModel is { } current ? LevelIn(current, upgrade._uniqueId) : -1;

    private static int LevelIn(UpgradeModel upgrades, int id) =>
        upgrades.upgradeLevels.ContainsKey(id) ? upgrades.upgradeLevels[id] : -1;

    /// <summary>
    /// Adds a created upgrade to the game
    /// </summary>
    internal static void Register(UpgradeDefinition upgrade, string referenceId, UpgradeDefinition template, UpgradeDefinition? after, PlayerUpgradeActions? actions)
    {
        var entry = new Entry(upgrade, referenceId, template, after, actions);

        Created[upgrade._uniqueId] = entry;

        foreach (var list in GetAll<UpgradeDefinitionList>()) Insert(list.items, upgrade, template, after);

        if (Player?.upgradeModel is { } current && !current.upgradeLevels.ContainsKey(upgrade._uniqueId))
            current.upgradeLevels.Add(upgrade._uniqueId, -1);

        if (actions?.CustomPurchaseAction is { } purchase)
            PrismSync.Register(upgrade.Pointer, $"player upgrade {referenceId}", purchase, actions.RunsOn);
    }

    /// <summary>
    /// Adds every created upgrade to the Fabricator
    /// </summary>
    internal static void AddToFabricator()
    {
        if (Created.Count == 0) return;

        foreach (var category in GetAll<PlayerUpgradeFabricateCategory>())
        foreach (var entry in Created.Values)
            Insert(category._upgradeDefinitions?.items, entry.Upgrade, entry.Template, entry.After);
    }

    /// <summary>
    /// Inserts an entry after another one
    /// </summary>
    /// <remarks> Lists without the template are left alone </remarks>
    internal static void Insert<T>(CppCollections.List<T>? list, T added, T template, T? after) where T : ScriptableObject
    {
        if (list == null || IndexOf(list, added) >= 0 || IndexOf(list, template) < 0) return;

        var index = after == null ? -1 : IndexOf(list, after);

        list.Insert(index >= 0 ? index + 1 : list.Count, added);
    }

    private static int IndexOf<T>(CppCollections.List<T> list, T searched) where T : ScriptableObject
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i]?.Pointer == searched.Pointer) return i;
        }

        return -1;
    }

    internal static T Copy<T>(T original, string name) where T : ScriptableObject
    {
        var copy = Object.Instantiate(original);

        copy.name      = name;
        copy.hideFlags = HideFlags.DontUnloadUnusedAsset;

        return copy;
    }

    /// <summary>
    /// Registers the icon of an upgrade or component
    /// </summary>
    /// <returns> Its icon </returns>
    internal static Sprite Art(ScriptableObject owner, Sprite templateIcon, AssetReferenceT<Sprite>? templateArt, Sprite? icon, ColorShift? shift)
    {
        if (icon != null)
        {
            PageArt.Register(owner, icon);
            return SpriteEUtil.Hold(icon)!;
        }

        if (shift == null) return templateIcon;

        PageArt.RegisterRecolor(owner, templateArt, shift);
        return SpriteEUtil.Hold(templateIcon.Recolor(shift) ?? templateIcon)!;
    }

    /// <summary>
    /// Builds the levels of an upgrade
    /// </summary>
    internal static CppCollections.List<UpgradeDefinition.UpgradeLevelDefinition> BuildLevels(UpgradeDefinition template, PlayerUpgradeRequest request, string name)
    {
        var levels = new CppCollections.List<UpgradeDefinition.UpgradeLevelDefinition>();

        for (var i = 0; i < request.Levels.Count; i++)
        {
            var level    = request.Levels[i];
            var original = template._levels[Math.Min(i, template._levels.Count - 1)];

            levels.Add(new UpgradeDefinition.UpgradeLevelDefinition
            {
                Title       = level.Title ?? request.DisplayName,
                Description = level.Description ?? request.Description ?? original.Description,
                Effects     = BuildEffects(level.Effects, name),
                _costs      = level.Cost == null ? original._costs : BuildCost(level.Cost, name)
            });
        }

        return levels;
    }

    private static CppCollections.List<FloatModifier> BuildEffects(IReadOnlyList<PlayerUpgradeEffect> effects, string name)
    {
        var modifiers = new CppCollections.List<FloatModifier>();

        foreach (var effect in effects)
        {
            if (effect.Property == null)
            {
                LogWarning($"Prism: Player upgrade '{name}' has an effect without a property, it is left out");
                continue;
            }

            modifiers.Add(new FloatModifier(effect.Operation, effect.Value, effect.Order) { TargetProperty = effect.Property });
        }

        return modifiers;
    }

    private static PurchaseCost BuildCost(PlayerUpgradeCost cost, string name)
    {
        var currencies = new CppCollections.List<CurrencyCostEntry>();
        if (cost.Newbucks > 0) currencies.Add(CurrencyCostEntry.CreateNewbucks(cost.Newbucks));

        var items = new CppCollections.List<IdentCostEntry>();
        foreach (var (item, amount) in cost.Items)
        {
            if (item != null && amount > 0) items.Add(new IdentCostEntry(item, amount));
        }

        var components = new CppCollections.List<UpgradeComponent>();
        foreach (var component in cost.Components.Where(component => component != null).DistinctBy(component => component.Pointer))
            components.Add(component);

        var ingredients = currencies.Count + items.Count + components.Count;
        if (ingredients > PrismGadgetCreatorV02.MaxCraftingIngredients)
            LogWarning($"Prism: A level of '{name}' costs {ingredients} ingredients, but the Fabricator only fits {PrismGadgetCreatorV02.MaxCraftingIngredients}, so it can't be bought");

        return new PurchaseCost(currencies, items, components);
    }

    /// <summary>
    /// Applies the created upgrades of a world
    /// </summary>
    internal static void ApplyLevels(UpgradeModel loaded)
    {
        model = loaded;
        ApplyLevels();
    }

    /// <summary>
    /// Applies the created upgrade's levels
    /// </summary>
    internal static void ApplyLevels()
    {
        if (Created.Count == 0 || model == null || !sceneContext) return;

        var player = sceneContext.Player;
        if (!player) return;

        var isOtherPlayer = appliedTo != player.GetInstanceID();
        appliedTo = player.GetInstanceID();

        foreach (var (id, entry) in Created.ToArray())
        {
            var level    = LevelIn(model, id);
            var previous = Applied.GetValueOrDefault(id, -1);

            if (level == previous && (level < 0 || !isOtherPlayer)) continue;

            Applied[id] = level;

            try
            {
                entry.Actions?.CustomApplyAction?.Invoke(new PlayerUpgradeApply(entry.Upgrade, level, isOtherPlayer && level >= 0 ? -1 : previous, buying == id));
            }
            catch (Exception ex)
            {
                LogError($"Prism: The custom apply action of player upgrade '{entry.ReferenceId}' failed", ex);
            }

            if (level >= 0 && entry.Actions?.CustomTickAction is { } tick)
                PrismTicks.Add(player, null, entry.Upgrade.Pointer, tick, entry.Actions.RunsOn, entry.Actions.TickInterval,
                    elapsed => tick(new PlayerUpgradeTick(entry.Upgrade, Applied[id], elapsed)),
                    () => Applied.GetValueOrDefault(id, -1) >= 0);
        }
    }

    /// <summary>
    /// Remembers which upgrade is being bought
    /// </summary>
    internal static void BeginPurchase(UpgradeDefinition? upgrade) => buying = IsCreated(upgrade) ? upgrade!._uniqueId : null;

    /// <summary>
    /// Runs the purchase action of a created upgrade
    /// </summary>
    /// <param name="bought"> Whether the level incremented </param>
    internal static void EndPurchase(UpgradeModel upgrades, bool bought)
    {
        if (buying is not { } id) return;

        buying = null;

        if (!bought || Created[id] is not { Actions.CustomPurchaseAction: { } action } entry) return;

        var about = entry.Upgrade.Pointer;

        if (Multiplayer.IsReplaying && !PrismSync.Handles(action, about)) return;

        try
        {
            PrismSync.Raise(action, new PlayerUpgradePurchase(entry.Upgrade, LevelIn(upgrades, id)), about);
        }
        catch (Exception ex)
        {
            LogError($"Prism: The custom purchase action of player upgrade '{entry.ReferenceId}' failed", ex);
        }
    }

    /// <summary>
    /// Moves the upgrade levels along when an upgrade has more levels than the Fabricator can show
    /// </summary>
    /// <param name="shown"> How many levels it can show </param>
    /// <param name="level"> The level the player has </param>
    /// <param name="count"> How many levels there are </param>
    internal static void FitLevels(int shown, ref int level, ref int count)
    {
        if (shown <= 0 || count <= shown) return;

        level -= Math.Clamp(level + 2 - shown, 0, count - shown);
        count  = shown;
    }
}