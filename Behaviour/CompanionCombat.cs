using System.Collections.Generic;

using BondedCompanion.Companion;
using BondedCompanion.Gear;
using BondedCompanion.Riding;
using BondedCompanion.Roles;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// Runs a companion's AI in place of vanilla's, on whichever client simulates it, so it fights with intent. Vanilla
/// tames drop a target as soon as it's a few metres from their owner (6 m for a boar, lox or moose), switch to whatever
/// is nearest every two seconds, wander around a target between bites, circle it, and a boar runs from anything it
/// isn't yet alert to. A companion instead picks one target and stays on it until it's dead, out of reach or too far
/// from its owner or post.
/// <list type="bullet">
/// <item>Whatever its mode or role, it fights back against whatever hits it.</item>
/// <item>Passive: nothing else. Defensive: also anything that hit or is going for its owner or another companion.
/// Offensive: also any enemy it senses near its owner or post, except harmless animals.</item>
/// <item>Hunter: seeks enemies further out, prey included, and chases them further.</item>
/// <item>Guardian: stays close to its owner, goes first for anything after them, and switches to it from anything
/// else.</item>
/// <item>At home, a hunter's or guardian's job picks its target first.</item>
/// </list>
/// Ridden, it goes where its rider steers it. When the rider stops steering it fights from where it stands, as if
/// unridden but never further than <see cref="MountedRange"/> from that spot, so moving again always gets you away.
/// </summary>
internal static class CompanionCombat
{
    /// <summary>How far from its owner or post a companion picks fights in Offensive mode, and a hunter.</summary>
    private const float EngageRange = 20f;

    private const float HunterEngageRange = 30f;

    /// <summary>How much further than it picks fights it chases a target before giving up and coming back.</summary>
    private const float ChaseMargin = 10f;

    /// <summary>How far a passive or defensive companion chases a threat from its owner or post.</summary>
    private const float DefendRange = 25f;

    /// <summary>How long it keeps after a target it can neither see nor hear, or can't find a way to.</summary>
    private const float LostSeconds = 6f;

    /// <summary>After losing a target, how long it leaves it alone.</summary>
    private const float IgnoreSeconds = 10f;

    /// <summary>How far from where its rider stopped a ridden companion picks fights and chases.</summary>
    private const float MountedRange = 12f;

    private const float ChooseInterval = 0.5f;
    private const float PathInterval = 1f;

    private sealed class State
    {
        public Character Target;
        public float LostFor;
        public float NextChoose;
        public Vector3? StandPoint;
        public float NextPathCheck;
        public bool HasPath = true;
        public readonly Dictionary<Character, float> Ignored = [];
    }

    private static readonly Dictionary<ZDOID, State> States = [];

    /// <summary>
    /// In place of vanilla's MonsterAI.UpdateAI for a companion. Returns false to let vanilla run instead: for anything
    /// that isn't a companion simulated here, and while its rider steers it.
    /// </summary>
    public static bool Drive(MonsterAI ai, float dt, out bool result)
    {
        result = true;
        ZDO zdo = CompanionBrain.CompanionZdoOf(ai);
        if (zdo == null)
        {
            return false;
        }

        State state = StateOf(zdo);
        bool ridden = RideControls.IsRidden(ai);
        if (ridden && RideControls.IsSteering(ai.m_tamable.m_saddle))
        {
            state.StandPoint = null;
            return false;
        }

        if (!ridden)
        {
            state.StandPoint = null;
        }
        else
        {
            state.StandPoint ??= ai.transform.position;
        }

        if (!BaseUpdate(ai, dt))
        {
            result = false;
            return true;
        }

        Humanoid humanoid = ai.m_character as Humanoid;
        Character target = Target(ai, zdo, dt);
        ai.m_targetCreature = target;
        ai.m_targetStatic = null;
        ai.SetTargetInfo(target != null ? target.GetZDOID() : ZDOID.None);

        ItemDrop.ItemData weapon = target != null && humanoid != null ? ai.SelectBestAttack(humanoid, dt) : null;
        if (weapon == null || weapon.m_shared.m_aiTargetType != ItemDrop.ItemData.AiTarget.Enemy)
        {
            if (ai.IsAlerted())
            {
                ai.SetAlerted(false);
            }

            ai.ChargeStop();
            if (ridden)
            {
                ai.StopMoving();
                return true;
            }

            if (humanoid != null && ai.UpdateConsumeItem(humanoid, dt))
            {
                return true;
            }

            if (ai.m_follow != null)
            {
                ai.Follow(ai.m_follow, dt);
            }
            else
            {
                ai.IdleMovement(dt);
            }

            return true;
        }

        Fight(ai, target, weapon, dt);
        return true;
    }

    /// <summary>What vanilla's BaseAI.UpdateAI does each frame, which MonsterAI's update would otherwise call first.</summary>
    private static bool BaseUpdate(MonsterAI ai, float dt)
    {
        if (!ai.m_nview.IsValid() || !ai.m_nview.IsOwner())
        {
            return false;
        }

        ai.UpdateTakeoffLanding(dt);
        if (ai.m_jumpInterval > 0f)
        {
            ai.m_jumpTimer += dt;
        }

        if (ai.m_randomMoveUpdateTimer > 0f)
        {
            ai.m_randomMoveUpdateTimer -= dt;
        }

        ai.UpdateRegeneration(dt);
        ai.m_timeSinceHurt += dt;
        return true;
    }

    /// <summary>Closes in on the target and attacks it whenever an attack is ready, facing it in between.</summary>
    private static void Fight(MonsterAI ai, Character target, ItemDrop.ItemData weapon, float dt)
    {
        if (!ai.IsAlerted())
        {
            ai.SetAlerted(true);
        }

        Vector3 position = target.transform.position;
        float distance = Vector3.Distance(position, ai.transform.position) - target.GetRadius();
        bool canSee = ai.CanSeeTarget(target);
        if (distance > weapon.m_shared.m_aiAttackRange || !canSee)
        {
            // Aim a little ahead of a target on the move.
            Vector3 lead = target.GetVelocity() * ai.m_interceptTime;
            Vector3 aim = distance > lead.magnitude / 4f ? position + lead : position;
            _ = ai.MoveTo(dt, aim, 0f, run: true);
            return;
        }

        ai.StopMoving();
        ai.LookAt(target.GetTopPoint());
        bool ready = Time.time - weapon.m_lastAttackTime > weapon.m_shared.m_aiAttackInterval
            && ai.m_character.GetTimeSinceLastAttack() >= ai.m_minAttackInterval
            && !ai.m_character.InAttack() && !ai.IsTakingOff();
        if (ready && ai.IsLookingAt(position, weapon.m_shared.m_aiAttackMaxAngle, weapon.m_shared.m_aiInvertAngleCheck))
        {
            _ = ai.DoAttack(target, isFriend: false);
        }
    }

    /// <summary>The companion's target: the one it's on while it's still worth fighting, otherwise a new one.</summary>
    private static State StateOf(ZDO zdo)
    {
        if (!States.TryGetValue(zdo.m_uid, out State state))
        {
            state = new State();
            States[zdo.m_uid] = state;
        }

        return state;
    }

    private static Character Target(MonsterAI ai, ZDO zdo, float dt)
    {
        State state = StateOf(zdo);
        if (CompanionZdo.IsInjured(zdo))
        {
            state.Target = null;
            return null;
        }

        Vector3 anchor = state.StandPoint ?? Anchor(ai);
        PetRole role = RolePerks.ActiveRole(zdo);
        CombatMode mode = CompanionZdo.Combat(zdo);
        float cap = state.StandPoint.HasValue ? MountedRange : float.MaxValue;
        float leash = Mathf.Min(cap, Leash(zdo, role, mode));

        Character current = state.Target;
        if (current != null && !StillWorthFighting(ai, state, current, anchor, leash, dt))
        {
            state.Ignored[current] = Time.time + IgnoreSeconds;
            current = null;
        }

        if (Time.time >= state.NextChoose || current == null)
        {
            state.NextChoose = Time.time + ChooseInterval;
            Character chosen = Choose(ai, zdo, state, current, anchor, role, mode, leash, cap);
            if (chosen != current)
            {
                state.LostFor = 0f;
                state.HasPath = true;
                state.NextPathCheck = 0f;
            }

            current = chosen;
        }

        state.Target = current;
        return current;
    }

    /// <summary>
    /// A new target, or the current one kept. A companion sticks with what it's fighting; only a guardian turns from
    /// something else to a threat to its owner.
    /// </summary>
    private static Character Choose(MonsterAI ai, ZDO zdo, State state, Character current, Vector3 anchor, PetRole role,
        CombatMode mode, float leash, float cap)
    {
        Character job = HomeJobs.JobTarget(ai, zdo, current);
        if (job != null)
        {
            return job;
        }

        if (current != null && !(role == PetRole.Guardian && !CombatModes.IsThreat(current)))
        {
            return current;
        }

        Character attacker = CombatModes.AttackerOf(zdo);
        if (attacker != null && Usable(ai, state, attacker, anchor, leash))
        {
            return attacker;
        }

        if (mode == CombatMode.Passive)
        {
            return current;
        }

        Character threat = Nearest(ai, state, CombatModes.CurrentThreats(), anchor, leash, _ => true);
        if (threat != null || mode == CombatMode.Defensive || current != null)
        {
            return threat ?? current;
        }

        float range = role switch
        {
            PetRole.Hunter => HunterEngageRange,
            PetRole.Guardian => RolePerks.GuardianRange(zdo),
            _ => EngageRange,
        };
        return Nearest(ai, state, Character.GetAllCharacters(), anchor, Mathf.Min(cap, range),
            other => ai.CanSenseTarget(other) && (role == PetRole.Hunter || Seeks(other)));
    }

    /// <summary>
    /// Whether an Offensive companion that isn't a hunter goes for this unprovoked: not harmless animals that only run,
    /// and nothing asleep.
    /// </summary>
    private static bool Seeks(Character other)
    {
        BaseAI otherAi = other.GetBaseAI();
        return other.GetFaction() != Character.Faction.AnimalsVeg && (otherAi == null || !otherAi.IsSleeping());
    }

    private static bool StillWorthFighting(MonsterAI ai, State state, Character target, Vector3 anchor, float leash, float dt)
    {
        if (!Usable(ai, state, target, anchor, leash))
        {
            return false;
        }

        if (Time.time >= state.NextPathCheck)
        {
            state.NextPathCheck = Time.time + PathInterval;
            state.HasPath = ai.HavePath(target.transform.position);
        }

        bool sensed = ai.CanSeeTarget(target) || ai.CanHearTarget(target);
        state.LostFor = sensed && state.HasPath ? 0f : state.LostFor + dt;
        return state.LostFor < LostSeconds;
    }

    private static bool Usable(MonsterAI ai, State state, Character other, Vector3 anchor, float leash)
    {
        if (other == null || other.IsDead() || other.m_aiSkipTarget || !BaseAI.IsEnemy(ai.m_character, other)
            || Vector3.Distance(other.transform.position, anchor) > leash)
        {
            return false;
        }

        // A calm animal someone is taming is left alone; one that's frightened may be fighting back.
        if (other.TryGetComponent(out Tameable tameable)
            && Taming.TameProgress.StateOf(tameable) is Taming.TameProgress.State.Calm or Taming.TameProgress.State.Hungry)
        {
            return false;
        }

        if (state.Ignored.TryGetValue(other, out float until))
        {
            if (Time.time < until)
            {
                return false;
            }

            _ = state.Ignored.Remove(other);
        }

        return true;
    }

    private static Character Nearest(MonsterAI ai, State state, IEnumerable<Character> candidates, Vector3 anchor,
        float range, System.Func<Character, bool> wanted)
    {
        Character nearest = null;
        float best = float.MaxValue;
        foreach (Character other in candidates)
        {
            if (!Usable(ai, state, other, anchor, range) || !wanted(other))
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

    /// <summary>What a companion fights around: its owner while following, otherwise its post or home.</summary>
    private static Vector3 Anchor(MonsterAI ai)
    {
        return ai.m_follow != null ? ai.m_follow.transform.position : PostOrHere(ai);
    }

    private static Vector3 PostOrHere(MonsterAI ai)
    {
        return ai.GetPatrolPoint(out Vector3 point) ? point : ai.transform.position;
    }

    /// <summary>How far from its owner or post it chases a target before turning back.</summary>
    private static float Leash(ZDO zdo, PetRole role, CombatMode mode)
    {
        return HomeJobs.Job(zdo) != PetRole.None
            ? HomeJobs.Range(zdo) + ChaseMargin
            : role switch
            {
                PetRole.Hunter => HunterEngageRange + ChaseMargin,
                PetRole.Guardian => RolePerks.GuardianRange(zdo) + ChaseMargin,
                _ => mode == CombatMode.Offensive ? EngageRange + ChaseMargin : DefendRange,
            };
    }
}
