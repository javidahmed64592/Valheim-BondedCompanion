using System.Collections.Generic;

using BondedCompanion.Care;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// Runs with the companion's AI, on whichever client simulates it (normally its owner's). Turns its orders into the
/// vanilla follow target and patrol point, lets pets at home live around their beds, and removes copies of a follower
/// whose owner isn't playing as that character any more.
/// </summary>
internal static class CompanionBrain
{
    /// <summary>How long a companion may be without its owner before it's removed; covers respawning and slow lists.</summary>
    private const float LeftoverGrace = 10f;

    /// <summary>How close to its spot a staying or guarding companion keeps.</summary>
    private const float HoldDistance = 1.5f;

    /// <summary>Further than this from its spot it runs back rather than walking.</summary>
    private const float RunDistance = 6f;

    /// <summary>Every this many frames, a companion checks whether its beds were moved.</summary>
    private const int BedCheckFrames = 30;

    /// <summary>Further than this beyond its following gap, a following companion runs to catch up.</summary>
    private const float FollowRunMargin = 7f;

    private static readonly Dictionary<ZDOID, float> OwnerMissingSince = [];
    private static readonly Dictionary<int, float> FollowGaps = [];

    /// <summary>Before the AI updates. Returns false when the companion was removed and the update should stop.</summary>
    public static bool BeforeUpdate(MonsterAI ai)
    {
        ZDO zdo = CompanionZdoOf(ai);
        if (zdo == null)
        {
            return true;
        }

        if (IsLeftover(zdo))
        {
            if (!OwnerMissingSince.TryGetValue(zdo.m_uid, out float since))
            {
                OwnerMissingSince[zdo.m_uid] = Time.time;
            }
            else if (Time.time - since > LeftoverGrace)
            {
                _ = OwnerMissingSince.Remove(zdo.m_uid);
                BondedCompanionPlugin._log.LogInfo($"Removing {CompanionText.Name(zdo, null)}: its owner isn't here.");
                ai.m_nview.Destroy();
                return false;
            }
        }
        else
        {
            _ = OwnerMissingSince.Remove(zdo.m_uid);
        }

        Injury.UpdateRecovery(ai, zdo);
        CompanionCare.Update(ai, zdo);

        if ((Time.frameCount + zdo.m_uid.ID) % BedCheckFrames == 0)
        {
            CompanionZdo.FollowMovedBeds(zdo);
        }

        bool home = CompanionZdo.IsHome(zdo);
        if (home)
        {
            HomeLife.Update(ai, zdo);
        }

        // An injured follower limps after its owner; an injured pet at home stays home.
        bool injured = CompanionZdo.IsInjured(zdo);
        CompanionOrder order = injured && !home ? CompanionOrder.Follow : CompanionZdo.Order(zdo);
        if (!string.IsNullOrEmpty(zdo.GetString(ZDOVars.s_follow)))
        {
            // Vanilla would otherwise send the companion after whoever last commanded it.
            zdo.Set(ZDOVars.s_follow, "");
        }

        if (order == CompanionOrder.Follow)
        {
            if (ai.GetPatrolPoint(out _))
            {
                ai.ResetPatrolPoint();
            }

            Player owner = FindOwner(zdo);
            GameObject target = owner != null ? owner.gameObject : null;
            if (ai.GetFollowTarget() != target)
            {
                ai.SetFollowTarget(target);
            }
        }
        else
        {
            if (ai.GetFollowTarget() != null)
            {
                ai.SetFollowTarget(null);
            }

            Vector3 point = home && HomeLife.SleepSpot(zdo, out Vector3 bed) ? bed : CompanionZdo.GuardPoint(zdo);
            if (!ai.GetPatrolPoint(out Vector3 current) || (current - point).sqrMagnitude > 0.25f)
            {
                ai.SetPatrolPoint(point);
            }
        }

        return true;
    }

    /// <summary>
    /// In place of vanilla's idle wandering, which keeps a tame anywhere within 10-20 m of its patrol point: a
    /// companion told to stay or guard goes straight back to its spot and holds it, and a pet at home goes to its bed
    /// at night and stays there. By day a pet at home wanders around its home bed as vanilla tames do. Returns false
    /// to skip vanilla.
    /// </summary>
    /// <remarks>
    /// The wandering can't simply be followed by a move to the spot in the same frame: the AI reuses its last path for
    /// a second, so the move would follow the wandering path, zigzagging.
    /// </remarks>
    public static bool BeforeIdleMovement(BaseAI ai, float dt)
    {
        ZDO zdo = CompanionZdoOf(ai);
        if (zdo == null)
        {
            return true;
        }

        Vector3 point;
        if (CompanionZdo.IsHome(zdo))
        {
            if (!HomeLife.SleepSpot(zdo, out point))
            {
                // By day: at work, or wandering around its bed.
                return !Roles.HomeJobs.Steer(ai, zdo, dt);
            }
        }
        else if (CompanionZdo.IsInjured(zdo) || CompanionZdo.Order(zdo) == CompanionOrder.Follow)
        {
            return true;
        }
        else
        {
            point = CompanionZdo.GuardPoint(zdo);
        }

        float distance = Utils.DistanceXZ(point, ai.transform.position);
        if (distance > HoldDistance)
        {
            _ = ai.MoveTo(dt, point, HoldDistance * 0.5f, run: distance > RunDistance);
        }
        else
        {
            ai.StopMoving();
        }

        return false;
    }

    /// <summary>
    /// Following its owner, a companion stops at a distance that grows with its size: vanilla's 3 metres suits a boar,
    /// but leaves a moose's or lox's body pressed against you. Returns false when it handled the follow.
    /// </summary>
    public static bool BeforeFollow(BaseAI ai, GameObject target, float dt)
    {
        ZDO zdo = target != null ? CompanionZdoOf(ai) : null;
        if (zdo == null)
        {
            return true;
        }

        if (Roles.Scavenging.Steer(ai, zdo, target, dt))
        {
            return false;
        }

        float gap = FollowGap(ai);
        float distance = Vector3.Distance(target.transform.position, ai.transform.position);
        if (distance < gap)
        {
            ai.StopMoving();
        }
        else
        {
            _ = ai.MoveTo(dt, target.transform.position, 0f, run: distance > gap + FollowRunMargin);
        }

        return false;
    }

    /// <summary>
    /// How far from its owner a companion stops: 2 metres plus its body's reach on each side, so 3 metres for a boar,
    /// about 5 for a lox or asksvin and 6 for a moose. Cached per kind.
    /// </summary>
    private static float FollowGap(BaseAI ai)
    {
        int prefab = ai.m_nview.GetZDO().GetPrefab();
        if (FollowGaps.TryGetValue(prefab, out float gap))
        {
            return gap;
        }

        float reach = 0.5f;
        if (ai.TryGetComponent(out CapsuleCollider capsule))
        {
            // A capsule lying along the body (asksvin, moose) reaches half its length forwards and back.
            float scale = ai.transform.lossyScale.x;
            reach = (capsule.direction == 1 ? capsule.radius : Mathf.Max(capsule.radius, capsule.height * 0.5f)) * scale;
        }

        gap = 2f + (2f * reach);
        FollowGaps[prefab] = gap;
        return gap;
    }

    /// <summary>The companion's ZDO, when this client simulates a companion; otherwise null.</summary>
    public static ZDO CompanionZdoOf(BaseAI ai)
    {
        ZNetView nview = ai.m_nview;
        if (nview == null || !nview.IsValid() || !nview.IsOwner())
        {
            return null;
        }

        ZDO zdo = nview.GetZDO();
        return CompanionZdo.IsCompanion(zdo) ? zdo : null;
    }

    /// <summary>The companion's owner, when their character is loaded here.</summary>
    public static Player FindOwner(ZDO zdo)
    {
        long owner = CompanionZdo.Owner(zdo);
        foreach (Player player in Player.GetAllPlayers())
        {
            if (player.GetPlayerID() == owner)
            {
                return player;
            }
        }

        return null;
    }

    /// <summary>
    /// A pet whose owner isn't online as the character it belongs to (they logged out, crashed or came back in a new
    /// session), or a copy of their follower that isn't its current spawn.
    /// </summary>
    private static bool IsLeftover(ZDO zdo)
    {
        ZDOID character = CompanionZdo.OwnerCharacter(zdo);
        bool online = false;
        foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
        {
            if (info.m_characterID == character)
            {
                online = true;
                break;
            }
        }

        // A pet at home is only in the world while its owner is; its owner's client removes old copies of it.
        if (!online || CompanionZdo.IsHome(zdo))
        {
            return !online;
        }

        Player owner = FindOwner(zdo);
        ZDO ownerZdo = owner != null && owner.m_nview != null ? owner.m_nview.GetZDO() : null;
        string spawn = ownerZdo?.GetString(CompanionZdo.PlayerSpawnKey) ?? "";
        return spawn.Length > 0 && spawn != CompanionZdo.Spawn(zdo);
    }
}
