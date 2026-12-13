using BondedCompanion.Companion;
using BondedCompanion.Core;
using BondedCompanion.Gear;
using BondedCompanion.UI;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>
/// A pet's barding is its armour, and resists its biome's damage. Vanilla only applies body armour to players, so
/// both are applied here, the resistance first as vanilla does.
/// </summary>
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
[Feature(Features.Gear)]
internal static class Character_ApplyDamage_GearPatch
{
    private static void Prefix(Character __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_ApplyDamage_Gear");

        ZNetView nview = __instance.m_nview;
        if (!__instance.IsPlayer() && nview != null && nview.IsValid() && CompanionZdo.IsCompanion(nview.GetZDO()))
        {
            if (hit.GetAttacker() != null && hit.GetTotalDamage() > 0f)
            {
                PetCharms.AddAdrenaline(__instance, 1f);
            }

            PetGear.Resist(nview.GetZDO(), hit);
            float armour = PetGear.Armour(nview.GetZDO()) + PetCharms.ExtraArmour(__instance);
            if (armour > 0f)
            {
                hit.ApplyArmor(armour);
            }
        }
    }
}

/// <summary>
/// A pet's hits give it adrenaline for the trinket it wears as its charm. Vanilla's Character.AddAdrenaline does nothing
/// for creatures (Player overrides it), so this prefix only ever sees creatures.
/// </summary>
[HarmonyPatch(typeof(Character), nameof(Character.AddAdrenaline))]
[Feature(Features.Gear)]
internal static class Character_AddAdrenaline_CharmPatch
{
    private static void Prefix(Character __instance, float v)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_AddAdrenaline_Charm");

        if (!__instance.IsPlayer())
        {
            PetCharms.AddAdrenaline(__instance, v);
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
        using SlowCalls.Timer timer = SlowCalls.Time("Menu_Update");

        return !PetScreen.HoldsEscape;
    }
}

/// <summary>Item tooltips say who can wear pet gear, your trinkets and helmets with a light: your pets, or you and your pets.</summary>
[HarmonyPatch(
    typeof(ItemDrop.ItemData),
    nameof(ItemDrop.ItemData.GetTooltip),
    [typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool)])]
[Feature(Features.Gear)]
internal static class ItemData_GetTooltip_WhoWearsPatch
{
    private static void Postfix(ItemDrop.ItemData item, ref string __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("ItemData_GetTooltip_WhoWears");

        string line = WhoWears.Line(item);
        if (line.Length > 0)
        {
            __result = __result.TrimEnd('\n') + "\n\n" + line;
        }
    }
}
