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

/// <summary>A hungry wild animal goes for food near it straight away, instead of backing away from a player it can see.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
[Feature(Features.Taming)]
internal static class MonsterAI_UpdateAI_GoForFood_Patch
{
    private static void Prefix(MonsterAI __instance, out bool __state)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("GoForFood");

        __state = GoForFood.Before(__instance);
    }

    private static void Postfix(MonsterAI __instance, bool __state)
    {
        GoForFood.After(__instance, __state);
    }
}

/// <summary>A thin bond bar under the health bar above each of your pets.</summary>
[HarmonyPatch(typeof(EnemyHud), nameof(EnemyHud.LateUpdate))]
[Feature(Features.PetScreen)]
internal static class EnemyHud_LateUpdate_BondBar_Patch
{
    private static void Postfix(EnemyHud __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("BondBars");

        UI.BondBars.AfterEnemyHud(__instance);
    }
}
