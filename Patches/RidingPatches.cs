using BondedCompanion.Core;
using BondedCompanion.Riding;

using HarmonyLib;

using UnityEngine;

namespace BondedCompanion.Patches;

/// <summary>A saddle listens for its rider's jumps.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.Awake))]
[Feature(Features.Riding)]
internal static class Sadle_Awake_Patch
{
    private static void Postfix(Sadle __instance)
    {
        RideControls.AfterAwake(__instance);
    }
}

/// <summary>Getting on, the rider is told that Space jumps and crouch gets them off.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.RPC_RequestRespons))]
[Feature(Features.Riding)]
internal static class Sadle_RPC_RequestRespons_Patch
{
    private static void Postfix(bool granted)
    {
        RideControls.AfterMounted(granted);
    }
}

/// <summary>The mount goes where the rider holds the movement keys, instead of latching a speed.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.ApplyControlls))]
[Feature(Features.Riding)]
internal static class Sadle_ApplyControlls_Patch
{
    private static bool Prefix(Sadle __instance, Vector3 moveDir, Vector3 lookDir, bool run, bool block)
    {
        return RideControls.ApplyControls(__instance, moveDir, lookDir, run, block);
    }
}

/// <summary>Riding, Space makes the mount jump and crouch gets you off.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
[Feature(Features.Riding)]
internal static class Player_SetControls_RidingPatch
{
    private static void Prefix(Player __instance, ref bool jump, ref bool crouch)
    {
        RideControls.BeforeSetControls(__instance, ref jump, ref crouch);
    }
}

/// <summary>A ridden animal its rider isn't steering stands still instead of wandering.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IdleMovement))]
[Feature(Features.Riding)]
internal static class BaseAI_IdleMovement_RidingPatch
{
    private static bool Prefix(BaseAI __instance)
    {
        return RideControls.BeforeIdle(__instance);
    }
}

/// <summary>A ridden animal its rider isn't steering doesn't walk after anyone.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.Follow))]
[Feature(Features.Riding)]
internal static class BaseAI_Follow_RidingPatch
{
    private static bool Prefix(BaseAI __instance)
    {
        return RideControls.BeforeIdle(__instance);
    }
}
