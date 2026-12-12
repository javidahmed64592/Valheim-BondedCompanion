using BondedCompanion.Core;
using BondedCompanion.Taming;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Taming goes on at half speed while hungry, and twice as fast with a follower of the same kind nearby.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.TamingUpdate))]
[Feature(Features.Taming)]
internal static class Tameable_TamingUpdate_Patch
{
    private static bool Prefix(Tameable __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Tameable_TamingUpdate");

        return TameProgress.BeforeTamingUpdate(__instance);
    }
}

/// <summary>A bar above each animal being tamed nearby.</summary>
[HarmonyPatch(typeof(EnemyHud), nameof(EnemyHud.LateUpdate))]
[Feature(Features.Taming)]
internal static class EnemyHud_LateUpdate_Patch
{
    private static void Postfix(EnemyHud __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("TamingBars");

        TamingBars.AfterEnemyHud(__instance);
    }
}
