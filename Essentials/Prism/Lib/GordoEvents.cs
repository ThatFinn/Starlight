using System;
using System.Linq;
using Starlight.Networking;
using Starlight.Prism.Creators.Actions;

namespace Starlight.Prism.Lib;

/// <summary>
/// Gordo Slime Events
/// </summary>
internal static class GordoEvents
{
    private static readonly Dictionary<IntPtr, GordoActions> Registered = new();

    internal static void Register(IdentifiableType type, GordoActions? actions)
    {
        if (actions == null) return;

        Registered[type.Pointer] = actions;
        PrismSync.Register(type, actions, actions.RunsOn);
    }

    /// <summary>
    /// Tells a gordo slime's creator that it has been fed
    /// </summary>
    internal static void NotifyFeed(GordoEat gordo, GameObject? food)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(gordo, out var type, out var slime, out var actions)) return;

        var foodType = food == null ? null : food.GetComponent<IdentifiableActor>()?.identType;
        var isFavourite = foodType != null && IsFavourite(slime, foodType);

        var feed = new GordoFeed(gordo.gameObject, type, slime, foodType, isFavourite);

        fed = feed;

        if (actions.CustomFeedAction != null)
            PrismSync.Raise(actions.CustomFeedAction, feed, type.Pointer);

        if (isFavourite && actions.CustomFavouriteFeedAction != null)
            PrismSync.Raise(actions.CustomFavouriteFeedAction, feed, type.Pointer);
    }

    /// <summary>
    /// The food that is being eaten, until it was counted
    /// </summary>
    private static GordoFeed? fed;

    /// <summary>
    /// Whether any created gordo slime asked for an action
    /// </summary>
    internal static bool AnyAction => Registered.Count != 0;

    /// <summary>
    /// Tells a gordo slime's creator that a meal was counted
    /// </summary>
    internal static void NotifyFed(GordoEat gordo)
    {
        if (fed is not { } feed) return;

        fed = null;

        if (feed.Gordo != gordo.gameObject || !Registered.TryGetValue(feed.Type.Pointer, out var actions)) return;
        if (actions.CustomPostFeedAction is not { } action) return;

        PrismSync.Raise(action,
            new GordoPostFeed(feed.Gordo, feed.Type, feed.Slime, feed.Food, feed.IsFavourite, gordo.GetEatenCount(), gordo.GetTargetCount()),
            feed.Type.Pointer);
    }

    /// <summary>
    /// Tells a gordo slime's creator that it has burst and dropped everything
    /// </summary>
    internal static void NotifyBurstDone(GordoEat gordo, GameObject[] dropped)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(gordo, out var type, out var slime, out var actions) || actions.CustomPostBurstAction is not { } action) return;

        PrismSync.Raise(action, new GordoPostBurst(gordo.gameObject, type, slime, gordo.transform.position, dropped), type.Pointer);
    }

    /// <summary>
    /// The gordo slimes that were let through, by the instance id of their object, with what they drop & how much of it
    /// </summary>
    private static readonly Dictionary<int, Dictionary<GameObject, int>?> Bursting = new();

    /// <summary>
    /// Lets a gordo slime's creator prevent that it bursts or add drops to it
    /// </summary>
    /// <remarks> Only asks once for each burst </remarks>
    /// <returns> Whether it may burst </returns>
    internal static bool BeforeBurst(GordoEat gordo)
    {
        if (Registered.Count == 0) return true;

        var id = gordo.gameObject.GetInstanceID();
        if (Bursting.ContainsKey(id)) return true;
        if (!TryGet(gordo, out var type, out var slime, out var actions) || actions.CustomPreBurstAction is not { } action) return true;

        if (Multiplayer.IsReplaying)
        {
            Bursting[id] = null;
            return true;
        }

        var asked = new GordoPreBurst(gordo.gameObject, type, slime);

        action(asked);

        if (asked.Cancel)
        {
            gordo.SetEatenCount(Math.Max(0, gordo.GetTargetCount() - 1));
            return false;
        }

        Bursting[id] = asked.DroppedObjects;
        return true;
    }

    /// <summary>
    /// What a bursting gordo slime drops on top of its rewards, null for nothing
    /// </summary>
    internal static Dictionary<GameObject, int>? TakeDrops(GordoEat gordo) =>
        Bursting.Remove(gordo.gameObject.GetInstanceID(), out var dropped) ? dropped : null;

    /// <summary>
    /// Tells a gordo slime's creator that it is bursting
    /// </summary>
    internal static void NotifyBurst(GordoEat gordo)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(gordo, out var type, out var slime, out var actions) || actions.CustomBurstAction == null) return;

        PrismSync.Raise(actions.CustomBurstAction, new GordoBurst(gordo.gameObject, type, slime, gordo.transform.position), type.Pointer);
    }
    
    /// <summary>
    /// Starts the tick action of a gordo slime
    /// </summary>
    internal static void StartTicks(GordoEat gordo)
    {
        if (Registered.Count == 0) return;
        if (!TryGet(gordo, out var type, out var slime, out var actions) || actions.CustomTickAction is not { } action) return;

        var target = gordo.gameObject;

        PrismTicks.Add(target, target, type.Pointer, action, actions.RunsOn, actions.TickInterval,
            elapsed => action(new GordoTick(target, type, slime, elapsed)),
            () => !gordo.HasPopped());
    }

    private static bool IsFavourite(SlimeDefinition slime, IdentifiableType food)
    {
        var favourites = slime.Diet?.FavoriteIdents;
        return favourites != null && favourites.AsEnumerable().Any(favourite => favourite != null && favourite.Pointer == food.Pointer);
    }

    /// <summary>
    /// Finds the actions asked for by the gordo slime
    /// </summary>
    /// <returns> False if it isn't a created gordo slime that asked for any action </returns>
    private static bool TryGet(GordoEat gordo, out IdentifiableType type, out SlimeDefinition slime, out GordoActions actions)
    {
        type = null!;
        slime = null!;
        actions = null!;

        var identifiable = gordo.GetComponent<GordoIdentifiable>();
        var found = identifiable == null ? null : identifiable.identType;
        if (found == null || !Registered.TryGetValue(found.Pointer, out var registered)) return false;
        if (gordo.SlimeDefinition == null) return false;

        type = found;
        slime = gordo.SlimeDefinition;
        actions = registered;
        return true;
    }
}