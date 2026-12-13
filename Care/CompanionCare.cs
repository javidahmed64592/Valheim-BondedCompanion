using System.Collections.Generic;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// Applies the companion's care to it, on whichever client simulates it: extra maximum health and healing from food,
/// petting and rest, extra damage and protection from rest, and the bond's growth from time together.
/// </summary>
internal static class CompanionCare
{
    private const float TickInterval = 1f;

    /// <summary>Lying on its bed, a companion heals this many times as fast.</summary>
    private const float RestingRegen = 5f;

    private static readonly Dictionary<ZDOID, float> LastTick = [];

    /// <summary>Each AI update of a companion simulated here; does the work once a second.</summary>
    public static void Update(MonsterAI ai, ZDO zdo)
    {
        float now = Time.time;
        if (!LastTick.TryGetValue(zdo.m_uid, out float last))
        {
            LastTick[zdo.m_uid] = now;
            Diet.Extend(ai, Utils.GetPrefabName(ai.gameObject));
            return;
        }

        float seconds = now - last;
        if (seconds < TickInterval)
        {
            return;
        }

        LastTick[zdo.m_uid] = now;
        seconds = Mathf.Min(seconds, 5f);

        if (HomeBubbleCompat.PausesTimersAt(ai.transform.position))
        {
            HoldTimers(zdo, seconds);
        }

        // Vanilla heals every tame fully in an hour; a companion's healing grows with the bond.
        ai.m_character.m_regenAllHPTime = Toughness.FullHealSeconds(zdo);
        bool resting = Resting.Update(ai, zdo, seconds);
        Regenerate(ai.m_character, zdo, seconds, resting);
        RefreshMaxHealth(ai.m_character, zdo);
        Bond.AddTimeTogether(ai, zdo, seconds);
        Gear.PetCharms.RegenerateMountStamina(ai.m_character, seconds);
    }

    /// <summary>The companion's maximum health compared with an ordinary tame of its kind and level.</summary>
    public static float MaxHealthFactor(Character character, ZDO zdo)
    {
        return Toughness.HealthFactor(character) * Bond.HealthFactor(Bond.Level(zdo))
            * Feeding.HealthFactor(CareZdo.WellFedTier(zdo)) * Gear.PetCharms.StrengthFactor(zdo);
    }

    public static float DamageFactor(ZDO zdo)
    {
        return Bond.DamageFactor(Bond.Level(zdo)) * Resting.DamageFactor(CareZdo.IsRested(zdo)) * Gear.PetCharms.StrengthFactor(zdo);
    }

    public static float DamageTakenFactor(ZDO zdo)
    {
        return Resting.DamageTakenFactor(CareZdo.IsRested(zdo));
    }

    /// <summary>After the game sets a character's maximum health: a companion's grows with its care and bond.</summary>
    public static void AfterSetupMaxHealth(Character character)
    {
        ZNetView nview = character.m_nview;
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || !CompanionZdo.IsCompanion(nview.GetZDO()))
        {
            return;
        }

        float factor = MaxHealthFactor(character, nview.GetZDO());
        CareZdo.SetHealthFactor(nview.GetZDO(), factor);
        if (!Mathf.Approximately(factor, 1f))
        {
            character.SetMaxHealth(character.GetMaxHealth() * factor);
        }
    }

    /// <summary>Re-applies maximum health when food or the bond changed it.</summary>
    private static void RefreshMaxHealth(Character character, ZDO zdo)
    {
        if (Mathf.Abs(MaxHealthFactor(character, zdo) - CareZdo.HealthFactor(zdo)) > 0.001f)
        {
            character.SetupMaxHealth();
        }
    }

    /// <summary>
    /// Healing on top of vanilla's (at the bond's rate, see <see cref="Toughness"/>): food heals 1 + tier times as fast,
    /// petting doubles it and lying on its bed multiplies it again.
    /// </summary>
    private static void Regenerate(Character character, ZDO zdo, float seconds, bool resting)
    {
        float rate = (1f + CareZdo.WellFedTier(zdo)) * (CareZdo.IsContent(zdo) ? 2f : 1f) * (resting ? RestingRegen : 1f)
            * Gear.PetCharms.HealthRegen(character);
        if (rate <= 1f || CompanionZdo.IsInjured(zdo) || character.GetHealth() >= character.GetMaxHealth())
        {
            return;
        }

        float extra = character.GetMaxHealth() / character.m_regenAllHPTime * (rate - 1f) * seconds;
        character.Heal(extra, showText: false);
    }

    /// <summary>Inside a HomeBubble that pauses timers, the companion's care wears off no faster than the player's.</summary>
    private static void HoldTimers(ZDO zdo, float seconds)
    {
        long ticks = CareZdo.Hold(zdo, seconds);
        int tier = CareZdo.WellFedTier(zdo);
        if (tier > 0)
        {
            CareZdo.SetWellFed(zdo, tier, CareZdo.WellFedUntil(zdo) + ticks);
        }

        if (CareZdo.IsRested(zdo))
        {
            CareZdo.SetRestedUntil(zdo, CareZdo.RestedUntil(zdo) + ticks);
        }

        if (CareZdo.IsContent(zdo))
        {
            CareZdo.SetContentUntil(zdo, CareZdo.ContentUntil(zdo) + ticks);
        }
    }
}
