using System;
using System.Reflection;
using Starlight.Networking;

namespace Starlight.Prism.Lib;

/// <summary>
/// Runs the custom tick actions of everything that is in the world
/// </summary>
internal static class PrismTicks
{
    private sealed class Rule
    {
        internal SkipOn? Skip;
        internal SyncMode? Mode;
        internal GameEffects LeftOut;
        internal HashSet<MethodBase>? Without;
        internal bool Failed;
    }

    private sealed class Ticking
    {
        internal required (int Target, Delegate Action, IntPtr About, bool Radiant) Key;
        internal required GameObject Target;
        internal required GameObject? Subject;
        internal required float Interval;
        internal required Rule Rule;
        internal required Func<bool>? IsValid;
        internal required Action<float> Run;

        internal float Elapsed;
    }

    private static readonly List<Ticking> Running = new();

    private static readonly HashSet<(int, Delegate, IntPtr, bool)> Known = new();

    private static readonly Dictionary<(Delegate, SyncMode?), Rule> Rules = new();

    /// <summary>
    /// Runs an action regularly for as long as an object is in the world
    /// </summary>
    /// <remarks> Does nothing if it does something already </remarks>
    /// <param name="target"> The object </param>
    /// <param name="subject"> The object whose owner counts in multiplayer, null if every machine has one of its own </param>
    /// <param name="about"> The creation the action belongs to </param>
    /// <param name="action"> The action of the creation, <paramref name="run"/> has to call it </param>
    /// <param name="runsOn"> Where it runs if it has no attribute </param>
    /// <param name="interval"> The seconds between two ticks, 0 for every frame </param>
    /// <param name="run"> Calls the action with the seconds that passed </param>
    /// <param name="isValid"> Whether it still applies, it is dropped once it doesn't </param>
    /// <param name="radiant"> Whether it belongs to a radiant form </param>
    internal static void Add(
        GameObject target,
        GameObject? subject,
        IntPtr about,
        Delegate action,
        SyncMode? runsOn,
        float interval,
        Action<float> run,
        Func<bool>? isValid = null,
        bool radiant = false)
    {
        if (!target || StandIns.Contains(target)) return;

        var key = (target.GetInstanceID(), action, about, radiant);
        if (!Known.Add(key)) return;

        Running.Add(new Ticking
        {
            Key      = key,
            Target   = target,
            Subject  = subject,
            Interval = interval,
            Rule     = RuleOf(action, runsOn),
            IsValid  = isValid,
            Run      = run
        });
    }

    private static Rule RuleOf(Delegate action, SyncMode? runsOn)
    {
        if (Rules.TryGetValue((action, runsOn), out var known)) return known;

        var rule = Rules[(action, runsOn)] = new Rule { Mode = runsOn, LeftOut = GameEffects.AlreadyShared };

        if (!Multiplayer.IsInstalled) return rule;

        try
        {
            var method = action.Method;
            var sync   = method.GetCustomAttribute<MultiplayerSyncAttribute>();

            rule.Skip    = method.GetCustomAttribute<MultiplayerSkipAttribute>()?.On;
            rule.Mode    = sync?.Mode ?? runsOn;
            rule.LeftOut = sync?.Skip ?? GameEffects.AlreadyShared;
            rule.Without = SyncedMethods.WithoutOf(method);
        }
        catch (Exception ex)
        {
            LogError("Prism: The multiplayer attributes of a custom tick action can't be used", ex);
        }

        return rule;
    }

    /// <summary>
    /// Runs every action that is due
    /// </summary>
    internal static void Update()
    {
        if (Running.Count == 0) return;

        var passed = Time.deltaTime;
        if (passed <= 0f) return;

        for (var i = Running.Count - 1; i >= 0; i--)
        {
            var ticking = Running[i];

            ticking.Elapsed += passed;
            if (ticking.Elapsed < ticking.Interval) continue;

            var elapsed = ticking.Elapsed;
            ticking.Elapsed = 0f;

            try
            {
                if (!ticking.Target || ticking.IsValid?.Invoke() == false)
                {
                    Known.Remove(ticking.Key);
                    Running[i] = Running[^1];
                    Running.RemoveAt(Running.Count - 1);
                    continue;
                }

                if (ticking.Target.activeInHierarchy) Tick(ticking, elapsed);
            }
            catch (Exception ex)
            {
                if (ticking.Rule.Failed) continue;

                ticking.Rule.Failed = true;
                LogError($"Prism: A custom tick action of '{ticking.Target.name}' failed, it won't be logged again", ex);
            }
        }
    }

    private static void Tick(Ticking ticking, float elapsed)
    {
        if (!Multiplayer.IsActive)
        {
            ticking.Run(elapsed);
            return;
        }

        var rule = ticking.Rule;
        var owns = Multiplayer.Owns(ticking.Subject);

        if (rule.Skip is { } skip)
        {
            if (skip == SkipOn.Clients ? Multiplayer.IsHost : owns) ticking.Run(elapsed);
            return;
        }

        if (rule.Mode == SyncMode.Host || rule.Mode == SyncMode.Owner)
        {
            if (rule.Mode == SyncMode.Host ? Multiplayer.IsHost : owns) ticking.Run(elapsed);
            return;
        }

        if (owns && rule.Mode == null)
        {
            ticking.Run(elapsed);
            return;
        }

        var frame = owns ? CallFrame.EnterOrigin() : CallFrame.EnterReplay(string.Empty, rule.LeftOut, rule.Without);

        try
        {
            ticking.Run(elapsed);
        }
        finally
        {
            frame.Leave();
        }
    }
}