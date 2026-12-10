using BepInEx.Configuration;

using BondedCompanion.Care;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>
/// Runs on the owner's client and looks after their companion: places it in the world when they arrive, keeps its
/// network data pointing at their current character, copies its state into their save, brings it along when it falls
/// behind or gets stuck, and takes it out of the world when they leave.
/// </summary>
internal static class CompanionKeeper
{
    private const float TickInterval = 0.25f;
    private const float SnapshotInterval = 2f;
    private const float LeftoverInterval = 2f;

    /// <summary>Time for the world around a newly arrived player to load before their companion is placed.</summary>
    private const float ArrivalDelay = 3f;

    /// <summary>Within this distance a companion that isn't getting closer counts as fighting or pottering, not stuck.</summary>
    private const float StuckMinDistance = 10f;

    private static ConfigEntry<float> _catchUpDistance;
    private static ConfigEntry<float> _stuckSeconds;

    private static Player _recordPlayer;
    private static CompanionRecord _record;
    private static ZDOID _current = ZDOID.None;

    private static float _nextTick;
    private static float _nextSnapshot;
    private static float _nextLeftoverCheck;
    private static float _arrivedAt;
    private static float _closestDistance;
    private static float _closestSince;
    private static bool _wasInjured;
    private static bool _wasRested;
    private static int _lastLevel;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _catchUpDistance = config.Bind("Following", "Catch Up Distance", 50f,
            new ConfigDescription(
                "A following companion further away than this many metres appears behind you, for example after you use a portal. (Synced with server)",
                new AcceptableValueRange<float>(20f, 200f), synced));
        _stuckSeconds = config.Bind("Following", "Stuck Seconds", 8f,
            new ConfigDescription(
                "A following companion that hasn't got any closer to you for this many seconds appears behind you. (Synced with server)",
                new AcceptableValueRange<float>(3f, 60f), synced));
    }

    /// <summary>The local character's companion record, or null without one.</summary>
    public static CompanionRecord Record(Player player)
    {
        if (player != _recordPlayer)
        {
            _recordPlayer = player;
            _record = CompanionRecord.Load(player);
            _current = ZDOID.None;
        }

        return _record;
    }

    /// <summary>The local character's companion's network data, if this client knows it.</summary>
    public static ZDO Current()
    {
        return _current.IsNone() ? null : ZDOMan.instance.GetZDO(_current);
    }

    /// <summary>The companion's loaded object, if it's near enough to be loaded here.</summary>
    public static GameObject CurrentInstance()
    {
        ZDO zdo = Current();
        ZNetView view = zdo == null ? null : ZNetScene.instance.FindInstance(zdo);
        return view != null ? view.gameObject : null;
    }

    /// <summary>Makes this client the owner of the companion's data, so it can change it.</summary>
    public static void TakeOwnership(ZDO zdo)
    {
        if (!zdo.IsOwner())
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
        }
    }

    /// <summary>Starts a new record for an animal the player just bonded with.</summary>
    public static void Adopt(Player player, CompanionRecord record, ZDO zdo)
    {
        _recordPlayer = player;
        _record = record;
        _current = zdo.m_uid;
        ResetReports(zdo);
        record.Save(player);
        SetPlayerSpawn(player, record.Spawn);
    }

    /// <summary>Forgets the companion: after releasing it, or when it died for good.</summary>
    public static void Forget(Player player)
    {
        CompanionRecord.Delete(player);
        _record = null;
        _current = ZDOID.None;
        SetPlayerSpawn(player, "");
    }

    /// <summary>When the local character appears: after logging in, or respawning after death.</summary>
    public static void OnLocalPlayerSpawned()
    {
        _arrivedAt = Time.time;
        _nextTick = 0f;
    }

    /// <summary>Each frame for the local player.</summary>
    public static void Update(Player player)
    {
        if (Time.time < _nextTick || ZNetScene.instance == null || ZDOMan.instance == null)
        {
            return;
        }

        _nextTick = Time.time + TickInterval;
        if (player.IsDead() || player.IsTeleporting() || Time.time - _arrivedAt < ArrivalDelay)
        {
            return;
        }

        CompanionRecord record = Record(player);
        if (Time.time >= _nextLeftoverCheck)
        {
            _nextLeftoverCheck = Time.time + LeftoverInterval;
            record = CheckLoadedCompanions(player, record);
        }

        if (record == null)
        {
            return;
        }

        ZDO zdo = Find(player, record);
        if (zdo == null)
        {
            Place(player, record);
            return;
        }

        if (_current != zdo.m_uid)
        {
            ResetReports(zdo);
        }

        _current = zdo.m_uid;
        if (CompanionZdo.OwnerCharacter(zdo) != player.GetZDOID())
        {
            TakeOwnership(zdo);
            CompanionZdo.SetOwnerCharacter(zdo, player);
        }

        SetPlayerSpawn(player, record.Spawn);

        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        GameObject instance = view != null ? view.gameObject : null;
        if (instance != null)
        {
            // The owner simulates their own companion: its commands, combat mode and catching up all run here.
            TakeOwnership(zdo);
        }

        ReportChanges(player, zdo, record);

        if (Time.time >= _nextSnapshot)
        {
            _nextSnapshot = Time.time + SnapshotInterval;
            CompanionSpawner.Snapshot(zdo, record);
            record.Save(player);
        }

        CatchUp(player, zdo, instance);
    }

    /// <summary>When the owner leaves the world: saves the companion and takes it out of the world.</summary>
    public static void OnLogout()
    {
        Player player = Player.m_localPlayer;
        if (player == null || ZNetScene.instance == null || ZDOMan.instance == null)
        {
            return;
        }

        CompanionRecord record = Record(player);
        ZDO zdo = record == null ? null : Find(player, record);
        if (zdo == null)
        {
            return;
        }

        CompanionSpawner.Snapshot(zdo, record);
        record.Save(player);
        CompanionSpawner.Despawn(zdo, flush: true);
        _current = ZDOID.None;
    }

    /// <summary>The companion's ZDO, by the remembered ID or among loaded creatures.</summary>
    private static ZDO Find(Player player, CompanionRecord record)
    {
        ZDO zdo = Current();
        if (IsThisSpawn(zdo, player, record))
        {
            return zdo;
        }

        foreach (Character character in Character.GetAllCharacters())
        {
            ZDO other = character.m_nview != null ? character.m_nview.GetZDO() : null;
            if (IsThisSpawn(other, player, record))
            {
                return other;
            }
        }

        return null;
    }

    private static bool IsThisSpawn(ZDO zdo, Player player, CompanionRecord record)
    {
        return zdo != null
            && zdo.IsValid()
            && CompanionZdo.IsCompanion(zdo)
            && CompanionZdo.Owner(zdo) == player.GetPlayerID()
            && CompanionZdo.CompanionId(zdo) == record.Id
            && CompanionZdo.Spawn(zdo) == record.Spawn;
    }

    /// <summary>Places the companion in this world: where it was told to stay, or behind its owner.</summary>
    private static void Place(Player player, CompanionRecord record)
    {
        bool staysHere = record.Order != (int)CompanionOrder.Follow && record.GuardWorld == ZNet.instance.GetWorldUID();
        Vector3 position = staysHere ? record.GuardPosition : BehindPlayer(player);
        ZDO zdo = CompanionSpawner.Spawn(record, player, position);
        if (zdo == null)
        {
            return;
        }

        _current = zdo.m_uid;
        ResetReports(zdo);
        record.Save(player);
        SetPlayerSpawn(player, record.Spawn);
        ResetStuck(0f);
    }

    /// <summary>
    /// Removes loaded copies of this player's companion that aren't the current spawn (left behind by a crash), and
    /// rebuilds a lost record from a loaded companion of this player's. Returns the record to use.
    /// </summary>
    private static CompanionRecord CheckLoadedCompanions(Player player, CompanionRecord record)
    {
        long me = player.GetPlayerID();
        foreach (Character character in Character.GetAllCharacters())
        {
            ZDO zdo = character.m_nview != null ? character.m_nview.GetZDO() : null;
            if (zdo == null || !CompanionZdo.IsCompanion(zdo) || CompanionZdo.Owner(zdo) != me || character.IsDead())
            {
                continue;
            }

            if (record == null)
            {
                record = new CompanionRecord { Id = CompanionZdo.CompanionId(zdo), Spawn = CompanionZdo.Spawn(zdo) };
                CompanionSpawner.Snapshot(zdo, record);
                Adopt(player, record, zdo);
                continue;
            }

            if (!IsThisSpawn(zdo, player, record))
            {
                BondedCompanionPlugin._log.LogInfo("Removing a leftover copy of the companion.");
                CompanionSpawner.Despawn(zdo, flush: false);
            }
        }

        return record;
    }

    /// <summary>Tells the owner when their companion is injured or recovers, becomes rested, or the bond grows.</summary>
    private static void ReportChanges(Player player, ZDO zdo, CompanionRecord record)
    {
        string name = CompanionText.Name(zdo, record);
        bool injured = CompanionZdo.IsInjured(zdo);
        if (injured != _wasInjured)
        {
            _wasInjured = injured;
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize(injured ? "$bondedcompanion_injured" : "$bondedcompanion_recovered", name));
        }

        bool rested = CareZdo.IsRested(zdo);
        if (rested && !_wasRested)
        {
            player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$bondedcompanion_rested", name));
        }

        _wasRested = rested;

        int level = Bond.Level(zdo);
        if (level > _lastLevel)
        {
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize("$bondedcompanion_level_up", name, level.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        _lastLevel = level;
    }

    /// <summary>Starts the change messages from the companion's current state, so nothing is announced on arrival.</summary>
    private static void ResetReports(ZDO zdo)
    {
        _wasInjured = CompanionZdo.IsInjured(zdo);
        _wasRested = CareZdo.IsRested(zdo);
        _lastLevel = Bond.Level(zdo);
    }

    /// <summary>Brings a following companion to its owner when it's far behind or not getting any closer.</summary>
    private static void CatchUp(Player player, ZDO zdo, GameObject instance)
    {
        bool follows = CompanionZdo.Order(zdo) == CompanionOrder.Follow || CompanionZdo.IsInjured(zdo);
        if (!follows || !CanArriveBeside(player))
        {
            ResetStuck(float.MaxValue);
            return;
        }

        Vector3 position = instance != null ? instance.transform.position : zdo.GetPosition();
        float distance = Vector3.Distance(position, player.transform.position);
        if (distance > _catchUpDistance.Value)
        {
            Teleport(player, zdo, instance);
            return;
        }

        bool fighting = instance != null && instance.TryGetComponent(out MonsterAI ai) && ai.GetTargetCreature() != null;
        if (instance == null || fighting || distance < StuckMinDistance || distance < _closestDistance - 1f)
        {
            ResetStuck(distance);
            return;
        }

        if (Time.time - _closestSince > _stuckSeconds.Value)
        {
            Teleport(player, zdo, instance);
        }
    }

    private static void ResetStuck(float distance)
    {
        _closestDistance = distance;
        _closestSince = Time.time;
    }

    /// <summary>
    /// Whether there's somewhere beside the player for the companion to appear: not at sea, swimming, sitting or in
    /// the air. Boats come later, with room for each companion on board.
    /// </summary>
    private static bool CanArriveBeside(Player player)
    {
        return player.IsOnGround()
            && !player.IsSwimming()
            && !player.IsAttached()
            && player.GetStandingOnShip() == null;
    }

    private static void Teleport(Player player, ZDO zdo, GameObject instance)
    {
        Vector3 position = BehindPlayer(player);
        TakeOwnership(zdo);
        if (instance != null && instance.TryGetComponent(out Character character))
        {
            character.transform.position = position;
            character.m_body.position = position;
            character.m_body.linearVelocity = Vector3.zero;
            if (instance.TryGetComponent(out Tameable tameable))
            {
                _ = tameable.m_petEffect.Create(position, Quaternion.identity);
            }
        }

        zdo.SetPosition(position);
        ResetStuck(0f);
    }

    /// <summary>A spot on the ground just behind the player, or their own spot when there's none.</summary>
    private static Vector3 BehindPlayer(Player player)
    {
        Vector3 origin = player.transform.position;
        Vector3 behind = origin - (player.transform.forward * 2.5f);
        return ZoneSystem.instance.GetSolidHeight(behind, out float height, 2) && Mathf.Abs(height - origin.y) < 2f
            ? new Vector3(behind.x, height, behind.z)
            : origin;
    }

    private static void SetPlayerSpawn(Player player, string spawn)
    {
        ZDO zdo = player.m_nview != null ? player.m_nview.GetZDO() : null;
        if (zdo != null && zdo.IsOwner() && zdo.GetString(CompanionZdo.PlayerSpawnKey) != spawn)
        {
            zdo.Set(CompanionZdo.PlayerSpawnKey, spawn);
        }
    }
}
