using BondedCompanion.Core;
using BondedCompanion.MainMenu;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>The character select screen shows the character's companion beside them.</summary>
[HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.SetupCharacterPreview))]
[Feature(Features.SelectScreen)]
internal static class FejdStartup_SetupCharacterPreview_Patch
{
    private static void Postfix(FejdStartup __instance)
    {
        MenuPreview.AfterSetupPreview(__instance);
    }
}

/// <summary>The companion goes with the character preview.</summary>
[HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.ClearCharacterPreview))]
[Feature(Features.SelectScreen)]
internal static class FejdStartup_ClearCharacterPreview_Patch
{
    private static void Postfix()
    {
        MenuPreview.Clear();
    }
}

/// <summary>Each world in the list names the character's pets at home there.</summary>
[HarmonyPatch(typeof(FejdStartup), nameof(FejdStartup.UpdateWorldList))]
[Feature(Features.SelectScreen)]
internal static class FejdStartup_UpdateWorldList_Patch
{
    private static void Postfix(FejdStartup __instance)
    {
        MenuPreview.AfterUpdateWorldList(__instance);
    }
}
