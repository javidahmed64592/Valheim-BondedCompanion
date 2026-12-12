using BondedCompanion.Care;
using BondedCompanion.Core;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>Holds the Comforted effect's timer inside a HomeBubble.</summary>
[HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.UpdateStatusEffect))]
[Feature(Features.Care)]
internal static class SE_Stats_UpdateStatusEffect_Patch
{
    private static void Postfix(SE_Stats __instance, float dt)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("SE_Stats_UpdateStatusEffect");

        Petting.AfterUpdateEffect(__instance, dt);
    }
}
