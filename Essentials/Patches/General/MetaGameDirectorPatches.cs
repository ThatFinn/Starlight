using System.Reflection;
using Il2CppMonomiPark.SlimeRancher;

namespace Starlight.Patches.General;

[HarmonyPatch(typeof(MetaGameDirector), nameof(MetaGameDirector.ChangeGameActivity))]
internal static class MetaGameDirectorChangeGameActivityPatch
{
    public static bool Prefix()
    {
        if (StarlightEntryPoint.changedUserFolder || ForceLoadMainMenu.HasFlag()) return false;
        return true;
    }
}
[HarmonyPatch]
internal static class MetaGameDirectorSetAchievementProgressPatch
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(MetaGameDirector), nameof(MetaGameDirector.SetAchievementProgress), [typeof(MetaGameDirector.AchievementData), typeof(int)]);
        yield return AccessTools.Method(typeof(MetaGameDirector), nameof(MetaGameDirector.SetAchievementProgress), [typeof(MetaGameDirector.Achievement), typeof(int)]);
    }

    public static bool Prefix()
    {
        if (StarlightEntryPoint.changedUserFolder || ForceLoadMainMenu.HasFlag()) return false;
        return true;
    }
}