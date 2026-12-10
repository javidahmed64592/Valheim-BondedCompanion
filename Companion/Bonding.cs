using System;
using System.Collections.Generic;

using BepInEx.Configuration;

using BondedCompanion.Care;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>
/// Making one of your tames your companion, and letting it go again. Each character has at most one companion.
/// </summary>
internal static class Bonding
{
    private static ConfigEntry<string> _creatures;

    public static void BindConfig(ConfigFile config)
    {
        _creatures = config.Bind("Bonding", "Creatures", "Boar,Wolf,Lox,Asksvin",
            new ConfigDescription(
                "Prefab names of the tames you can bond with, separated by commas. (Synced with server)",
                null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
    }

    /// <summary>The tame under the crosshair that the local player could bond with now, if any.</summary>
    public static Tameable Bondable(Player player)
    {
        if (player == null || CompanionKeeper.Record(player) != null)
        {
            return null;
        }

        GameObject hover = player.GetHoverObject();
        Tameable tameable = hover != null ? hover.GetComponentInParent<Tameable>() : null;
        return CanBond(tameable) ? tameable : null;
    }

    public static bool CanBond(Tameable tameable)
    {
        if (tameable == null || tameable.m_nview == null || !tameable.m_nview.IsValid() || !tameable.IsTamed())
        {
            return false;
        }

        // Summons such as the Staff of the Wild's wolves vanish by themselves; they can't be companions.
        if (tameable.m_unsummonDistance > 0f || tameable.m_unsummonOnOwnerLogoutSeconds > 0f)
        {
            return false;
        }

        ZDO zdo = tameable.m_nview.GetZDO();
        return !CompanionZdo.IsCompanion(zdo)
            && tameable.m_monsterAI != null
            && tameable.TryGetComponent(out Character character)
            && !character.IsDead()
            && IsAllowed(Utils.GetPrefabName(tameable.gameObject));
    }

    /// <summary>Makes the tame the local player's companion.</summary>
    public static void Bond(Player player, Tameable tameable)
    {
        if (!CanBond(tameable) || CompanionKeeper.Record(player) != null)
        {
            return;
        }

        ZNetView nview = tameable.m_nview;
        nview.ClaimOwnership();
        ZDO zdo = nview.GetZDO();

        CompanionRecord record = new() { Id = Guid.NewGuid().ToString("N"), Spawn = Guid.NewGuid().ToString("N") };
        CompanionZdo.SetOwner(zdo, player, record.Id, record.Spawn);
        CompanionZdo.SetOrder(zdo, CompanionOrder.Follow, tameable.transform.position);
        CompanionZdo.SetCombat(zdo, CombatMode.Defensive);
        zdo.Set(ZDOVars.s_follow, "");
        CompanionSpawner.Snapshot(zdo, record);
        CompanionKeeper.Adopt(player, record, zdo);

        _ = tameable.m_petEffect.Create(tameable.transform.position, Quaternion.identity);
        player.Message(MessageHud.MessageType.Center,
            Localization.instance.Localize("$bondedcompanion_bonded", tameable.GetHoverName()));
    }

    /// <summary>Lets the companion go: it stays where it is as an ordinary tame. It must be loaded nearby.</summary>
    public static void Release(Player player)
    {
        GameObject instance = CompanionKeeper.CurrentInstance();
        if (instance == null || !instance.TryGetComponent(out ZNetView nview) || !nview.IsValid())
        {
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_release_far");
            return;
        }

        string name = CompanionText.Name(nview.GetZDO(), null);
        nview.ClaimOwnership();
        CompanionZdo.Clear(nview.GetZDO());
        CareZdo.Clear(nview.GetZDO());
        if (instance.TryGetComponent(out MonsterAI ai))
        {
            ai.SetFollowTarget(null);
            ai.ResetPatrolPoint();
        }

        if (instance.TryGetComponent(out Character character))
        {
            // Back to an ordinary tame's health, without the bond and food.
            character.SetupMaxHealth();
        }

        CompanionKeeper.Forget(player);
        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_released", name));
    }

    private static bool IsAllowed(string prefab)
    {
        foreach (string name in Names())
        {
            if (string.Equals(name, prefab, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> Names()
    {
        foreach (string part in _creatures.Value.Split(','))
        {
            string name = part.Trim();
            if (name.Length > 0)
            {
                yield return name;
            }
        }
    }
}
