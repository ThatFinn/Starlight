using System;
using Il2CppMonomiPark.SlimeRancher;
using Il2CppMonomiPark.SlimeRancher.Damage;
using Il2CppMonomiPark.SlimeRancher.Player;
using Starlight.Networking;
using Starlight.Prism.Creators.Actions;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches.Actions;

/// <summary>
/// Invokes the custom actor spawn action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(InstantiationHelpers), nameof(InstantiationHelpers.InstantiateActor))]
internal static class ActorSpawnPatch
{
    public static bool Prefix(ref GameObject original, Vector3 position, Quaternion rotation, ref GameObject __result, out Dictionary<GameObject, int>? __state)
    {
        __state = null;

        if (!ActorEventPatch.AsksBeforeSpawn) return true;

        var type = ActorEventPatch.TypeOf(original);
        if (type == null) return true;

        if (!ActorEventPatch.BeforeSpawn(type, position, out var spawned, out __state))
        {
            __result = ActorEventPatch.PlaceholderOf(original, position, rotation);
            return false;
        }

        if (spawned != type) original = spawned.prefab;

        return true;
    }

    public static void Postfix(GameObject __result, Vector3 position, Dictionary<GameObject, int>? __state)
    {
        ActorEventPatch.Spawned(__result, isNew: true);
        ActorEventPatch.SpawnAdditions(__state, position);
    }
}

/// <summary>
/// Invokes the custom actor load action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(InstantiationHelpers), nameof(InstantiationHelpers.InstantiateActorFromModel))]
internal static class ActorRestoreSpawnPatch
{
    public static void Postfix(GameObject __result) => ActorEventPatch.Spawned(__result, isNew: false);
}

/// <summary>
/// Invokes the custom slime death action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(DeathHandler), nameof(DeathHandler.Kill))]
internal static class SlimeKillPatch
{
    private static readonly HashSet<int> Dropped = new();

    public static bool Prefix(GameObject gameObject, Damage damage, out Dictionary<GameObject, int>? __state)
    {
        SlimePreDeath? asked = null;

        __state = null;

        ActorEventPatch.Invoke("custom pre death action", () => asked = SlimeEvents.BeforeDeath(gameObject, damage));

        if (asked is { Cancel: true }) return false;

        ActorEventPatch.Invoke("custom death action", () => SlimeEvents.NotifyDeath(gameObject, damage));

        if (asked is { DroppedObjects.Count: > 0 } && Dropped.Add(gameObject.GetInstanceID()))
            __state = asked.DroppedObjects;

        return true;
    }

    public static void Postfix(GameObject gameObject, Damage damage, bool __runOriginal, Dictionary<GameObject, int>? __state)
    {
        if (!__runOriginal || !SlimeEvents.AnyAction) return;

        var outer   = ActorEventPatch.Collected;
        var dropped = ActorEventPatch.Collected = new List<GameObject>();

        ActorEventPatch.Invoke("custom pre death action's drop", () => ActorEventPatch.Drop(__state, gameObject.transform.position));

        ActorEventPatch.Collected = outer;

        ActorEventPatch.Invoke("custom post death action", () => SlimeEvents.NotifyDied(gameObject, damage, dropped.ToArray()));
    }
}

/// <summary>
/// Invokes the custom vac in action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(Vacuumable), nameof(Vacuumable.TryConsume))]
internal static class ActorVacInPatch
{
    public static bool Prefix(Vacuumable __instance, ref bool __result, out Dictionary<GameObject, int>? __state)
    {
        SlimePreVacIn? slime = null;
        ItemPreVacIn? item   = null;

        ActorEventPatch.Invoke("custom pre vac in action", () =>
        {
            slime = SlimeEvents.BeforeVacIn(__instance.gameObject);
            item  = ItemEvents.BeforeVacIn(__instance.gameObject);
        });

        __state = slime?.VacuumedObjects ?? item?.VacuumedObjects;

        if (slime is not { Cancel: true } && item is not { Cancel: true }) return true;

        __result = false;
        return false;
    }

    public static void Postfix(Vacuumable __instance, bool __result, Dictionary<GameObject, int>? __state)
    {
        if (!__result) return;

        if (__state is { Count: > 0 }) ActorEventPatch.Invoke("custom pre vac in action's addition", () => AddToAmmo(__state));

        ActorEventPatch.Invoke("custom vac in action", () =>
        {
            SlimeEvents.NotifyVacIn(__instance.gameObject);
            ItemEvents.NotifyVacIn(__instance.gameObject);
        });
    }

    private static void AddToAmmo(Dictionary<GameObject, int> added)
    {
        var ammo = sceneContext.PlayerState.Ammo;

        foreach (var (prefab, amount) in added)
        {
            var type = ActorEventPatch.TypeOf(prefab);

            if (type == null)
            {
                LogWarning("Prism: Only the prefab of a slime or item can be added to the ammo");
                continue;
            }

            for (var i = 0; i < amount; i++)
                if (!ammo.MaybeAddToAnySlot(new AmmoSlot.AmmoMetadata(type))) break;
        }
    }
}

/// <summary>
/// Invokes the custom vac shoot action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(Vacuumable), nameof(Vacuumable.Launch))]
internal static class ActorShootOutPatch
{
    public static void Postfix(Vacuumable __instance, Vacuumable.LaunchSource source)
    {
        if (StandIns.Contains(__instance.gameObject)) return;

        ActorEventPatch.Invoke("custom shoot out action", () =>
        {
            SlimeEvents.NotifyShootOut(__instance.gameObject, source);
            ItemEvents.NotifyShootOut(__instance.gameObject, source);
        });
    }
}

/// <summary>
/// Invokes the custom vac hold action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(Vacuumable), nameof(Vacuumable.Hold))]
internal static class SlimeHoldPatch
{
    public static void Postfix(Vacuumable __instance) =>
        ActorEventPatch.Invoke("custom hold action", () =>
        {
            SlimeEvents.NotifyHold(__instance.gameObject);
            ToyEvents.NotifyHold(__instance.gameObject);
        });
}

/// <summary>
/// Invokes the custom eat(en) action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(SlimeEat), nameof(SlimeEat.InvokeOnEat))]
internal static class SlimeEatPatch
{
    public static void Postfix(SlimeEat __instance, IdentifiableType otherId, bool eatingLaunchedFood, bool isFavorite) =>
        ActorEventPatch.Invoke("custom eat action", () =>
        {
            SlimeEvents.NotifyAte(__instance.gameObject, otherId, isFavorite, eatingLaunchedFood);
            ItemEvents.NotifyEaten(otherId, __instance.gameObject, isFavorite, eatingLaunchedFood);
        });
}

/// <summary>
/// Invokes the custom slime produce plort action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(SlimeEat), nameof(SlimeEat.Produce))]
internal static class SlimeProducePatch
{
    private static bool isAddition;

    [HarmonyPriority(Priority.First)]
    public static bool Prefix(SlimeEat __instance, ref int count, ref GameObject produces, out Dictionary<GameObject, int>? __state)
    {
        __state = null;

        if (!SlimeEvents.AnyAction) return true;

        ActorEventPatch.Collected = new List<GameObject>();

        if (isAddition) return true;

        SlimePreProduce? asked = null;
        var original = ActorEventPatch.TypeOf(produces);
        var amount   = count;

        ActorEventPatch.Invoke("custom pre produce action", () => asked = SlimeEvents.BeforeProduce(__instance.gameObject, original, amount));

        if (asked == null) return true;
        if (asked.Cancel) return false;

        __state = asked.ProducedObjects;

        if (asked.Count <= 0) return false;

        count = asked.Count;

        if (asked.Produced == null || asked.Produced == original) return true;

        if (asked.Produced.prefab != null) produces = asked.Produced.prefab;
        else LogWarning($"Prism: A slime can't produce '{asked.Produced.name}', it has no prefab");

        return true;
    }

    public static void Postfix(SlimeEat __instance, int count, GameObject produces, double plortSpawnTime, bool __runOriginal, Dictionary<GameObject, int>? __state)
    {
        var objects = ActorEventPatch.Collected?.ToArray() ?? Array.Empty<GameObject>();
        ActorEventPatch.Collected = null;

        if (__runOriginal)
            ActorEventPatch.Invoke("custom produce action", () =>
                SlimeEvents.NotifyProduce(__instance.gameObject, ActorEventPatch.TypeOf(produces), count, objects));

        if (__state is { Count: > 0 })
            ActorEventPatch.Invoke("custom pre produce action's addition", () => ProduceAdditions(__instance, __state, plortSpawnTime));
    }

    public static void Finalizer() => ActorEventPatch.Collected = null;

    private static void ProduceAdditions(SlimeEat slime, Dictionary<GameObject, int> added, double plortSpawnTime)
    {
        isAddition = true;

        try
        {
            foreach (var (prefab, amount) in added)
                if (prefab != null && amount > 0) slime.Produce(amount, prefab, plortSpawnTime);
        }
        finally
        {
            isAddition = false;
        }
    }
}

/// <summary>
/// Invokes the custom slime damage action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(SlimeHealth), nameof(SlimeHealth.Damage))]
internal static class SlimeDamagePatch
{
    public static bool Prefix(SlimeHealth __instance, ref Damage damage, ref bool __result)
    {
        if (damage == null) return true;

        SlimePreDamage? asked = null;
        var original = damage;

        ActorEventPatch.Invoke("custom pre damage action", () => asked = SlimeEvents.BeforeDamage(__instance.gameObject, original));

        if (asked == null) return true;

        if (asked.Cancel)
        {
            __result = false;
            return false;
        }

        ActorEventPatch.Invoke("custom pre damage action's drop", () => ActorEventPatch.Drop(asked.DroppedObjects, __instance.transform.position));

        if (asked.Amount != original.Amount)
            damage = new Damage { Amount = Math.Max(0, asked.Amount), DamageSource = original.DamageSource, SourceObject = original.SourceObject };

        return true;
    }

    public static void Postfix(SlimeHealth __instance, Damage damage, bool __runOriginal)
    {
        if (!__runOriginal || damage == null) return;

        ActorEventPatch.Invoke("custom damage action", () =>
            SlimeEvents.NotifyDamaged(__instance.gameObject, damage, __instance.GetCurrHealth()));
    }
}

/// <summary>
/// Invokes the custom destroy action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(Destroyer), nameof(Destroyer.Destroy), new Type[] { typeof(UnityEngine.Object), typeof(float), typeof(string), typeof(bool), typeof(bool) })]
internal static class ActorRemovePatch
{
    public static void Prefix(Object instance, float t, string source)
    {
        if (!SlimeEvents.AnyAction && !ItemEvents.AnyAction) return;

        ActorEventPatch.Invoke("custom remove action", () =>
        {
            var removed = instance == null ? null : instance.TryCast<GameObject>();
            if (removed == null) return;

            SlimeEvents.NotifyRemoved(removed, source, t);
            ItemEvents.NotifyRemoved(removed, source, t);
        });
    }
}

internal static class ActorEventPatch
{
    /// <summary>
    /// What was spawned by the slime or gordo slime that produces or drops something
    /// </summary>
    internal static List<GameObject>? Collected;

    private static bool isAddition;

    internal static bool AsksBeforeSpawn => !isAddition && (SlimeEvents.AnyAction || ItemEvents.AnyAction) && !Multiplayer.IsReplaying;

    /// <summary>
    /// Lets the creator of something change what is about to spawn
    /// </summary>
    /// <param name="spawned"> What spawns instead, or the same </param>
    /// <param name="added"> What spawns next to it </param>
    /// <returns> Whether anything may spawn </returns>
    internal static bool BeforeSpawn(IdentifiableType type, Vector3 position, out IdentifiableType spawned, out Dictionary<GameObject, int>? added)
    {
        PreSpawnEvent? asked = null;

        spawned = type;
        added   = null;

        Invoke("custom pre spawn action", () => asked = SlimeEvents.BeforeSpawn(type, position) ?? ItemEvents.BeforeSpawn(type, position));

        if (asked == null) return true;
        if (asked.Cancel) return false;

        added = asked.SpawnedObjects;

        if (asked.Spawned == null || asked.Spawned == type) return true;

        if (TypeOf(asked.Spawned.prefab) != null) spawned = asked.Spawned;
        else LogWarning($"Prism: '{asked.Spawned.name}' can't spawn instead of '{type.name}', it isn't a slime or item");

        return true;
    }

    /// <summary>
    /// What the game gets as a placeholder for something that was supposed to spawn
    /// </summary>
    internal static GameObject PlaceholderOf(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        ExecuteInTicks(StandIns.Clear, 1);

        return StandIns.Make(prefab, position, rotation);
    }

    /// <summary>
    /// Spawns what a custom pre spawn action added
    /// </summary>
    internal static void SpawnAdditions(Dictionary<GameObject, int>? added, Vector3 position)
    {
        if (added is not { Count: > 0 }) return;

        var collected = Collected;

        Collected  = null;
        isAddition = true;

        Invoke("custom pre spawn action's addition", () => Drop(added, position));

        isAddition = false;
        Collected  = collected;
    }

    /// <summary>
    /// The slime or item a prefab is of
    /// </summary>
    internal static IdentifiableType? TypeOf(GameObject? prefab)
    {
        var actor = prefab == null ? null : prefab.GetComponent<IdentifiableActor>();
        return actor == null ? null : actor.identType;
    }

    /// <summary>
    /// Spawns what something drops around a position
    /// </summary>
    internal static void Drop(Dictionary<GameObject, int>? dropped, Vector3 position)
    {
        if (dropped == null) return;

        foreach (var (prefab, amount) in dropped)
        {
            if (TypeOf(prefab) == null)
            {
                LogWarning("Prism: Only the prefab of a slime or item can be dropped");
                continue;
            }

            for (var i = 0; i < amount; i++)
            {
                var offset = UnityEngine.Random.insideUnitSphere * 0.5f;
                offset.y = Math.Abs(offset.y);

                InstantiationHelpers.InstantiateActor(prefab, sceneContext.RegionRegistry.CurrentSceneGroup, position + offset, UnityEngine.Random.rotation);
            }
        }
    }

    internal static void Spawned(GameObject? spawned, bool isNew)
    {
        if (StandIns.Contains(spawned)) return;

        NetRegistry.SearchSoon();

        var collected = Collected;

        if (spawned != null) collected?.Add(spawned);
        Collected = null;

        Invoke("custom tick action", () =>
        {
            SlimeEvents.StartTicks(spawned);
            ItemEvents.StartTicks(spawned);
            ToyEvents.StartTicks(spawned);
        });

        Invoke("custom spawn action", () =>
        {
            SlimeEvents.NotifySpawn(spawned, isNew);
            ItemEvents.NotifySpawn(spawned, isNew);
        });

        Collected = collected;
    }
    
    internal static void Invoke(string what, Action notify)
    {
        try
        {
            notify();
        }
        catch (Exception ex)
        {
            LogError($"Prism: A {what} failed", ex);
        }
    }
}