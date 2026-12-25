using System.Collections;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppMonomiPark.SlimeRancher.UI.MainMenu;
using UnityEngine.InputSystem;

namespace Starlight.Patches.MainMenu;

internal static class PlatformEngagementPromptPatch
{
    [HarmonyPatch(typeof(PlatformEngagementPrompt), nameof(PlatformEngagementPrompt.Start))]
    internal static class StartPatch
    {
        internal static void Postfix(PlatformEngagementPrompt __instance)
        {
            if (ForceLoadMainMenu.HasFlag()) StartCoroutine(Load(__instance));
        }

        private static IEnumerator Load(PlatformEngagementPrompt prompt)
        {
            yield return new WaitForSecondsRealtime(5f);

            if (prompt && prompt.gameObject.activeInHierarchy) prompt.LoadSceneGroup();
        }
    }

    [HarmonyPatch(typeof(PlatformEngagementPrompt), nameof(PlatformEngagementPrompt.Onloaded))]
    internal static class OnloadedPatch
    {
        internal static void Postfix(PlatformEngagementPrompt __instance)
        {
            if (__instance.EngagementPromptTextUI) __instance.EngagementPromptTextUI.SetActive(false);
            if (__instance.InteractionPrompt) __instance.InteractionPrompt.SetActive(false);

            __instance.StartupClick = null;

            ExecuteInTicks(() =>
            {
                try { AnswerLogo(); }
                catch (Exception e) { LogError(e); }

                if (__instance) __instance.OnInteract(new InputAction.CallbackContext());
            }, 1);
        }

        private static void AnswerLogo()
        {
            var logo = Object.FindObjectOfType<CompanyLogoScene>(true);

            if (!logo || !logo.EventSystem || !logo.EventSystem.activeSelf) return;

            if (logo.isActiveAndEnabled) logo.OnInteract(new InputAction.CallbackContext());
            else logo.EventSystem.SetActive(false);
        }
    }
}