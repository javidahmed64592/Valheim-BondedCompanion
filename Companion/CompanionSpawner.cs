using System;

using BondedCompanion.Care;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>
/// Moves the companion between the character's save and the world: copies it into the record, places it in a world
/// from the record, and takes it out again when its owner leaves.
/// </summary>
internal static class CompanionSpawner
{
    /// <summary>Copies the companion's current state into the record. Readable by anyone, so no ownership needed.</summary>
    public static void Snapshot(ZDO zdo, CompanionRecord record)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(zdo.GetPrefab());
        if (prefab != null)
        {
            record.Prefab = prefab.name;
        }

        record.Name = zdo.GetString(ZDOVars.s_tamedName);
        record.NameAuthor = zdo.GetString(ZDOVars.s_tamedNameAuthor);
        record.Level = Math.Max(1, zdo.GetInt(ZDOVars.s_level, 1));
        record.Health = zdo.GetFloat(ZDOVars.s_health, 0f);
        record.Saddle = zdo.GetBool(ZDOVars.s_haveSaddleHash);
        record.Order = (int)CompanionZdo.Order(zdo);
        record.Combat = (int)CompanionZdo.Combat(zdo);
        if (record.Order != (int)CompanionOrder.Follow)
        {
            record.GuardPosition = CompanionZdo.GuardPoint(zdo);
            record.GuardWorld = ZNet.instance.GetWorldUID();
        }

        long injuredUntil = CompanionZdo.InjuredUntil(zdo);
        record.InjuredSeconds = injuredUntil == 0L
            ? 0f
            : Mathf.Max(1f, (float)(new DateTime(injuredUntil) - ZNet.instance.GetTime()).TotalSeconds);

        record.Gear = PetGear.Save(zdo);
        record.Pouch = Roles.Pouch.Save(zdo);
        record.BondXp = CareZdo.BondXp(zdo);
        record.WellFedTier = CareZdo.WellFedTier(zdo);
        record.WellFedSeconds = record.WellFedTier > 0 ? CareZdo.SecondsLeft(CareZdo.WellFedUntil(zdo)) : 0f;
        record.RestedSeconds = CareZdo.SecondsLeft(CareZdo.RestedUntil(zdo));
        record.ContentSeconds = CareZdo.SecondsLeft(CareZdo.ContentUntil(zdo));

        long fed = zdo.GetLong(ZDOVars.s_tameLastFeeding);
        record.SecondsSinceFed = fed == 0L
            ? float.MaxValue
            : Mathf.Max(0f, (float)(ZNet.instance.GetTime() - new DateTime(fed)).TotalSeconds);
    }

    /// <summary>
    /// Places the companion in the world at <paramref name="position"/> as a new spawn, owned by this client. Returns
    /// its ZDO, or null when the animal doesn't exist in this game (a removed mod's creature).
    /// </summary>
    public static ZDO Spawn(CompanionRecord record, Player owner, Vector3 position)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(record.Prefab);
        if (prefab == null || prefab.GetComponent<Tameable>() == null || prefab.GetComponent<MonsterAI>() == null)
        {
            BondedCompanionPlugin._log.LogWarning($"Can't place the companion: there's no tameable creature called {record.Prefab}.");
            return null;
        }

        Quaternion rotation = Quaternion.LookRotation(Flat(owner.transform.position - position));
        GameObject go = UnityEngine.Object.Instantiate(prefab, position, rotation);
        ZNetView nview = go.GetComponent<ZNetView>();
        Character character = go.GetComponent<Character>();
        MonsterAI ai = go.GetComponent<MonsterAI>();
        Tameable tameable = go.GetComponent<Tameable>();
        ZDO zdo = nview.GetZDO();

        record.Spawn = Guid.NewGuid().ToString("N");
        CompanionZdo.SetOwner(zdo, owner, record.Id, record.Spawn);
        CompanionZdo.SetCombat(zdo, (CombatMode)record.Combat);

        bool sameWorld = record.GuardWorld == ZNet.instance.GetWorldUID();
        CompanionOrder order = sameWorld ? (CompanionOrder)record.Order : CompanionOrder.Follow;
        CompanionZdo.SetOrder(zdo, order, sameWorld ? record.GuardPosition : position);

        PetGear.Load(zdo, record.Gear);
        Roles.Pouch.Load(zdo, record.Pouch);
        CareZdo.SetBondXp(zdo, record.BondXp);
        if (record.WellFedTier > 0 && record.WellFedSeconds > 0f)
        {
            CareZdo.SetWellFed(zdo, record.WellFedTier, CareZdo.Until(record.WellFedSeconds));
        }

        CareZdo.SetRestedUntil(zdo, CareZdo.Until(record.RestedSeconds));
        CareZdo.SetContentUntil(zdo, CareZdo.Until(record.ContentSeconds));

        // The level sets maximum health, which now includes the bond and food set above.
        character.SetLevel(record.Level);
        ai.MakeTame();
        zdo.Set(ZDOVars.s_tamedName, record.Name ?? "");
        zdo.Set(ZDOVars.s_tamedNameAuthor, record.NameAuthor ?? "");
        zdo.Set(ZDOVars.s_follow, "");
        if (record.Saddle && tameable.m_saddle != null)
        {
            zdo.Set(ZDOVars.s_haveSaddleHash, true);
            tameable.SetSaddle(true);
        }

        if (record.SecondsSinceFed < 1e7f)
        {
            zdo.Set(ZDOVars.s_tameLastFeeding, ZNet.instance.GetTime().AddSeconds(-record.SecondsSinceFed).Ticks);
        }

        if (record.InjuredSeconds > 0f)
        {
            CompanionZdo.SetInjuredUntil(zdo, ZNet.instance.GetTime().AddSeconds(record.InjuredSeconds).Ticks);
        }

        if (record.Health > 0f)
        {
            character.SetHealth(Mathf.Min(record.Health, character.GetMaxHealth()));
        }

        return zdo;
    }

    /// <summary>Takes the companion out of the world, whether or not it's loaded here.</summary>
    public static void Despawn(ZDO zdo, bool flush)
    {
        if (zdo == null || !zdo.IsValid())
        {
            return;
        }

        if (!zdo.IsOwner())
        {
            zdo.SetOwner(ZDOMan.GetSessionID());
        }

        ZNetView instance = ZNetScene.instance.FindInstance(zdo);
        if (instance != null)
        {
            ZNetScene.instance.Destroy(instance.gameObject);
        }
        else
        {
            ZDOMan.instance.DestroyZDO(zdo);
        }

        if (flush)
        {
            // When logging out the game shuts down before its next update would send this.
            ZDOMan.instance.SendDestroyed();
        }
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude < 0.01f ? Vector3.forward : direction;
    }
}
