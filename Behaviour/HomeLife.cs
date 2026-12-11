using System.Collections.Generic;

using BondedCompanion.Care;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// The life of a pet left at home, on whichever client simulates it: by day it roams around the nearest bed its owner
/// claimed for its kind, and at night it sleeps in a bed until morning: one of its owner's, or else a free one, never
/// a bed another pet is using.
/// </summary>
internal static class HomeLife
{
    /// <summary>How far from a pet its owner's beds count as its home.</summary>
    private const float HomeRange = 100f;

    /// <summary>How far from its home a pet looks for a bed to sleep in.</summary>
    private const float BedRange = 60f;

    private const float CheckInterval = 3f;

    private static readonly Dictionary<ZDOID, float> NextCheck = [];

    public static bool IsNight => EnvMan.instance != null && EnvMan.IsNight();

    /// <summary>Each AI update of a pet at home: picks its home bed by day and its sleeping bed at night.</summary>
    public static void Update(MonsterAI ai, ZDO zdo)
    {
        if (NextCheck.TryGetValue(zdo.m_uid, out float next) && Time.time < next)
        {
            return;
        }

        NextCheck[zdo.m_uid] = Time.time + CheckInterval;
        string species = Utils.GetPrefabName(ai.gameObject);
        long owner = CompanionZdo.Owner(zdo);
        CompanionBed home = CompanionBed.NearestClaimed(ai.transform.position, species, owner, HomeRange);
        Vector3 homePoint = home != null ? home.transform.position : CompanionZdo.GuardPoint(zdo);

        if (!IsNight || CompanionZdo.IsInjured(zdo))
        {
            // Morning: it gets up and lives around its home bed again.
            if (CompanionZdo.Order(zdo) != CompanionOrder.Stay || CompanionZdo.GuardPoint(zdo) != homePoint
                || CompanionZdo.Bed(zdo) != Vector3.zero)
            {
                CompanionZdo.SetOrder(zdo, CompanionOrder.Stay, homePoint);
            }

            return;
        }

        Vector3 reserved = CompanionZdo.Bed(zdo);
        CompanionBed bed = reserved != Vector3.zero ? CompanionBed.At(reserved) : null;
        if (bed == null || (bed.ClaimedBy != 0L && bed.ClaimedBy != owner) || bed.IsInUse(zdo, keeping: true))
        {
            bed = CompanionBed.FindFree(zdo, homePoint, BedRange, sheltered: false);
        }

        CompanionZdo.SetBed(zdo, bed != null ? bed.transform.position : Vector3.zero);
    }

    /// <summary>Where a pet at home should be now: its bed at night; otherwise it roams around its home.</summary>
    public static bool SleepSpot(ZDO zdo, out Vector3 bed)
    {
        bed = CompanionZdo.Bed(zdo);
        return bed != Vector3.zero;
    }
}
