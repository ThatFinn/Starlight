using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Economy;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppMonomiPark.SlimeRancher.UI.Plot;
using Starlight.Networking;
using Starlight.Prism.Creators;
using Starlight.Prism.Creators.Actions;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using CppCollections = Il2CppSystem.Collections.Generic;

namespace Starlight.Prism.Lib;

/// <summary>
/// The custom upgrades of plots, their menu entries and what they do
/// </summary>
internal static class PrismLibPlots
{
    private sealed class Rules
    {
        internal IReadOnlyList<LandPlot.Upgrade> Requires = Array.Empty<LandPlot.Upgrade>();
        internal bool Hidden;
    }

    private sealed record Effect(IntPtr About, IReadOnlyList<ComponentEdit> Components, PlotUpgradeActions? Actions);

    private static readonly Dictionary<LandPlot.Upgrade, string> Created = new();

    private static readonly Dictionary<IntPtr, Rules> RulesByItem = new();

    private static readonly Dictionary<(LandPlot.Id Plot, LandPlot.Upgrade Upgrade), List<Effect>> Effects = new();

    /// <summary>
    /// What was applied to each built plot, by its instance id
    /// </summary>
    private static readonly Dictionary<int, HashSet<LandPlot.Upgrade>> Applied = new();

    /// <summary>
    /// The reference id of a created upgrade, or null for the game's own
    /// </summary>
    internal static string? CreatedId(LandPlot.Upgrade upgrade) => Created.GetValueOrDefault(upgrade);

    internal static void RegisterCreated(LandPlot.Upgrade upgrade, string referenceId) => Created[upgrade] = referenceId;

    /// <summary>
    /// Adds a menu entry after the last upgrade of the template's category
    /// </summary>
    /// <returns> The entry, or null if there is no such template </returns>
    internal static PlotUpgradePurchaseItemModel? AddItem(LandPlot.Id plot, LandPlot.Upgrade? template, string name, LandPlot.Upgrade upgrade)
    {
        if (!TryFind(plot, template, out var category, out var index)) return null;

        var items = category.items;
        var item  = Copy(items[index].Cast<PlotUpgradePurchaseItemModel>(), name);

        item._upgrade = upgrade;

        for (var i = index; i < items.Count; i++)
        {
            if (items[i]?.TryCast<PlotUpgradePurchaseItemModel>() != null) index = i;
        }

        items.Insert(index + 1, item);
        return item;
    }

    /// <summary>
    /// The menu entry of an upgrade
    /// </summary>
    internal static PlotUpgradePurchaseItemModel? OwnItem(LandPlot.Id plot, LandPlot.Upgrade upgrade)
    {
        if (!TryFind(plot, upgrade, out var category, out var index)) return null;

        var item = category.items[index].Cast<PlotUpgradePurchaseItemModel>();

        if (!OtherCategories(plot).Any(other => Contains(other, item))) return item;

        var copy = Copy(item, item.name + plot);

        if (RulesByItem.TryGetValue(item.Pointer, out var rules))
            RulesByItem[copy.Pointer] = new Rules { Requires = rules.Requires, Hidden = rules.Hidden };

        category.items[index] = copy;
        return copy;
    }

    /// <summary>
    /// Changes what a menu entry shows, null keeps what it has
    /// </summary>
    internal static void Change(PlotUpgradePurchaseItemModel item, LocalizedString? title, LocalizedString? description, Sprite? icon,
        PlotUpgradeCost? cost, PediaEntry? pedia)
    {
        if (title != null) item._title = title;
        if (description != null) item._description = description;
        if (cost != null) item._purchaseCost = BuildCost(cost);
        if (pedia != null) item._pediaEntry = pedia;

        if (icon == null) return;

        SpriteEUtil.Hold(icon);
        item._icon             = icon;
        item._unavailableIcon  = icon;
        item._fullArtReference = new AssetReferenceT<Sprite>(string.Empty);
    }

    /// <summary>
    /// Says when a menu entry shows up, null keeps what was said before
    /// </summary>
    internal static void SetRules(PlotUpgradePurchaseItemModel item, IReadOnlyList<LandPlot.Upgrade>? requires, bool? hidden)
    {
        if (!RulesByItem.TryGetValue(item.Pointer, out var rules)) RulesByItem[item.Pointer] = rules = new Rules();

        if (requires != null) rules.Requires = requires.ToArray();
        if (hidden.HasValue) rules.Hidden = hidden.Value;
    }

    /// <summary>
    /// Hides a menu entry whose rules are not met, on top of what the game decided
    /// </summary>
    internal static void UpdateHidden(PlotUpgradePurchaseItemModel item, IPlotInfoProvider plot)
    {
        if (!RulesByItem.TryGetValue(item.Pointer, out var rules)) return;
        if (!rules.Hidden && rules.Requires.Count == 0) return;

        var original = item.IsHidden;

        item.IsHidden = (Func<bool>)(() => rules.Hidden
                                           || rules.Requires.Any(upgrade => !plot.HasUpgrade(upgrade))
                                           || (original != null && original.Invoke()));
    }

    /// <summary>
    /// Registers what an upgrade does to plots that have it
    /// </summary>
    internal static void AddEffect(LandPlot.Id plot, LandPlot.Upgrade upgrade, IntPtr about, IReadOnlyList<ComponentEdit> components, PlotUpgradeActions? actions)
    {
        if (components.Count == 0 && actions == null) return;

        if (!Effects.TryGetValue((plot, upgrade), out var effects)) Effects[(plot, upgrade)] = effects = new List<Effect>();

        effects.Add(new Effect(about, components, actions));

        var key = $"plot upgrade {plot} {(int)upgrade}";

        for (var i = 0; i < components.Count; i++)
        {
            if (components[i].Sync is not { } sync) continue;

            SyncedComponents.Register(sync, $"prism {key} {sync.Component.FullName} {i}", component => IsOn(component, plot));
        }

        if (actions?.CustomPurchaseAction is { } purchase)
            PrismSync.Register(about, $"{key} {purchase.Method.DeclaringType?.FullName}.{purchase.Method.Name}", purchase, actions.RunsOn);
    }

    private static bool IsOn(Component component, LandPlot.Id plot)
    {
        var found = component.GetComponent<LandPlot>();

        return found && found.TypeId == plot;
    }

    /// <summary>
    /// Applies every upgrade a plot already had when it was built
    /// </summary>
    internal static void ApplyLoaded(LandPlot plot, CppCollections.IEnumerable<LandPlot.Upgrade>? upgrades)
    {
        if (Effects.Count == 0) return;

        // Ranching Together applies them before the model has them, so the model can't be asked first
        var owned = upgrades?.TryCast<CppCollections.HashSet<LandPlot.Upgrade>>();

        foreach (var (type, upgrade) in Effects.Keys.ToArray())
        {
            if (type != plot.TypeId) continue;
            if (owned != null ? owned.Contains(upgrade) : plot.HasUpgrade(upgrade)) Apply(plot, upgrade, false);
        }
    }

    /// <summary>
    /// Applies an upgrade that was just bought
    /// </summary>
    internal static void ApplyBought(LandPlot plot, LandPlot.Upgrade upgrade) => Apply(plot, upgrade, true);

    private static void Apply(LandPlot plot, LandPlot.Upgrade upgrade, bool isNew)
    {
        if (!Effects.TryGetValue((plot.TypeId, upgrade), out var effects)) return;

        var id = plot.GetInstanceID();

        if (!Applied.TryGetValue(id, out var applied)) Applied[id] = applied = new HashSet<LandPlot.Upgrade>();
        if (!applied.Add(upgrade)) return;

        foreach (var effect in effects.ToArray())
        {
            ComponentEdit.ApplyEdits(plot.gameObject, effect.Components);

            try
            {
                effect.Actions?.CustomApplyAction?.Invoke(new PlotUpgradeApply(plot, upgrade, isNew));
            }
            catch (Exception ex)
            {
                LogError($"Prism: The custom apply action of plot upgrade '{CreatedId(upgrade) ?? upgrade.ToString()}' failed", ex);
            }

            if (isNew) NotifyPurchase(effect, plot, upgrade);
        }
    }

    private static void NotifyPurchase(Effect effect, LandPlot plot, LandPlot.Upgrade upgrade)
    {
        if (effect.Actions?.CustomPurchaseAction is not { } action) return;

        if (Multiplayer.IsReplaying && !PrismSync.Handles(action, effect.About)) return;

        try
        {
            PrismSync.Raise(action, new PlotUpgradePurchase(plot, upgrade), effect.About);
        }
        catch (Exception ex)
        {
            LogError($"Prism: The custom purchase action of plot upgrade '{CreatedId(upgrade) ?? upgrade.ToString()}' failed", ex);
        }
    }

    /// <summary>
    /// Finds an upgrade in a plot's menu
    /// </summary>
    /// <param name="upgrade"> Null for the first one </param>
    /// <param name="category"> The category it is in </param>
    private static bool TryFind(LandPlot.Id plot, LandPlot.Upgrade? upgrade, out PlotPurchaseCategory category, out int index)
    {
        category = null!;
        index = -1;

        var categories = CategoriesOf(plot);
        if (categories == null) return false;

        for (var i = 0; i < categories.Count; i++)
        {
            var items = categories[i]?.items;
            if (items == null) continue;

            for (var j = 0; j < items.Count; j++)
            {
                var item = items[j]?.TryCast<PlotUpgradePurchaseItemModel>();
                if (item == null || (upgrade.HasValue && item.Upgrade != upgrade.Value)) continue;

                category = categories[i];
                index = j;

                if (OtherCategories(plot).Any(other => other.Pointer == categories[i].Pointer))
                    categories[i] = category = Copy(category, category.name + plot);

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The categories of the menu a kind of plot opens
    /// </summary>
    private static CppCollections.List<PlotPurchaseCategory>? CategoriesOf(LandPlot.Id plot)
    {
        var prefabs = lookupDirector._plotPrefabDict;
        if (prefabs == null || !prefabs.ContainsKey(plot)) return null;

        var prefab = prefabs[plot];
        if (!prefab) return null;

        foreach (var activator in prefab.GetComponentsInChildren<LandPlotUIActivator>(true))
        {
            var root = activator.uiPrefab ? activator.uiPrefab.GetComponent<LandPlotUIRoot>() : null;

            if (root && root!.menuConfig) return root.menuConfig.Categories;
        }

        return null;
    }

    private static IEnumerable<PlotPurchaseCategory> OtherCategories(LandPlot.Id plot)
    {
        foreach (var other in Enum.GetValues<LandPlot.Id>())
        {
            if (other == plot || CategoriesOf(other) is not { } categories) continue;

            for (var i = 0; i < categories.Count; i++)
            {
                if (categories[i]) yield return categories[i];
            }
        }
    }

    private static bool Contains(PlotPurchaseCategory category, PlotUpgradePurchaseItemModel item)
    {
        var items = category.items;

        for (var i = 0; items != null && i < items.Count; i++)
        {
            if (items[i]?.Pointer == item.Pointer) return true;
        }

        return false;
    }

    private static T Copy<T>(T original, string name) where T : ScriptableObject
    {
        var copy = Object.Instantiate(original);

        copy.name      = name;
        copy.hideFlags = HideFlags.DontUnloadUnusedAsset;

        return copy;
    }

    private static PurchaseCost BuildCost(PlotUpgradeCost cost)
    {
        var currencies = new CppCollections.List<CurrencyCostEntry>();
        if (cost.Newbucks > 0) currencies.Add(CurrencyCostEntry.CreateNewbucks(cost.Newbucks));

        var items = new CppCollections.List<IdentCostEntry>();
        foreach (var (item, amount) in cost.Items)
        {
            if (item != null && amount > 0) items.Add(new IdentCostEntry(item, amount));
        }

        return new PurchaseCost(currencies, items, new CppCollections.List<Il2CppMonomiPark.SlimeRancher.Player.Component.UpgradeComponent>());
    }
}