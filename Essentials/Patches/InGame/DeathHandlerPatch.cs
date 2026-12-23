using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Damage;

namespace Starlight.Patches.InGame;

/// <summary>
/// Gives damage without a source one, the game throws for it for some reason
/// </summary>
[HarmonyPatch(typeof(DeathHandler), nameof(DeathHandler.Kill))]
internal static class DeathHandlerPatch
{
    private const string SlimeAttack = "SlimeAttack";

    private static DamageSourceDefinition slimeAttack;

    [HarmonyPriority(Priority.First)]
    public static void Prefix(ref Damage damage)
    {
        damage ??= new Damage();

        if (damage.DamageSource) return;

        if (!slimeAttack) slimeAttack = Resources.FindObjectsOfTypeAll<DamageSourceDefinition>().FirstOrDefault(source => source.name == SlimeAttack);

        damage.DamageSource = slimeAttack ? slimeAttack : killDamage.DamageSource;
    }
}