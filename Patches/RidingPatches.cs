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
        using SlowCalls.Timer timer = SlowCalls.Time("Sadle_Awake");

        RideControls.AfterAwake(__instance);
    }
}

/// <summary>Getting on, the rider is told that Space jumps (or charges, on a lox) and E gets them off.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.RPC_RequestRespons))]
[Feature(Features.Riding)]
internal static class Sadle_RPC_RequestRespons_Patch
{
    private static void Postfix(Sadle __instance, bool granted)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Sadle_RPC_RequestRespons");

        RideControls.AfterMounted(__instance, granted);
    }
}

/// <summary>The mount goes where the rider holds the movement keys, instead of latching a speed.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.ApplyControlls))]
[Feature(Features.Riding)]
internal static class Sadle_ApplyControlls_Patch
{
    private static bool Prefix(Sadle __instance, Vector3 moveDir, Vector3 lookDir, bool run, bool autoRun, bool block)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Sadle_ApplyControlls");

        return RideControls.ApplyControls(__instance, moveDir, lookDir, run, autoRun, block);
    }
}

/// <summary>Riding, Space makes the mount jump instead of throwing you off.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
[Feature(Features.Riding)]
internal static class Player_SetControls_RidingPatch
{
    private static void Prefix(Player __instance, ref bool jump, ref bool attack, ref bool attackHold,
        ref bool secondaryAttack, ref bool secondaryAttackHold)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Player_SetControls_Riding");

        RideControls.BeforeSetControls(__instance, ref jump, ref attack, ref attackHold, ref secondaryAttack, ref secondaryAttackHold);
    }
}

/// <summary>Only a pet's owner rides it, and getting on a pet at home takes it along.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.Interact))]
[Feature(Features.Riding)]
internal static class Sadle_Interact_Patch
{
    private static bool Prefix(Sadle __instance, Humanoid character, bool repeat, bool alt, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Sadle_Interact");

        __result = false;
        return RideControls.BeforeMount(__instance, character, repeat, alt);
    }
}

/// <summary>Getting off a follower told to stay or guard leaves it doing so there.</summary>
[HarmonyPatch(typeof(Sadle), nameof(Sadle.OnUseStop))]
[Feature(Features.Riding)]
internal static class Sadle_OnUseStop_Patch
{
    private static void Postfix(Sadle __instance, Player player)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Sadle_OnUseStop");

        RideControls.AfterDismount(__instance, player);
    }
}

/// <summary>A ridden animal its rider isn't steering stands still instead of wandering.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IdleMovement))]
[Feature(Features.Riding)]
internal static class BaseAI_IdleMovement_RidingPatch
{
    private static bool Prefix(BaseAI __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("BaseAI_IdleMovement_Riding");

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
        using SlowCalls.Timer timer = SlowCalls.Time("BaseAI_Follow_Riding");

        return RideControls.BeforeIdle(__instance);
    }
}

/// <summary>While riding, the riding keys show at the bottom right in place of vanilla's combat hints.</summary>
[HarmonyPatch(typeof(KeyHints), "UpdateHints")]
[Feature(Features.Riding)]
internal static class KeyHints_UpdateHints_RidingPatch
{
    private static void Postfix(KeyHints __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("KeyHints_UpdateHints_Riding");

        RideKeyHints.AfterUpdateHints(__instance);
    }
}
