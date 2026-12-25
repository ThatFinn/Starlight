namespace Starlight.Networking;

/// <summary>
/// Who a message goes to
/// </summary>
public enum MessageAudience : byte
{
    /// <summary>
    /// Everyone but the sender
    /// </summary>
    Others,

    /// <summary>
    /// Only the host
    /// </summary>
    Host,

    /// <summary>
    /// One player
    /// </summary>
    Player
}

/// <summary>
/// What Ranching Together does for <see cref="Multiplayer"/>
/// </summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public interface IRanchingTogether
{
    /// <summary>
    /// Given to it to tell about its session
    /// </summary>
    MultiplayerLink Link { set; }

    /// <summary>
    /// Whether a session is open, hosted or joined
    /// </summary>
    bool IsActive { get; }

    /// <summary>
    /// Whether this machine hosts it
    /// </summary>
    bool IsHost { get; }

    /// <summary>
    /// The local player's id
    /// </summary>
    string LocalPlayer { get; }

    /// <summary>
    /// The host's id
    /// </summary>
    string HostPlayer { get; }

    /// <summary>
    /// The ids of everyone in the session, the local player too
    /// </summary>
    IReadOnlyList<string> Players { get; }

    /// <summary>
    /// Whether a change another machine made is being applied
    /// </summary>
    /// <remarks> While it is set nothing that happens is sent anywhere </remarks>
    bool IsApplying { get; set; }

    /// <summary>
    /// Whether the actor being created was just spawned by someone else, as against loaded with the world
    /// </summary>
    bool IsShowingNewActor { get; }

    /// <summary>
    /// The name a player goes by
    /// </summary>
    string NameOf(string player);

    /// <summary>
    /// The object another player is shown with, null if they have none here
    /// </summary>
    GameObject ObjectOf(string player);

    /// <summary>
    /// The other player an object shows, null if it isn't one
    /// </summary>
    string PlayerOf(GameObject shown);

    /// <summary>
    /// The player whose machine simulates an object
    /// </summary>
    /// <remarks> The host for everything that nobody else does </remarks>
    string OwnerOf(GameObject target);

    /// <summary>
    /// Sends a message
    /// </summary>
    /// <param name="player"> Who gets it, only for <see cref="MessageAudience.Player"/> </param>
    void Send(MessageAudience audience, string player, byte[] data);
}