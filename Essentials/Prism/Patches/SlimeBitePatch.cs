using Starlight.Prism.Creators;
using Starlight.Storage;

namespace Starlight.Prism.Patches;

/// <summary>
/// Makes one bite enough for the slimes in a custom diet
/// </summary>
/// <remarks>
/// A bite does 20 damage and the food only counts as eaten when it is killed;
/// Example: Tarr slimes have 60 health, so they would not be properly eaten
/// </remarks>
[PrismPatch]
[HarmonyPatch(typeof(SlimeEat), nameof(SlimeEat.DoDamage))]
internal static class SlimeBitePatch
{
    public static void Prefix(SlimeEat __instance, GameObject other, out int __state)
    {
        __state = __instance.DamagePerAttack;

        try
        {
            if (!other || !__instance.SlimeDefinition) return;

            var health = other.GetComponent<SlimeHealth>();
            if (!health || health.GetCurrHealth() <= __state) return;

            var food = other.GetComponent<IdentifiableActor>()?.identType;
            if (!food || !PrismSlimeDietCreatorV02.IsCustomFood(__instance.SlimeDefinition, food!)) return;

            __instance.DamagePerAttack = health.GetCurrHealth();
        }
        catch (Exception ex)
        {
            LogError("Prism: Failed to make a slime eat its custom food", ex);
        }
    }

    public static void Finalizer(SlimeEat __instance, int __state) => __instance.DamagePerAttack = __state;
}