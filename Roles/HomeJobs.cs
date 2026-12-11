using System.Collections.Generic;

using BepInEx.Configuration;

using BondedCompanion.Behaviour;
using BondedCompanion.Companion;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// What a pet at home does with its collar's role, on whichever client simulates it, while its owner is in the world
/// (pets at home only exist then). It works within a range of its home bed that grows with the bond:
/// <list type="bullet">
/// <item>Hunter: by day, hunts wild prey animals and carries what they drop into its pouch.</item>
/// <item>Guardian: day and night, fights enemies that come near its home.</item>
/// <item>Forager: by day, gathers wild plants that grow back into its pouch.</item>
/// </list>
/// With a full pouch, a hunter or forager stops working and lazes around its bed.
/// </summary>
internal static class HomeJobs
{
    /// <summary>How far beyond its work range a pet chases or fetches before giving up and going home.</summary>
    private const float LeashMargin = 10f;

    /// <summary>How long after a kill the hunter looks for what it dropped, and how far from where it fell.</summary>
    private const float LootSeconds = 60f;
    private const float LootRadius = 4f;

    /// <summary>How close it gets to an item on the ground before taking it, beyond its own size.</summary>
    private const float PickReach = 1.2f;

    private const float SearchInterval = 1f;

    private const string DefaultPrey = "Deer, Hare, Neck, Boar, Chicken";

    private static BondScaled _range;
    private static ConfigEntry<string> _prey;
    private static string _parsedPrey;
    private static HashSet<string> _preyNames = [];

    /// <summary>Where each hunter's recent kills fell, and when.</summary>
    private static readonly Dictionary<ZDOID, List<(Vector3 Spot, float Time)>> Kills = [];

    /// <summary>The item each hunter is going to pick up.</summary>
    private static readonly Dictionary<ZDOID, ItemDrop> Fetching = [];
    private static readonly Dictionary<ZDOID, float> NextSearch = [];

    /// <summary>Items a hunter couldn't fit in its pouch, left for its owner.</summary>
    private static readonly HashSet<ItemDrop> Skipped = [];

    private static readonly Collider[] Hits = new Collider[128];
    private static int _itemMask;

    public static void BindConfig(ConfigFile config)
    {
        _range = new BondScaled(config, "Roles", "Home Job Range",
            "How far from its bed, in metres, a pet at home hunts, guards or gathers", 20f, 2.2f, 100f);
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _prey = config.Bind("Roles", "Hunter Prey", DefaultPrey,
            new ConfigDescription(
                "The wild creatures a hunter at home hunts, by prefab name, separated by commas. Tames are never hunted. (Synced with server)",
                null, synced));
    }

    public static float Range(ZDO zdo)
    {
        return _range.At(zdo);
    }

    /// <summary>The pet's job: its role when it's at home and not injured, otherwise none.</summary>
    public static PetRole Job(ZDO zdo)
    {
        return zdo != null && CompanionZdo.IsHome(zdo) && !CompanionZdo.IsInjured(zdo) ? PetGear.Role(zdo) : PetRole.None;
    }

    /// <summary>Its home bed: by day, a pet at home's guard point is its bed.</summary>
    private static Vector3 Home(ZDO zdo)
    {
        return CompanionZdo.GuardPoint(zdo);
    }

    /// <summary>
    /// After the AI picked its target: a working hunter picks prey near home, and a guardian an enemy near home.
    /// Returns true when it chose the target here; otherwise its combat mode decides, so it still defends itself.
    /// </summary>
    public static bool ChooseTarget(MonsterAI ai, ZDO zdo, ref bool canHear, ref bool canSee)
    {
        PetRole job = Job(zdo);
        bool working = job == PetRole.Guardian
            || (job == PetRole.Hunter && !HomeLife.IsNight && ai.TryGetComponent(out Character pet) && Pouch.HasEmptySlot(pet));
        if (!working)
        {
            return false;
        }

        Vector3 home = Home(zdo);
        float range = Range(zdo);
        Character before = ai.m_targetCreature;
        Character target = before;
        if (target == null || !Wanted(job, ai, target)
            || Vector3.Distance(target.transform.position, home) > range + LeashMargin)
        {
            target = Nearest(job, ai, home, range);
        }

        if (target == null)
        {
            return false;
        }

        ai.m_targetCreature = target;
        ai.m_targetStatic = null;
        if (target != before || !(canHear || canSee))
        {
            // Vanilla sensed its own choice before this ran; this target is sensed here instead.
            canHear = ai.CanHearTarget(target);
            canSee = ai.CanSeeTarget(target);
            if (canHear || canSee)
            {
                ai.m_timeSinceSensedTargetCreature = 0f;
            }
        }

        return true;
    }

    /// <summary>Whether a hunter would hunt this, or a guardian fight it.</summary>
    private static bool Wanted(PetRole job, MonsterAI ai, Character other)
    {
        if (other == null || other.IsDead() || other.IsPlayer() || other.IsTamed() || !BaseAI.IsEnemy(ai.m_character, other))
        {
            return false;
        }

        bool prey = IsPrey(other);
        return job == PetRole.Hunter ? prey : !prey && other.GetFaction() != Character.Faction.AnimalsVeg;
    }

    private static Character Nearest(PetRole job, MonsterAI ai, Vector3 home, float range)
    {
        Character nearest = null;
        float best = float.MaxValue;
        foreach (Character other in Character.GetAllCharacters())
        {
            if (Vector3.Distance(other.transform.position, home) > range || !Wanted(job, ai, other))
            {
                continue;
            }

            float distance = Vector3.Distance(other.transform.position, ai.transform.position);
            if (distance < best)
            {
                best = distance;
                nearest = other;
            }
        }

        return nearest;
    }

    private static bool IsPrey(Character character)
    {
        string text = _prey.Value;
        if (text != _parsedPrey)
        {
            _parsedPrey = text;
            _preyNames = [];
            foreach (string name in text.Split(','))
            {
                if (name.Trim().Length > 0)
                {
                    _ = _preyNames.Add(name.Trim().ToLowerInvariant());
                }
            }
        }

        return _preyNames.Contains(Utils.GetPrefabName(character.gameObject).ToLowerInvariant());
    }

    /// <summary>When a creature dies: if a hunter at home simulated here killed it, it remembers where.</summary>
    public static void OnDeath(Character dead)
    {
        Character killer = dead.m_lastHit?.GetAttacker();
        ZNetView nview = killer != null ? killer.m_nview : null;
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || Job(nview.GetZDO()) != PetRole.Hunter)
        {
            return;
        }

        ZDOID id = nview.GetZDO().m_uid;
        if (!Kills.TryGetValue(id, out List<(Vector3 Spot, float Time)> kills))
        {
            kills = [];
            Kills[id] = kills;
        }

        _ = kills.RemoveAll(kill => Time.time - kill.Time > LootSeconds);
        kills.Add((dead.transform.position, Time.time));
    }

    /// <summary>
    /// In place of idle wandering by day: a hunter fetches its kills' loot and a forager gathers. Returns true while
    /// it's busy, so it doesn't wander.
    /// </summary>
    public static bool Steer(BaseAI ai, ZDO zdo, float dt)
    {
        PetRole job = HomeLife.IsNight ? PetRole.None : Job(zdo);
        if (job != PetRole.Forager)
        {
            Scavenging.Forget(zdo);
        }

        if (job != PetRole.Hunter)
        {
            _ = Fetching.Remove(zdo.m_uid);
        }

        float range = Range(zdo);
        return job switch
        {
            PetRole.Forager => Scavenging.Gather(ai, zdo, Home(zdo), range, range + LeashMargin, dt),
            PetRole.Hunter => FetchLoot(ai, zdo, dt),
            _ => false,
        };
    }

    /// <summary>Walks to something its kills dropped and takes it into the pouch.</summary>
    private static bool FetchLoot(BaseAI ai, ZDO zdo, float dt)
    {
        ZDOID id = zdo.m_uid;
        if (!ai.TryGetComponent(out Character pet) || !Pouch.HasEmptySlot(pet))
        {
            _ = Fetching.Remove(id);
            return false;
        }

        if (!Fetching.TryGetValue(id, out ItemDrop item) || item == null || !item.m_nview.IsValid())
        {
            if (NextSearch.TryGetValue(id, out float next) && Time.time < next)
            {
                return false;
            }

            NextSearch[id] = Time.time + SearchInterval;
            item = FindLoot(id);
            if (item == null)
            {
                _ = Fetching.Remove(id);
                return false;
            }

            Fetching[id] = item;
        }

        Vector3 spot = item.transform.position;
        float distance = Utils.DistanceXZ(spot, pet.transform.position);
        if (distance > pet.GetRadius() + PickReach)
        {
            _ = ai.MoveTo(dt, spot, 0f, run: distance > 6f);
            return true;
        }

        ai.StopMoving();
        if (!item.CanPickup())
        {
            // Whoever simulates the item hands it over; it's taken once it's ours.
            item.RequestOwn();
            return true;
        }

        _ = Fetching.Remove(id);
        if (Pouch.Add(pet, item.m_itemData.Clone()))
        {
            item.m_nview.Destroy();
        }
        else
        {
            _ = Skipped.Add(item);
        }

        return true;
    }

    /// <summary>Something on the ground where one of this hunter's recent kills fell.</summary>
    private static ItemDrop FindLoot(ZDOID hunter)
    {
        if (!Kills.TryGetValue(hunter, out List<(Vector3 Spot, float Time)> kills))
        {
            return null;
        }

        _ = kills.RemoveAll(kill => Time.time - kill.Time > LootSeconds);
        _ = Skipped.RemoveWhere(item => item == null);
        if (_itemMask == 0)
        {
            _itemMask = LayerMask.GetMask("item");
        }

        foreach ((Vector3 spot, float _) in kills)
        {
            int count = Physics.OverlapSphereNonAlloc(spot, LootRadius, Hits, _itemMask);
            for (int i = 0; i < count; i++)
            {
                ItemDrop item = Hits[i].GetComponentInParent<ItemDrop>();
                if (item != null && item.m_nview != null && item.m_nview.IsValid() && !Skipped.Contains(item))
                {
                    return item;
                }
            }
        }

        return null;
    }
}
