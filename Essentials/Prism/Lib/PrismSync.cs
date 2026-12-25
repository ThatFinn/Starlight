using System;
using System.Linq;
using System.Reflection;
using Il2CppMonomiPark.SlimeRancher.Slime;
using Starlight.Networking;

namespace Starlight.Prism.Lib;

/// <summary>
/// Where the custom actions and components of Prism creations run in multiplayer
/// </summary>
internal static class PrismSync
{
    private sealed class Rule
    {
        internal SkipOn? Skip;

        internal SyncedCall Call;
        internal SyncMode Mode;
        internal GameEffects LeftOut;
        internal HashSet<MethodBase> Without;
    }

    private static readonly Dictionary<(IntPtr About, Delegate Action, bool Radiant), Rule> Rules = new();

    /// <summary>
    /// Takes in every action of a set, such as a <c>SlimeActions</c>
    /// </summary>
    /// <param name="runsOn"> Where the ones without an attribute run, null for wherever the game has them happen </param>
    internal static void Register(IdentifiableType about, object actions, SyncMode? runsOn, bool radiant = false)
    {
        if (!Multiplayer.IsInstalled) return;

        foreach (var property in actions.GetType().GetProperties())
        {
            if (typeof(Delegate).IsAssignableFrom(property.PropertyType)
                && typeof(IActionEvent).IsAssignableFrom(property.PropertyType.GetGenericArguments().FirstOrDefault())
                && property.GetValue(actions) is Delegate action)
                Register(about.Pointer, $"{about.ReferenceId}{(radiant ? " radiant" : string.Empty)} {property.Name}", action, runsOn, radiant);
        }
    }

    internal static void Register(IntPtr about, string key, Delegate action, SyncMode? runsOn = null, bool radiant = false)
    {
        if (!Multiplayer.IsInstalled) return;

        var method = action.Method;

        try
        {
            if (method.GetCustomAttribute<MultiplayerSkipAttribute>() is { } skip)
            {
                Rules[(about, action, radiant)] = new Rule { Skip = skip.On };
                return;
            }

            var sync = method.GetCustomAttribute<MultiplayerSyncAttribute>();

            if (sync == null && runsOn == null) return;

            var rule = new Rule
            {
                Mode    = sync?.Mode ?? runsOn!.Value,
                LeftOut = sync?.Skip ?? GameEffects.AlreadyShared,
                Without = SyncedMethods.WithoutOf(method)
            };

            var type = method.GetParameters()[^1].ParameterType;

            rule.Call = new SyncedCall(rule.Mode, rule.LeftOut, rule.Without, null, new[] { type }, (_, arguments) => action.DynamicInvoke(arguments))
            {
                Subject            = value => (value as IActionEvent)?.Subject,
                RunsWithoutObjects = typeof(IGoneEvent).IsAssignableFrom(type),
                RunsWithSubject    = typeof(IPartialEvent).IsAssignableFrom(type)
            };

            if (NetRegistry.Add(rule.Call, $"prism {key}", method.Module.Assembly)) Rules[(about, action, radiant)] = rule;
        }
        catch (Exception ex)
        {
            LogError($"Prism: '{key}' can't be synced", ex);
        }
    }

    /// <summary>
    /// Whether an action said where it runs
    /// </summary>
    internal static bool Handles(Delegate action, IntPtr about) => Rules.ContainsKey((about, action, false));

    /// <summary>
    /// Runs an action where it should run
    /// </summary>
    internal static void Raise<TEvent>(Action<TEvent> action, TEvent happened, IntPtr about, bool radiant = false) where TEvent : IActionEvent
    {
        if (!Multiplayer.IsActive || !Rules.TryGetValue((about, action, radiant), out var rule))
        {
            action(happened);
            return;
        }

        var subject = happened.Subject;

        var copy = Multiplayer.Session.IsApplying || (happened is IRemoveEvent && !Multiplayer.Owns(subject));

        if (rule.Skip is { } on)
        {
            if (!(on == SkipOn.Replays ? copy : SyncedMethods.ShouldSkip(on, subject))) action(happened);
            return;
        }

        if (happened is ISpawnEvent spawn)
        {
            var shown = Multiplayer.Session.IsShowingNewActor;

            if (!spawn.IsNew && !shown)
            {
                action(happened);
                return;
            }

            if (rule.Mode == SyncMode.Everyone)
            {
                RunSpawn(action, (TEvent)spawn.AsNew(), rule, copy);
                return;
            }
        }

        if (copy || !rule.Call.Begin(null, new object[] { happened }, true, out var frame)) return;

        try
        {
            action(happened);
        }
        finally
        {
            frame?.Leave();
        }
    }

    private static void RunSpawn<TEvent>(Action<TEvent> action, TEvent happened, Rule rule, bool copy)
    {
        var frame = copy ? CallFrame.EnterReplay(string.Empty, rule.LeftOut, rule.Without) : CallFrame.EnterOrigin();

        try
        {
            action(happened);
        }
        finally
        {
            frame.Leave();
        }
    }

    /// <summary>
    /// Syncs the components that were added to a creation
    /// </summary>
    internal static void Register(IdentifiableType about, IReadOnlyList<ComponentEdit> edits, bool radiant = false)
    {
        for (var i = 0; i < edits.Count; i++)
        {
            if (edits[i].Sync is not { } sync) continue;

            SyncedComponents.Register(sync, $"prism {about.ReferenceId}{(radiant ? " radiant" : string.Empty)} {sync.Component.FullName} {i}",
                component => IsOf(component, about, radiant));
        }
    }

    private static bool IsOf(Component component, IdentifiableType about, bool radiant)
    {
        if (radiant)
        {
            var state = component.GetComponent<SlimeRadiant>();

            return state && state.IsRadiant && state.RadiantBaseType == about;
        }

        var type = component.GetComponent<Identifiable>()?.identType;

        if (!type) type = component.GetComponent<GordoIdentifiable>()?.identType;
        if (!type) return false;
        if (type == about) return true;

        var bases = type.TryCast<SlimeDefinition>()?.BaseSlimes;

        if (bases == null) return false;

        foreach (var slime in bases)
        {
            if (slime == about) return true;
        }

        return false;
    }
}