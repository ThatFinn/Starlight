using System;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary>
/// A level of an upgrade that the player now has
/// </summary>
/// <param name="Upgrade"> Which upgrade it is </param>
/// <param name="Level"> The level the player has, 0 for the first one, -1 when the upgrade was taken away </param>
/// <param name="PreviousLevel"> The level that was applied before, -1 for none </param>
/// <param name="IsNew"> Whether it was just bought, false when a world was loaded or a command changed it </param>
public sealed record PlayerUpgradeApply(UpgradeDefinition Upgrade, int Level, int PreviousLevel, bool IsNew) : ActionEvent;

/// <summary>
/// A level of an upgrade that has just been bought
/// </summary>
/// <param name="Upgrade"> Which upgrade it is </param>
/// <param name="Level"> The level that was bought, 0 for the first one </param>
public sealed record PlayerUpgradePurchase(UpgradeDefinition Upgrade, int Level) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => null;
}

/// <summary>
/// An upgrade that the player has
/// </summary>
/// <param name="Upgrade"> Which upgrade it is </param>
/// <param name="Level"> The level the player has, 0 for the first one </param>
/// <param name="DeltaTime"> The seconds since its last tick </param>
public sealed record PlayerUpgradeTick(UpgradeDefinition Upgrade, int Level, float DeltaTime) : ActionEvent;

/// <summary>
/// What a player upgrade does
/// </summary>
/// <remarks>
/// Give them to an upgrade with <c>PlayerUpgradeRequest.Actions</c>
/// </remarks>
/// <example>
/// <code>
/// Actions = new PlayerUpgradeActions
/// {
///     CustomApplyAction    = applied => nightVision.SetActive(applied.Level >= 0),
///     CustomPurchaseAction = bought => PlaySound(bought.Level)
/// }
/// </code>
/// </example>
public sealed record PlayerUpgradeActions
{
    /// <summary>
    /// Where <see cref="CustomPurchaseAction"/> and <see cref="CustomTickAction"/> run in multiplayer,
    /// if they have no <see cref="MultiplayerSyncAttribute"/> of their own
    /// </summary>
    /// <remarks> Null runs the purchase only for the player who bought the upgrade, and the tick on every machine </remarks>
    public SyncMode? RunsOn { get; init; }

    /// <summary>
    /// Runs whenever the level of the upgrade changes
    /// </summary>
    /// <remarks>
    /// It runs for every player that has the upgrade in multiplayer, it needs no attribute;
    /// Nothing should be spawned or paid here, use <see cref="CustomPurchaseAction"/> for that
    /// </remarks>
    public Action<PlayerUpgradeApply>? CustomApplyAction { get; init; }

    /// <summary>
    /// Runs once when a level is bought, after <see cref="CustomApplyAction"/>
    /// </summary>
    public Action<PlayerUpgradePurchase>? CustomPurchaseAction { get; init; }

    /// <summary>
    /// Runs regularly while the player has the upgrade, as often as <see cref="TickInterval"/> says
    /// </summary>
    /// <remarks>
    /// Not while the game is paused;
    /// In multiplayer it runs for every player that has the upgrade, on their own machine
    /// </remarks>
    public Action<PlayerUpgradeTick>? CustomTickAction { get; init; }

    /// <summary>
    /// The seconds between two ticks
    /// </summary>
    /// <remarks> 0 = every frame, use more than that whenever it is enough </remarks>
    public float TickInterval { get; init; }
}