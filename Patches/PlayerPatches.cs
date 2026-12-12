using BondedCompanion.Care;
using BondedCompanion.Commands;
using BondedCompanion.Companion;

using BondedCompanion.Core;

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

        SlowCalls.EndFrame();
        using (SlowCalls.Time("CompanionKeeper"))
        {
            CompanionKeeper.Update(__instance);
        }

        using (SlowCalls.Time("Commands"))
        {
            CompanionCommands.Update(__instance);
        }

        using (SlowCalls.Time("PetScreen"))
        {
            UI.PetScreen.Update(__instance);
        }

        using (SlowCalls.Time("TrinketLight"))
        {
            Gear.TrinketLight.Update();
        }

        using (SlowCalls.Time("RolePerks"))
        {
            Roles.RolePerks.Update(__instance);
        }

        using (SlowCalls.Time("Pouch"))
        {
            Roles.Pouch.Update();
        }

        using (SlowCalls.Time("PetFinder"))
        {
            UI.PetFinder.Tick();
        }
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

/// <summary>Lying down in a bed sends the companion to its own bed.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.AttachStart))]
[Feature(Features.Care)]
internal static class Player_AttachStart_Patch
{
    private static void Postfix(Player __instance, bool isBed)
    {
        if (isBed && __instance == Player.m_localPlayer)
        {
            Bedtime.OnLayDown(__instance);
        }
    }
}

/// <summary>Waking up in the morning: the companion wakes rested too, and gets up.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.SetSleeping))]
[Feature(Features.Care)]
internal static class Player_SetSleeping_Patch
{
    private static void Prefix(Player __instance, bool sleep, out bool __state)
    {
        __state = __instance.m_sleeping && !sleep;
    }

    private static void Postfix(Player __instance, bool __state)
    {
        if (__state && __instance == Player.m_localPlayer)
        {
            Bedtime.OnWake(__instance);
        }
    }
}

/// <summary>Getting out of bed without sleeping: the companion gets up too.</summary>
[HarmonyPatch(typeof(Player), nameof(Player.AttachStop))]
[Feature(Features.Care)]
internal static class Player_AttachStop_Patch
{
    private static void Postfix(Player __instance)
    {
        if (__instance == Player.m_localPlayer && !__instance.IsAttached())
        {
            Bedtime.GetUp();
        }
    }
}
