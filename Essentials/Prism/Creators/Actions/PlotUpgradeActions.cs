using System;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary> An upgrade that a plot now has </summary>
/// <param name="Plot"> The plot that has it </param>
/// <param name="Upgrade"> Which upgrade it is </param>
/// <param name="IsNew"> Whether it was just bought, false when a plot that already had it was loaded </param>
public sealed record PlotUpgradeApply(LandPlot Plot, LandPlot.Upgrade Upgrade, bool IsNew) : ActionEvent;

/// <summary> An upgrade that has just been bought </summary>
/// <param name="Plot"> The plot it was bought for </param>
/// <param name="Upgrade"> Which upgrade it is </param>
public sealed record PlotUpgradePurchase(LandPlot Plot, LandPlot.Upgrade Upgrade) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Plot ? Plot.gameObject : null;
}

/// <summary>
/// What a plot upgrade does
/// </summary>
/// <remarks>
/// Give them to an upgrade with <c>PlotUpgradeRequest.Actions</c> or <c>PlotUpgradeEdit.Actions</c>
/// </remarks>
/// <example>
/// <code>
/// Actions = new PlotUpgradeActions
/// {
///     CustomApplyAction = applied => applied.Plot.transform.Find("Lamp").gameObject.SetActive(true),
///     CustomPurchaseAction = bought => Log($"bought {bought.Upgrade}")
/// }
/// </code>
/// </example>
public sealed record PlotUpgradeActions
{
    /// <summary>
    /// Where <see cref="CustomPurchaseAction"/> runs in multiplayer,
    /// if it has no <see cref="MultiplayerSyncAttribute"/> of its own
    /// </summary>
    /// <remarks> Null runs it only for the player who bought the upgrade </remarks>
    public SyncMode? RunsOn { get; init; }

    /// <summary>
    /// Runs once for every plot that has the upgrade: when it is bought and whenever the plot is loaded again
    /// </summary>
    /// <remarks>
    /// It runs on every machine in multiplayer, it needs no attribute;
    /// Nothing should be spawned or paid here, use <see cref="CustomPurchaseAction"/> for that
    /// </remarks>
    public Action<PlotUpgradeApply>? CustomApplyAction { get; init; }

    /// <summary>
    /// Runs once when the upgrade is bought, after <see cref="CustomApplyAction"/>
    /// </summary>
    public Action<PlotUpgradePurchase>? CustomPurchaseAction { get; init; }
}