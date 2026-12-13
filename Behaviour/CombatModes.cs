using System.Collections.Generic;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// Remembers the creatures that threaten the local player and the companions simulated here: what hit them, and what
/// is going for them. <see cref="CompanionCombat"/> picks its targets from these.
/// </summary>
internal static class CombatModes
{
    /// <summary>How long something that hit the owner or the companion stays a threat.</summary>
    private const float ThreatMemory = 20f;

    /// <summary>
    /// Creatures that hit the local player or a companion simulated here, or went for them, and when they last did.
    /// </summary>
    private static readonly Dictionary<Character, float> Threats = [];

    /// <summary>What last hit each companion simulated here, and when.</summary>
    private static readonly Dictionary<ZDOID, (Character Attacker, float Time)> Attackers = [];

    private static float _nextPrune;

    /// <summary>
    /// After a wild creature's AI chose its target: one going for the local player or a companion counts as a threat
    /// before it lands a hit. A companion only gets here while it's ridden; the rider steers, so it fights nothing.
    /// </summary>
    public static void AfterUpdateTarget(MonsterAI ai)
    {
        if (CompanionBrain.CompanionZdoOf(ai) != null)
        {
            ai.m_targetCreature = null;
            ai.m_targetStatic = null;
            return;
        }

        RememberIfThreatening(ai);
    }

    /// <summary>Before damage lands on a character simulated here: remembers who attacked the owner or a companion.</summary>
    public static void OnDamaged(Character victim, HitData hit)
    {
        Character attacker = hit.GetAttacker();
        if (attacker == null || attacker == victim || attacker.IsPlayer())
        {
            return;
        }

        ZDO zdo = victim.m_nview != null && victim.m_nview.IsValid() ? victim.m_nview.GetZDO() : null;
        bool companion = CompanionZdo.IsCompanion(zdo);
        if (companion)
        {
            Attackers[zdo.m_uid] = (attacker, Time.time);
        }

        if (companion || victim == Player.m_localPlayer)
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

    /// <summary>A scout at home spotted this near home: it counts as a threat, so the pets there defend against it.</summary>
    public static void Alert(Character threat)
    {
        Remember(threat);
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

    /// <summary>Whether this hit or went for the local player or a companion within the last 20 seconds.</summary>
    public static bool IsThreat(Character character)
    {
        return character != null && !character.IsDead() && Threats.TryGetValue(character, out float time)
            && Time.time - time < ThreatMemory;
    }

    /// <summary>The creatures that are threats now.</summary>
    public static IEnumerable<Character> CurrentThreats()
    {
        foreach (Character character in Threats.Keys)
        {
            if (IsThreat(character))
            {
                yield return character;
            }
        }
    }

    /// <summary>What hit this companion within the last 20 seconds and is still alive, if anything did.</summary>
    public static Character AttackerOf(ZDO zdo)
    {
        return Attackers.TryGetValue(zdo.m_uid, out (Character Attacker, float Time) hit) && hit.Attacker != null
            && !hit.Attacker.IsDead() && Time.time - hit.Time < ThreatMemory
            ? hit.Attacker
            : null;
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

        List<ZDOID> forgotten = [];
        foreach (KeyValuePair<ZDOID, (Character Attacker, float Time)> entry in Attackers)
        {
            if (entry.Value.Attacker == null || Time.time - entry.Value.Time > ThreatMemory)
            {
                forgotten.Add(entry.Key);
            }
        }

        foreach (ZDOID id in forgotten)
        {
            _ = Attackers.Remove(id);
        }
    }
}
