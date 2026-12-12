using BondedCompanion.Care;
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
        using SlowCalls.Timer timer = SlowCalls.Time("Tameable_GetHoverText");

        __result = CompanionHoverText.For(__instance, __result);
    }
}

/// <summary>Using a companion pets it rather than toggling following, and only its owner renames it.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.Interact))]
internal static class Tameable_Interact_Patch
{
    private static bool Prefix(Tameable __instance, Humanoid user, bool hold, bool alt, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Tameable_Interact");

        if (CompanionHoverText.BeforeInteract(__instance, user, hold, alt))
        {
            return true;
        }

        __result = true;
        return false;
    }
}

/// <summary>Using food on your pet feeds it, and using pet gear on it puts the gear on.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.UseItem))]
[Feature(Features.Care)]
internal static class Tameable_UseItem_Patch
{
    private static void Postfix(Tameable __instance, Humanoid user, ItemDrop.ItemData item, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Tameable_UseItem");

        if (!__result && Feeding.Feed(__instance, user, item))
        {
            __result = true;
        }

        if (!__result && Gear.PetGear.Equip(__instance, user, item))
        {
            __result = true;
        }
    }
}

/// <summary>Eating makes a companion well fed, heals an injury and grows the bond.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.OnConsumedItem))]
[Feature(Features.Care)]
internal static class Tameable_OnConsumedItem_Patch
{
    private static void Postfix(Tameable __instance, ItemDrop item)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Tameable_OnConsumedItem");

        Feeding.OnAte(__instance, item);
    }
}

/// <summary>An injured companion looks for food on the ground even when it isn't hungry.</summary>
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateConsumeItem))]
[Feature(Features.Care)]
internal static class MonsterAI_UpdateConsumeItem_Patch
{
    private static void Prefix(MonsterAI __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("MonsterAI_UpdateConsumeItem");

        Feeding.BeforeLookForFood(__instance);
    }

    private static void Finalizer()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("MonsterAI_UpdateConsumeItem");

        Feeding.AfterLookForFood();
    }
}

/// <summary>A companion is hungry when it isn't well fed, or injured while its AI looks for food.</summary>
[HarmonyPatch(typeof(Tameable), nameof(Tameable.IsHungry))]
[Feature(Features.Care)]
internal static class Tameable_IsHungry_Patch
{
    private static void Postfix(Tameable __instance, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Tameable_IsHungry");

        __result = Feeding.IsHungry(__instance) ?? __result;
    }
}
