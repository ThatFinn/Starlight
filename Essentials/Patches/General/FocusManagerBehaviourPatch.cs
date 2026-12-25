using Il2CppMonomiPark.SlimeRancher.UI.Framework.Interaction.Focus;
using UnityEngine.InputSystem;

namespace Starlight.Patches.General;

[HarmonyPatch(typeof(FocusManagerBehaviour), nameof(FocusManagerBehaviour.TryStealInputActions))]
internal static class FocusManagerBehaviourPatch
{
    internal static void Postfix(FocusManagerBehaviour __instance)
    {
        Follow(__instance._moveAction);
        Follow(__instance._submitAction);
        Follow(__instance._cancelAction);
    }

    private static void Follow(InputAction action)
    {
        if (action == null || action.enabled) return;

        var map = action.actionMap;

        if (map != null && map.enabled) action.Enable();
    }
}