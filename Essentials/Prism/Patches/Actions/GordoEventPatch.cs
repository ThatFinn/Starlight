using System;
using Starlight.Prism.Lib;
using Starlight.Storage;

namespace Starlight.Prism.Patches.Actions;

/// <summary>
/// Invokes the gordo slime custom eat action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GordoEat), nameof(GordoEat.DoEat))]
internal static class GordoFeedPatch
{
    public static void Prefix(GordoEat __instance, GameObject obj) =>
        ActorEventPatch.Invoke("custom feed action", () => GordoEvents.NotifyFeed(__instance, obj));
}

/// <summary>
/// Invokes the gordo slime custom post feed action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GordoEat), nameof(GordoEat.MaybeEat))]
internal static class GordoFedPatch
{
    public static void Postfix(GordoEat __instance, bool __result)
    {
        if (__result) ActorEventPatch.Invoke("custom post feed action", () => GordoEvents.NotifyFed(__instance));
    }
}

/// <summary>
/// Starts the gordo slime custom tick action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GordoEat), nameof(GordoEat.Start))]
internal static class GordoTickPatch
{
    public static void Postfix(GordoEat __instance) =>
        ActorEventPatch.Invoke("custom tick action", () => GordoEvents.StartTicks(__instance));
}

/// <summary>
/// Invokes the gordo slime custom pre burst action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GordoEat), nameof(GordoEat.ReachedTarget))]
internal static class GordoPreBurstPatch
{
    public static bool Prefix(GordoEat __instance, ref Il2CppSystem.Collections.IEnumerator __result)
    {
        var allowed = true;

        ActorEventPatch.Invoke("custom pre burst action", () => allowed = GordoEvents.BeforeBurst(__instance));

        if (!allowed) __result = new Il2CppSystem.Collections.ArrayList().GetEnumerator();

        return allowed;
    }
}

/// <summary>
/// Drops what the custom pre burst action added and collects everything that was dropped
/// </summary>
/// <remarks> The rewards are only given on one machine in multiplayer </remarks>
[PrismPatch]
[HarmonyPatch(typeof(GordoRewardsBase), nameof(GordoRewardsBase.GiveRewards))]
internal static class GordoDropPatch
{
    /// <summary>
    /// What the gordo slime dropped
    /// </summary>
    internal static GameObject[] Dropped = Array.Empty<GameObject>();

    public static void Prefix()
    {
        if (GordoEvents.AnyAction) ActorEventPatch.Collected = new List<GameObject>();
    }

    public static void Postfix(GordoRewardsBase __instance, bool __runOriginal)
    {
        ActorEventPatch.Invoke("custom pre burst action's drop", () =>
        {
            var gordo = __instance._eat;
            if (!gordo) return;

            var dropped = GordoEvents.TakeDrops(gordo);

            if (__runOriginal) ActorEventPatch.Drop(dropped, gordo.transform.position);
        });

        Dropped = ActorEventPatch.Collected?.ToArray() ?? Array.Empty<GameObject>();
        ActorEventPatch.Collected = null;
    }

    public static void Finalizer() => ActorEventPatch.Collected = null;
}

/// <summary>
/// Invokes the gordo slime custom burst action
/// </summary>
[PrismPatch]
[HarmonyPatch(typeof(GordoEat), nameof(GordoEat.ImmediateReachedTarget))]
internal static class GordoBurstPatch
{
    [HarmonyPriority(Priority.First)]
    public static bool Prefix(GordoEat __instance)
    {
        var allowed = true;

        ActorEventPatch.Invoke("custom pre burst action", () => allowed = GordoEvents.BeforeBurst(__instance));

        if (allowed) ActorEventPatch.Invoke("custom burst action", () => GordoEvents.NotifyBurst(__instance));

        return allowed;
    }

    public static void Postfix(GordoEat __instance, bool __runOriginal)
    {
        var dropped = GordoDropPatch.Dropped;
        GordoDropPatch.Dropped = Array.Empty<GameObject>();

        if (__runOriginal) ActorEventPatch.Invoke("custom post burst action", () => GordoEvents.NotifyBurstDone(__instance, dropped));
    }
}