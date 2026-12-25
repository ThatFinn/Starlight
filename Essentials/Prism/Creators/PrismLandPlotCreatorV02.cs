using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Pedia;
using Il2CppMonomiPark.SlimeRancher.UI.Plot;
using Starlight.Networking;
using Starlight.Prism.Creators.Actions;
using Starlight.Prism.Lib;
using UnityEngine.Localization;

namespace Starlight.Prism.Creators;

/// <summary>
/// A request to create a kind of landplot
/// </summary>
public record LandPlotRequest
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
    /// The plot that is copied, with its model, its behaviour and its upgrades
    /// </summary>
    /// <remarks> Can be a created one, but not the empty plot </remarks>
    public LandPlot.Id Template { get; init; } = LandPlot.Id.CORRAL;

    /// <summary>
    /// The plot it comes right after in the menu
    /// </summary>
    /// <remarks> Null = the end of the menu </remarks>
    public LandPlot.Id? After { get; init; }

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
    /// The cost of the plot
    /// </summary>
    /// <remarks> Null = the template's cost </remarks>
    public PlotUpgradeCost? Cost { get; init; }

    /// <summary>
    /// The Slimepedia page the menu entry leads to
    /// </summary>
    /// <remarks> Null = the template's page </remarks>
    public PediaEntry? Pedia { get; init; }

    /// <summary>
    /// The template's upgrades that can be bought for it
    /// </summary>
    /// <remarks>
    /// Null = all of them, including the created ones it has by now;
    /// Use the <see cref="PrismPlotUpgradeCreatorV02"/> to add more
    /// </remarks>
    public IReadOnlyList<LandPlot.Upgrade>? Upgrades { get; init; }

    /// <summary>
    /// Changes to the components of its prefab, for behaviour of its own
    /// </summary>
    /// <remarks> Give one a <c>ComponentSync</c> to have it work in multiplayer </remarks>
    public IReadOnlyList<ComponentEdit> Components { get; init; } = Array.Empty<ComponentEdit>();

    /// <summary>
    /// What the plot does
    /// </summary>
    public LandPlotActions? Actions { get; init; }
}

/// <summary>
/// A landplot created by Prism
/// </summary>
/// <param name="Type"> The kind of plot </param>
/// <param name="Prefab"> What is built, change its model here </param>
/// <param name="Item"> Its entry in the menu of the empty plot </param>
/// <param name="ReferenceId"> The id <paramref name="Type"/> is made from </param>
public record CreatedLandPlot(LandPlot.Id Type, GameObject Prefab, PlotPatchPurchaseItemModel Item, string ReferenceId)
{
    /// <summary>
    /// Whether a plot is of this kind
    /// </summary>
    public bool Is(LandPlot plot) => plot && plot.TypeId == Type;
}

/// <summary>
/// The landplot creator, used to add new kinds of plots
/// </summary>
/// <example>
/// <code>
/// var volcano = PrismLandPlotCreatorV02.Create(new LandPlotRequest
/// {
///     Name        = "Volcano",
///     DisplayName = AddTranslation("Volcano Corral"),
///     Template    = LandPlot.Id.CORRAL,
///     Cost        = new PlotUpgradeCost { Newbucks = 1000 },
///     Upgrades    = new[] { LandPlot.Upgrade.WALLS, LandPlot.Upgrade.AIR_NET },
///     Actions     = new LandPlotActions { CustomSetupAction = built => AddLava(built.Plot) }
/// });
///
/// PrismPlotUpgradeCreatorV02.Create(new PlotUpgradeRequest
/// {
///     Name        = "Eruption",
///     DisplayName = AddTranslation("Eruption"),
///     Plot        = volcano.Type
/// });
/// </code>
/// </example>
public static class PrismLandPlotCreatorV02
{
    private const string Kind = "LandPlot";

    /// <summary>
    /// Creates a kind of plot from a <see cref="LandPlotRequest"/>
    /// </summary>
    /// <returns> The created plot, or null </returns>
    public static CreatedLandPlot? Create(LandPlotRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsGameReady)
        {
            LogError($"Prism: Can't create landplot '{request.Name}': the game isn't ready");
            return null;
        }

        var stableName  = ContentNames.StableName(request.Name, Kind);
        var referenceId = ContentNames.ReferenceId(Kind, stableName, Kind);
        var type        = TypeFor(referenceId);

        if (PrismLibPlots.CreatedId(type) is { } taken)
        {
            LogError($"Prism: Can't create landplot '{request.Name}': '{taken}' already exists, give it another name");
            return null;
        }

        var template = PrismLibPlots.PrefabOf(request.Template);
        var item     = template ? PrismLibPlots.AddPlotItem(request.Template, stableName + Kind, request.After) : null;

        if (item == null)
        {
            LogError($"Prism: Can't create landplot '{request.Name}': there is no plot {request.Template} to copy in the menu");
            return null;
        }

        var prefab = Prefabs.Create(stableName + Kind, template!);

        prefab.GetComponent<LandPlot>().TypeId = type;

        PrismLibPlots.RegisterCreated(type, referenceId, request.Template, prefab);
        PrismLibPlots.Change(item, request.DisplayName, request.Description, request.Icon, request.Cost, request.Pedia);
        PrismLibPlots.SetPlot(item, type, prefab, referenceId);
        PrismLibPlots.CopyMenu(prefab, request.Template, type, stableName + Kind, request.DisplayName, request.Upgrades?.ToHashSet());

        ComponentEdit.ApplyEdits(prefab, request.Components);
        PrismLibPlots.AddBehaviour(type, item.Pointer, request.Components, request.Actions);

        return new CreatedLandPlot(type, prefab, item, referenceId);
    }

    /// <summary>
    /// The game's own kind of plot that a created one was copied from
    /// </summary>
    /// <remarks> The game's own plots return themselves </remarks>
    public static LandPlot.Id KindOf(LandPlot.Id type) => PrismLibPlots.KindOf(type);

    /// <summary>
    /// Stable hash
    /// </summary>
    private static LandPlot.Id TypeFor(string referenceId) =>
        (LandPlot.Id)(int)((NetEntry.Hash(referenceId) & 0x3FFFFFFF) | 0x40000000);
}