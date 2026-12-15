using Il2CppMonomiPark.SlimeRancher.Input;
using Starlight.Managers;

namespace Starlight.Patches.General;

[HarmonyPatch(typeof(InputDeviceTracker), nameof(InputDeviceTracker.SetInputDevice))]
internal static class InputDeviceTrackerPatch
{
    internal static void Postfix(InputDeviceTracker __instance) => StarlightInputDeviceManager.Share(__instance);
}