using BondedCompanion.Behaviour;
using BondedCompanion.Care;
using BondedCompanion.Companion;

using BondedCompanion.Core;

using HarmonyLib;

namespace BondedCompanion.Patches;

/// <summary>A companion at 0 health is injured instead of dying, unless the world makes death permanent.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.CheckDeath))]
[Feature(Features.Injury)]
internal static class Character_CheckDeath_Patch
{
    private static bool Prefix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_CheckDeath");

        return Injury.BeforeCheckDeath(__instance);
    }
}

/// <summary>A companion that died for good: its owner's character forgets it.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
internal static class Character_OnDeath_Patch
{
    private static void Prefix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_OnDeath");

        Injury.OnDeath(__instance);
    }
}

/// <summary>A kill made together grows the bond.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
[Feature(Features.Care)]
internal static class Character_OnDeath_BondPatch
{
    private static void Prefix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_OnDeath_Bond");

        Bond.OnDeath(__instance);
    }
}

/// <summary>A hunter at home remembers where its kills fell, to fetch what they drop.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
[Feature(Features.Roles)]
internal static class Character_OnDeath_HomeJobsPatch
{
    private static void Prefix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_OnDeath_HomeJobs");

        Roles.HomeJobs.OnDeath(__instance);
    }
}

/// <summary>A companion's maximum health grows with its food and bond.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.SetupMaxHealth))]
[Feature(Features.Care)]
internal static class Character_SetupMaxHealth_Patch
{
    private static void Postfix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_SetupMaxHealth");

        CompanionCare.AfterSetupMaxHealth(__instance);
    }
}

/// <summary>A rested companion takes less damage, and a hit doubled for a stagger is halved back.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
[Feature(Features.Care)]
internal static class Character_ApplyDamage_CarePatch
{
    /// <summary>Before barding (Gear), as vanilla multiplies a hit before armour.</summary>
    [HarmonyPriority(Priority.High)]
    private static void Prefix(Character __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_ApplyDamage_Care");

        Toughness.BeforeApplyDamage(__instance, hit);
        ZDO zdo = __instance.m_nview != null ? __instance.m_nview.GetZDO() : null;
        if (zdo != null && CompanionZdo.IsCompanion(zdo))
        {
            hit.ApplyModifier(CompanionCare.DamageTakenFactor(zdo));
        }
    }
}

/// <summary>A companion can't be sneak attacked and isn't hurt double while staggered, as a player isn't.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.RPC_Damage))]
[Feature(Features.Care)]
internal static class Character_RPC_Damage_ToughnessPatch
{
    private static void Prefix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_RPC_Damage_Toughness");

        Toughness.BeforeDamage(__instance);
    }

    private static void Postfix()
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_RPC_Damage_Toughness");

        Toughness.AfterDamage();
    }
}

/// <summary>A companion hits harder as the bond grows, and when rested.</summary>
[HarmonyPatch(typeof(SEMan), nameof(SEMan.ModifyAttack))]
[Feature(Features.Care)]
internal static class SEMan_ModifyAttack_Patch
{
    private static void Postfix(SEMan __instance, ref HitData hitData)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("SEMan_ModifyAttack");

        Character character = __instance.m_character;
        ZDO zdo = character != null && character.m_nview != null ? character.m_nview.GetZDO() : null;
        if (zdo != null && CompanionZdo.IsCompanion(zdo))
        {
            hitData.m_damage.Modify(CompanionCare.DamageFactor(zdo));
        }
    }
}

/// <summary>An injured companion takes no damage.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
[Feature(Features.Injury)]
internal static class Character_ApplyDamage_InjuryPatch
{
    private static bool Prefix(Character __instance)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_ApplyDamage_Injury");

        return !Injury.IsInjured(__instance);
    }
}

/// <summary>Remembers what attacked the player or their companion, for the Defensive combat mode.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
[Feature(Features.CombatModes)]
internal static class Character_ApplyDamage_ThreatPatch
{
    private static void Prefix(Character __instance, HitData hit)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_ApplyDamage_Threat");

        CombatModes.OnDamaged(__instance, hit);
    }
}

/// <summary>An injured companion moves slower.</summary>
[HarmonyPatch(typeof(Character), nameof(Character.GetJogSpeedFactor))]
[Feature(Features.Injury)]
internal static class Character_GetJogSpeedFactor_Patch
{
    private static void Postfix(Character __instance, ref float __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_GetJogSpeedFactor");

        __result *= Injury.SpeedFactor(__instance);
    }
}

[HarmonyPatch(typeof(Character), nameof(Character.GetRunSpeedFactor))]
[Feature(Features.Injury)]
internal static class Character_GetRunSpeedFactor_Patch
{
    private static void Postfix(Character __instance, ref float __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("Character_GetRunSpeedFactor");

        __result *= Injury.SpeedFactor(__instance);
    }
}

/// <summary>Nothing treats an injured companion as an enemy, so nothing attacks it and it attacks nothing.</summary>
[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IsEnemy), typeof(Character), typeof(Character))]
[Feature(Features.Injury)]
internal static class BaseAI_IsEnemy_Patch
{
    private static void Postfix(Character a, Character b, ref bool __result)
    {
        using SlowCalls.Timer timer = SlowCalls.Time("BaseAI_IsEnemy");

        if (__result && (Injury.IsInjured(a) || Injury.IsInjured(b)))
        {
            __result = false;
        }
    }
}
