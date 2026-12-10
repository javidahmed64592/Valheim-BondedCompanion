using BondedCompanion.Commands;
using BondedCompanion.Companion;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Each frame for the local player: looks after their companion and reads the command keys.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.Update))]
internal static class Player_Update_Patch
{
    private static void Postfix(Player __instance)
    {
        if (__instance != Player.m_localPlayer)
        {
            return;
        }

        CompanionKeeper.Update(__instance);
        CompanionCommands.Update(__instance);
    }
}

/// <summary>When the local character appears, after logging in or respawning.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
internal static class Player_OnSpawned_Patch
{
    private static void Postfix(Player __instance)
    {
        if (__instance == Player.m_localPlayer)
        {
            CompanionKeeper.OnLocalPlayerSpawned();
        }
    }
}
