using System.Linq;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// On whose behalf the code that runs right now runs
/// </summary>
internal sealed class CallFrame
{
    private enum Kind
    {
        /// <summary>
        /// The origin is here and it is being shared to everyone else
        /// </summary>
        Origin,

        /// <summary>
        /// The origin is not here and it is being replayed
        /// </summary>
        Replay,

        /// <summary>
        /// The origin is here and it is not being shared
        /// </summary>
        Alone
    }

    private static readonly HashSet<MethodBase> Nothing = new();

    private static CallFrame current;

    private readonly CallFrame outer;
    private readonly Kind kind;
    private readonly string caller;
    private readonly GameEffects skip;
    private readonly HashSet<MethodBase> without;
    private readonly bool wasApplying;

    private bool left;

    private CallFrame(Kind kind, string caller, GameEffects skip, HashSet<MethodBase> without)
    {
        this.kind    = kind;
        this.caller  = caller;
        this.skip    = skip;
        this.without = without ?? Nothing;

        outer       = current;
        wasApplying = Multiplayer.Session.IsApplying;
        current     = this;

        Multiplayer.Session.IsApplying = kind == Kind.Replay;
    }

    /// <summary>
    /// Whether something is repeated that happened on another machine
    /// </summary>
    internal static bool IsReplay => current is { kind: Kind.Replay };

    /// <summary>
    /// Whether the others repeat everything that happens now
    /// </summary>
    internal static bool IsOrigin => current is { kind: Kind.Origin };

    /// <summary>
    /// Whose doing it is
    /// </summary>
    internal static string Caller => current?.caller;

    internal static bool Skips(GameEffects effect) => IsReplay && (current.skip & effect) != 0;

    internal static bool Skips(MethodBase method) => IsReplay && current.without.Contains(method);

    internal static CallFrame EnterOrigin() => new(Kind.Origin, current?.caller, GameEffects.None, null);

    internal static CallFrame EnterAlone(string caller) => new(Kind.Alone, caller, GameEffects.None, null);

    internal static CallFrame EnterReplay(string caller, GameEffects skip, HashSet<MethodBase> without)
    {
        if (IsReplay && current.without.Count > 0)
            without = without == null ? current.without : new HashSet<MethodBase>(without.Concat(current.without));

        return new CallFrame(Kind.Replay, caller, skip, without);
    }

    internal void Leave()
    {
        if (left) return;

        left    = true;
        current = outer;

        Multiplayer.Session.IsApplying = wasApplying;

        if (outer == null) Multiplayer.World.FrameEnded();
    }
}