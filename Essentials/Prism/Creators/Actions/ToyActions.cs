using System;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary> A toy the vacpack has taken hold of </summary>
/// <param name="Toy"> The toy's object </param>
/// <param name="Type"> Which toy it is </param>
public sealed record ToyHold(GameObject Toy, ToyDefinition Type) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Toy;
}

/// <summary> A toy that is in the world </summary>
/// <param name="Toy"> The toy's object </param>
/// <param name="Type"> Which toy it is </param>
/// <param name="DeltaTime"> The seconds since its last tick </param>
public sealed record ToyTick(GameObject Toy, ToyDefinition Type, float DeltaTime) : ActionEvent;

/// <summary>
/// What a created toy does when something happens to it.
/// </summary>
/// <remarks> Give it to a toy with <c>ToyActions</c> on its <c>ToyRequest</c> </remarks>
public sealed record ToyActions
{
    /// <summary>
    /// Where the actions run in multiplayer, for those without a <see cref="MultiplayerSyncAttribute"/> of their own
    /// </summary>
    /// <remarks> Null runs them wherever the game has them happen, for most that is only the machine it happened on </remarks>
    public SyncMode? RunsOn { get; init; }

    /// <summary>
    /// Runs when the vacpack takes hold of one of these toys
    /// </summary>
    public Action<ToyHold>? CustomHoldAction { get; init; }

    /// <summary>
    /// Runs regularly for each of these toys in the world, as often as <see cref="TickInterval"/> says
    /// </summary>
    /// <remarks>
    /// Not while the game is paused or the object is inactive;
    /// In multiplayer every machine ticks by itself, but only what the owner's spawns, removes or pays counts.
    /// Use <see cref="SyncMode.Owner"/> for behaviour that only one machine should decide
    /// </remarks>
    public Action<ToyTick>? CustomTickAction { get; init; }

    /// <summary>
    /// The seconds between two ticks
    /// </summary>
    /// <remarks> 0 = every frame, use more than that whenever it is enough </remarks>
    public float TickInterval { get; init; }
}