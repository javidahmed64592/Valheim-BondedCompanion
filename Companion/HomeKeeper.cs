using System.Collections.Generic;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>
/// Runs on the owner's client and looks after their pets at home in the world they're in: puts each one at its home
/// when they arrive, keeps it pointing at their current character, copies its state into their save, and takes it out
/// of the world when they leave. While their owner is elsewhere, pets at home are only in the save, so nothing can
/// happen to them.
/// </summary>
internal static class HomeKeeper
{
    private const float SnapshotInterval = 2f;

    /// <summary>The network data of each pet at home placed this session, by pet ID.</summary>
    private static readonly Dictionary<string, ZDOID> Placed = [];

    private static Player _player;
    private static float _nextSnapshot;

    /// <summary>Each keeper tick: places missing pets at home in this world and saves the state of those placed.</summary>
    public static void Update(Player player)
    {
        if (player != _player)
        {
            _player = player;
            Placed.Clear();
        }

        long world = ZNet.instance.GetWorldUID();
        bool snapshot = Time.time >= _nextSnapshot;
        if (snapshot)
        {
            _nextSnapshot = Time.time + SnapshotInterval;
        }

        bool work = Roles.HomeJobs.ShouldWork();
        bool changed = false;
        foreach (CompanionRecord record in PetRoster.Pets(player))
        {
            if (record.HomeWorld != world)
            {
                continue;
            }

            ZDO zdo = Find(player, record);
            if (zdo == null)
            {
                // A pet listed by 0.1 still lives in the world without a home spot; it's taken in when it's seen.
                if (!string.IsNullOrEmpty(record.Spawn) && record.HomePosition != Vector3.zero)
                {
                    changed |= Place(player, record);
                }

                continue;
            }

            if (CompanionZdo.OwnerCharacter(zdo) != player.GetZDOID())
            {
                CompanionKeeper.TakeOwnership(zdo);
                CompanionZdo.SetOwnerCharacter(zdo, player);
            }

            if (work)
            {
                Roles.HomeJobs.Work(player, zdo);
            }

            if (snapshot)
            {
                Snapshot(zdo, record);
                changed = true;
            }
        }

        if (changed)
        {
            PetRoster.Save(player);
        }
    }

    /// <summary>
    /// A loaded pet at home of this player's: keeps it if it's the one placed (or one from before a crash), takes it in
    /// if the list doesn't know it yet, and removes it if it's an old copy.
    /// </summary>
    public static void OnLoaded(Player player, ZDO zdo)
    {
        string id = CompanionZdo.CompanionId(zdo);
        string spawn = CompanionZdo.Spawn(zdo);
        CompanionRecord record = PetRoster.Find(player, id);
        if (record != null && record.Spawn == spawn)
        {
            Placed[id] = zdo.m_uid;
            return;
        }

        if (record != null && !string.IsNullOrEmpty(record.Spawn) && record.HomePosition != Vector3.zero)
        {
            BondedCompanionPlugin._log.LogInfo("Removing a leftover copy of a pet at home.");
            CompanionSpawner.Despawn(zdo, flush: false);
            return;
        }

        // Not on the list yet (a pet left at home before pets were kept in the save): it joins the list as it is.
        record ??= new CompanionRecord { Id = id };
        record.Spawn = spawn;
        Snapshot(zdo, record);
        record.HomeWorld = ZNet.instance.GetWorldUID();
        record.HomeWorldName = ZNet.instance.GetWorldName();
        Track(player, record, zdo);
    }

    /// <summary>Adds a pet that was just left at home to the save, with the network data it already has.</summary>
    public static void Track(Player player, CompanionRecord record, ZDO zdo)
    {
        PetRoster.Add(player, record);
        Placed[record.Id] = zdo.m_uid;
    }

    /// <summary>A pet that leaves home, to follow the player or because it was released.</summary>
    public static void Untrack(string id)
    {
        _ = Placed.Remove(id);
    }

    /// <summary>When the owner leaves the world: saves their pets at home here and takes them out of the world.</summary>
    public static void OnLogout(Player player)
    {
        bool despawned = false;
        foreach (CompanionRecord record in PetRoster.Pets(player))
        {
            ZDO zdo = record.HomeWorld == ZNet.instance.GetWorldUID() ? Find(player, record) : null;
            if (zdo != null)
            {
                Snapshot(zdo, record);
                CompanionSpawner.Despawn(zdo, flush: false);
                despawned = true;
            }
        }

        if (despawned)
        {
            // When logging out the game shuts down before its next update would send this.
            ZDOMan.instance.SendDestroyed();
        }

        PetRoster.Save(player);
        Placed.Clear();
    }

    private static void Snapshot(ZDO zdo, CompanionRecord record)
    {
        CompanionSpawner.Snapshot(zdo, record);

        // By day its guard point is its home bed (see HomeLife), so that's where it comes back.
        record.HomePosition = CompanionZdo.GuardPoint(zdo);
    }

    /// <summary>Places a pet at home at its home spot as a new spawn. Returns whether the save changed.</summary>
    private static bool Place(Player player, CompanionRecord record)
    {
        ZDO zdo = CompanionSpawner.Spawn(record, player, record.HomePosition);
        if (zdo == null)
        {
            return false;
        }

        CompanionZdo.SetHome(zdo, true);
        CompanionZdo.SetOrder(zdo, CompanionOrder.Stay, record.HomePosition);
        Placed[record.Id] = zdo.m_uid;
        return true;
    }

    private static ZDO Find(Player player, CompanionRecord record)
    {
        if (Placed.TryGetValue(record.Id, out ZDOID id))
        {
            ZDO zdo = ZDOMan.instance.GetZDO(id);
            if (IsThisSpawn(zdo, player, record))
            {
                return zdo;
            }

            _ = Placed.Remove(record.Id);
        }

        return null;
    }

    private static bool IsThisSpawn(ZDO zdo, Player player, CompanionRecord record)
    {
        return zdo != null
            && zdo.IsValid()
            && CompanionZdo.IsHome(zdo)
            && CompanionZdo.Owner(zdo) == player.GetPlayerID()
            && CompanionZdo.CompanionId(zdo) == record.Id
            && CompanionZdo.Spawn(zdo) == record.Spawn;
    }
}
