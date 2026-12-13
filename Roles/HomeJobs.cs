using System.Collections.Generic;

using BepInEx.Configuration;

using BondedCompanion.Behaviour;
using BondedCompanion.Care;
using BondedCompanion.Companion;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// What a pet at home does with its collar's role, on whichever client simulates it, while its owner is in the world
/// (pets at home only exist then). It works within a range of its home bed that grows with the bond:
/// <list type="bullet">
/// <item>Hunter: by day, hunts wild prey animals and carries what they drop into its pouch.</item>
/// <item>Healer: day and night, heals its owner's hurt pets at home, and their injuries heal twice as fast.</item>
/// <item>Forager: by day, gathers wild plants that grow back into its pouch.</item>
/// <item>Scout: day and night, keeps the map around its home explored for its owner.</item>
/// <item>Hauler: by day, moves what's in its owner's pets' pouches at home into their chests nearby.</item>
/// </list>
/// With a full pouch, a hunter or forager stops working and lazes around its bed. The healer, scout and hauler work
/// from their owner's client (see <see cref="Work"/>), which owns pets at home.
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

    /// <summary>How often a scout at home explores the map, and a hauler empties the pouches.</summary>
    private const float ExploreInterval = 10f;
    private const float HaulInterval = 30f;

    private const string DefaultPrey = "Deer, Hare, Neck, Boar, Chicken";

    private static BondScaled _range;
    private static BondScaled _exploreRange;
    private static ConfigEntry<string> _prey;
    private static string _parsedPrey;
    private static HashSet<string> _preyNames = [];

    /// <summary>Where each hunter's recent kills fell, and when.</summary>
    private static readonly Dictionary<ZDOID, List<(Vector3 Spot, float Time)>> Kills = [];

    /// <summary>The item each hunter is going to pick up.</summary>
    private static readonly Dictionary<ZDOID, ItemDrop> Fetching = [];
    private static readonly Dictionary<ZDOID, float> NextSearch = [];

    /// <summary>When each scout or hauler at home next explores or hauls.</summary>
    private static readonly Dictionary<ZDOID, float> NextWork = [];
    private static float _nextTick;

    /// <summary>Items a hunter couldn't fit in its pouch, left for its owner.</summary>
    private static readonly HashSet<ItemDrop> Skipped = [];

    private static readonly Collider[] Hits = new Collider[128];
    private static int _itemMask;

    public static void BindConfig(ConfigFile config)
    {
        _range = new BondScaled(config, "Roles", "Home Job Range",
            "How far from its bed, in metres, a pet at home hunts, heals, gathers or hauls", 20f, 2.2f, 100f);
        _exploreRange = new BondScaled(config, "Roles", "Scout Home Map Range",
            "How far around its home, in metres, a scout at home keeps your map explored", 150f, 20f, 1000f);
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

    public static float ExploreRange(ZDO zdo)
    {
        return _exploreRange.At(zdo);
    }

    /// <summary>The pet's job: its role when it's at home and not injured, otherwise none.</summary>
    public static PetRole Job(ZDO zdo)
    {
        return zdo != null && CompanionZdo.IsHome(zdo) && !CompanionZdo.IsInjured(zdo) && Bond.PerksUnlocked(zdo)
            ? PetGear.Role(zdo)
            : PetRole.None;
    }

    /// <summary>Its home bed: by day, a pet at home's guard point is its bed.</summary>
    private static Vector3 Home(ZDO zdo)
    {
        return CompanionZdo.GuardPoint(zdo);
    }

    /// <summary>
    /// A working pet's target: a hunter's prey near home. It keeps the one it has
    /// while that's still wanted and not too far from home. Null when it isn't working or finds nothing, so its
    /// combat mode decides instead and it still defends itself.
    /// </summary>
    public static Character JobTarget(MonsterAI ai, ZDO zdo, Character current)
    {
        PetRole job = Job(zdo);
        if (job != PetRole.Hunter || HomeLife.IsNight || !ai.TryGetComponent(out Character pet) || !Pouch.HasEmptySlot(pet))
        {
            return null;
        }

        Vector3 home = Home(zdo);
        float range = Range(zdo);
        return current != null && Wanted(ai, current)
            && Vector3.Distance(current.transform.position, home) <= range + LeashMargin
            ? current
            : Nearest(ai, home, range);
    }

    /// <summary>Whether a hunter would hunt this.</summary>
    private static bool Wanted(MonsterAI ai, Character other)
    {
        return other != null && !other.IsDead() && !other.IsPlayer() && !other.IsTamed()
            && BaseAI.IsEnemy(ai.m_character, other) && IsPrey(other);
    }

    private static Character Nearest(MonsterAI ai, Vector3 home, float range)
    {
        Character nearest = null;
        float best = float.MaxValue;
        foreach (Character other in Character.GetAllCharacters())
        {
            if (Vector3.Distance(other.transform.position, home) > range || !Wanted(ai, other))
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

    /// <summary>Whether the healer, scout and hauler at home work this frame: once a second.</summary>
    public static bool ShouldWork()
    {
        if (Time.time < _nextTick)
        {
            return false;
        }

        _nextTick = Time.time + 1f;
        return true;
    }

    /// <summary>
    /// Once a second on its owner's client, for each of their pets at home: a healer heals, a scout explores the map
    /// around home, and a hauler empties pouches into chests.
    /// </summary>
    public static void Work(Player player, ZDO zdo)
    {
        PetRole job = Job(zdo);
        if (job is not (PetRole.Healer or PetRole.Scout or PetRole.Hauler) || (job == PetRole.Hauler && HomeLife.IsNight)
            || !Due(zdo, job))
        {
            return;
        }

        switch (job)
        {
            case PetRole.Healer:
                Heal(player, zdo);
                break;
            case PetRole.Scout:
                Minimap.instance?.Explore(Home(zdo), ExploreRange(zdo));
                break;
            default:
                Haul(player, zdo);
                break;
        }
    }

    /// <summary>Whether a scout or hauler is due to work again; the healer works every second.</summary>
    private static bool Due(ZDO zdo, PetRole job)
    {
        if (job == PetRole.Healer)
        {
            return true;
        }

        if (NextWork.TryGetValue(zdo.m_uid, out float next) && Time.time < next)
        {
            return false;
        }

        NextWork[zdo.m_uid] = Time.time + (job == PetRole.Scout ? ExploreInterval : HaulInterval);
        return true;
    }

    /// <summary>The owner's pets at home within the pet's work range of its home, loaded here, itself included.</summary>
    private static List<Character> PetsNearHome(Player player, ZDO zdo)
    {
        Vector3 home = Home(zdo);
        float range = Range(zdo);
        List<Character> pets = [];
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            ZDO other = !character.IsPlayer() && nview != null && nview.IsValid() ? nview.GetZDO() : null;
            if (other != null && CompanionZdo.IsCompanion(other) && CompanionZdo.IsHome(other)
                && CompanionZdo.Owner(other) == player.GetPlayerID() && !character.IsDead()
                && Vector3.Distance(character.transform.position, home) <= range)
            {
                pets.Add(character);
            }
        }

        return pets;
    }

    /// <summary>A healer heals the hurt pets near home, and takes a second more off each injured one's recovery.</summary>
    private static void Heal(Player player, ZDO zdo)
    {
        float health = RolePerks.HealerHeal(zdo);
        foreach (Character pet in PetsNearHome(player, zdo))
        {
            if (pet.GetHealth() < pet.GetMaxHealth())
            {
                pet.Heal(health, showText: false);
            }

            ZDO other = pet.m_nview.GetZDO();
            long until = CompanionZdo.InjuredUntil(other);
            if (until != 0L && other.IsOwner())
            {
                CompanionZdo.SetInjuredUntil(other, until - System.TimeSpan.TicksPerSecond);
            }
        }
    }

    /// <summary>
    /// A hauler moves what's in the pouches of the pets near home into chests near home that its owner may open:
    /// each item into a chest that already holds some first, then any with room. Whatever finds no room stays.
    /// </summary>
    private static void Haul(Player player, ZDO zdo)
    {
        List<Container> chests = Chests(player, Home(zdo), Range(zdo));
        if (chests.Count == 0)
        {
            return;
        }

        int moved = 0;
        foreach (Character pet in PetsNearHome(player, zdo))
        {
            Container pouch = Pouch.Of(pet);
            Inventory from = pouch.GetInventory();
            if (from == null || pouch.IsInUse() || !pet.m_nview.IsOwner())
            {
                continue;
            }

            foreach (ItemDrop.ItemData item in new List<ItemDrop.ItemData>(from.GetAllItems()))
            {
                Inventory to = ChestFor(chests, item);
                if (to != null)
                {
                    moved += item.m_stack;
                    _ = to.AddItem(item.Clone());
                    _ = from.RemoveItem(item);
                }
            }
        }

        if (moved > 0)
        {
            player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$bondedcompanion_hauler_stored",
                CompanionText.Name(zdo, null), moved.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>The chest for an item: one with the same item and room for it all, otherwise any with room.</summary>
    private static Inventory ChestFor(List<Container> chests, ItemDrop.ItemData item)
    {
        Inventory any = null;
        foreach (Container chest in chests)
        {
            Inventory inventory = chest.GetInventory();
            if (!inventory.CanAddItem(item))
            {
                continue;
            }

            if (inventory.ContainsItemByName(item.m_shared.m_name))
            {
                return inventory;
            }

            any ??= inventory;
        }

        return any;
    }

    /// <summary>
    /// Built chests near home that the player may open and no one has open, made ours so their changes are saved.
    /// Carts and ships' holds aren't chests.
    /// </summary>
    private static List<Container> Chests(Player player, Vector3 home, float range)
    {
        List<Piece> pieces = [];
        Piece.GetAllPiecesInRadius(home, range, pieces);
        List<Container> chests = [];
        foreach (Piece piece in pieces)
        {
            if (!piece.TryGetComponent(out Container chest) || chest.m_wagon != null || chest.m_nview == null
                || !chest.m_nview.IsValid() || chest.GetComponentInParent<Ship>() != null || chest.GetInventory() == null
                || !chest.CheckAccess(player.GetPlayerID())
                || !PrivateArea.CheckAccess(chest.transform.position, 0f, flash: false)
                || chest.IsInUse() || chest.m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1)
            {
                continue;
            }

            if (!chest.m_nview.IsOwner())
            {
                chest.m_nview.ClaimOwnership();
            }

            // Catches up with any change its last owner made.
            _ = chest.Load();
            chests.Add(chest);
        }

        return chests;
    }
}
