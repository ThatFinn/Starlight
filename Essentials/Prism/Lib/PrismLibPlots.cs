using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Economy;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Il2CppMonomiPark.SlimeRancher.Player.Component;
using Il2CppMonomiPark.SlimeRancher.Player.Spend;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppMonomiPark.SlimeRancher.UI.Fabricator;
using Il2CppMonomiPark.SlimeRancher.UI.Plot;
using Il2CppMonomiPark.SlimeRancher.UI.Purchase;
using Starlight.Networking;
using Starlight.Prism.Creators;
using Starlight.Prism.Creators.Actions;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.UI;
using CppCollections = Il2CppSystem.Collections.Generic;

namespace Starlight.Prism.Lib;

/// <summary>
/// The custom plots and upgrades, their menu entries and what they do
/// </summary>
internal static class PrismLibPlots
{
    private sealed class Rules
    {
        internal IReadOnlyList<LandPlot.Upgrade> Requires = Array.Empty<LandPlot.Upgrade>();
        internal bool Hidden;
    }

    private sealed record Effect(IntPtr About, IReadOnlyList<ComponentEdit> Components, PlotUpgradeActions? Actions);

    private sealed record Behaviour(IntPtr About, LandPlotActions Actions);

    private static readonly Dictionary<LandPlot.Upgrade, string> Created = new();

    private static readonly Dictionary<LandPlot.Id, (string ReferenceId, LandPlot.Id Kind)> CreatedPlots = new();

    private static readonly Dictionary<LandPlot.Id, Behaviour> Behaviours = new();

    /// <summary>
    /// The built plots that were set up, by their instance id
    /// </summary>
    private static readonly HashSet<int> SetUp = new();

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

    internal static bool HasCreatedPlots => CreatedPlots.Count > 0;

    /// <summary>
    /// The reference id of a created plot, or null for the game's own
    /// </summary>
    internal static string? CreatedId(LandPlot.Id plot) => CreatedPlots.TryGetValue(plot, out var created) ? created.ReferenceId : null;

    /// <summary>
    /// The game's own plot that a created one was copied from
    /// </summary>
    internal static LandPlot.Id KindOf(LandPlot.Id plot) => CreatedPlots.TryGetValue(plot, out var created) ? created.Kind : plot;

    internal static void RegisterCreated(LandPlot.Id plot, string referenceId, LandPlot.Id template, GameObject prefab)
    {
        CreatedPlots[plot] = (referenceId, KindOf(template));

        lookupDirector._plotPrefabDict[plot] = prefab;
    }

    /// <summary>
    /// What is built for a kind of plot
    /// </summary>
    internal static GameObject? PrefabOf(LandPlot.Id plot)
    {
        var prefabs = lookupDirector._plotPrefabDict;

        return prefabs != null && prefabs.ContainsKey(plot) ? prefabs[plot] : null;
    }

    /// <summary>
    /// Adds an entry to the menu of the empty plot, after the ones it has or after the given one
    /// </summary>
    /// <returns> The entry, or null if the template can't be bought there </returns>
    internal static PlotPatchPurchaseItemModel? AddPlotItem(LandPlot.Id template, string name, LandPlot.Id? after = null)
    {
        if (FindPlotItem(template) is not { } found) return null;

        var copy = Copy(found.Items[found.Index].Cast<PlotPatchPurchaseItemModel>(), name);

        if (after.HasValue && FindPlotItem(after.Value) is { } place)
        {
            place.Items.Insert(place.Index + 1, copy);
            return copy;
        }

        if (after.HasValue) LogWarning($"Prism: Can't put landplot '{name}' after {after.Value}: the menu doesn't have it");

        found.Items.Add(copy);
        return copy;
    }

    private static (CppCollections.List<PlotPurchaseItemModel> Items, int Index)? FindPlotItem(LandPlot.Id plot)
    {
        var categories = CategoriesOf(LandPlot.Id.EMPTY);

        for (var i = 0; categories != null && i < categories.Count; i++)
        {
            var items = categories[i]?.items;

            for (var j = 0; items != null && j < items.Count; j++)
            {
                var item = items[j]?.TryCast<PlotPatchPurchaseItemModel>();
                var sold = item?.PlotPrefab ? item!.PlotPrefab.GetComponent<LandPlot>() : null;

                if (sold && sold!.TypeId == plot) return (items, j);
            }
        }

        return null;
    }

    /// <summary>
    /// Makes a menu entry sell a plot
    /// </summary>
    internal static void SetPlot(PlotPatchPurchaseItemModel item, LandPlot.Id plot, GameObject prefab, string referenceId)
    {
        item._plotPrefab = prefab;

        if (!item._plotDefinition) return;

        var definition = Copy(item._plotDefinition, prefab.name);

        definition.Type = plot;
        definition.Guid = referenceId;

        item._plotDefinition = definition;
    }

    /// <summary>
    /// Gives a copied plot a menu of its own, with what the upgrades in it do
    /// </summary>
    /// <param name="kept"> The upgrades that stay in the menu, null for all of them </param>
    internal static void CopyMenu(GameObject prefab, LandPlot.Id template, LandPlot.Id plot, string name, LocalizedString title, HashSet<LandPlot.Upgrade>? kept)
    {
        foreach (var activator in prefab.GetComponentsInChildren<LandPlotUIActivator>(true))
        {
            var original = activator.uiPrefab ? activator.uiPrefab.GetComponent<LandPlotUIRoot>() : null;
            if (!original || !original!.menuConfig) continue;

            var ui         = Prefabs.Create(name + "UI", activator.uiPrefab);
            var config     = Copy(original.menuConfig, name + "Menu");
            var categories = config.Categories;

            config.title = title;

            for (var i = 0; i < categories.Count; i++)
            {
                if (categories[i]) categories[i] = CopyCategory(categories[i], template, plot, name, kept);
            }

            ui.GetComponent<LandPlotUIRoot>().menuConfig = config;
            activator.uiPrefab = ui;
        }
    }

    private static PlotPurchaseCategory CopyCategory(PlotPurchaseCategory original, LandPlot.Id template, LandPlot.Id plot, string name, HashSet<LandPlot.Upgrade>? kept)
    {
        var category = Copy(original, original.name + name);
        var items    = category.items;

        for (var i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i]?.TryCast<PlotUpgradePurchaseItemModel>();
            if (item == null) continue;

            if (kept != null && !kept.Contains(item.Upgrade))
            {
                items.RemoveAt(i);
                continue;
            }

            var copy = Copy(item, item.name + name);

            CopyRules(item, copy);
            items[i] = copy;

            if (!Effects.TryGetValue((template, item.Upgrade), out var effects)) continue;

            foreach (var effect in effects.ToArray()) AddEffect(plot, item.Upgrade, copy.Pointer, effect.Components, effect.Actions);
        }

        return category;
    }

    /// <summary>
    /// Registers what a created plot does
    /// </summary>
    internal static void AddBehaviour(LandPlot.Id plot, IntPtr about, IReadOnlyList<ComponentEdit> components, LandPlotActions? actions)
    {
        var key = $"plot {CreatedId(plot)}";

        SyncComponents(plot, key, components);

        if (actions == null) return;

        Behaviours[plot] = new Behaviour(about, actions);

        if (actions.CustomPurchaseAction is { } purchase)
            PrismSync.Register(about, $"{key} {purchase.Method.DeclaringType?.FullName}.{purchase.Method.Name}", purchase, actions.RunsOn);
    }

    private static void SyncComponents(LandPlot.Id plot, string key, IReadOnlyList<ComponentEdit> components)
    {
        for (var i = 0; i < components.Count; i++)
        {
            if (components[i].Sync is not { } sync) continue;

            SyncedComponents.Register(sync, $"prism {key} {sync.Component.FullName} {i}", component => IsOn(component, plot));
        }
    }

    /// <summary>
    /// Runs the setup action of a created plot once and starts its tick action
    /// </summary>
    internal static void Setup(LandPlot plot)
    {
        if (!Behaviours.TryGetValue(plot.TypeId, out var behaviour)) return;

        if (behaviour.Actions.CustomTickAction is { } tick)
            PrismTicks.Add(plot.gameObject, plot.gameObject, behaviour.About, tick, behaviour.Actions.RunsOn, behaviour.Actions.TickInterval,
                elapsed => tick(new LandPlotTick(plot, plot.TypeId, elapsed)));

        if (behaviour.Actions.CustomSetupAction is not { } action) return;
        if (!SetUp.Add(plot.GetInstanceID())) return;

        action(new LandPlotSetup(plot, plot.TypeId));
    }

    /// <summary>
    /// Runs the purchase action of a created plot
    /// </summary>
    internal static void NotifyBuilt(LandPlotLocation location, GameObject prefab)
    {
        var plot = prefab ? prefab.GetComponent<LandPlot>() : null;

        if (!plot || !Behaviours.TryGetValue(plot!.TypeId, out var behaviour)) return;
        if (behaviour.Actions.CustomPurchaseAction is not { } action) return;
        if (Multiplayer.IsReplaying && !PrismSync.Handles(action, behaviour.About)) return;

        PrismSync.Raise(action, new LandPlotPurchase(location, plot.TypeId), behaviour.About);
    }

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
    /// Moves the menu entry of an upgrade right after another one
    /// </summary>
    /// <returns> False if the plot doesn't have both </returns>
    internal static bool MoveAfter(LandPlot.Id plot, LandPlot.Upgrade upgrade, LandPlot.Upgrade after)
    {
        if (upgrade == after || !TryFind(plot, after, out _, out _) || !TryFind(plot, upgrade, out var category, out var index)) return false;

        var item = category.items[index];

        category.items.RemoveAt(index);

        TryFind(plot, after, out category, out index);
        category.items.Insert(index + 1, item);

        return true;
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

        CopyRules(item, copy);

        category.items[index] = copy;
        return copy;
    }

    private static void CopyRules(PlotUpgradePurchaseItemModel from, PlotUpgradePurchaseItemModel to)
    {
        if (RulesByItem.TryGetValue(from.Pointer, out var rules))
            RulesByItem[to.Pointer] = new Rules { Requires = rules.Requires, Hidden = rules.Hidden };
    }

    /// <summary>
    /// Changes what a menu entry shows, null keeps what it has
    /// </summary>
    internal static void Change(PlotPurchaseItemModel item, LocalizedString? title, LocalizedString? description, Sprite? icon,
        PlotUpgradeCost? cost, PediaEntry? pedia, ColorShift? shift = null)
    {
        if (title != null) item._title = title;
        if (description != null) item._description = description;
        if (cost != null) item._purchaseCost = BuildCost(cost);
        if (pedia != null) item._pediaEntry = pedia;

        if (icon == null && shift != null) icon = item._icon.Recolor(shift);

        if (icon == null) return;

        SpriteEUtil.Hold(icon);
        item._icon             = icon;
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

        SyncComponents(plot, key, components);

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

            if (effect.Actions?.CustomTickAction is { } tick)
                PrismTicks.Add(plot.gameObject, plot.gameObject, effect.About, tick, effect.Actions.RunsOn, effect.Actions.TickInterval,
                    elapsed => tick(new PlotUpgradeTick(plot, upgrade, elapsed)));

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
        var prefab = PrefabOf(plot);
        if (!prefab) return null;

        foreach (var activator in prefab!.GetComponentsInChildren<LandPlotUIActivator>(true))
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
        currencies.Add(CurrencyCostEntry.CreateNewbucks(Math.Max(cost.Newbucks, 0)));

        var items = new CppCollections.List<IdentCostEntry>();
        foreach (var (item, amount) in cost.Items)
        {
            if (item != null && amount > 0) items.Add(new IdentCostEntry(item, amount));
        }

        return new PurchaseCost(currencies, items, new CppCollections.List<UpgradeComponent>());
    }

    private const string CostRowName = "PrismCostRow";
    private const int CostsPerRow = 3;
    private const float CostSpacing = 36f;

    /// <summary>
    /// The menu entries with an item cost, by the details that were made for them
    /// </summary>
    private static readonly Dictionary<IntPtr, (PlotPurchaseItemModel Item, IntPtr Description)> ItemsByDetails = new();

    /// <summary>
    /// Remembers which menu entry the details belong to
    /// </summary>
    internal static void RememberDetails(PurchaseItemDetailsContentViewModel details, PlotPurchaseItemModel item)
    {
        if (details == null) return;

        if (item && item._purchaseCost.IdentCosts is { Count: > 0 }) ItemsByDetails[details.Pointer] = (item, DescriptionOf(details));
        else ItemsByDetails.Remove(details.Pointer);
    }

    private static IntPtr DescriptionOf(PurchaseItemDetailsContentViewModel details) => details._description?.Pointer ?? IntPtr.Zero;

    /// <summary>
    /// The menu entry the details were made for, null if it has no item cost
    /// </summary>
    private static PlotPurchaseItemModel? ItemOf(PurchaseItemDetailsContentViewModel details) =>
        ItemsByDetails.TryGetValue(details.Pointer, out var known) && known.Item && known.Description == DescriptionOf(details) ? known.Item : null;

    /// <summary>
    /// Shows the items a menu entry costs next to its newbucks
    /// </summary>
    internal static void ShowItemCosts(PurchaseItemDetailsContentView view, PurchaseItemDetailsContentViewModel details)
    {
        var original = view._craftCostView;
        if (!original || details == null) return;

        var shown    = view.GetComponentsInChildren<CraftCostView>(true).Where(cost => cost.Pointer != original.Pointer).ToList();
        var director = sceneContext ? sceneContext.SpendableDirector : null;
        var item     = ItemOf(details);
        var costs    = director && item && IsAvailable(item!) ? item!._purchaseCost.IdentCosts : null;
        var count    = costs?.Count ?? 0;

        for (var i = 0; i < count; i++)
        {
            if (i == shown.Count) shown.Add(AddCostView(original, i + 1));

            var cost = new CraftCostViewModel(costs![i], director!.Cast<ISpendableAmountProvider>()) { ShouldShowSpendable = true };

            shown[i].gameObject.SetActive(true);
            shown[i].BindData(cost);
        }

        for (var i = count; i < shown.Count; i++) shown[i].gameObject.SetActive(false);
    }

    /// <summary>
    /// Copies the newbucks display for another cost
    /// </summary>
    /// <param name="position"> Its place among all costs, the newbucks are 0 </param>
    private static CraftCostView AddCostView(CraftCostView original, int position)
    {
        var first = original.transform.parent;
        if (first.name != CostRowName)
        {
            first = AddCostRow(first, original.transform.GetSiblingIndex());
            original.transform.SetParent(first, false);
            FitCost(original);
        }

        var content = first.parent;
        var row     = first;

        for (var i = 0; i < position / CostsPerRow; i++)
        {
            var next = row.GetSiblingIndex() + 1;

            row = next < content.childCount && content.GetChild(next).name == CostRowName ? content.GetChild(next) : AddCostRow(content, next);
        }

        var copy = Object.Instantiate(original.gameObject, row, false).GetComponent<CraftCostView>();

        copy._costAmountText.color   = original._defaultTextColor;
        copy._playerAmountText.color = original._defaultTextColor;
        copy._defaultTextColor       = original._defaultTextColor;

        return copy;
    }

    private static Transform AddCostRow(Transform content, int index)
    {
        var row = new GameObject(CostRowName) { layer = content.gameObject.layer };

        row.AddComponent<RectTransform>().SetParent(content, false);
        row.transform.SetSiblingIndex(index);

        var layout = row.AddComponent<HorizontalLayoutGroup>();

        layout.childAlignment         = TextAnchor.MiddleCenter;
        layout.spacing                = CostSpacing;
        layout.childControlWidth      = true;
        layout.childControlHeight     = true;
        layout.childForceExpandWidth  = false;
        layout.childForceExpandHeight = false;

        return row.transform;
    }

    /// <summary>
    /// Lets a cost be as narrow as its text, so several fit next to each other
    /// </summary>
    private static void FitCost(CraftCostView cost)
    {
        var element = cost.GetComponent<LayoutElement>();
        if (element) element.minWidth = -1f;
    }

    private static bool IsAvailable(PlotPurchaseItemModel item) => item.IsAvailable == null || item.IsAvailable.Invoke();

    /// <summary>
    /// Whether an entry can't be bought because of its items, there are enough newbucks
    /// </summary>
    internal static bool IsMissingItems(PlotPurchaseItemModel item)
    {
        var director = sceneContext ? sceneContext.SpendableDirector : null;
        if (!director || !item || !IsAvailable(item)) return false;

        var cost = item._purchaseCost;
        if (director!.HasSpendables(cost)) return false;

        var currencies = new PurchaseCost(cost._currencyCosts, new CppCollections.List<IdentCostEntry>(), new CppCollections.List<UpgradeComponent>());

        return director.HasSpendables(currencies);
    }
}