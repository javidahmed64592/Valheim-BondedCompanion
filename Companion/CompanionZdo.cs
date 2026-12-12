using BondedCompanion.Care;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>What a companion does when it isn't fighting.</summary>
internal enum CompanionOrder
{
    Follow = 0,
    Stay = 1,
    Guard = 2,
}

/// <summary>When a companion fights.</summary>
internal enum CombatMode
{
    /// <summary>Never starts a fight, but fights back when attacked.</summary>
    Passive = 0,

    /// <summary>Only fights what is attacking its owner or itself.</summary>
    Defensive = 1,

    /// <summary>Also seeks out enemies near its owner or post.</summary>
    Offensive = 2,
}

/// <summary>
/// The companion's network data. It's the only thing other players need: whose companion it is, what it was told to do
/// and whether it's injured. Only the ZDO owner writes it.
/// </summary>
internal static class CompanionZdo
{
    /// <summary>The owner's player ID (Player.GetPlayerID), which stays the same across sessions.</summary>
    private static readonly int OwnerKey = "bondedcompanion_owner".GetStableHashCode();

    /// <summary>The owner's character this session. It changes when they log in again or respawn.</summary>
    private static readonly int OwnerCharacterUserKey = "bondedcompanion_owner_char_user".GetStableHashCode();

    private static readonly int OwnerCharacterIdKey = "bondedcompanion_owner_char_id".GetStableHashCode();

    private static readonly int OwnerNameKey = "bondedcompanion_owner_name".GetStableHashCode();

    /// <summary>The companion's lasting ID, kept in the owner's save.</summary>
    private static readonly int CompanionIdKey = "bondedcompanion_id".GetStableHashCode();

    /// <summary>Which spawn of the companion this is: a copy with an older spawn is a leftover to remove.</summary>
    private static readonly int SpawnKey = "bondedcompanion_spawn".GetStableHashCode();

    private static readonly int OrderKey = "bondedcompanion_order".GetStableHashCode();
    private static readonly int GuardPointKey = "bondedcompanion_guard_point".GetStableHashCode();
    private static readonly int CombatModeKey = "bondedcompanion_combat_mode".GetStableHashCode();

    /// <summary>When the injury ends by itself, in ZNet time ticks; 0 when not injured.</summary>
    private static readonly int InjuredUntilKey = "bondedcompanion_injured_until".GetStableHashCode();

    /// <summary>
    /// A pet left at home: it lives in this world near its owner's beds instead of travelling with them, so it's never
    /// a leftover to remove.
    /// </summary>
    private static readonly int HomeKey = "bondedcompanion_home".GetStableHashCode();

    /// <summary>Where the bed it's using or heading for is (beds don't move); zero when none.</summary>
    private static readonly int BedKey = "bondedcompanion_bed".GetStableHashCode();

    /// <summary>The lasting ids (see CompanionBed.Id) of the beds under the guard point and at the bed, or "".</summary>
    private static readonly int GuardBedKey = "bondedcompanion_guard_bed".GetStableHashCode();
    private static readonly int BedIdKey = "bondedcompanion_bed_id".GetStableHashCode();

    /// <summary>On the owner's player: the spawn of their companion, so others can spot a leftover copy.</summary>
    public static readonly int PlayerSpawnKey = "bondedcompanion_player_spawn".GetStableHashCode();

    public static bool IsCompanion(ZDO zdo)
    {
        return zdo != null && zdo.GetLong(OwnerKey) != 0L;
    }

    public static long Owner(ZDO zdo)
    {
        return zdo.GetLong(OwnerKey);
    }

    public static ZDOID OwnerCharacter(ZDO zdo)
    {
        return new ZDOID(zdo.GetLong(OwnerCharacterUserKey), (uint)zdo.GetLong(OwnerCharacterIdKey));
    }

    public static string OwnerName(ZDO zdo)
    {
        return zdo.GetString(OwnerNameKey);
    }

    public static string CompanionId(ZDO zdo)
    {
        return zdo.GetString(CompanionIdKey);
    }

    public static string Spawn(ZDO zdo)
    {
        return zdo.GetString(SpawnKey);
    }

    public static CompanionOrder Order(ZDO zdo)
    {
        return (CompanionOrder)zdo.GetInt(OrderKey);
    }

    public static Vector3 GuardPoint(ZDO zdo)
    {
        return zdo.GetVec3(GuardPointKey, zdo.GetPosition());
    }

    public static CombatMode Combat(ZDO zdo)
    {
        return (CombatMode)zdo.GetInt(CombatModeKey, (int)CombatMode.Defensive);
    }

    public static long InjuredUntil(ZDO zdo)
    {
        return zdo.GetLong(InjuredUntilKey);
    }

    public static bool IsInjured(ZDO zdo)
    {
        return zdo != null && zdo.GetLong(InjuredUntilKey) != 0L;
    }

    public static bool IsHome(ZDO zdo)
    {
        return zdo != null && zdo.GetBool(HomeKey);
    }

    /// <summary>The bed the pet is using or heading for, or zero.</summary>
    public static Vector3 Bed(ZDO zdo)
    {
        return zdo.GetVec3(BedKey, Vector3.zero);
    }

    public static void SetHome(ZDO zdo, bool home)
    {
        zdo.Set(HomeKey, home);
    }

    /// <summary>Marks the bed at <paramref name="bed"/> as this pet's for now, or none with zero.</summary>
    public static void SetBed(ZDO zdo, Vector3 bed)
    {
        if (Bed(zdo) != bed)
        {
            zdo.Set(BedKey, bed);
            zdo.Set(BedIdKey, BedIdAt(bed));
        }
    }

    /// <summary>
    /// After its beds moved: the guard point and the bed it's using follow them to where they are now, so it doesn't
    /// stay, sleep or roam around where a bed used to be. The caller owns the ZDO.
    /// </summary>
    public static void FollowMovedBeds(ZDO zdo)
    {
        if (FollowBed(zdo, GuardBedKey, GuardPoint(zdo), out Vector3 guardPoint))
        {
            zdo.Set(GuardPointKey, guardPoint);
        }

        Vector3 bed = Bed(zdo);
        if (bed != Vector3.zero && FollowBed(zdo, BedIdKey, bed, out Vector3 newBed))
        {
            zdo.Set(BedKey, newBed);
        }
    }

    /// <summary>
    /// Whether the bed whose id is under <paramref name="idKey"/> is no longer at <paramref name="was"/>, and where it
    /// is now. A pet given its spot before beds had ids learns the id of the bed there, if there is one.
    /// </summary>
    private static bool FollowBed(ZDO zdo, int idKey, Vector3 was, out Vector3 now)
    {
        now = was;
        string id = zdo.GetString(idKey);
        if (id.Length == 0)
        {
            id = BedIdAt(was);
            if (id.Length > 0)
            {
                zdo.Set(idKey, id);
            }

            return false;
        }

        CompanionBed bed = CompanionBed.WithId(id, was);
        now = bed != null ? bed.transform.position : was;
        return (now - was).sqrMagnitude > 0.01f;
    }

    private static string BedIdAt(Vector3 position)
    {
        CompanionBed bed = position == Vector3.zero ? null : CompanionBed.At(position);
        return bed != null ? bed.Id : "";
    }

    /// <summary>Marks the animal as the companion of <paramref name="player"/>. The caller owns the ZDO.</summary>
    public static void SetOwner(ZDO zdo, Player player, string companionId, string spawn)
    {
        zdo.Set(OwnerKey, player.GetPlayerID());
        SetOwnerCharacter(zdo, player);
        zdo.Set(CompanionIdKey, companionId);
        zdo.Set(SpawnKey, spawn);
    }

    /// <summary>Points the companion at the owner's current character, after they log in again or respawn.</summary>
    public static void SetOwnerCharacter(ZDO zdo, Player player)
    {
        ZDOID character = player.GetZDOID();
        zdo.Set(OwnerCharacterUserKey, character.UserID);
        zdo.Set(OwnerCharacterIdKey, character.ID);
        zdo.Set(OwnerNameKey, player.GetPlayerName());
    }

    /// <summary>Turns the companion back into an ordinary tame.</summary>
    public static void Clear(ZDO zdo)
    {
        zdo.Set(OwnerKey, 0L);
        zdo.Set(OwnerCharacterUserKey, 0L);
        zdo.Set(OwnerCharacterIdKey, 0L);
        zdo.Set(OwnerNameKey, "");
        zdo.Set(CompanionIdKey, "");
        zdo.Set(SpawnKey, "");
        zdo.Set(OrderKey, 0);
        zdo.Set(CombatModeKey, (int)CombatMode.Defensive);
        zdo.Set(InjuredUntilKey, 0L);
        zdo.Set(HomeKey, false);
        zdo.Set(BedKey, Vector3.zero);
    }

    /// <summary>A new order, which also lets go of any bed it was using.</summary>
    public static void SetOrder(ZDO zdo, CompanionOrder order, Vector3 guardPoint)
    {
        zdo.Set(OrderKey, (int)order);
        zdo.Set(GuardPointKey, guardPoint);
        zdo.Set(GuardBedKey, BedIdAt(guardPoint));
        SetBed(zdo, Vector3.zero);
    }

    public static void SetCombat(ZDO zdo, CombatMode mode)
    {
        zdo.Set(CombatModeKey, (int)mode);
    }

    public static void SetInjuredUntil(ZDO zdo, long ticks)
    {
        zdo.Set(InjuredUntilKey, ticks);
    }
}
