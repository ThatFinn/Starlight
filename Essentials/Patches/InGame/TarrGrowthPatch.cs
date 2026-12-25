using Il2CppMonomiPark.SlimeRancher.DataModel;
using Il2CppMonomiPark.SlimeRancher.Slime;
using Starlight.Commands;

namespace Starlight.Patches.InGame;

/// <summary>
/// Takes a spawned tarr growth out of the save once it bursts, however that happened
/// </summary>
[HarmonyPatch(typeof(TarrGrowthController), nameof(TarrGrowthController.ImmediateReachedTarget))]
internal static class TarrGrowthBurstPatch
{
    public static void Prefix(TarrGrowthController __instance)
    {
        try
        {
            KillCommand.ForgetGrowth(__instance);
        }
        catch (Exception ex)
        {
            LogError("Failed to take a tarr growth out of the save", ex);
        }
    }
}

[HarmonyPatch(typeof(MaybeCullOnReenable), nameof(MaybeCullOnReenable.SetModel))]
internal static class CullWithoutSlimePatch
{
    public static bool Prefix(ActorModel model) => model == null || model.TryCast<SlimeModel>() != null;
}