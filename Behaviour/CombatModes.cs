using System.Collections.Generic;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// Applies the companion's combat mode to the target its AI picked. Passive never fights, Defensive fights only what
/// attacked its owner or itself, or is going for them, and Offensive keeps vanilla's choice of the nearest enemy.
/// </summary>
internal static class CombatModes
{
    /// <summary>How long something that hit the owner or the companion stays a target in Defensive mode.</summary>
    private const float ThreatMemory = 20f;

    /// <summary>How far from the companion a remembered attacker can be for it to go after them.</summary>
    private const float ThreatRange = 30f;

    /// <summary>
    /// Creatures that hit the local player or a companion simulated here, or went for them, and when they last did.
    /// </summary>
    private static readonly Dictionary<Character, float> Threats = [];

    private static float _nextPrune;

    /// <summary>After any creature's AI chose its target.</summary>
    public static void AfterUpdateTarget(MonsterAI ai, ref bool canHearTarget, ref bool canSeeTarget)
    {
        ZDO zdo = CompanionBrain.CompanionZdoOf(ai);
        if (zdo == null)
        {
            RememberIfThreatening(ai);
            return;
        }

        if (CompanionZdo.IsInjured(zdo))
        {
            StopFighting(ai);
            return;
        }

        if (Roles.HomeJobs.ChooseTarget(ai, zdo, ref canHearTarget, ref canSeeTarget))
        {
            return;
        }

        switch (CompanionZdo.Combat(zdo))
        {
            case CombatMode.Passive:
                StopFighting(ai);
                break;
            case CombatMode.Defensive:
                if (ai.m_targetCreature != null && !IsThreat(ai.m_targetCreature, ai))
                {
                    ai.m_targetCreature = null;
                }

                ai.m_targetCreature ??= NearestThreat(ai);
                ai.m_targetStatic = null;
                break;
        }
    }

    /// <summary>Before damage lands on a character simulated here: remembers who attacked the owner or a companion.</summary>
    public static void OnDamaged(Character victim, HitData hit)
    {
        Character attacker = hit.GetAttacker();
        if (attacker == null || attacker == victim || attacker.IsPlayer())
        {
            return;
        }

        bool ours = victim == Player.m_localPlayer
            || (victim.m_nview != null && CompanionZdo.IsCompanion(victim.m_nview.GetZDO()));
        if (ours)
        {
            Remember(attacker);
        }
    }

    /// <summary>An enemy going for the local player or a companion counts as a threat before it lands a hit.</summary>
    private static void RememberIfThreatening(MonsterAI ai)
    {
        Character target = ai.m_targetCreature;
        if (target == null || ai.m_character.IsTamed())
        {
            return;
        }

        if (target == Player.m_localPlayer || (target.m_nview != null && CompanionZdo.IsCompanion(target.m_nview.GetZDO())))
        {
            Remember(ai.m_character);
        }
    }

    private static void Remember(Character threat)
    {
        Threats[threat] = Time.time;
        if (Time.time >= _nextPrune)
        {
            _nextPrune = Time.time + 10f;
            Prune();
        }
    }

    private static void StopFighting(MonsterAI ai)
    {
        ai.m_targetCreature = null;
        ai.m_targetStatic = null;
        if (ai.IsAlerted())
        {
            ai.SetAlerted(false);
        }
    }

    private static bool IsThreat(Character target, MonsterAI ai)
    {
        return target != null && !target.IsDead() && BaseAI.IsEnemy(ai.m_character, target) && Threats.TryGetValue(target, out float time) && Time.time - time < ThreatMemory;
    }

    private static Character NearestThreat(MonsterAI ai)
    {
        Character nearest = null;
        float best = ThreatRange;
        foreach (Character character in Threats.Keys)
        {
            if (character == null)
            {
                continue;
            }

            float distance = Vector3.Distance(character.transform.position, ai.transform.position);
            if (distance < best && IsThreat(character, ai))
            {
                best = distance;
                nearest = character;
            }
        }

        return nearest;
    }

    private static void Prune()
    {
        List<Character> stale = [];
        foreach (KeyValuePair<Character, float> entry in Threats)
        {
            if (entry.Key == null || entry.Key.IsDead() || Time.time - entry.Value > ThreatMemory)
            {
                stale.Add(entry.Key);
            }
        }

        foreach (Character character in stale)
        {
            _ = Threats.Remove(character);
        }
    }
}
