using BondedCompanion.Core;
using BondedCompanion.Gear;
using BondedCompanion.UI;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>A pet's barding counts as its armour. Players override this method, so only creatures come here.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.GetBodyArmor))]
[Feature(Features.Gear)]
internal static class Character_GetBodyArmor_Patch
{
    private static void Postfix(Character __instance, ref float __result)
    {
        ZNetView nview = __instance.m_nview;
        if (nview != null && nview.IsValid())
        {
            __result += PetGear.Armour(nview.GetZDO());
        }
    }
}

/// <summary>While the pet screen is open, Escape closes it instead of opening the game menu.</summary>
[HarmonyPatch(typeof(Menu), nameof(Menu.Update))]
[Feature(Features.PetScreen)]
internal static class Menu_Update_Patch
{
    private static bool Prefix()
    {
        return !PetScreen.HoldsEscape;
    }
}
