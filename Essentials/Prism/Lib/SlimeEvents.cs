using System;
using Il2CppMonomiPark.SlimeRancher;
using Il2CppMonomiPark.SlimeRancher.Damage;
using Il2CppMonomiPark.SlimeRancher.Slime;
using Starlight.Networking;
using Starlight.Prism.Creators.Actions;

namespace Starlight.Prism.Lib;

/// <summary>
/// What a created slime does when something happens to it
/// </summary>
internal static class SlimeEvents
{
    /// <summary>
    /// The actions of each created slime
    /// </summary>
    private static readonly Dictionary<IntPtr, SlimeActions> Registered = new();

    /// <summary>
    /// The actions that only a created slime's radiant form has
    /// </summary>
    private static readonly Dictionary<IntPtr, SlimeActions> RegisteredRadiant = new();

    /// <summary>
    /// The components a created slime's radiant form is given
    /// </summary>
    private static readonly Dictionary<IntPtr, IReadOnlyList<ComponentEdit>> RadiantComponents = new();

    /// <summary>
    /// The radiants already announced
    /// </summary>
    private static readonly HashSet<int> AnnouncedRadiants = new();

    /// <summary>
    /// Whether any created slime asked for an action
    /// </summary>
    internal static bool AnyAction => Registered.Count != 0 || RegisteredRadiant.Count != 0;

    internal static void Register(SlimeDefinition definition, SlimeActions? actions)
    {
        if (actions == null) return;

        Registered[definition.Pointer] = actions;
        PrismSync.Register(definition, actions, actions.RunsOn);
    }

    internal static void RegisterRadiant(SlimeDefinition definition, IReadOnlyList<ComponentEdit> components, SlimeActions? actions)
    {
        if (actions != null)
        {
            RegisteredRadiant[definition.Pointer] = actions;
            PrismSync.Register(definition, actions, actions.RunsOn, radiant: true);
        }

        if (components.Count == 0) return;

        RadiantComponents[definition.Pointer] = components;
        PrismSync.Register(definition, components, radiant: true);
    }

    /// <summary>
    /// Tells a slime's creator that one has appeared
    /// </summary>
    internal static void NotifySpawn(GameObject? spawned, bool isNew)
    {
        if (!AnyAction) return;

        Dispatch(spawned, actions => actions.CustomSpawnAction,
            (definition, isRadiant) => new SlimeSpawn(spawned!, definition, isNew, isRadiant),
            includeRadiant: false);
    }

    /// <summary>
    /// Tells a slime's creator that one has been killed
    /// </summary>
    internal static void NotifyDeath(GameObject? killed, Damage? damage)
    {
        if (!AnyAction) return;

        Dispatch(killed, actions => actions.CustomDeathAction,
            (definition, isRadiant) => new SlimeDeath(
                killed!, definition, killed!.transform.position, isRadiant, damage?.DamageSource, damage?.SourceObject));
    }

    /// <summary>
    /// Tells a slime's creator that one is dead and has dropped everything
    /// </summary>
    internal static void NotifyDied(GameObject? killed, Damage? damage, GameObject[] dropped)
    {
        if (!AnyAction) return;

        Dispatch(killed, actions => actions.CustomPostDeathAction,
            (definition, isRadiant) => new SlimePostDeath(
                killed!, definition, killed!.transform.position, isRadiant, damage?.DamageSource, damage?.SourceObject, dropped));
    }

    /// <summary>
    /// Tells a slime's creator that one has been vacuumed
    /// </summary>
    internal static void NotifyVacIn(GameObject? vacuumed)
    {
        if (!AnyAction) return;

        Dispatch(vacuumed, actions => actions.CustomVacInAction,
            (definition, isRadiant) => new SlimeVacIn(vacuumed!, definition, isRadiant));
    }

    /// <summary>
    /// Tells a slime's creator that one has been shot out
    /// </summary>
    internal static void NotifyShootOut(GameObject? shot, Vacuumable.LaunchSource source)
    {
        if (!AnyAction) return;

        Dispatch(shot, actions => actions.CustomShootOutAction,
            (definition, isRadiant) => new SlimeShootOut(shot!, definition, isRadiant, source));
    }

    /// <summary>
    /// Tells a slime's creator that a largo slime is held
    /// </summary>
    internal static void NotifyHold(GameObject? held)
    {
        if (!AnyAction || !IsSlime(held)) return;

        Dispatch(held, actions => actions.CustomHoldAction,
            (definition, isRadiant) => new SlimeHold(held!, definition, isRadiant));
    }

    /// <summary>
    /// Whether an object is a slime
    /// </summary>
    private static bool IsSlime(GameObject? candidate)
    {
        if (candidate == null) return false;

        var actor = candidate.GetComponent<IdentifiableActor>();
        var type = actor == null ? null : actor.identType;

        return type != null && SlimeDefinition.IsSlimeDefinition(type);
    }

    /// <summary>
    /// Tells a slime's creator that one has eaten
    /// </summary>
    internal static void NotifyAte(GameObject? eater, IdentifiableType eaten, bool isFavourite, bool wasLaunched)
    {
        if (!AnyAction) return;

        SlimeAte Make(SlimeDefinition definition, bool isRadiant) =>
            new(eater!, definition, eaten, isFavourite, wasLaunched, isRadiant);

        Dispatch(eater, actions => actions.CustomEatAction, Make);

        if (isFavourite)
            Dispatch(eater, actions => actions.CustomFavouriteEatAction, Make);
    }

    /// <summary>
    /// Tells a slime's creator that one has produced plorts
    /// </summary>
    internal static void NotifyProduce(GameObject? producer, IdentifiableType? produced, int count, GameObject[] objects)
    {
        if (!AnyAction) return;

        Dispatch(producer, actions => actions.CustomProduceAction,
            (definition, isRadiant) => new SlimeProduce(producer!, definition, produced, count, isRadiant, objects));
    }

    /// <summary>
    /// Tells a slime's creator that one has been damaged
    /// </summary>
    internal static void NotifyDamaged(GameObject? hit, Damage damage, int healthLeft)
    {
        if (!AnyAction) return;

        Dispatch(hit, actions => actions.CustomDamageAction,
            (definition, isRadiant) => new SlimeDamage(
                hit!, definition, damage.Amount, healthLeft, isRadiant, damage.DamageSource, damage.SourceObject));
    }

    /// <summary>
    /// Tells a slime's creator that one is being removed from the world
    /// </summary>
    internal static void NotifyRemoved(GameObject? removed, string reason, float delay)
    {
        if (!AnyAction) return;

        Dispatch(removed, actions => actions.CustomRemoveAction,
            (definition, isRadiant) => new SlimeRemove(removed!, definition, isRadiant, reason, delay));
    }

    /// <summary>
    /// Gives a radiant slime the components its slime asked for
    /// </summary>
    internal static void ApplyRadiantComponents(SlimeRadiant radiant)
    {
        if (RadiantComponents.Count == 0 || !radiant.IsRadiant) return;

        var radiantBase = radiant.RadiantBaseType;
        if (radiantBase == null || !RadiantComponents.TryGetValue(radiantBase.Pointer, out var components)) return;

        ComponentEdit.ApplyEdits(radiant.gameObject, components);
    }

    /// <summary>
    /// Tells a radiant slime's creator that it has appeared
    /// </summary>
    /// <param name="isNew"> Whether this is the slime becoming radiant, as against it loading already radiant </param>
    internal static void NotifyRadiantSpawn(SlimeRadiant radiant, bool isNew)
    {
        if (!TryGetRadiant(radiant, out var radiantBase, out var actions) || actions.CustomSpawnAction == null) return;

        if (!AnnouncedRadiants.Add(radiant.gameObject.GetInstanceID())) return;

        PrismSync.Raise(actions.CustomSpawnAction, new SlimeSpawn(radiant.gameObject, radiantBase, isNew, true), radiantBase.Pointer, radiant: true);
    }

    /// <summary>
    /// Lets a slime's creator change what is about to spawn
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static PreSpawnEvent? BeforeSpawn(IdentifiableType type, Vector3 position)
    {
        if (Registered.Count == 0 || type.TryCast<SlimeDefinition>() is not { } definition) return null;

        SlimePreSpawn? asked = null;

        foreach (var (_, action) in ActionsOf(definition, actions => actions.CustomPreSpawnAction))
        {
            asked ??= new SlimePreSpawn(position) { Definition = definition, Spawned = type };

            action(asked);

            if (asked.Cancel) break;
        }

        return asked;
    }

    /// <summary>
    /// Lets a slime's creator change what it is about to produce
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static SlimePreProduce? BeforeProduce(GameObject? producer, IdentifiableType? produced, int count) =>
        Ask(producer, actions => actions.CustomPreProduceAction,
            isRadiant => new SlimePreProduce(producer!, isRadiant) { Produced = produced, Count = count });

    /// <summary>
    /// Lets a slime's creator change the damage it is about to take
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static SlimePreDamage? BeforeDamage(GameObject? hit, Damage damage) =>
        Ask(hit, actions => actions.CustomPreDamageAction,
            isRadiant => new SlimePreDamage(hit!, isRadiant, damage.DamageSource, damage.SourceObject) { Amount = damage.Amount });

    /// <summary>
    /// Lets a slime's creator prevent its death or add drops to it
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static SlimePreDeath? BeforeDeath(GameObject? killed, Damage? damage) =>
        Ask(killed, actions => actions.CustomPreDeathAction,
            isRadiant => new SlimePreDeath(killed!, isRadiant, damage?.DamageSource, damage?.SourceObject));

    /// <summary>
    /// Lets a slime's creator prevent that it is vacuumed or add to it
    /// </summary>
    /// <returns> What they made of it, or null if nobody asked </returns>
    internal static SlimePreVacIn? BeforeVacIn(GameObject? vacuumed) =>
        Ask(vacuumed, actions => actions.CustomPreVacInAction, isRadiant => new SlimePreVacIn(vacuumed!, isRadiant));

    /// <summary>
    /// Runs the actions of a slime for something that is about to happen, until one cancels it
    /// </summary>
    /// <returns> The event as the actions left it, or null if there are none </returns>
    private static TEvent? Ask<TEvent>(GameObject? slime, Func<SlimeActions, Action<TEvent>?> pick, Func<bool, TEvent> make) where TEvent : SlimePreEvent
    {
        if (!AnyAction || !TryGetSlime(slime, out var definition, out var radiant, out var isRadiant)) return null;

        TEvent? asked = null;

        foreach (var (_, action) in ActionsOf(definition, pick))
        {
            asked ??= make(isRadiant);
            asked.Definition = definition;

            action(asked);

            if (asked.Cancel) return asked;
        }

        if (!isRadiant || !TryGetRadiant(radiant!, out var radiantBase, out var radiantActions)) return asked;
        if (pick(radiantActions) is not { } radiantAction) return asked;

        asked ??= make(true);
        asked.Definition = radiantBase;

        radiantAction(asked);

        return asked;
    }

    /// <summary>
    /// Starts the tick actions of a slime that has appeared
    /// </summary>
    internal static void StartTicks(GameObject? spawned)
    {
        if (Registered.Count == 0 || !TryGetSlime(spawned, out var definition, out var radiant, out _)) return;

        foreach (var (owner, action) in ActionsOf(definition, actions => actions.CustomTickAction))
        {
            var actions = Registered[owner];

            PrismTicks.Add(spawned!, spawned, owner, action, actions.RunsOn, actions.TickInterval,
                elapsed => action(new SlimeTick(spawned!, definition, radiant != null && radiant.IsRadiant, elapsed)));
        }
    }

    /// <summary>
    /// Starts the tick action of a slime's radiant form, it runs for as long as the slime is radiant
    /// </summary>
    internal static void StartRadiantTicks(SlimeRadiant radiant)
    {
        if (!TryGetRadiant(radiant, out var radiantBase, out var actions) || actions.CustomTickAction is not { } action) return;

        var slime = radiant.gameObject;
        var about = radiantBase.Pointer;

        PrismTicks.Add(slime, slime, about, action, actions.RunsOn, actions.TickInterval,
            elapsed => action(new SlimeTick(slime, radiantBase, true, elapsed)),
            () => radiant && radiant.IsRadiant && radiant.RadiantBaseType is { } current && current.Pointer == about,
            radiant: true);
    }

    /// <summary>
    /// Finds out which slime an object is
    /// </summary>
    /// <returns> False if it isn't a slime </returns>
    private static bool TryGetSlime(GameObject? slime, out SlimeDefinition definition, out SlimeRadiant? radiant, out bool isRadiant)
    {
        definition = null!;
        radiant    = null;
        isRadiant  = false;

        if (slime == null) return false;

        var actor = slime.GetComponent<IdentifiableActor>();
        var found = actor == null ? null : actor.identType?.TryCast<SlimeDefinition>();
        if (found == null) return false;

        definition = found;
        radiant    = slime.GetComponent<SlimeRadiant>();
        isRadiant  = radiant != null && radiant.IsRadiant;
        return true;
    }

    /// <summary>
    /// Runs the action a slime's creator gave for an event
    /// </summary>
    private static void Dispatch<TEvent>(
        GameObject? slime,
        Func<SlimeActions, Action<TEvent>?> pick,
        Func<SlimeDefinition, bool, TEvent> make,
        bool includeRadiant = true) where TEvent : IActionEvent
    {
        if (!TryGetSlime(slime, out var definition, out var radiant, out var isRadiant)) return;

        foreach (var (owner, action) in ActionsOf(definition, pick))
            PrismSync.Raise(action, make(definition, isRadiant), owner);

        if (!includeRadiant || !isRadiant) return;
        if (!TryGetRadiant(radiant!, out var radiantBase, out var radiantActions)) return;

        if (pick(radiantActions) is { } radiantAction)
            PrismSync.Raise(radiantAction, make(radiantBase, true), radiantBase.Pointer, radiant: true);
    }

    /// <summary>
    /// The actions a slime has for an event, a largo also has the ones of its halves
    /// </summary>
    /// <remarks> An action given to more than one of them is only listed once </remarks>
    private static List<(IntPtr Owner, Action<TEvent> Action)> ActionsOf<TEvent>(
        SlimeDefinition definition,
        Func<SlimeActions, Action<TEvent>?> pick)
    {
        var found = new List<(IntPtr Owner, Action<TEvent> Action)>();
        if (Registered.Count == 0) return found;

        Add(definition);

        if (!definition.IsLargo || definition.BaseSlimes == null) return found;

        foreach (var half in definition.BaseSlimes)
            if (half != null) Add(half);

        return found;

        void Add(SlimeDefinition owner)
        {
            if (!Registered.TryGetValue(owner.Pointer, out var actions) || pick(actions) is not { } action) return;
            if (found.Exists(known => known.Action == action)) return;

            found.Add((owner.Pointer, action));
        }
    }

    /// <summary>
    /// Finds the radiant actions asked for by the slime
    /// </summary>
    /// <returns> False if it isn't radiant or asked for no action </returns>
    private static bool TryGetRadiant(SlimeRadiant radiant, out SlimeDefinition radiantBase, out SlimeActions actions)
    {
        radiantBase = null!;
        actions = null!;

        if (RegisteredRadiant.Count == 0 || !radiant.IsRadiant) return false;

        var found = radiant.RadiantBaseType;
        if (found == null || !RegisteredRadiant.TryGetValue(found.Pointer, out var registered)) return false;

        radiantBase = found;
        actions = registered;
        return true;
    }
}