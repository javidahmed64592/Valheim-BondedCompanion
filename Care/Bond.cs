using BepInEx.Configuration;

using BondedCompanion.Behaviour;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// The bond between a player and their companion, kept on the companion. It grows with time spent together outside
/// the base, fights won together and care, and its level makes the companion stronger and its buffs bigger.
/// </summary>
internal static class Bond
{
    public const float TimeXpPerMinute = 1f;
    public const float FeedXpPerTier = 2f;
    public const float PetXp = 3f;
    public const float RestXp = 5f;

    /// <summary>A kill gives this share of the enemy's maximum health as experience, at least 1.</summary>
    private const float KillXpPerHealth = 0.02f;

    /// <summary>How close the companion must be to a kill to share in it.</summary>
    private const float KillRange = 30f;

    private static ConfigEntry<int> _maxLevel;
    private static ConfigEntry<float> _xpRate;
    private static ConfigEntry<float> _healthPerLevel;
    private static ConfigEntry<float> _damagePerLevel;
    private static ConfigEntry<float> _buffPerLevel;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _maxLevel = config.Bind("Bond", "Max Level", 10,
            new ConfigDescription("The highest bond level. (Synced with server)", new AcceptableValueRange<int>(1, 30), synced));
        _xpRate = config.Bind("Bond", "Experience Rate", 1f,
            new ConfigDescription("How fast the bond grows, compared with normal. (Synced with server)",
                new AcceptableValueRange<float>(0.1f, 10f), synced));
        _healthPerLevel = config.Bind("Bond", "Health Per Level", 0.1f,
            new ConfigDescription("Extra maximum health for the companion for each bond level above 1. (Synced with server)",
                new AcceptableValueRange<float>(0f, 0.5f), synced));
        _damagePerLevel = config.Bind("Bond", "Damage Per Level", 0.03f,
            new ConfigDescription("Extra damage for the companion for each bond level above 1. (Synced with server)",
                new AcceptableValueRange<float>(0f, 0.5f), synced));
        _buffPerLevel = config.Bind("Bond", "Buff Strength Per Level", 0.05f,
            new ConfigDescription("How much stronger the buffs from petting get for each bond level above 1. (Synced with server)",
                new AcceptableValueRange<float>(0f, 0.5f), synced));
    }

    /// <summary>
    /// Experience for bond level 1. A new bond starts at level 0, where the collar's role does nothing yet; a first
    /// adventure together (about 10-15 minutes of travelling, fighting and care) reaches level 1 and switches it on.
    /// </summary>
    public const float Level1Xp = 25f;

    /// <summary>
    /// The lowest level whose role perks and jobs work. Below it the pet is still getting to know you.
    /// </summary>
    public const int PerksLevel = 1;

    /// <summary>Experience needed to reach a level from nothing: 25 for level 1, then 100, 283, 520, 800... for levels 2, 3, 4, 5...</summary>
    public static float XpForLevel(int level)
    {
        return level switch
        {
            <= 0 => 0f,
            1 => Level1Xp,
            _ => 100f * Mathf.Pow(level - 1, 1.5f),
        };
    }

    /// <summary>How far the pet is from its level to the next, 0 to 1; 1 at the highest level.</summary>
    public static float LevelProgress(ZDO zdo)
    {
        int level = Level(zdo);
        if (IsMaxLevel(level))
        {
            return 1f;
        }

        float from = XpForLevel(level);
        float to = XpForLevel(level + 1);
        return to > from ? Mathf.Clamp01((CareZdo.BondXp(zdo) - from) / (to - from)) : 1f;
    }

    /// <summary>Whether the pet's collar role works yet: its perks out with you and its job at home.</summary>
    public static bool PerksUnlocked(ZDO zdo)
    {
        return Level(zdo) >= PerksLevel;
    }

    public static int Level(float xp)
    {
        int level = 0;
        while (level < _maxLevel.Value && xp >= XpForLevel(level + 1))
        {
            level++;
        }

        return level;
    }

    public static int Level(ZDO zdo)
    {
        return Level(CareZdo.BondXp(zdo));
    }

    public static bool IsMaxLevel(int level)
    {
        return level >= _maxLevel.Value;
    }

    /// <summary>Adds experience to a companion this client owns.</summary>
    public static void AddXp(ZDO zdo, float xp)
    {
        if (zdo != null && zdo.IsOwner() && xp > 0f)
        {
            CareZdo.SetBondXp(zdo, CareZdo.BondXp(zdo) + (xp * _xpRate.Value * Gear.PetCharms.BondFactor(zdo)));
        }
    }

    public static float HealthFactor(int level)
    {
        return 1f + (_healthPerLevel.Value * Mathf.Max(0, level - 1));
    }

    public static float DamageFactor(int level)
    {
        return 1f + (_damagePerLevel.Value * Mathf.Max(0, level - 1));
    }

    /// <summary>How much stronger buffs are at this level, compared with levels 0 and 1.</summary>
    public static float BuffScale(int level)
    {
        return 1f + (_buffPerLevel.Value * Mathf.Max(0, level - 1));
    }

    /// <summary>
    /// When a creature dies: companions simulated here that are close by share in the kill if they or their owner
    /// landed the last hit. Stronger enemies give more.
    /// </summary>
    public static void OnDeath(Character dead)
    {
        if (dead.IsPlayer() || dead.IsTamed() || dead.m_lastHit == null)
        {
            return;
        }

        Character killer = dead.m_lastHit.GetAttacker();
        if (killer == null)
        {
            return;
        }

        float xp = Mathf.Max(1f, dead.GetMaxHealth() * KillXpPerHealth);
        foreach (Character character in Character.GetAllCharacters())
        {
            // Kills by a pet at home working on its own aren't adventures together.
            ZDO zdo = character.m_nview != null && character.m_nview.IsOwner() ? character.m_nview.GetZDO() : null;
            if (zdo == null || !CompanionZdo.IsCompanion(zdo) || CompanionZdo.IsInjured(zdo) || CompanionZdo.IsHome(zdo)
                || Vector3.Distance(character.transform.position, dead.transform.position) > KillRange)
            {
                continue;
            }

            bool together = killer == character
                || (killer is Player player && player.GetPlayerID() == CompanionZdo.Owner(zdo));
            if (together)
            {
                AddXp(zdo, xp);
            }
        }
    }

    /// <summary>Time together: while the companion follows its owner, close by, away from a base.</summary>
    public static void AddTimeTogether(MonsterAI ai, ZDO zdo, float seconds)
    {
        if (CompanionZdo.Order(zdo) != CompanionOrder.Follow || CompanionZdo.IsInjured(zdo))
        {
            return;
        }

        Player owner = CompanionBrain.FindOwner(zdo);
        if (owner == null || owner.IsDead()
            || Vector3.Distance(owner.transform.position, ai.transform.position) > KillRange
            || EffectArea.IsPointInsideArea(owner.transform.position, EffectArea.Type.PlayerBase, 1f) != null)
        {
            return;
        }

        AddXp(zdo, seconds / 60f * TimeXpPerMinute);
    }
}
