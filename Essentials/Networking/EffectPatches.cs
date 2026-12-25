using System.Reflection;
using Il2CppMonomiPark.SlimeRancher.Player;

namespace Starlight.Networking;

/// <summary>
/// What should not be synchronized
/// </summary>
internal static class EffectPatches
{
    internal static void Apply(HarmonyLib.Harmony harmony)
    {
        Patch(harmony, AccessTools.Method(typeof(InstantiationHelpers), nameof(InstantiationHelpers.InstantiateActor)), nameof(BeforeSpawn));
        Patch(harmony, AccessTools.Method(typeof(GadgetDirector), nameof(GadgetDirector.InstantiateGadget)), nameof(BeforeSpawn));

        Patch(harmony, AccessTools.Method(typeof(Destroyer), nameof(Destroyer.DestroyActor)), nameof(BeforeRemoval));
        Patch(harmony, AccessTools.Method(typeof(Destroyer), nameof(Destroyer.DestroyGadget)), nameof(BeforeRemoval));

        Patch(harmony, AccessTools.Method(typeof(PlayerState), nameof(PlayerState.AddCurrency)), nameof(BeforeCurrency));
        Patch(harmony, AccessTools.Method(typeof(PlayerState), nameof(PlayerState.SpendCurrency)), nameof(BeforeCurrency));

        Patch(harmony, AccessTools.Method(typeof(AmmoSlotManager), nameof(AmmoSlotManager.MaybeAddToAnySlot)), nameof(BeforeInventory));
        Patch(harmony, AccessTools.Method(typeof(AmmoSlotManager), nameof(AmmoSlotManager.MaybeAddToSpecificSlot)), nameof(BeforeInventory));
        Patch(harmony, AccessTools.Method(typeof(AmmoSlotManager), nameof(AmmoSlotManager.Decrement), new[] { typeof(int), typeof(int) }), nameof(BeforeInventory));
        Patch(harmony, AccessTools.Method(typeof(UpgradeComponentsModel), nameof(UpgradeComponentsModel.GainComponent)), nameof(BeforeInventory));
    }

    private static void Patch(HarmonyLib.Harmony harmony, MethodBase method, string before)
    {
        try
        {
            harmony.Patch(method, new HarmonyMethod(typeof(EffectPatches), before) { priority = Priority.First });
        }
        catch (Exception ex)
        {
            LogError($"Multiplayer: {before} could not be put on {method?.Name ?? "a method that is gone"}, some things may be desynced between players", ex);
        }
    }

    private static bool BeforeSpawn(GameObject original, Vector3 position, Quaternion rotation, ref GameObject __result)
    {
        if (!CallFrame.Skips(GameEffects.Spawns)) return true;

        __result = StandIns.Make(original, position, rotation);
        return false;
    }

    private static bool BeforeRemoval() => !CallFrame.Skips(GameEffects.Removals);

    private static bool BeforeCurrency() => !CallFrame.Skips(GameEffects.Currency);

    private static bool BeforeInventory() => !CallFrame.Skips(GameEffects.Inventory);
}

/// <summary>
/// What a replay gets in place of something it would have spawned
/// </summary>
internal static class StandIns
{
    private static readonly List<GameObject> Made = new();

    private static GameObject holder;

    internal static GameObject Make(GameObject original, Vector3 position, Quaternion rotation)
    {
        if (!original) return null;

        if (!holder)
        {
            holder = new GameObject("StarlightStandIns");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
        }

        var made = Object.Instantiate(original, position, rotation, holder.transform);

        Made.Add(made);
        return made;
    }

    internal static bool Contains(GameObject candidate) => Made.Count > 0 && candidate && candidate.transform.IsChildOf(holder.transform);

    internal static void Clear()
    {
        if (Made.Count == 0) return;

        foreach (var made in Made)
        {
            if (made) Object.Destroy(made);
        }

        Made.Clear();
    }
}