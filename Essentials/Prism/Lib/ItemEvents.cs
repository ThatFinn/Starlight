using System;
using Il2CppMonomiPark.SlimeRancher;
using Starlight.Prism.Creators.Actions;

namespace Starlight.Prism.Lib;

/// <summary>
/// Item Events
/// </summary>
internal static class ItemEvents
{
    private static readonly Dictionary<IntPtr, ItemActions> Registered = new();

    internal static void Register(IdentifiableType type, ItemActions? actions)
    {
        if (actions == null) return;

        Registered[type.Pointer] = actions;
        PrismSync.Register(type, actions, actions.RunsOn);
    }

    /// <summary>
    /// Whether any created item asked for an action
    /// </summary>
    internal static bool AnyAction => Registered.Count != 0;

    /// <summary>
    /// Tells an item's creator that a slime has eaten one
    /// </summary>
    internal static void NotifyEaten(IdentifiableType? eaten, GameObject? eater, bool isFavourite, bool wasLaunched)
    {
        if (Registered.Count == 0 || eaten == null || eater == null) return;
        if (!Registered.TryGetValue(eaten.Pointer, out var actions) || actions.CustomEatenAction == null) return;

        var actor = eater.GetComponent<IdentifiableActor>();
        var definition = actor == null ? null : actor.identType?.TryCast<SlimeDefinition>();

        PrismSync.Raise(actions.CustomEatenAction, new ItemEaten(eaten, eater, definition, isFavourite, wasLaunched), eaten.Pointer);
    }

    /// <summary>
    /// Tells an item's creator that one is being removed from the world
    /// </summary>
    internal static void NotifyRemoved(GameObject? removed, string reason, float delay)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(removed, out var type, out var actions) || actions.CustomRemoveAction == null) return;

        PrismSync.Raise(actions.CustomRemoveAction, new ItemRemove(removed!, type, reason, delay), type.Pointer);
    }

    /// <summary>
    /// Tells an item's creator that one has appeared
    /// </summary>
    internal static void NotifySpawn(GameObject? spawned, bool isNew)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(spawned, out var type, out var actions) || actions.CustomSpawnAction == null) return;

        PrismSync.Raise(actions.CustomSpawnAction, new ItemSpawn(spawned!, type, isNew), type.Pointer);
    }

    /// <summary>
    /// Tells an item's creator that one has been vacuumed into the player's ammo
    /// </summary>
    internal static void NotifyVacIn(GameObject? vacuumed)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(vacuumed, out var type, out var actions) || actions.CustomVacInAction == null) return;

        PrismSync.Raise(actions.CustomVacInAction, new ItemVacIn(vacuumed!, type), type.Pointer);
    }

    /// <summary>
    /// Lets an item's creator change what is about to spawn
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static PreSpawnEvent? BeforeSpawn(IdentifiableType type, Vector3 position)
    {
        if (!Registered.TryGetValue(type.Pointer, out var actions) || actions.CustomPreSpawnAction == null) return null;

        var asked = new ItemPreSpawn(type, position) { Spawned = type };

        actions.CustomPreSpawnAction(asked);

        return asked;
    }

    /// <summary>
    /// Lets an item's creator prevent that one is vacuumed or add to it
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static ItemPreVacIn? BeforeVacIn(GameObject? vacuumed)
    {
        if (Registered.Count == 0) return null;
        if (!TryGet(vacuumed, out var type, out var actions) || actions.CustomPreVacInAction == null) return null;

        var asked = new ItemPreVacIn(vacuumed!, type);

        actions.CustomPreVacInAction(asked);

        return asked;
    }

    /// <summary>
    /// Starts the tick action of an item that has appeared
    /// </summary>
    internal static void StartTicks(GameObject? spawned)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(spawned, out var type, out var actions) || actions.CustomTickAction is not { } action) return;

        PrismTicks.Add(spawned!, spawned, type.Pointer, action, actions.RunsOn, actions.TickInterval,
            elapsed => action(new ItemTick(spawned!, type, elapsed)));
    }

    /// <summary>
    /// Tells an item's creator that one has been shot out
    /// </summary>
    internal static void NotifyShootOut(GameObject? shot, Vacuumable.LaunchSource source)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(shot, out var type, out var actions) || actions.CustomShootOutAction == null) return;

        PrismSync.Raise(actions.CustomShootOutAction, new ItemShootOut(shot!, type, source), type.Pointer);
    }

    /// <summary>
    /// Tells an item's creator that some has been sold on the plort market
    /// </summary>
    internal static void NotifySell(IdentifiableType? sold, int count, int price)
    {
        if (Registered.Count == 0 || sold == null) return;
        if (!Registered.TryGetValue(sold.Pointer, out var actions) || actions.CustomSellAction == null) return;

        PrismSync.Raise(actions.CustomSellAction, new ItemSell(sold, count, price), sold.Pointer);
    }

    /// <summary>
    /// Finds the actions asked for by the item
    /// </summary>
    /// <returns> False if it isn't one that asked for any </returns>
    private static bool TryGet(GameObject? item, out IdentifiableType type, out ItemActions actions)
    {
        type = null!;
        actions = null!;

        if (item == null) return false;

        var actor = item.GetComponent<IdentifiableActor>();
        var found = actor == null ? null : actor.identType;
        if (found == null || !Registered.TryGetValue(found.Pointer, out var registered)) return false;

        type = found;
        actions = registered;
        return true;
    }
}