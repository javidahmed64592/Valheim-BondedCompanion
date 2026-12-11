using BepInEx.Configuration;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// A companion brought to 0 health is injured instead of killed: it limps after its owner, doesn't fight, and enemies
/// leave it alone. Feeding it heals it straight away; otherwise it recovers a little health after a while. On
/// hardcore worlds it dies for good, as the player would.
/// </summary>
internal static class Injury
{
    public enum DeathRule
    {
        /// <summary>Permanent death only where dying deletes the player's items (the Hardcore death penalty).</summary>
        HardcoreWorlds = 0,
        Always = 1,
        Never = 2,
    }

    public const string DiedRpc = "BondedCompanion_Died";

    private static ConfigEntry<DeathRule> _permanentDeath;
    private static ConfigEntry<float> _injuryMinutes;
    private static ConfigEntry<float> _recoveredHealth;
    private static ConfigEntry<float> _fedHealth;
    private static ConfigEntry<float> _injuredSpeed;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _permanentDeath = config.Bind("Injury", "Permanent Death", DeathRule.HardcoreWorlds,
            new ConfigDescription(
                "When a companion at 0 health dies for good instead of being injured. HardcoreWorlds: only where dying deletes your items. (Synced with server)",
                null, synced));
        _injuryMinutes = config.Bind("Injury", "Injury Minutes", 5f,
            new ConfigDescription("How long an injured companion that isn't fed takes to recover. (Synced with server)",
                new AcceptableValueRange<float>(0.5f, 60f), synced));
        _recoveredHealth = config.Bind("Injury", "Recovered Health", 0.25f,
            new ConfigDescription("Share of its health a companion has when it recovers by itself. (Synced with server)",
                new AcceptableValueRange<float>(0.05f, 1f), synced));
        _fedHealth = config.Bind("Injury", "Fed Health", 0.5f,
            new ConfigDescription("Share of its health an injured companion has after it eats. (Synced with server)",
                new AcceptableValueRange<float>(0.05f, 1f), synced));
        _injuredSpeed = config.Bind("Injury", "Injured Speed", 0.6f,
            new ConfigDescription("How fast an injured companion moves, compared with normal. (Synced with server)",
                new AcceptableValueRange<float>(0.2f, 1f), synced));
    }

    public static bool IsInjured(Character character)
    {
        return character != null && character.m_nview != null && CompanionZdo.IsInjured(character.m_nview.GetZDO());
    }

    public static bool DiesForGood()
    {
        return _permanentDeath.Value switch
        {
            DeathRule.Always => true,
            DeathRule.Never => false,
            _ => ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.DeathDeleteItems),
        };
    }

    /// <summary>
    /// Before the game checks whether a character died: a companion at 0 health is injured instead. Returns false to
    /// skip the death.
    /// </summary>
    public static bool BeforeCheckDeath(Character character)
    {
        if (character.IsPlayer() || character.IsDead() || character.GetHealth() > 0f)
        {
            return true;
        }

        ZNetView nview = character.m_nview;
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || !CompanionZdo.IsCompanion(nview.GetZDO()) || DiesForGood())
        {
            return true;
        }

        ZDO zdo = nview.GetZDO();
        character.SetHealth(Mathf.Max(1f, character.GetMaxHealth() * 0.02f));
        if (!CompanionZdo.IsInjured(zdo))
        {
            CompanionZdo.SetInjuredUntil(zdo, ZNet.instance.GetTime().AddMinutes(_injuryMinutes.Value).Ticks);
        }

        return false;
    }

    /// <summary>When a companion dies for good: tells its owner, wherever they are, so their character forgets it.</summary>
    public static void OnDeath(Character character)
    {
        ZDO zdo = character.m_nview != null ? character.m_nview.GetZDO() : null;
        if (zdo != null && character.m_nview.IsOwner() && CompanionZdo.IsCompanion(zdo))
        {
            // Its gear falls where it died, as a player's does.
            Gear.PetGear.DropAll(zdo, character.transform.position);
            Roles.Pouch.Empty(zdo, null, character.transform.position + Vector3.up);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, DiedRpc,
                CompanionZdo.Owner(zdo), CompanionZdo.CompanionId(zdo), CompanionText.Name(zdo, null));
        }
    }

    /// <summary>On every client: the owner's character forgets a companion that died for good.</summary>
    public static void RPC_Died(long _, long owner, string companionId, string name)
    {
        Player player = Player.m_localPlayer;
        if (player == null || player.GetPlayerID() != owner)
        {
            return;
        }

        CompanionRecord record = CompanionKeeper.Record(player);
        if (record != null && record.Id == companionId)
        {
            CompanionKeeper.Forget(player);
        }
        else if (PetRoster.Remove(player, companionId))
        {
            HomeKeeper.Untrack(companionId);
        }
        else
        {
            return;
        }

        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_died", name));
    }

    /// <summary>Each AI update: an injured companion recovers when its time is up.</summary>
    public static void UpdateRecovery(MonsterAI ai, ZDO zdo)
    {
        long until = CompanionZdo.InjuredUntil(zdo);
        if (until != 0L && ZNet.instance.GetTime().Ticks >= until)
        {
            Recover(ai.m_character, zdo, _recoveredHealth.Value);
        }
    }

    /// <summary>Food heals an injury at once (see Feeding).</summary>
    public static void HealFromFood(Character character, ZDO zdo)
    {
        Recover(character, zdo, _fedHealth.Value);
    }

    /// <summary>Speed of an injured companion, compared with normal.</summary>
    public static float SpeedFactor(Character character)
    {
        return IsInjured(character) ? _injuredSpeed.Value : 1f;
    }

    private static void Recover(Character character, ZDO zdo, float healthShare)
    {
        CompanionZdo.SetInjuredUntil(zdo, 0L);
        float health = character.GetMaxHealth() * healthShare;
        if (character.GetHealth() < health)
        {
            character.SetHealth(health);
        }
    }
}
