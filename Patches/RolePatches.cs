using BondedCompanion.Core;
using BondedCompanion.Roles;

using HarmonyLib;

using UnityEngine;

namespace BondedCompanion.Patches;

/// <summary>A hunter hits creatures harder; a guardian takes a share of the hits on its owner.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
[Feature(Features.Roles)]
internal static class Character_ApplyDamage_RolePatch
{
    private static void Prefix(Character __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_ApplyDamage_Role");

        RolePerks.BeforeApplyDamage(__instance, hit);
    }
}

/// <summary>What a hunter kills drops at its owner's feet.</summary>
[HarmonyPatch(typeof(CharacterDrop), nameof(CharacterDrop.OnDeath))]
[Feature(Features.Roles)]
internal static class CharacterDrop_OnDeath_Patch
{
    private static void Prefix(CharacterDrop __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("CharacterDrop_OnDeath");

        RolePerks.BeforeDrop(__instance);
    }

    private static void Finalizer()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("CharacterDrop_OnDeath");

        RolePerks.AfterDrop();
    }
}

/// <summary>Creatures with a ragdoll drop their loot when it vanishes, so the ragdoll remembers the hunter's owner.</summary>
[HarmonyPatch(typeof(Ragdoll), nameof(Ragdoll.Setup))]
[Feature(Features.Roles)]
internal static class Ragdoll_Setup_Patch
{
    private static void Postfix(Ragdoll __instance, CharacterDrop characterDrop)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Ragdoll_Setup");

        RolePerks.AfterRagdollSetup(__instance, characterDrop);
    }
}

[HarmonyPatch(typeof(Ragdoll), nameof(Ragdoll.SpawnLoot))]
[Feature(Features.Roles)]
internal static class Ragdoll_SpawnLoot_Patch
{
    private static void Prefix(Ragdoll __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Ragdoll_SpawnLoot");

        RolePerks.BeforeRagdollLoot(__instance);
    }

    private static void Finalizer()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Ragdoll_SpawnLoot");

        RolePerks.AfterDrop();
    }
}

[HarmonyPatch(typeof(CharacterDrop), nameof(CharacterDrop.DropItems))]
[Feature(Features.Roles)]
internal static class CharacterDrop_DropItems_Patch
{
    private static void Prefix(ref Vector3 centerPos)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("CharacterDrop_DropItems");

        RolePerks.RedirectDrop(ref centerPos);
    }
}

/// <summary>A forager nearby may find one more of what its owner picks.</summary>
[HarmonyPatch(typeof(Pickable), nameof(Pickable.Interact))]
[Feature(Features.Roles)]
internal static class Pickable_Interact_Patch
{
    private static void Prefix(Pickable __instance, Humanoid character, out bool __state)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Pickable_Interact");

        __state = RolePerks.CanPick(__instance, character);
    }

    private static void Postfix(Pickable __instance, Humanoid character, bool __state)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Pickable_Interact");

        if (__state)
        {
            RolePerks.AfterPick(__instance, (Player)character);
        }
    }
}

/// <summary>A pet's pouch stays open while the pet keeps its following distance, beyond vanilla's 4 metres.</summary>
[HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Update))]
[Feature(Features.Roles)]
internal static class InventoryGui_Update_Patch
{
    private static void Prefix(InventoryGui __instance, out float __state)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("InventoryGui_Update");

        __state = __instance.m_autoCloseDistance;
        __instance.m_autoCloseDistance = Pouch.CloseDistance(__instance.m_currentContainer, __state);
    }

    private static void Finalizer(InventoryGui __instance, float __state)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("InventoryGui_Update");

        __instance.m_autoCloseDistance = __state;
    }
}
