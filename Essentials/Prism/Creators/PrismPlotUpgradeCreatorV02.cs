using System;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Il2CppMonomiPark.SlimeRancher.UI.Plot;
using Starlight.Networking;
using Starlight.Prism.Creators.Actions;
using Starlight.Prism.Lib;
using UnityEngine.Localization;

namespace Starlight.Prism.Creators;

/// <summary>
/// The cost of a plot or a plot upgrade
/// </summary>
public record PlotUpgradeCost
{
    /// <summary>
    /// Newbucks
    /// </summary>
    public int Newbucks { get; init; }

    /// <summary>
    /// The items it costs
    /// </summary>
    public IReadOnlyList<(IdentifiableType Item, int Amount)> Items { get; init; } = Array.Empty<(IdentifiableType, int)>();
}

/// <summary>
/// A request to create an upgrade for a landplot
/// </summary>
public record PlotUpgradeRequest
{
    /// <summary>
    /// The internal name
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The display name
    /// </summary>
    public required LocalizedString DisplayName { get; init; }

    /// <summary>
    /// The kind of plot it is for
    /// </summary>
    public LandPlot.Id Plot { get; init; } = LandPlot.Id.CORRAL;

    /// <summary>
    /// The upgrade of the same plot whose menu entry is copied
    /// </summary>
    /// <remarks> Null = the first one in the menu; only visuals are copied, no behaviour </remarks>
    public LandPlot.Upgrade? Template { get; init; }

    /// <summary>
    /// The upgrade of the same plot it comes right after in the menu
    /// </summary>
    /// <remarks> Null = the end of the menu; multiple = the last created one comes first </remarks>
    public LandPlot.Upgrade? After { get; init; }

    /// <summary>
    /// The description in the menu
    /// </summary>
    /// <remarks> Null = the template's description </remarks>
    public LocalizedString? Description { get; init; }

    /// <summary>
    /// The icon in the menu
    /// </summary>
    /// <remarks> Null = the template's icon </remarks>
    public Sprite? Icon { get; init; }

    /// <summary>
    /// How the colors of the template's icon change
    /// </summary>
    /// <remarks> Null keeps the template's icon as it is; ignored when there is an <see cref="Icon"/> specified </remarks>
    public ColorShift? ArtShift { get; init; }

    /// <summary>
    /// The cost of the upgrade
    /// </summary>
    /// <remarks> Null = the template's cost </remarks>
    public PlotUpgradeCost? Cost { get; init; }

    /// <summary>
    /// The Slimepedia page the menu entry leads to
    /// </summary>
    /// <remarks> Null = the template's page </remarks>
    public PediaEntry? Pedia { get; init; }

    /// <summary>
    /// The upgrades the plot needs before this one shows up in the menu
    /// </summary>
    public IReadOnlyList<LandPlot.Upgrade> Requires { get; init; } = Array.Empty<LandPlot.Upgrade>();

    /// <summary>
    /// Changes to the components of a plot that has the upgrade
    /// </summary>
    /// <remarks>
    /// Give one a <c>ComponentSync</c> to have it work in multiplayer
    /// </remarks>
    public IReadOnlyList<ComponentEdit> Components { get; init; } = Array.Empty<ComponentEdit>();

    /// <summary>
    /// What the upgrade does
    /// </summary>
    public PlotUpgradeActions? Actions { get; init; }
}

/// <summary>
/// A change to an upgrade that already exists, one of the game's or a created one
/// </summary>
/// <remarks> Everything that is null stays as it is </remarks>
public record PlotUpgradeEdit
{
    /// <summary>
    /// The upgrade to change
    /// </summary>
    public required LandPlot.Upgrade Upgrade { get; init; }

    /// <summary>
    /// The kind of plot to change it for
    /// </summary>
    /// <remarks> Other plots that have the same upgrade keep theirs </remarks>
    public LandPlot.Id Plot { get; init; } = LandPlot.Id.CORRAL;

    /// <summary>
    /// The upgrade of the same plot it is moved right after in the menu
    /// </summary>
    public LandPlot.Upgrade? After { get; init; }

    /// <summary>
    /// The new display name
    /// </summary>
    public LocalizedString? DisplayName { get; init; }

    /// <summary>
    /// The new description
    /// </summary>
    public LocalizedString? Description { get; init; }

    /// <summary>
    /// The new icon
    /// </summary>
    public Sprite? Icon { get; init; }

    /// <summary>
    /// How the colors of its icon change
    /// </summary>
    /// <remarks> Ignored when there is an <see cref="Icon"/> specified </remarks>
    public ColorShift? ArtShift { get; init; }

    /// <summary>
    /// The new cost
    /// </summary>
    public PlotUpgradeCost? Cost { get; init; }

    /// <summary>
    /// The new Slimepedia page
    /// </summary>
    public PediaEntry? Pedia { get; init; }

    /// <summary>
    /// The upgrades the plot needs before this one shows up in the menu
    /// </summary>
    /// <remarks> What the game itself requires is still required </remarks>
    public IReadOnlyList<LandPlot.Upgrade>? Requires { get; init; }

    /// <summary>
    /// Whether it is taken out of the menu
    /// </summary>
    /// <remarks> Plots that already have it keep it </remarks>
    public bool? Hidden { get; init; }

    /// <summary>
    /// Changes to the components of a plot that has the upgrade
    /// </summary>
    /// <remarks> Give one a <c>ComponentSync</c> to have it work in multiplayer </remarks>
    public IReadOnlyList<ComponentEdit> Components { get; init; } = Array.Empty<ComponentEdit>();

    /// <summary>
    /// What the upgrade does in addition to what it already did
    /// </summary>
    public PlotUpgradeActions? Actions { get; init; }
}

/// <summary>
/// A plot upgrade created by Prism
/// </summary>
/// <param name="Upgrade"> The upgrade </param>
/// <param name="Plot"> The kind of plot it is for </param>
/// <param name="Item"> Its menu entry </param>
/// <param name="ReferenceId"> The id <paramref name="Upgrade"/> is made from </param>
public record CreatedPlotUpgrade(LandPlot.Upgrade Upgrade, LandPlot.Id Plot, PlotUpgradePurchaseItemModel Item, string ReferenceId)
{
    /// <summary>
    /// Whether a plot has the upgrade
    /// </summary>
    public bool IsOn(LandPlot plot) => plot && plot._model != null && plot.HasUpgrade(Upgrade);
}

/// <summary>
/// The plot upgrade creator, used to add upgrades to corrals and other plots and to change existing ones
/// </summary>
/// <example>
/// <code>
/// PrismPlotUpgradeCreatorV02.Create(new PlotUpgradeRequest
/// {
///     Name        = "Heater",
///     DisplayName = AddTranslation("Corral Heater"),
///     ArtShift    = new ColorShift(Color.blue, Color.red),
///     Cost        = new PlotUpgradeCost { Newbucks = 500 },
///     Requires    = new[] { LandPlot.Upgrade.WALLS },
///     Actions     = new PlotUpgradeActions { CustomApplyAction = applied => AddHeater(applied.Plot) }
/// });
///
/// PrismPlotUpgradeCreatorV02.Modify(new PlotUpgradeEdit
/// {
///     Upgrade = LandPlot.Upgrade.AIR_NET,
///     Cost    = new PlotUpgradeCost { Newbucks = 100 }
/// });
/// </code>
/// </example>
public static class PrismPlotUpgradeCreatorV02
{
    /// <summary>
    /// Creates an upgrade from a <see cref="PlotUpgradeRequest"/>
    /// </summary>
    /// <returns> The created upgrade, or null </returns>
    public static CreatedPlotUpgrade? Create(PlotUpgradeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsGameReady)
        {
            LogError($"Prism: Can't create plot upgrade '{request.Name}': the game isn't ready");
            return null;
        }

        var kind        = ContentNames.Sanitize(request.Plot.ToString().ToLowerInvariant());
        var stableName  = ContentNames.StableName(request.Name, kind);
        var referenceId = ContentNames.ReferenceId("PlotUpgrade", stableName, kind);
        var upgrade     = UpgradeFor(referenceId);

        if (PrismLibPlots.CreatedId(upgrade) is { } taken)
        {
            LogError($"Prism: Can't create plot upgrade '{request.Name}': '{taken}' already exists, give it another name");
            return null;
        }

        var item = PrismLibPlots.AddItem(request.Plot, request.Template, stableName + kind, upgrade);
        if (item == null)
        {
            LogError($"Prism: Can't create plot upgrade '{request.Name}': {request.Plot} has no upgrade {request.Template?.ToString() ?? "at all"} to copy");
            return null;
        }

        PrismLibPlots.RegisterCreated(upgrade, referenceId);
        Move(request.Plot, upgrade, request.After, request.Name);
        PrismLibPlots.Change(item, request.DisplayName, request.Description, request.Icon, request.Cost, request.Pedia, request.ArtShift);
        PrismLibPlots.SetRules(item, request.Requires, null);
        PrismLibPlots.AddEffect(request.Plot, upgrade, item.Pointer, request.Components, request.Actions);

        return new CreatedPlotUpgrade(upgrade, request.Plot, item, referenceId);
    }

    /// <summary>
    /// Changes an existing upgrade
    /// </summary>
    /// <returns> False if the plot has no such upgrade </returns>
    public static bool Modify(PlotUpgradeEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);

        if (!IsGameReady)
        {
            LogError($"Prism: Can't modify plot upgrade {edit.Upgrade}: the game isn't ready");
            return false;
        }

        var item = PrismLibPlots.OwnItem(edit.Plot, edit.Upgrade);
        if (item == null)
        {
            LogError($"Prism: Can't modify plot upgrade {edit.Upgrade}: {edit.Plot} doesn't have it");
            return false;
        }

        Move(edit.Plot, edit.Upgrade, edit.After, edit.Upgrade.ToString());
        PrismLibPlots.Change(item, edit.DisplayName, edit.Description, edit.Icon, edit.Cost, edit.Pedia, edit.ArtShift);
        PrismLibPlots.SetRules(item, edit.Requires, edit.Hidden);
        PrismLibPlots.AddEffect(edit.Plot, edit.Upgrade, item.Pointer, edit.Components, edit.Actions);

        return true;
    }

    private static void Move(LandPlot.Id plot, LandPlot.Upgrade upgrade, LandPlot.Upgrade? after, string name)
    {
        if (after.HasValue && !PrismLibPlots.MoveAfter(plot, upgrade, after.Value))
            LogWarning($"Prism: Can't move plot upgrade '{name}' after {after.Value}: {plot} doesn't have it");
    }

    /// <summary>
    /// Stable hash
    /// </summary>
    private static LandPlot.Upgrade UpgradeFor(string referenceId) =>
        (LandPlot.Upgrade)(int)((NetEntry.Hash(referenceId) & 0x3FFFFFFF) | 0x40000000);
}