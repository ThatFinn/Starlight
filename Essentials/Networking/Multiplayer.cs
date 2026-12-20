using System;
using System.Linq;

namespace Starlight.Networking;

/// <summary>
/// A player in a session
/// </summary>
/// <param name="Id"> Stays the same for the whole session, empty if it isn't known who it is </param>
public readonly record struct MultiplayerPlayer(string Id)
{
    /// <summary>
    /// The name they go by
    /// </summary>
    public string Name => string.IsNullOrEmpty(Id) ? string.Empty : Multiplayer.Session?.NameOf(Id) ?? string.Empty;

    /// <summary>
    /// Whether it is the player at this machine
    /// </summary>
    public bool IsLocal => !Multiplayer.IsActive || Id == Multiplayer.Session.LocalPlayer;

    /// <summary>
    /// Whether they host the session
    /// </summary>
    public bool IsHost => !Multiplayer.IsActive || Id == Multiplayer.Session.HostPlayer;

    /// <summary>
    /// Their object in the world, null while they have none here
    /// </summary>
    public GameObject Object => IsLocal ? Multiplayer.World?.LocalPlayerObject : Multiplayer.Session.ObjectOf(Id);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>
/// Multiplayer with Ranching Together.
/// Everything here works in singleplayer and without it too
/// </summary>
/// <remarks>
/// <see cref="MultiplayerSyncAttribute"/>, <see cref="StarlightAction"/> and <see cref="SyncedValue{T}"/> do most of the work,
/// this is for asking who is who
/// </remarks>
public static class Multiplayer
{
    /// <summary>
    /// The most a single call or value can take up, in bytes
    /// </summary>
    public const int LargestMessage = 60 * 1024;

    private static readonly HashSet<object> Warned = new();

    private static int mainThread;

    internal static IRanchingTogether Session { get; private set; }

    internal static INetWorld World { get; set; }

    internal static bool OnMainThread => Environment.CurrentManagedThreadId == mainThread;

    /// <summary>
    /// Whether Ranching Together is installed
    /// </summary>
    public static bool IsInstalled => Session != null;

    /// <summary>
    /// Whether a session is open, hosted or joined
    /// </summary>
    public static bool IsActive => Session is { IsActive: true };

    /// <summary>
    /// Whether this machine has the last word
    /// </summary>
    /// <remarks> True in singleplayer </remarks>
    public static bool IsHost => !IsActive || Session.IsHost;

    /// <summary>
    /// Whether this machine joined somebody else's session
    /// </summary>
    public static bool IsClient => !IsHost;

    /// <summary>
    /// Whether the code that runs now repeats something that happened on another machine
    /// </summary>
    /// <remarks> Ask before a coroutine's first yield, it is over by the time the coroutine goes on </remarks>
    public static bool IsReplaying => IsActive && Session.IsApplying;

    /// <summary>
    /// The player at this machine
    /// </summary>
    public static MultiplayerPlayer LocalPlayer => new(IsActive ? Session.LocalPlayer : string.Empty);

    /// <summary>
    /// Who called the synced method or action that runs now, the local player if nobody else did
    /// </summary>
    public static MultiplayerPlayer Caller => IsActive && CallFrame.Caller is { } caller ? new MultiplayerPlayer(caller) : LocalPlayer;

    /// <summary>
    /// Everyone in the session, the local player too
    /// </summary>
    public static IReadOnlyList<MultiplayerPlayer> Players
        => IsActive ? Session.Players.Select(player => new MultiplayerPlayer(player)).ToArray() : new[] { LocalPlayer };

    /// <summary>
    /// Raised after a session was opened or joined
    /// </summary>
    /// <remarks> The host's world state may still be on its way </remarks>
    public static event Action SessionStarted;

    /// <summary>
    /// Raised after a session was closed or left
    /// </summary>
    public static event Action SessionEnded;

    /// <summary>
    /// Raised when someone else joined
    /// </summary>
    public static event Action<MultiplayerPlayer> PlayerJoined;

    /// <summary>
    /// Raised when someone else left
    /// </summary>
    public static event Action<MultiplayerPlayer> PlayerLeft;

    /// <summary>
    /// Whether this machine simulates an object (always true in singleplayer)
    /// </summary>
    /// <remarks>
    /// Slimes and items belong to whoever is near them and change hands, everything else is the host's.
    /// Only the owner should move an object or decide what it does, the others are shown the result
    /// </remarks>
    public static bool Owns(GameObject target) => !IsActive || !target || Session.OwnerOf(target) == Session.LocalPlayer;

    /// <inheritdoc cref="Owns(GameObject)"/>
    public static bool Owns(Component target) => !target || Owns(target.gameObject);

    /// <summary>
    /// Who simulates an object
    /// </summary>
    public static MultiplayerPlayer OwnerOf(GameObject target) => IsActive && target ? new MultiplayerPlayer(Session.OwnerOf(target)) : LocalPlayer;

    /// <summary>
    /// Whether a change to the game must be left out, because it is shared already and only repeated here
    /// </summary>
    /// <remarks>
    /// For a mod that changes the game in a way of its own,
    /// going around the game's methods
    /// </remarks>
    public static bool Skips(GameEffects effect) => CallFrame.Skips(effect);

    /// <summary>
    /// Says how every component of a type behaves in multiplayer,
    /// for components that Prism didn't put there
    /// </summary>
    /// <remarks> Once for each type, <c>OnInitialize</c> is a good place.
    /// Every player's game has to do it </remarks>
    public static void Sync(ComponentSync sync)
    {
        ArgumentNullException.ThrowIfNull(sync);

        SyncedComponents.Register(sync, $"sync {sync.Component.FullName}", null);
    }

    /// <summary>
    /// Starts working with Ranching Together
    /// </summary>
    internal static void Start(IRanchingTogether ranchingTogether)
    {
        mainThread = Environment.CurrentManagedThreadId;
        Session    = ranchingTogether;

        ranchingTogether.Link = new MultiplayerLink();
    }

    /// <summary>
    /// Says something once for the thing it is about
    /// </summary>
    internal static void WarnOnce(object about, string message)
    {
        lock (Warned)
        {
            if (!Warned.Add(about)) return;
        }

        LogWarning($"Multiplayer: {message}");
    }

    internal static NetWriter Message(NetEntry to)
    {
        var writer = new NetWriter();

        writer.Write(to.Id);

        return writer;
    }

    internal static void Send(MessageAudience audience, string player, NetWriter writer, NetEntry to)
    {
        var data = writer.ToArray();

        if (data.Length > LargestMessage)
        {
            LogError($"Multiplayer: '{to.Key}' was not sent, {data.Length} bytes is past the limit of {LargestMessage}");
            return;
        }

        Session.Send(audience, player, data);
    }

    internal static void RaiseStarted() => Raise(SessionStarted, listener => listener());

    internal static void RaiseEnded() => Raise(SessionEnded, listener => listener());

    internal static void RaiseJoined(string player) => Raise(PlayerJoined, listener => listener(new MultiplayerPlayer(player)));

    internal static void RaiseLeft(string player) => Raise(PlayerLeft, listener => listener(new MultiplayerPlayer(player)));

    private static void Raise<T>(T listeners, Action<T> call) where T : Delegate
    {
        if (listeners == null) return;

        foreach (var listener in listeners.GetInvocationList())
        {
            try
            {
                call((T)listener);
            }
            catch (Exception ex)
            {
                LogError($"Multiplayer: {listener.Method.DeclaringType?.FullName}.{listener.Method.Name} failed", ex);
            }
        }
    }
}