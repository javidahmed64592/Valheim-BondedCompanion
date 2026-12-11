using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// When its owner goes to bed, a companion nearby goes to a bed too (one of its owner's, or a free one that no other
/// pet is using), and wakes up rested with them in the morning. Getting up without sleeping, or waking, sends it back
/// to what it was doing.
/// </summary>
internal static class Bedtime
{
    /// <summary>How near the player's bed the companion and its own bed must be.</summary>
    public const float Range = 60f;

    private static bool _waiting;
    private static CompanionOrder _order;
    private static Vector3 _guardPoint;
    private static ZDOID _companion = ZDOID.None;

    /// <summary>The local player lay down in a bed: sends their companion to its bed, if both are nearby.</summary>
    public static void OnLayDown(Player player)
    {
        ZDO zdo = CompanionKeeper.Current();
        if (_waiting || zdo == null || CompanionZdo.IsInjured(zdo)
            || Vector3.Distance(zdo.GetPosition(), player.transform.position) > Range)
        {
            return;
        }

        CompanionBed bed = CompanionBed.FindFree(zdo, player.transform.position, Range, sheltered: true);
        if (bed == null)
        {
            return;
        }

        _waiting = true;
        _companion = zdo.m_uid;
        _order = CompanionZdo.Order(zdo);
        _guardPoint = CompanionZdo.GuardPoint(zdo);
        CompanionKeeper.TakeOwnership(zdo);
        CompanionZdo.SetOrder(zdo, CompanionOrder.Stay, bed.transform.position);
        CompanionZdo.SetBed(zdo, bed.transform.position);
        player.Message(MessageHud.MessageType.TopLeft,
            Localization.instance.Localize("$bondedcompanion_bedtime", CompanionText.Name(zdo, null)));
    }

    /// <summary>The local player woke up after sleeping through the night: the companion is rested too.</summary>
    public static void OnWake(Player player)
    {
        ZDO zdo = Waiting();
        if (zdo != null)
        {
            CompanionBed bed = CompanionBed.At(CompanionZdo.Bed(zdo));
            if (bed != null && bed.IsSheltered() && !CompanionZdo.IsInjured(zdo)
                && Vector3.Distance(zdo.GetPosition(), player.transform.position) <= Range)
            {
                Resting.MakeRested(zdo, bed);
            }
        }

        GetUp();
    }

    /// <summary>
    /// The local player got out of bed (after waking, or without sleeping) or is leaving the world: the companion
    /// goes back to what it was doing.
    /// </summary>
    public static void GetUp()
    {
        ZDO zdo = Waiting();
        _waiting = false;
        _companion = ZDOID.None;
        if (zdo != null && CompanionZdo.Order(zdo) == CompanionOrder.Stay)
        {
            CompanionKeeper.TakeOwnership(zdo);
            CompanionZdo.SetOrder(zdo, _order, _guardPoint);
        }
    }

    private static ZDO Waiting()
    {
        ZDO zdo = _waiting ? CompanionKeeper.Current() : null;
        return zdo != null && zdo.m_uid == _companion ? zdo : null;
    }
}
