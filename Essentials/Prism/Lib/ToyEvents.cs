using System;
using Starlight.Prism.Creators.Actions;

namespace Starlight.Prism.Lib;

/// <summary>
/// What a created slime toy does when something happens to it
/// </summary>
internal static class ToyEvents
{
    private static readonly Dictionary<IntPtr, ToyActions> Registered = new();

    internal static void Register(IdentifiableType type, ToyActions? actions)
    {
        if (actions == null) return;

        Registered[type.Pointer] = actions;
        PrismSync.Register(type, actions, actions.RunsOn);
    }

    /// <summary>
    /// Tells a toy's creator that the vacpack has taken hold of one
    /// </summary>
    internal static void NotifyHold(GameObject? held)
    {
        if (!TryGet(held, out var toy, out var actions)) return;

        if (actions.CustomHoldAction != null) PrismSync.Raise(actions.CustomHoldAction, new ToyHold(held!, toy), toy.Pointer);
    }

    /// <summary>
    /// Starts the tick action of a toy that has appeared
    /// </summary>
    internal static void StartTicks(GameObject? spawned)
    {
        if (!TryGet(spawned, out var toy, out var actions) || actions.CustomTickAction is not { } action) return;

        PrismTicks.Add(spawned!, spawned, toy.Pointer, action, actions.RunsOn, actions.TickInterval,
            elapsed => action(new ToyTick(spawned!, toy, elapsed)));
    }

    /// <summary>
    /// Finds the actions asked for by the toy
    /// </summary>
    /// <returns> False if it isn't one that asked for any </returns>
    private static bool TryGet(GameObject? candidate, out ToyDefinition toy, out ToyActions actions)
    {
        toy     = null!;
        actions = null!;

        if (Registered.Count == 0 || candidate == null) return false;

        var actor = candidate.GetComponent<IdentifiableActor>();
        var found = actor == null ? null : actor.identType?.TryCast<ToyDefinition>();
        if (found == null || !Registered.TryGetValue(found.Pointer, out var registered)) return false;

        toy     = found;
        actions = registered;
        return true;
    }
}