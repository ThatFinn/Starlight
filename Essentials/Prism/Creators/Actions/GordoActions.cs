using System;
using Starlight.Networking;

namespace Starlight.Prism.Creators.Actions;

/// <summary> A gordo slime that has been fed </summary>
/// <param name="Gordo"> The gordo slime's object </param>
/// <param name="Type"> Which gordo slime it is </param>
/// <param name="Slime"> The slime it is a giant of </param>
/// <param name="Food"> What it was fed </param>
/// <param name="IsFavourite"> Whether that is one of the slime's favourite foods </param>
public sealed record GordoFeed(GameObject Gordo, IdentifiableType Type, SlimeDefinition Slime, IdentifiableType? Food, bool IsFavourite) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Gordo;
}

/// <summary> A gordo slime that is bursting </summary>
/// <param name="Gordo"> The gordo slimes's object. (removed afterwards) </param>
/// <param name="Type"> Which gordo slime it is </param>
/// <param name="Slime"> The slime it is a giant of </param>
/// <param name="Position"> Where it burst </param>
public sealed record GordoBurst(GameObject Gordo, IdentifiableType Type, SlimeDefinition Slime, Vector3 Position) : ActionEvent, IGoneEvent
{
    GameObject IActionEvent.Subject => Gordo;
}

/// <summary> A gordo slime that has eaten what it was fed </summary>
/// <param name="Gordo"> The gordo slime's object </param>
/// <param name="Type"> Which gordo slime it is </param>
/// <param name="Slime"> The slime it is a giant of </param>
/// <param name="Food"> What it was fed </param>
/// <param name="IsFavourite"> Whether that is one of the slime's favourite foods </param>
/// <param name="EatenCount"> How much it has eaten so far, a favourite food counts more than once </param>
/// <param name="TargetCount"> How much it has to eat to burst </param>
public sealed record GordoPostFeed(
    GameObject Gordo,
    IdentifiableType Type,
    SlimeDefinition Slime,
    IdentifiableType? Food,
    bool IsFavourite,
    int EatenCount,
    int TargetCount) : ActionEvent, IActionEvent
{
    GameObject IActionEvent.Subject => Gordo;
}

/// <summary> A gordo slime that has burst </summary>
/// <param name="Gordo"> The gordo slime's object, inactive by now </param>
/// <param name="Type"> Which gordo slime it is </param>
/// <param name="Slime"> The slime it is a giant of </param>
/// <param name="Position"> Where it burst </param>
/// <param name="DroppedObjects">
/// The objects of its rewards and what <see cref="GordoPreBurst.DroppedObjects"/> added;
/// In multiplayer only where it burst first, on the other machines the ones that aren't there are null
/// </param>
public sealed record GordoPostBurst(
    GameObject Gordo,
    IdentifiableType Type,
    SlimeDefinition Slime,
    Vector3 Position,
    GameObject[] DroppedObjects) : ActionEvent, IGoneEvent
{
    GameObject IActionEvent.Subject => Gordo;
}

/// <summary> A gordo slime that is about to burst </summary>
/// <param name="Gordo"> The gordo slime's object </param>
/// <param name="Type"> Which gordo slime it is </param>
/// <param name="Slime"> The slime it is a giant of </param>
public sealed record GordoPreBurst(GameObject Gordo, IdentifiableType Type, SlimeDefinition Slime) : ActionEvent
{
    /// <summary>
    /// What it drops on top of its rewards and how many of it
    /// </summary>
    public Dictionary<GameObject, int> DroppedObjects { get; } = new();

    /// <summary>
    /// Whether to keep it from happening
    /// </summary>
    public bool Cancel { get; set; }
}

/// <summary> A gordo slime that is in the world </summary>
/// <param name="Gordo"> The gordo slime's object </param>
/// <param name="Type"> Which gordo slime it is </param>
/// <param name="Slime"> The slime it is a giant of </param>
/// <param name="DeltaTime"> The seconds since its last tick </param>
public sealed record GordoTick(GameObject Gordo, IdentifiableType Type, SlimeDefinition Slime, float DeltaTime) : ActionEvent;

/// <summary>
/// What a created gordo slime does when something happens to it
/// </summary>
/// <remarks>
/// Give them to a gordo slime with <c>GordoRequest.Actions</c>
/// </remarks>
/// <example>
/// <code>
/// Actions = new GordoActions
/// {
///     CustomFavouriteFeedAction = feed => Log($"loved {feed.Food?.name}"),
///     CustomBurstAction = burst => Log($"burst at {burst.Position}")
/// }
/// </code>
/// </example>
public sealed record GordoActions
{
    /// <summary>
    /// Where the actions run in multiplayer, for those without a <see cref="MultiplayerSyncAttribute"/> of their own
    /// </summary>
    /// <remarks> Null runs them wherever the game has them happen, for most that is only the machine it happened on </remarks>
    public SyncMode? RunsOn { get; init; }

    /// <summary>
    /// Runs whenever one of these gordo slimes is fed
    /// </summary>
    public Action<GordoFeed>? CustomFeedAction { get; init; }

    /// <summary>
    /// Runs when one of these gordo slimes is fed one of its slime's favourite foods;
    /// Runs after <see cref="CustomFeedAction"/>
    /// </summary>
    public Action<GordoFeed>? CustomFavouriteFeedAction { get; init; }

    /// <summary>
    /// Runs after one of these gordo slimes was fed and the food was counted
    /// </summary>
    public Action<GordoPostFeed>? CustomPostFeedAction { get; init; }

    /// <summary>
    /// Runs before one of these gordo slimes bursts, to add drops or prevent it
    /// </summary>
    /// <remarks>
    /// A gordo slime that is kept from it lacks one meal again, so it tries again the next time it is fed;
    /// Only on the machine it happens on, attributes and <see cref="RunsOn"/> don't matter
    /// </remarks>
    public Action<GordoPreBurst>? CustomPreBurstAction { get; init; }

    /// <summary>
    /// Runs when one of these gordo slimes bursts
    /// </summary>
    public Action<GordoBurst>? CustomBurstAction { get; init; }

    /// <summary>
    /// Runs after one of these gordo slimes has burst and dropped its rewards
    /// </summary>
    public Action<GordoPostBurst>? CustomPostBurstAction { get; init; }

    /// <summary>
    /// Runs regularly for each of these gordo slimes that has not burst, as often as <see cref="TickInterval"/> says
    /// </summary>
    /// <remarks>
    /// Not while the game is paused or the object is inactive;
    /// In multiplayer every machine ticks by itself, but only what the owner's spawns, removes or pays counts.
    /// Use <see cref="SyncMode.Owner"/> for behaviour that only one machine should decide
    /// </remarks>
    public Action<GordoTick>? CustomTickAction { get; init; }

    /// <summary>
    /// The seconds between two ticks
    /// </summary>
    /// <remarks> 0 = every frame, use more than that whenever it is enough </remarks>
    public float TickInterval { get; init; }
}