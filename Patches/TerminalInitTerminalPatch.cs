using BondedCompanion.Commands;

using BondedCompanion.Core;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Adds /companion and /pet after the game sets up its own commands.</summary>
[HarmonyPatch(typeof(Terminal), nameof(Terminal.InitTerminal))]
[Feature(Features.ChatCommands)]
internal static class Terminal_InitTerminal_Patch
{
    private static void Postfix()
    {
        CompanionCommands.RegisterChatCommands();
    }
}
