using BondedCompanion.Core;
using BondedCompanion.Taming;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>A baby born to one of your pets is marked to bond with you when it grows up.</summary>
[HarmonyPatch(typeof(Procreation), nameof(Procreation.Procreate))]
[Feature(Features.Babies)]
internal static class Procreation_Procreate_Patch
{
    private static void Prefix(Procreation __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Procreation_Procreate");

        Breeding.BeforeProcreate(__instance);
    }

    private static void Postfix()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Procreation_Procreate");

        Breeding.AfterProcreate();
    }
}

/// <summary>An egg laid by one of your pets passes its mark to the hatchling.</summary>
[HarmonyPatch(typeof(EggGrow), nameof(EggGrow.GrowUpdate))]
[Feature(Features.Babies)]
internal static class EggGrow_GrowUpdate_Patch
{
    private static void Prefix(EggGrow __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("EggGrow_GrowUpdate");

        Breeding.BeforeEggGrow(__instance);
    }

    private static void Postfix()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("EggGrow_GrowUpdate");

        Breeding.AfterEggGrow();
    }
}

/// <summary>A marked baby passes its mark to the adult it grows into.</summary>
[HarmonyPatch(typeof(Growup), nameof(Growup.GrowUpdate))]
[Feature(Features.Babies)]
internal static class Growup_GrowUpdate_Patch
{
    private static void Prefix(Growup __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Growup_GrowUpdate");

        Breeding.BeforeGrowUpdate(__instance);
    }

    private static void Postfix()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Growup_GrowUpdate");

        Breeding.AfterGrowUpdate();
    }
}

/// <summary>A young tame's hover text shows how far it's grown, and whether it'll bond to you.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.GetHoverText))]
[Feature(Features.Babies)]
internal static class Character_GetHoverText_Patch
{
    private static void Postfix(Character __instance, ref string __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_GetHoverText");

        __result = Breeding.HoverText(__instance, __result);
    }
}
