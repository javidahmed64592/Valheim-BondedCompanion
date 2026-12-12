using System.Collections.Generic;
using System.Globalization;

using BepInEx.Configuration;

using BondedCompanion.Companion;
using BondedCompanion.Roles;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// Makes companions hold up in a fight better than a player in that biome's armour, since they can't dodge or block:
/// their own base health by species, keeping vanilla's order but lifting the small ones (vanilla gives a boar 10 and a
/// lox 1000), healing as a share of their health that grows with the bond, and none of the hits
/// that only monsters suffer: a monster that isn't alert takes four times the damage from a sneak attack, and one that
/// is staggered twice. Players never do, and a following pet is rarely alert.
/// </summary>
internal static class Toughness
{
    private const string DefaultHealth = "Boar:150, Wolf:350, Lox:1000, Asksvin:850, Moose:1000";

    private static ConfigEntry<string> _health;
    private static string _parsedHealth;
    private static Dictionary<string, float> _healthBySpecies = [];
    private static BondScaled _healing;

    /// <summary>The companion whose damage vanilla doubled for being staggered, until that hit is applied.</summary>
    private static Character _staggered;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _health = config.Bind("Health", "Health By Species", DefaultHealth,
            new ConfigDescription(
                "A companion's maximum health at bond level 1 and one star, by prefab name, separated by commas. The bond, stars and food add to it. A species not listed keeps its vanilla health. (Synced with server)",
                null, synced));
        _healing = new BondScaled(config, "Health", "Healing",
            "How much of its maximum health a companion heals each minute, in percent, before food, petting and rest", 5f, 1f, 100f);
    }

    /// <summary>A companion's maximum health compared with vanilla's for its kind.</summary>
    public static float HealthFactor(Character character)
    {
        Parse();
        string species = Utils.GetPrefabName(character.gameObject).ToLowerInvariant();
        return character.m_health > 0f && _healthBySpecies.TryGetValue(species, out float health)
            ? health / character.m_health
            : 1f;
    }

    /// <summary>How many seconds the companion takes to heal fully on its own, at its bond level.</summary>
    public static float FullHealSeconds(ZDO zdo)
    {
        return 6000f / Mathf.Max(0.1f, _healing.At(zdo));
    }

    /// <summary>
    /// Before a hit reaches a companion simulated here: it can't be sneak attacked, as a player can't. Notes whether
    /// vanilla is about to double the hit for a stagger.
    /// </summary>
    public static void BeforeDamage(Character victim)
    {
        if (!IsCompanion(victim))
        {
            return;
        }

        victim.m_backstabTime = Time.time;
        _staggered = victim.IsStaggering() ? victim : null;
    }

    /// <summary>When the hit lands: takes back the stagger's doubling, before armour as vanilla applied it.</summary>
    public static void BeforeApplyDamage(Character victim, HitData hit)
    {
        if (_staggered != null && _staggered == victim)
        {
            hit.ApplyModifier(0.5f);
        }

        _staggered = null;
    }

    public static void AfterDamage()
    {
        _staggered = null;
    }

    private static bool IsCompanion(Character character)
    {
        ZNetView nview = character.m_nview;
        return nview != null && nview.IsValid() && nview.IsOwner() && CompanionZdo.IsCompanion(nview.GetZDO());
    }

    private static void Parse()
    {
        string text = _health.Value;
        if (text == _parsedHealth)
        {
            return;
        }

        _parsedHealth = text;
        _healthBySpecies = [];
        foreach (string part in text.Split(','))
        {
            string[] pair = part.Split(':');
            if (pair.Length == 2 && float.TryParse(pair[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float health) && health > 0f)
            {
                _healthBySpecies[pair[0].Trim().ToLowerInvariant()] = health;
            }
        }
    }
}
