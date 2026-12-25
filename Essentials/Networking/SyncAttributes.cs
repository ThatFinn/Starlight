using System;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// Where something runs in multiplayer
/// </summary>
public enum SyncMode
{
    /// <summary>
    /// Here right away, and on everyone else's machine too
    /// </summary>
    Everyone,

    /// <summary>
    /// Only on the host;
    /// Called by anyone else it is sent there and does nothing here
    /// </summary>
    Host,

    /// <summary>
    /// Only on the machine that simulates the object it is about: the component it is called on, or the first object it is given
    /// </summary>
    Owner
}

/// <summary>
/// Changes to the game that Ranching Together shares already that should not be replicated
/// </summary>
[Flags]
public enum GameEffects
{
    /// <summary>
    /// Nothing
    /// </summary>
    None = 0,

    /// <summary>
    /// Spawning slimes, items and gadgets;
    /// On the other machines the spawn returns an inactive placeholder that is gone afterwards
    /// </summary>
    Spawns = 1 << 0,

    /// <summary>
    /// Removing slimes, items and gadgets
    /// </summary>
    Removals = 1 << 1,

    /// <summary>
    /// Earning and spending currency
    /// </summary>
    Currency = 1 << 2,

    /// <summary>
    /// Adding to and taking from inventories, the vacpack's as well as a silo's and getting upgrade components
    /// </summary>
    Inventory = 1 << 3,

    /// <summary>
    /// All of them
    /// </summary>
    AlreadyShared = Spawns | Removals | Currency | Inventory
}

/// <summary>
/// Makes something a mod does happen in multiplayer:
/// Goes on a method, a Prism action or a component's field
/// </summary>
/// <remarks>
/// <para> On a method: calling it runs it where <see cref="Mode"/> says, with the same arguments </para>
/// <para> On a method or lambda given to a Prism action: runs it there whenever the action happens to anyone </para>
/// <para> On a field of a component: whoever simulates the object sends its changes, everyone else gets them </para>
/// Does nothing at all in singleplayer
/// </remarks>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field, Inherited = false)]
public sealed class MultiplayerSyncAttribute : Attribute
{
    /// <summary>
    /// Where it runs
    /// </summary>
    public SyncMode Mode { get; }

    /// <summary>
    /// What the other machines leave out
    /// </summary>
    public GameEffects Skip { get; init; } = GameEffects.AlreadyShared;

    /// <summary>
    /// For a field: the name of a method of the component to call after the value arrived
    /// </summary>
    public string Changed { get; init; }

    /// <param name="mode"> Where it runs </param>
    public MultiplayerSyncAttribute(SyncMode mode = SyncMode.Everyone) => Mode = mode;
}

/// <summary>
/// When a method is left out
/// </summary>
public enum SkipOn
{
    /// <summary>
    /// On the machines that only repeat what happened on another one
    /// </summary>
    Replays,

    /// <summary>
    /// On everyone's machine but the host's
    /// </summary>
    Clients,

    /// <summary>
    /// Wherever the object it is about is simulated by someone else. For a component's <c>Update</c>, for example
    /// </summary>
    NotOwned
}

/// <summary>
/// Keeps a method from doing anything on some machines, whoever calls it.
/// It returns the default value there
/// </summary>
/// <remarks> Does nothing at all in singleplayer </remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class MultiplayerSkipAttribute : Attribute
{
    /// <summary>
    /// When it is left out
    /// </summary>
    public SkipOn On { get; }

    /// <param name="on"> When it is left out </param>
    public MultiplayerSkipAttribute(SkipOn on = SkipOn.Replays) => On = on;
}

/// <summary>
/// Names a method, of the game or of any mod, that must not happen while the other machines repeat this one
/// </summary>
/// <remarks>
/// Goes next to <see cref="MultiplayerSyncAttribute"/> (as often as needed)
/// The named method gets patched, so it has to be one the game survives a Harmony patch on
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class MultiplayerWithoutAttribute : Attribute
{
    private readonly Type type;
    private readonly string method;
    private readonly Type[] arguments;

    /// <param name="type"> The type the method is in </param>
    /// <param name="method"> Its name </param>
    /// <param name="arguments"> Its parameter types, only needed if there are several overloads </param>
    public MultiplayerWithoutAttribute(Type type, string method, params Type[] arguments)
    {
        this.type = type;
        this.method = method;
        this.arguments = arguments;
    }

    internal MethodBase Find()
        => AccessTools.DeclaredMethod(type, method, arguments is { Length: > 0 } ? arguments : null)
           ?? throw new MissingMethodException($"{type.FullName} has no method '{method}' of its own with these parameters");
}