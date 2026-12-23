using System;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary> A plot that is now in the world </summary>
/// <param name="Plot"> The plot </param>
/// <param name="Type"> Which kind of plot it is </param>
public sealed record LandPlotSetup(LandPlot Plot, LandPlot.Id Type) : ActionEvent;

/// <summary> A plot that has just been bought </summary>
/// <param name="Location"> The place it was built at, it stays the same when the plot is replaced </param>
/// <param name="Type"> Which kind of plot it is </param>
public sealed record LandPlotPurchase(LandPlotLocation Location, LandPlot.Id Type) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Location ? Location.gameObject : null;
}

/// <summary>
/// What a plot does
/// </summary>
/// <remarks>
/// Give them to a plot with <c>LandPlotRequest.Actions</c>
/// </remarks>
/// <example>
/// <code>
/// Actions = new LandPlotActions
/// {
///     CustomSetupAction = built => built.Plot.transform.Find("Lamp").gameObject.SetActive(true),
///     CustomPurchaseAction = bought => Log($"built at {bought.Location.name}")
/// }
/// </code>
/// </example>
public sealed record LandPlotActions
{
    /// <summary>
    /// Where <see cref="CustomPurchaseAction"/> runs in multiplayer,
    /// if it has no <see cref="MultiplayerSyncAttribute"/> of its own
    /// </summary>
    /// <remarks> Null runs it only for the player who bought the plot </remarks>
    public SyncMode? RunsOn { get; init; }

    /// <summary>
    /// Runs once for every plot of this kind in the world: when it is built and whenever it is loaded again
    /// </summary>
    /// <remarks>
    /// Its upgrades are already applied;
    /// It runs on every machine in multiplayer, it needs no attribute;
    /// Nothing should be spawned or paid here, use <see cref="CustomPurchaseAction"/> for that
    /// </remarks>
    public Action<LandPlotSetup>? CustomSetupAction { get; init; }

    /// <summary>
    /// Runs once when the plot is bought, after <see cref="CustomSetupAction"/>
    /// </summary>
    /// <remarks> The other machines may still have the old plot there when it runs on them </remarks>
    public Action<LandPlotPurchase>? CustomPurchaseAction { get; init; }
}