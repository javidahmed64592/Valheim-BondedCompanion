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
}

/// <summary>A companion told to stay or guard holds its spot instead of wandering around it.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IdleMovement))]
internal static class BaseAI_IdleMovement_Patch
{
    private static bool Prefix(BaseAI __instance, float dt)
    {
        return CompanionBrain.BeforeIdleMovement(__instance, dt);
    }
}

/// <summary>A following companion leaves room for its size between it and its owner.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.Follow))]
internal static class BaseAI_Follow_Patch
{
    private static bool Prefix(BaseAI __instance, UnityEngine.GameObject go, float dt)
    {
        return CompanionBrain.BeforeFollow(__instance, go, dt);
    }
}

/// <summary>Applies the companion's combat mode to the target its AI picked.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateTarget))]
[Feature(Features.CombatModes)]
internal static class MonsterAI_UpdateTarget_Patch
{
    private static void Postfix(MonsterAI __instance, ref bool canHearTarget, ref bool canSeeTarget)
    {
        CombatModes.AfterUpdateTarget(__instance, ref canHearTarget, ref canSeeTarget);
    }
}
