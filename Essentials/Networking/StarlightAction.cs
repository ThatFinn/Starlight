using System;
using System.Reflection;

namespace Starlight.Networking;

/// <summary>
/// Something a mod does that also happens in multiplayer
/// </summary>
/// <remarks>
/// Keep it in a static field of the mod, that is how the machines know which one is meant.
/// In singleplayer running it just runs it.
/// </remarks>
public abstract class StarlightActionBase
{
    private readonly SyncMode mode;
    private readonly GameEffects skip;
    private readonly Type[] types;

    private SyncedCall call;

    private protected StarlightActionBase(SyncMode mode, GameEffects skip, params Type[] types)
    {
        this.mode  = mode;
        this.skip  = skip;
        this.types = types;
    }

    /// <summary>
    /// Whether a multiplayer session is running, hosted or joined
    /// </summary>
    /// <remarks> False in singleplayer and without Ranching Together, same as <see cref="Multiplayer.IsActive"/> </remarks>
    public static bool IsMultiplayer => Multiplayer.IsActive;

    private protected abstract MethodInfo Handler { get; }

    private protected abstract void Execute(object[] arguments);

    internal void Bind(string key, Assembly mod)
    {
        var without = SyncedMethods.WithoutOf(Handler);
        var made = new SyncedCall(mode, skip, without, null, types, (_, arguments) => Execute(arguments));

        if (NetRegistry.Add(made, key, mod)) call = made;
    }

    private protected void Start(params object[] arguments)
    {
        if (call == null)
        {
            if (Multiplayer.IsActive)
                Multiplayer.WarnOnce(this, $"An action that runs {Handler.DeclaringType?.FullName}.{Handler.Name} is not in a static field, it only runs on this machine");

            Execute(arguments);
            return;
        }

        if (!call.Begin(null, arguments, false, out var frame)) return;

        try
        {
            Execute(arguments);
        }
        finally
        {
            frame?.Leave();
        }
    }
}

/// <inheritdoc/>
public sealed class StarlightAction : StarlightActionBase
{
    private readonly Action action;

    /// <param name="action"> What it does </param>
    /// <param name="mode"> Where it runs </param>
    /// <param name="skip"> What the other machines leave out </param>
    public StarlightAction(Action action, SyncMode mode = SyncMode.Everyone, GameEffects skip = GameEffects.AlreadyShared)
        : base(mode, skip)
        => this.action = action;

    /// <summary>
    /// Runs it where it should run
    /// </summary>
    public void Run() => Start();

    private protected override MethodInfo Handler => action.Method;

    private protected override void Execute(object[] arguments) => action();
}

/// <inheritdoc/>
public sealed class StarlightAction<T> : StarlightActionBase
{
    private readonly Action<T> action;

    /// <inheritdoc cref="StarlightAction(Action, SyncMode, GameEffects)"/>
    public StarlightAction(Action<T> action, SyncMode mode = SyncMode.Everyone, GameEffects skip = GameEffects.AlreadyShared)
        : base(mode, skip, typeof(T))
        => this.action = action;

    /// <inheritdoc cref="StarlightAction.Run"/>
    public void Run(T value) => Start(value);

    private protected override MethodInfo Handler => action.Method;

    private protected override void Execute(object[] arguments) => action((T)arguments[0]);
}

/// <inheritdoc/>
public sealed class StarlightAction<T1, T2> : StarlightActionBase
{
    private readonly Action<T1, T2> action;

    /// <inheritdoc cref="StarlightAction(Action, SyncMode, GameEffects)"/>
    public StarlightAction(Action<T1, T2> action, SyncMode mode = SyncMode.Everyone, GameEffects skip = GameEffects.AlreadyShared)
        : base(mode, skip, typeof(T1), typeof(T2))
        => this.action = action;

    /// <inheritdoc cref="StarlightAction.Run"/>
    public void Run(T1 first, T2 second) => Start(first, second);

    private protected override MethodInfo Handler => action.Method;

    private protected override void Execute(object[] arguments) => action((T1)arguments[0], (T2)arguments[1]);
}

/// <inheritdoc/>
public sealed class StarlightAction<T1, T2, T3> : StarlightActionBase
{
    private readonly Action<T1, T2, T3> action;

    /// <inheritdoc cref="StarlightAction(Action, SyncMode, GameEffects)"/>
    public StarlightAction(Action<T1, T2, T3> action, SyncMode mode = SyncMode.Everyone, GameEffects skip = GameEffects.AlreadyShared)
        : base(mode, skip, typeof(T1), typeof(T2), typeof(T3))
        => this.action = action;

    /// <inheritdoc cref="StarlightAction.Run"/>
    public void Run(T1 first, T2 second, T3 third) => Start(first, second, third);

    private protected override MethodInfo Handler => action.Method;

    private protected override void Execute(object[] arguments) => action((T1)arguments[0], (T2)arguments[1], (T3)arguments[2]);
}

/// <inheritdoc/>
public sealed class StarlightAction<T1, T2, T3, T4> : StarlightActionBase
{
    private readonly Action<T1, T2, T3, T4> action;

    /// <inheritdoc cref="StarlightAction(Action, SyncMode, GameEffects)"/>
    public StarlightAction(Action<T1, T2, T3, T4> action, SyncMode mode = SyncMode.Everyone, GameEffects skip = GameEffects.AlreadyShared)
        : base(mode, skip, typeof(T1), typeof(T2), typeof(T3), typeof(T4))
        => this.action = action;

    /// <inheritdoc cref="StarlightAction.Run"/>
    public void Run(T1 first, T2 second, T3 third, T4 fourth) => Start(first, second, third, fourth);

    private protected override MethodInfo Handler => action.Method;

    private protected override void Execute(object[] arguments)
        => action((T1)arguments[0], (T2)arguments[1], (T3)arguments[2], (T4)arguments[3]);
}