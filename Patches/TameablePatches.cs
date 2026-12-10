using BondedCompanion.Behaviour;
using BondedCompanion.Core;
using BondedCompanion.UI;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>A companion's hover text shows its orders or owner; a tame you could bond with shows the key.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText))]
[Feature(Features.HoverText)]
internal static class Tameable_GetHoverText_Patch
{
    private static void Postfix(Tameable __instance, ref string __result)
    {
        __result = CompanionHoverText.For(__instance, __result);
    }
}

/// <summary>Using a companion pets it rather than toggling following, and only its owner renames it.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.Interact))]
internal static class Tameable_Interact_Patch
{
    private static bool Prefix(Tameable __instance, Humanoid user, bool hold, bool alt, ref bool __result)
    {
        if (CompanionHoverText.BeforeInteract(__instance, user, hold, alt))
        {
            return true;
        }

        __result = true;
        return false;
    }
}

/// <summary>Using food on your companion feeds it.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.UseItem))]
[Feature(Features.Injury)]
internal static class Tameable_UseItem_Patch
{
    private static void Postfix(Tameable __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
    {
        if (!__result && Injury.Feed(__instance, user, item))
        {
            __result = true;
        }
    }
}

/// <summary>Food heals an injured companion.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.OnConsumedItem))]
[Feature(Features.Injury)]
internal static class Tameable_OnConsumedItem_Patch
{
    private static void Postfix(Tameable __instance)
    {
        Injury.OnAte(__instance);
    }
}
