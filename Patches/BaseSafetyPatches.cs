using BondedCompanion.Behaviour;
using BondedCompanion.Core;

using HarmonyLib;

using UnityEngine;

namespace BondedCompanion.Patches;

/// <summary>A tame's hits do no damage to player-built pieces.</summary>
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.RPC_Damage))]
[Feature(Features.BaseSafety)]
internal static class WearNTear_RPC_Damage_Patch
{
    private static bool Prefix(WearNTear __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("WearNTear_RPC_Damage");

        return !BaseSafety.IsTameHitOnBuilt(__instance.m_piece, hit);
    }
}

/// <summary>A tame's hits do no damage to crops and other destructible things a player placed.</summary>
[HarmonyPatch(typeof(Destructible), nameof(Destructible.RPC_Damage))]
[Feature(Features.BaseSafety)]
internal static class Destructible_RPC_Damage_Patch
{
    private static bool Prefix(Destructible __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Destructible_RPC_Damage");

        return !BaseSafety.IsTameHitOnBuilt(__instance.GetComponent<Piece>(), hit);
    }
}

/// <summary>The flames of a player's hearth, campfire or brazier don't burn tames.</summary>
[HarmonyPatch(typeof(Aoe), nameof(Aoe.ShouldHit))]
[Feature(Features.BaseSafety)]
internal static class Aoe_ShouldHit_Patch
{
    private static void Postfix(Aoe __instance, Collider collider, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Aoe_ShouldHit");

        if (__result && BaseSafety.IsBuiltFireOnTame(__instance, collider))
        {
            __result = false;
        }
    }
}

/// <summary>
/// The butcher's knife does nothing to pets and their babies. This runs in the game of the player who swings it, the
/// only one that knows the weapon: the hit it sends on doesn't say.
/// </summary>
[HarmonyPatch(typeof(Character), nameof(Character.Damage))]
[Feature(Features.BaseSafety)]
internal static class Character_Damage_Patch
{
    private static bool Prefix(Character __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_Damage");

        return !BaseSafety.IsButcheringPet(__instance, hit);
    }
}
