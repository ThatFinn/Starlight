using System.Linq;
using System.Reflection;
using Il2CppMonomiPark.SlimeRancher.Platform;

namespace Starlight.Patches.General;

[HarmonyPatch]
internal static class SteamMetaGamePlatformPatch
{
    private static readonly string[] Methods =
    [
        nameof(SteamMetaGamePlatform.LoadAchievementProgress),
        nameof(SteamMetaGamePlatform.Grant),
        nameof(SteamMetaGamePlatform.UpdateGameActivity),
        nameof(SteamMetaGamePlatform.ClearAchievements)
    ];

    internal static IEnumerable<MethodBase> TargetMethods() =>
        Methods.Select(name => (MethodBase)AccessTools.Method(typeof(SteamMetaGamePlatform), name)).Where(method => method != null);

    internal static bool Prefix() => SteamEUtil.IsStarted() || SteamEUtil.IsOtherPlatform();
}