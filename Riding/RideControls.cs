using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Riding;

/// <summary>
/// Riding any saddled animal (lox, asksvin, moose) the way you walk. Vanilla latches its speed: W starts it walking
/// and it keeps going, S stops it, Shift sets it running, A and D do nothing, and Space throws you off. Here the
/// mount goes where you hold the keys, relative to the camera, turning to face that way: W, A, S and D like on foot,
/// Shift to run while held, and nothing held stops it. Q (auto run) toggles walking on toward where you look, and
/// Shift still runs; a movement key or Q again takes back over. Space makes it jump, or a lox charge, and the attack
/// buttons make it attack (<see cref="MountAttacks"/>); a lox stands still while it attacks. E gets you off, as in
/// vanilla. Blocking
/// while still turns it to face where you look, as in vanilla.
/// <para>
/// A pet is only ridden by its owner, and only as their follower: getting on a pet at home takes it along, as H does,
/// and you can't get on when it can't be taken along. Getting off, a follower told to stay or guard does so where you
/// got off; one told to follow carries on following.
/// </para>
/// </summary>
internal static class RideControls
{
    public const string JumpRpc = "BondedCompanion_RideJump";

    /// <summary>The speed this client last sent to its mount.</summary>
    private static int _lastSpeed;

    /// <summary>Whether the local rider's mount walks on by itself (Q).</summary>
    public static bool AutoWalking { get; private set; }

    /// <summary>Whether Q was held last frame.</summary>
    private static bool _autoRunHeld;


    /// <summary>Whether the local rider last told their mount to run.</summary>
    public static bool Running => _lastSpeed == Run;

    /// <summary>Whether Shift was held last frame, and with vanilla's toggle-run option, whether auto walk runs.</summary>
    private static bool _runHeld;
    private static bool _autoRunning;

    /// <summary>Mount stamina a jump costs, out of 100.</summary>
    private const float JumpStamina = 10f;

    /// <summary>A moose's jump speed against vanilla's; the height grows with its square.</summary>
    private const float MooseJumpScale = 1.4f;

    /// <summary>Vanilla Sadle.Speed values, which its Controls RPC takes as an int.</summary>
    private const int Stop = 0;
    private const int Walk = 1;
    private const int Run = 2;
    private const int Turn = 3;

    /// <summary>After a saddle wakes: it listens for its rider's jumps.</summary>
    public static void AfterAwake(Sadle saddle)
    {
        saddle.m_nview.Register(JumpRpc, _ => Jump(saddle));
        MountAttacks.AfterAwake(saddle);
    }

    /// <summary>
    /// In place of vanilla's controls, on the rider's client: sends where to go, whether to run, and the rider's skill
    /// to the mount's owner, through vanilla's own RPC. Returns false to skip vanilla.
    /// </summary>
    public static bool ApplyControls(Sadle saddle, Vector3 moveDir, Vector3 lookDir, bool run, bool autoRun, bool block)
    {
        Player player = Player.m_localPlayer;
        if (player == null || !saddle.m_nview.IsValid())
        {
            return false;
        }

        Vector3 forward = lookDir;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = (forward * moveDir.z) + (right * moveDir.x);
        direction.y = 0f;

        // Vanilla passes Q while it's held: a press toggles auto walk, and a movement key ends it.
        if (autoRun && !_autoRunHeld)
        {
            AutoWalking = !AutoWalking;
        }

        _autoRunHeld = autoRun;
        if (direction.sqrMagnitude > 0.01f)
        {
            AutoWalking = false;
        }
        else if (AutoWalking)
        {
            direction = forward;
            run = AutoWalkRuns();
        }

        int speed;
        if (Charge.Charges(saddle.m_character) && saddle.m_character.InAttack())
        {
            // A lox is too heavy to fight on the move: it stands its ground while it bites or stomps.
            direction = forward;
            speed = Stop;
        }
        else if (direction.sqrMagnitude > 0.01f)
        {
            direction.Normalize();
            speed = run ? Run : Walk;
        }
        else if (block)
        {
            direction = forward;
            speed = Turn;
        }
        else
        {
            direction = Vector3.zero;
            speed = Stop;
        }

        float skill = player.GetSkills().GetSkillFactor(Skills.SkillType.Ride);
        if (speed == Turn && _lastSpeed is Walk or Run)
        {
            // Vanilla ignores a turn while the mount is moving, which would leave it walking on.
            saddle.m_nview.InvokeRPC("Controls", Vector3.zero, Stop, skill);
        }

        _lastSpeed = speed;
        saddle.m_nview.InvokeRPC("Controls", direction, speed, skill);
        return false;
    }

    /// <summary>
    /// Whether auto walk runs: Shift held, or toggled with vanilla's toggle-run option. Vanilla's controller drops run
    /// while no movement key is held (it only keeps it for the player's own auto run), so it's read here.
    /// </summary>
    private static bool AutoWalkRuns()
    {
        bool held = ZInput.GetButton("Run") || ZInput.GetButton("JoyRun");
        if (held && !_runHeld)
        {
            _autoRunning = !_autoRunning;
        }

        _runHeld = held;
        return ZInput.ToggleRun ? _autoRunning : held;
    }

    /// <summary>
    /// When the local player gets on: auto walk starts off. With a gamepad, which has no riding key hints, a message
    /// tells them the riding keys.
    /// </summary>
    public static void AfterMounted(Sadle saddle, bool granted)
    {
        Player player = Player.m_localPlayer;
        if (granted && player != null)
        {
            AutoWalking = false;
            _autoRunning = false;
            if (ZInput.IsGamepadActive())
            {
                string message = Charge.Charges(saddle.m_character) ? "$bondedcompanion_ride_message_charge" : "$bondedcompanion_ride_message";
                player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize(message));
            }
        }
    }

    /// <summary>
    /// Before the local player's controls apply: riding, Space makes the mount jump instead of throwing you off, and the
    /// attack buttons make it attack (see <see cref="MountAttacks"/>).
    /// </summary>
    public static void BeforeSetControls(Player player, ref bool jump, ref bool attack, ref bool attackHold,
        ref bool secondaryAttack, ref bool secondaryAttackHold)
    {
        if (player.GetDoodadController() is not Sadle saddle || !saddle.IsValid())
        {
            return;
        }

        if (jump)
        {
            jump = false;
            saddle.m_nview.InvokeRPC(JumpRpc);
        }

        MountAttacks.BeforeSetControls(player, saddle, ref attack, ref attackHold, ref secondaryAttack, ref secondaryAttackHold);
    }

    /// <summary>
    /// Before someone gets on: nobody rides another player's pet, and getting on your own pet at home takes it along,
    /// sending your follower home. Returns false to keep them off, when it can't be taken along.
    /// </summary>
    public static bool BeforeMount(Sadle saddle, Humanoid user, bool repeat, bool alt)
    {
        ZDO zdo = saddle.m_nview != null && saddle.m_nview.IsValid() ? saddle.m_nview.GetZDO() : null;
        if (repeat || alt || user is not Player player || !CompanionZdo.IsCompanion(zdo))
        {
            return true;
        }

        if (CompanionZdo.Owner(zdo) != player.GetPlayerID())
        {
            player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_ride_not_yours"));
            return false;
        }

        if (CompanionZdo.IsHome(zdo))
        {
            Bonding.TakeAlong(player, saddle.m_tambable);
        }

        return !CompanionZdo.IsHome(zdo);
    }

    /// <summary>Getting off your follower: one told to stay or guard does so where you left it.</summary>
    public static void AfterDismount(Sadle saddle, Player player)
    {
        ZDO zdo = saddle.m_nview != null && saddle.m_nview.IsValid() ? saddle.m_nview.GetZDO() : null;
        if (!Bonding.IsOwnPet(player, zdo) || CompanionZdo.IsHome(zdo))
        {
            return;
        }

        CompanionOrder order = CompanionZdo.Order(zdo);
        if (order != CompanionOrder.Follow)
        {
            CompanionKeeper.TakeOwnership(zdo);
            CompanionZdo.SetOrder(zdo, order, saddle.m_character.transform.position);
        }
    }

    /// <summary>On the mount's owner: it jumps (a lox charges), if it's on the ground and has the stamina.</summary>
    private static void Jump(Sadle saddle)
    {
        Character mount = saddle.m_character;
        if (!saddle.m_nview.IsOwner() || mount == null || !mount.IsOnGround() || !saddle.HaveStamina(JumpStamina))
        {
            return;
        }

        if (Charge.Charges(mount))
        {
            if (saddle.HaveStamina(Charge.Stamina))
            {
                saddle.UseStamina(Charge.Stamina);
                Charge.Start(saddle);
            }

            return;
        }

        saddle.UseStamina(JumpStamina);
        float vanilla = mount.m_jumpForce;
        mount.m_jumpForce *= JumpScale(mount);
        mount.Jump(force: true);
        mount.m_jumpForce = vanilla;
    }

    /// <summary>
    /// How much higher than vanilla a mount jumps. Every mount jumps alike in vanilla; a moose, the fastest runner, is
    /// built to bound, so it clears about twice the height.
    /// </summary>
    private static float JumpScale(Character mount)
    {
        return Utils.GetPrefabName(mount.gameObject) == "Moose" ? MooseJumpScale : 1f;
    }

    /// <summary>Whether a rider is steering the mount: telling it to move or turn, not just sitting on it.</summary>
    public static bool IsSteering(Sadle saddle)
    {
        int speed = (int)saddle.m_speed;
        return saddle.HaveValidUser() && saddle.m_controlDir != Vector3.zero && (speed == Walk || speed == Run || speed == Turn);
    }

    /// <summary>Whether someone is sitting on this animal.</summary>
    public static bool IsRidden(BaseAI ai)
    {
        return ai.m_tamable != null && ai.m_tamable.m_saddle != null && ai.m_tamable.m_saddle.HaveValidUser();
    }

    /// <summary>
    /// Ridden but not steered, a mount stands still under its rider instead of wandering off or walking after them.
    /// Returns false to skip vanilla's idle wandering or following.
    /// </summary>
    public static bool BeforeIdle(BaseAI ai)
    {
        if (!IsRidden(ai))
        {
            return true;
        }

        ai.StopMoving();
        return false;
    }
}
