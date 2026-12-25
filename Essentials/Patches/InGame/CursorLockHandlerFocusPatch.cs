using Il2CppMonomiPark.SlimeRancher.UI;

namespace Starlight.Patches.InGame;

[HarmonyPatch(typeof(CursorLockHandler), "OnApplicationFocus")]
internal static class CursorLockHandlerFocusPatch
{
    internal static bool Prefix(bool hasFocus) => !hasFocus || !(MenuEUtil.isAnyMenuOpen || MenuEUtil.isAnyPopUpOpen);
}