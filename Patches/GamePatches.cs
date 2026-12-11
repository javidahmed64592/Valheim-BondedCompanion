using BondedCompanion.Behaviour;
using BondedCompanion.Care;
using BondedCompanion.Companion;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Listens for companions that died for good, so their owner's character forgets them.</summary>
[HarmonyPatch(typeof(Game), nameof(Game.Start))]
internal static class Game_Start_Patch
{
    private static void Postfix()
    {
        ZRoutedRpc.instance.Register<long, string, string>(Injury.DiedRpc, Injury.RPC_Died);
    }
}

/// <summary>Before leaving the world (and saving the character): saves the companion and takes it out of the world.</summary>
[HarmonyPatch(typeof(Game), nameof(Game.Shutdown))]
internal static class Game_Shutdown_Patch
{
    private static void Prefix(Game __instance)
    {
        if (!__instance.m_shuttingDown)
        {
            Bedtime.GetUp();
            CompanionKeeper.OnLogout();
        }
    }
}
