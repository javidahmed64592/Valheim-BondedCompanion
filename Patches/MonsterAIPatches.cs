using BondedCompanion.Behaviour;

using BondedCompanion.Core;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Turns a companion's orders into its follow target and patrol point, and runs its fighting brain.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
internal static class MonsterAI_UpdateAI_Patch
{
    private static bool Prefix(MonsterAI __instance, float dt, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("MonsterAI_UpdateAI");

        if (!CompanionBrain.BeforeUpdate(__instance))
        {
            __result = false;
            return false;
        }

        // A companion's own fighting brain runs in place of vanilla's.
        return !(SafePatcher.IsOn(Features.CombatModes) && CompanionCombat.Drive(__instance, dt, out __result));
    }
}

/// <summary>A companion told to stay or guard holds its spot instead of wandering around it.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IdleMovement))]
internal static class BaseAI_IdleMovement_Patch
{
    private static bool Prefix(BaseAI __instance, float dt)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("BaseAI_IdleMovement");

        return CompanionBrain.BeforeIdleMovement(__instance, dt);
    }
}

/// <summary>A following companion leaves room for its size between it and its owner.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.Follow))]
internal static class BaseAI_Follow_Patch
{
    private static bool Prefix(BaseAI __instance, UnityEngine.GameObject go, float dt)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("BaseAI_Follow");

        return CompanionBrain.BeforeFollow(__instance, go, dt);
    }
}

/// <summary>Notes wild creatures going for the local player or a companion; a ridden companion picks no target.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateTarget))]
[Feature(Features.CombatModes)]
internal static class MonsterAI_UpdateTarget_Patch
{
    private static void Postfix(MonsterAI __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("MonsterAI_UpdateTarget");

        CombatModes.AfterUpdateTarget(__instance);
    }
}

/// <summary>A companion stops at the water's edge instead of wading in deeper than it can stand.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.MoveTowards))]
[Feature(Features.Water)]
internal static class BaseAI_MoveTowards_Patch
{
    private static void Postfix(BaseAI __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("BaseAI_MoveTowards");

        WaterAvoidance.AfterMoveTowards(__instance);
    }
}
