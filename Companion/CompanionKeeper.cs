using BepInEx.Configuration;

using BondedCompanion.Behaviour;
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

    /// <summary>The player moving faster than this (metres a second) counts as travelling, for getting stuck.</summary>
    private const float MovingSpeed = 1f;

    /// <summary>Distances between the player and the companion's side to try, nearest last.</summary>
    private static readonly float[] ArrivalGaps = [1.5f, 0.75f];

    /// <summary>Directions to try, in degrees from straight behind the player.</summary>
    private static readonly float[] ArrivalAngles = [0f, 35f, -35f, 70f, -70f, 110f, -110f, 145f, -145f, 180f];

    /// <summary>Further than this, with deep water between, a following companion joins its owner on land at once.</summary>
    private const float WaterCatchUpDistance = 10f;

    private static ConfigEntry<float> _catchUpDistance;
    private static ConfigEntry<float> _stuckDistance;
    private static ConfigEntry<float> _stuckSeconds;

    private static int _solidMask;
    private static int _blockMask;

    private static Player _recordPlayer;
    private static CompanionRecord _record;
    private static ZDOID _current = ZDOID.None;

    private static float _nextTick;
    private static float _nextSnapshot;
    private static float _nextLeftoverCheck;
    private static float _arrivedAt;
    private static float _closestDistance;
    private static float _stuckFor;
    private static float _lastCatchUp;
    private static bool _wasInjured;
    private static bool _wasRested;
    private static int _lastLevel;
    private static int _lastSlots;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _catchUpDistance = config.Bind("Following", "Catch Up Distance", 50f,
            new ConfigDescription(
                "A following companion further away than this many metres appears behind you, for example after you use a portal. (Synced with server)",
                new AcceptableValueRange<float>(20f, 200f), synced));
        _stuckDistance = config.Bind("Following", "Stuck Distance", 20f,
            new ConfigDescription(
                "A following companion can only get stuck further away than this many metres, so it never jumps to you around your base. (Synced with server)",
                new AcceptableValueRange<float>(10f, 100f), synced));
        _stuckSeconds = config.Bind("Following", "Stuck Seconds", 8f,
            new ConfigDescription(
                "A following companion that hasn't got any closer while you've been on the move for this many seconds appears behind you. (Synced with server)",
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

        using (Core.SlowCalls.Time("HomeKeeper"))
        {
            HomeKeeper.Update(player);
        }

        if (Core.SafePatcher.IsOn(Patches.Features.Babies))
        {
            using (Core.SlowCalls.Time("Breeding"))
            {
                Taming.Breeding.Update(player);
            }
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

    /// <summary>When the owner leaves the world: saves their pets and takes them out of the world.</summary>
    public static void OnLogout()
    {
        Player player = Player.m_localPlayer;
        if (player == null || ZNetScene.instance == null || ZDOMan.instance == null)
        {
            return;
        }

        HomeKeeper.OnLogout(player);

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
            && !CompanionZdo.IsHome(zdo)
            && CompanionZdo.Owner(zdo) == player.GetPlayerID()
            && CompanionZdo.CompanionId(zdo) == record.Id
            && CompanionZdo.Spawn(zdo) == record.Spawn;
    }

    /// <summary>Places the companion in this world: where it was told to stay, or behind its owner.</summary>
    private static void Place(Player player, CompanionRecord record)
    {
        bool staysHere = record.Order != (int)CompanionOrder.Follow && record.GuardWorld == ZNet.instance.GetWorldUID();
        GameObject prefab = ZNetScene.instance.GetPrefab(record.Prefab);
        Vector3 position = staysHere ? record.GuardPosition : ArrivalSpot(player, prefab);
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
    /// Removes loaded copies of this player's follower that aren't the current spawn (left behind by a crash), rebuilds
    /// a lost record from a loaded follower of this player's, and keeps the list of their pets at home up to date.
    /// Returns the record to use.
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

            if (CompanionZdo.IsHome(zdo))
            {
                HomeKeeper.OnLoaded(player, zdo);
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
        int slots = Roles.Pouch.Slots(zdo);
        if (level > _lastLevel)
        {
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize("$bondedcompanion_level_up", name, level.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (level >= Bond.PerksLevel && _lastLevel < Bond.PerksLevel)
            {
                player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$bondedcompanion_perks_unlocked", name));
            }

            if (slots > _lastSlots)
            {
                player.Message(MessageHud.MessageType.TopLeft,
                    Localization.instance.Localize("$bondedcompanion_pouch_grew", name, slots.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
        }

        _lastLevel = level;
        _lastSlots = slots;
    }

    /// <summary>Starts the change messages from the companion's current state, so nothing is announced on arrival.</summary>
    private static void ResetReports(ZDO zdo)
    {
        _wasInjured = CompanionZdo.IsInjured(zdo);
        _wasRested = CareZdo.IsRested(zdo);
        _lastLevel = Bond.Level(zdo);
        _lastSlots = Roles.Pouch.Slots(zdo);
    }

    /// <summary>
    /// Brings a following companion to its owner when it's far behind, or stuck: well away and not getting any closer
    /// while the owner travels. Standing still, or pottering about near it, never makes it jump.
    /// </summary>
    private static void CatchUp(Player player, ZDO zdo, GameObject instance)
    {
        float dt = Mathf.Min(Time.time - _lastCatchUp, 1f);
        _lastCatchUp = Time.time;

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

        // Left on the far shore after you swam or sailed: it won't follow through the water, so it joins you on land.
        if (instance != null && distance > WaterCatchUpDistance && Core.SafePatcher.IsOn(Patches.Features.Water)
            && WaterAvoidance.IsWaterBetween(position, player.transform.position, instance.GetComponent<Character>()))
        {
            Teleport(player, zdo, instance);
            return;
        }

        bool fighting = instance != null && instance.TryGetComponent(out MonsterAI ai) && ai.GetTargetCreature() != null;
        if (instance == null || fighting || distance < _stuckDistance.Value || distance < _closestDistance - 1f)
        {
            ResetStuck(distance);
            return;
        }

        if (IsTravelling(player))
        {
            _stuckFor += dt;
        }

        if (_stuckFor > _stuckSeconds.Value)
        {
            Teleport(player, zdo, instance);
        }
    }

    private static bool IsTravelling(Player player)
    {
        Vector3 velocity = player.GetVelocity();
        velocity.y = 0f;
        return velocity.magnitude > MovingSpeed;
    }

    private static void ResetStuck(float distance)
    {
        _closestDistance = distance;
        _stuckFor = 0f;
    }

    /// <summary>
    /// Whether there's somewhere beside the player for the companion to appear: not at sea, swimming, sitting or in
    /// the air. Pets don't board boats; a follower joins you when you land.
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
        Vector3 position = ArrivalSpot(player, instance);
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

    /// <summary>
    /// A clear spot on the ground near the player for the companion (<paramref name="body"/>, its loaded object or
    /// prefab) to appear: behind them if there's room, otherwise beside or in front of them, never inside a wall or
    /// behind one. The player's own spot when there's nowhere else.
    /// </summary>
    private static Vector3 ArrivalSpot(Player player, GameObject body)
    {
        if (_solidMask == 0)
        {
            _solidMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            _blockMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "vehicle");
        }

        Size(body, out float radius, out float height);
        Vector3 origin = player.transform.position;
        Vector3 eye = origin + Vector3.up;
        Vector3 back = -player.transform.forward;
        back.y = 0f;
        back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;

        foreach (float gap in ArrivalGaps)
        {
            foreach (float angle in ArrivalAngles)
            {
                Vector3 spot = origin + (Quaternion.Euler(0f, angle, 0f) * back * (gap + radius));
                if (IsClear(eye, spot, origin.y, radius, height, out Vector3 ground))
                {
                    return ground;
                }
            }
        }

        return origin;
    }

    /// <summary>
    /// Whether the companion fits standing on the ground at <paramref name="spot"/>: ground near the player's height,
    /// nothing between it and the player, and room for its body.
    /// </summary>
    private static bool IsClear(Vector3 eye, Vector3 spot, float floor, float radius, float height, out Vector3 ground)
    {
        ground = spot;
        if (!Physics.Raycast(spot + (Vector3.up * 2f), Vector3.down, out RaycastHit hit, 4f, _solidMask, QueryTriggerInteraction.Ignore)
            || Mathf.Abs(hit.point.y - floor) > 1.5f)
        {
            return false;
        }

        ground = hit.point;
        if (WaterAvoidance.IsWet(ground))
        {
            return false;
        }

        if (Physics.Linecast(eye, ground + Vector3.up, _blockMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        float bottom = radius + 0.2f;
        float top = Mathf.Max(bottom, height - radius);
        return !Physics.CheckCapsule(ground + (Vector3.up * bottom), ground + (Vector3.up * top), radius * 0.9f,
            _blockMask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>The companion's body size from its capsule collider: its half-width and its height.</summary>
    private static void Size(GameObject body, out float radius, out float height)
    {
        radius = 0.5f;
        height = 1.5f;
        CapsuleCollider capsule = body != null ? body.GetComponent<CapsuleCollider>() : null;
        if (capsule == null)
        {
            return;
        }

        float scale = body.transform.lossyScale.x;
        radius = Mathf.Min(capsule.radius * scale, 1.5f);
        height = capsule.direction == 1 ? capsule.height * scale : radius * 2f;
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
