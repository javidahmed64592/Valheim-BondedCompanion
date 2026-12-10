using BondedCompanion.Behaviour;

using BondedCompanion.Core;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Turns a companion's orders into its follow target and patrol point.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
internal static class MonsterAI_UpdateAI_Patch
{
    private static bool Prefix(MonsterAI __instance, ref bool __result)
    {
        if (CompanionBrain.BeforeUpdate(__instance))
        {
            return true;
        }

        __result = false;
        return false;
    }

    private static void Postfix(MonsterAI __instance, float dt, bool __result)
    {
        if (__result)
        {
            CompanionBrain.AfterUpdate(__instance, dt);
        }
    }
}

/// <summary>Applies the companion's combat mode to the target its AI picked.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateTarget))]
[Feature(Features.CombatModes)]
internal static class MonsterAI_UpdateTarget_Patch
{
    private static void Postfix(MonsterAI __instance)
    {
        CombatModes.AfterUpdateTarget(__instance);
    }
}
