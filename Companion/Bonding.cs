using System;
using System.Collections.Generic;

using BepInEx.Configuration;

using BondedCompanion.Care;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>
/// Making tames your pets, choosing which one follows you, and letting them go again. A character has several pets:
/// one follows them between worlds and the rest stay at home, each in the world it was left in, around the beds the
/// character claimed for it.
/// </summary>
internal static class Bonding
{
    /// <summary>How close to one of their beds for its kind the player must be to leave their follower at home.</summary>
    public const float LeaveRange = 20f;

    private static ConfigEntry<string> _creatures;
    private static ConfigEntry<int> _maxPets;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _creatures = config.Bind("Bonding", "Creatures", "Boar,Wolf,Lox,Asksvin,Moose",
            new ConfigDescription(
                "Prefab names of the tames you can bond with, separated by commas. (Synced with server)",
                null, synced));
        // Configs written before the moose was added still have the old default; move them to the new one.
        if (_creatures.Value == "Boar,Wolf,Lox,Asksvin")
        {
            _creatures.Value = (string)_creatures.DefaultValue;
        }

        _maxPets = config.Bind("Bonding", "Max Pets", 5,
            new ConfigDescription(
                "How many pets each character can have: the one following them and those at home. (Synced with server)",
                new AcceptableValueRange<int>(1, 20), synced));
    }

    /// <summary>The tame under the crosshair that the local player could bond with, if any.</summary>
    public static Tameable Bondable(Player player)
    {
        Tameable tameable = Hovered(player);
        return CanBond(tameable) ? tameable : null;
    }

    /// <summary>The local player's pet at home under the crosshair, which they could take along, if any.</summary>
    public static Tameable OwnHomePet(Player player)
    {
        Tameable tameable = Hovered(player);
        ZDO zdo = tameable != null && tameable.m_nview != null && tameable.m_nview.IsValid() ? tameable.m_nview.GetZDO() : null;
        return CompanionZdo.IsHome(zdo) && CompanionZdo.Owner(zdo) == player.GetPlayerID() ? tameable : null;
    }

    /// <summary>The player's own pet they're looking at, their companion or one at home; null if none.</summary>
    public static Tameable OwnPet(Player player)
    {
        Tameable tameable = Hovered(player);
        ZDO zdo = tameable != null && tameable.m_nview != null && tameable.m_nview.IsValid() ? tameable.m_nview.GetZDO() : null;
        return IsOwnPet(player, zdo) ? tameable : null;
    }

    public static bool IsOwnPet(Player player, ZDO zdo)
    {
        return zdo != null && player != null && CompanionZdo.IsCompanion(zdo) && CompanionZdo.Owner(zdo) == player.GetPlayerID();
    }

    private static Tameable Hovered(Player player)
    {
        GameObject hover = player != null ? player.GetHoverObject() : null;
        return hover != null ? hover.GetComponentInParent<Tameable>() : null;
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

    /// <summary>Makes the tame the local player's companion. Their current follower stays at home.</summary>
    public static void Bond(Player player, Tameable tameable)
    {
        if (!CanBond(tameable))
        {
            return;
        }

        if (PetRoster.Count(player) >= _maxPets.Value)
        {
            player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_too_many",
                _maxPets.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return;
        }

        if (!SendFollowerHome(player))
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

    /// <summary>Whether the player can bond with another pet without going over <c>Max Pets</c>.</summary>
    public static bool HasRoom(Player player)
    {
        return PetRoster.Count(player) < _maxPets.Value;
    }

    /// <summary>
    /// Bonds a tame born to one of the player's pets, once it's grown, as a pet at home where it stands, starting with
    /// <paramref name="bondXp"/>. Their follower stays with them. Returns false if it can't be bonded or there's no room.
    /// </summary>
    public static bool BondAtHome(Player player, Tameable tameable, float bondXp)
    {
        if (!CanBond(tameable) || !HasRoom(player))
        {
            return false;
        }

        ZNetView nview = tameable.m_nview;
        nview.ClaimOwnership();
        ZDO zdo = nview.GetZDO();
        Vector3 position = tameable.transform.position;

        CompanionRecord record = new() { Id = Guid.NewGuid().ToString("N"), Spawn = Guid.NewGuid().ToString("N") };
        CompanionZdo.SetOwner(zdo, player, record.Id, record.Spawn);
        CompanionZdo.SetHome(zdo, true);
        CompanionZdo.SetOrder(zdo, CompanionOrder.Stay, position);
        CompanionZdo.SetCombat(zdo, CombatMode.Defensive);
        zdo.Set(ZDOVars.s_follow, "");
        CareZdo.SetBondXp(zdo, bondXp);

        CompanionSpawner.Snapshot(zdo, record);
        record.HomeWorld = ZNet.instance.GetWorldUID();
        record.HomeWorldName = ZNet.instance.GetWorldName();
        record.HomePosition = position;
        HomeKeeper.Track(player, record, zdo);
        PetRoster.Save(player);

        _ = tameable.m_petEffect.Create(position, Quaternion.identity);
        return true;
    }

    /// <summary>Takes one of the player's pets at home along: it follows them now, and their follower stays home.</summary>
    public static void TakeAlong(Player player, Tameable tameable)
    {
        ZNetView nview = tameable.m_nview;
        ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
        if (!CompanionZdo.IsHome(zdo) || CompanionZdo.Owner(zdo) != player.GetPlayerID() || !SendFollowerHome(player))
        {
            return;
        }

        nview.ClaimOwnership();
        string id = CompanionZdo.CompanionId(zdo);
        CompanionRecord record = PetRoster.Find(player, id) ?? new CompanionRecord { Id = id };
        record.Spawn = Guid.NewGuid().ToString("N");
        record.HomeWorld = 0L;
        record.HomeWorldName = "";
        CompanionZdo.SetHome(zdo, false);
        CompanionZdo.SetOwner(zdo, player, record.Id, record.Spawn);
        CompanionZdo.SetOrder(zdo, CompanionOrder.Follow, tameable.transform.position);
        zdo.Set(ZDOVars.s_follow, "");
        CompanionSpawner.Snapshot(zdo, record);
        _ = PetRoster.Remove(player, record.Id);
        HomeKeeper.Untrack(record.Id);
        CompanionKeeper.Adopt(player, record, zdo);

        _ = tameable.m_petEffect.Create(tameable.transform.position, Quaternion.identity);
        player.Message(MessageHud.MessageType.Center,
            Localization.instance.Localize("$bondedcompanion_took_along", tameable.GetHoverName()));
    }

    /// <summary>
    /// Whether the player's follower can be left at home now: there's one of their beds for its kind within reach of the
    /// follower itself (it's already there, however far away the player is), or of the player while it's with them.
    /// </summary>
    /// <remarks>
    /// With <paramref name="thorough"/> off, for text shown every frame: only beds loaded here count. A follower you're
    /// looking at is near you, so its beds are loaded too; looking through every object the game knows of, for a bed
    /// far away, took over 10 ms and caused stutters. The action itself always looks thoroughly.
    /// </remarks>
    public static bool HasHomeBed(Player player, bool thorough = true)
    {
        return HomeBed(player, out _, thorough);
    }

    /// <summary>The bed <see cref="HasHomeBed"/> found: the follower's nearest, else the player's nearest.</summary>
    private static bool HomeBed(Player player, out Vector3 bed, bool thorough = true)
    {
        bed = Vector3.zero;
        CompanionRecord record = CompanionKeeper.Record(player);
        ZDO zdo = CompanionKeeper.Current();
        if (record == null || zdo == null)
        {
            return false;
        }

        long owner = player.GetPlayerID();
        bool byFollower = thorough
            ? CompanionBed.NearestClaimedAnywhere(zdo.GetPosition(), record.Prefab, owner, LeaveRange, out bed)
            : NearestLoaded(zdo.GetPosition(), record.Prefab, owner, out bed);

        // Beds near the player are always loaded.
        return byFollower
            || (CompanionKeeper.CurrentInstance() != null
                && NearestLoaded(player.transform.position, record.Prefab, owner, out bed));
    }

    private static bool NearestLoaded(Vector3 near, string species, long owner, out Vector3 bed)
    {
        CompanionBed found = CompanionBed.NearestClaimed(near, species, owner, LeaveRange);
        bed = found != null ? found.transform.position : Vector3.zero;
        return found != null;
    }

    /// <summary>
    /// Leaves the player's follower at home, around the bed <see cref="HasHomeBed"/> finds. Returns true when it was
    /// left, or there's no follower; false, with a message saying why, when it can't be left now.
    /// </summary>
    public static bool SendFollowerHome(Player player)
    {
        CompanionRecord record = CompanionKeeper.Record(player);
        if (record == null)
        {
            return true;
        }

        ZDO zdo = CompanionKeeper.Current();
        string name = CompanionText.Name(zdo, record);
        if (!HomeBed(player, out Vector3 bed))
        {
            string reason = zdo == null || CompanionKeeper.CurrentInstance() == null
                ? "$bondedcompanion_home_far"
                : "$bondedcompanion_home_no_bed";
            player.Message(MessageHud.MessageType.Center, Localization.instance.Localize(reason, name));
            return false;
        }

        CompanionKeeper.TakeOwnership(zdo);
        CompanionZdo.SetHome(zdo, true);
        CompanionZdo.SetOrder(zdo, CompanionOrder.Stay, bed);
        CompanionSpawner.Snapshot(zdo, record);
        record.HomeWorld = ZNet.instance.GetWorldUID();
        record.HomeWorldName = ZNet.instance.GetWorldName();
        record.HomePosition = bed;
        CompanionKeeper.Forget(player);
        HomeKeeper.Track(player, record, zdo);
        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_home_stays", name));
        return true;
    }

    /// <summary>Lets the companion go for good: it stays where it is as an ordinary tame. It must be loaded nearby.</summary>
    public static void Release(Player player)
    {
        GameObject instance = CompanionKeeper.CurrentInstance();
        if (instance == null || !instance.TryGetComponent(out ZNetView nview) || !nview.IsValid())
        {
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_release_far");
            return;
        }

        CompanionKeeper.Forget(player);
        Unbond(player, nview);
    }

    /// <summary>Lets one of the player's pets at home go for good, where it is.</summary>
    public static void ReleaseHomePet(Player player, ZNetView nview)
    {
        string id = CompanionZdo.CompanionId(nview.GetZDO());
        _ = PetRoster.Remove(player, id);
        HomeKeeper.Untrack(id);
        Unbond(player, nview);
    }

    /// <summary>
    /// What releasing one of the player's loaded pets does: near one of their beds for its kind, their companion
    /// stays at home; anywhere else, and for a pet already at home, it goes for good.
    /// </summary>
    public static void ReleaseOrSendHome(Player player, ZNetView nview)
    {
        ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
        if (!IsOwnPet(player, zdo))
        {
            return;
        }

        if (CompanionZdo.IsHome(zdo))
        {
            ReleaseHomePet(player, nview);
        }
        else if (HasHomeBed(player))
        {
            _ = SendFollowerHome(player);
        }
        else
        {
            Release(player);
        }
    }

    /// <summary>Whether releasing this pet now would only leave it at home, rather than let it go for good.</summary>
    public static bool WouldSendHome(Player player, ZDO zdo, bool thorough = true)
    {
        return IsOwnPet(player, zdo) && !CompanionZdo.IsHome(zdo) && HasHomeBed(player, thorough);
    }

    /// <summary>Takes the bond off a pet: its gear and pouch go to the player, and it's an ordinary tame again.</summary>
    private static void Unbond(Player player, ZNetView nview)
    {
        GameObject instance = nview.gameObject;
        string name = CompanionText.Name(nview.GetZDO(), null);
        nview.ClaimOwnership();
        PetGear.UnequipAll(player, nview.GetZDO());
        Roles.Pouch.Empty(nview.GetZDO(), player, nview.transform.position);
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
