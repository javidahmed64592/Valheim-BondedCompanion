using System.Collections.Generic;

using BondedCompanion.Behaviour;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// A scout at home keeps watch around its home for its owner: the enemies it spots show on their minimap, it growls
/// when a new one comes near, and it rallies their pets at home, which treat what it spotted as a threat and defend
/// the home together (each within its own chase range) instead of noticing one by one.
/// </summary>
internal static class ScoutLookout
{
    /// <summary>How long an enemy keeps its pin after no scout at home has seen it.</summary>
    private const float SpottedFor = 1.5f;

    /// <summary>The least time between two growls about enemies near home.</summary>
    private const float WarnInterval = 30f;

    /// <summary>The enemies spotted around home, when last, and whether a scout that shows trophies saw them.</summary>
    private static readonly Dictionary<Character, (float Time, bool Trophies)> Seen = [];

    /// <summary>The enemies each scout at home saw at its last look, so it only growls about new ones.</summary>
    private static readonly Dictionary<ZDOID, HashSet<ZDOID>> Known = [];

    private static float _lastWarning = float.MinValue;

    /// <summary>
    /// Once a second on its owner's client, for a scout at home: spots the enemies within range of its home, rallies
    /// the pets there against them, and growls when one it hadn't seen comes near.
    /// </summary>
    public static void Watch(Player player, ZDO scout, Vector3 home, float range)
    {
        bool newEnemy = false;
        bool trophies = RolePerks.ShowsTrophies(scout);
        _ = Known.TryGetValue(scout.m_uid, out HashSet<ZDOID> known);
        HashSet<ZDOID> now = [];
        foreach (Character other in Character.GetAllCharacters())
        {
            if (!IsEnemy(player, other) || Vector3.Distance(other.transform.position, home) > range)
            {
                continue;
            }

            Seen[other] = (Time.time, trophies || (Seen.TryGetValue(other, out (float Time, bool Trophies) seen) && seen.Trophies && Time.time - seen.Time <= SpottedFor));
            CombatModes.Alert(other);
            ZDOID id = other.GetZDOID();
            _ = now.Add(id);
            newEnemy |= known == null || !known.Contains(id);
        }

        Known[scout.m_uid] = now;
        if (newEnemy && Time.time - _lastWarning >= WarnInterval)
        {
            _lastWarning = Time.time;
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize("$bondedcompanion_scout_lookout", CompanionText.Name(scout, null)));
        }
    }

    /// <summary>
    /// The enemies a scout at home spotted within the last moment and still alive, for the minimap, and whether their
    /// pins show trophies.
    /// </summary>
    public static IEnumerable<(Character Creature, bool Trophies)> Spotted()
    {
        List<Character> stale = null;
        foreach (KeyValuePair<Character, (float Time, bool Trophies)> entry in Seen)
        {
            if (entry.Key == null || entry.Key.IsDead() || Time.time - entry.Value.Time > SpottedFor)
            {
                (stale ??= []).Add(entry.Key);
            }
        }

        if (stale != null)
        {
            foreach (Character character in stale)
            {
                _ = Seen.Remove(character);
            }
        }

        List<(Character, bool)> spotted = [];
        foreach (KeyValuePair<Character, (float Time, bool Trophies)> entry in Seen)
        {
            spotted.Add((entry.Key, entry.Value.Trophies));
        }

        return spotted;
    }

    /// <summary>A wild creature hostile to the player: not animals that only run, nobody's tame, no player.</summary>
    private static bool IsEnemy(Player player, Character other)
    {
        return other != null && !other.IsDead() && !other.IsPlayer() && !other.IsTamed()
            && other.GetFaction() != Character.Faction.AnimalsVeg && BaseAI.IsEnemy(player, other);
    }
}
