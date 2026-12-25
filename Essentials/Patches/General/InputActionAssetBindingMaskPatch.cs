using Starlight.Managers;
using UnityEngine.InputSystem;

namespace Starlight.Patches.General;

[HarmonyPatch(typeof(InputActionAsset), nameof(InputActionAsset.bindingMask), MethodType.Setter)]
internal static class InputActionAssetBindingMaskPatch
{
    internal static bool Prefix(InputActionAsset __instance) => !StarlightInputDeviceManager.BlocksMask(__instance);
}