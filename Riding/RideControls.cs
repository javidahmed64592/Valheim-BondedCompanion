using UnityEngine;

namespace BondedCompanion.Riding;

/// <summary>
/// Riding any saddled animal (lox, asksvin, moose) the way you walk. Vanilla latches its speed: W starts it walking
/// and it keeps going, S stops it, Shift sets it running, A and D do nothing, and Space throws you off. Here the
/// mount goes where you hold the keys, relative to the camera, turning to face that way: W, A, S and D like on foot,
/// Shift to run while held, and nothing held stops it. Space makes it jump, and crouch gets you off. Blocking while
/// still turns it to face where you look, as in vanilla.
/// </summary>
internal static class RideControls
{
    public const string JumpRpc = "BondedCompanion_RideJump";

    /// <summary>The speed this client last sent to its mount.</summary>
    private static int _lastSpeed;

    /// <summary>Mount stamina a jump costs, out of 100.</summary>
    private const float JumpStamina = 10f;

    /// <summary>Vanilla Sadle.Speed values, which its Controls RPC takes as an int.</summary>
    private const int Stop = 0;
    private const int Walk = 1;
    private const int Run = 2;
    private const int Turn = 3;

    /// <summary>After a saddle wakes: it listens for its rider's jumps.</summary>
    public static void AfterAwake(Sadle saddle)
    {
        saddle.m_nview.Register(JumpRpc, _ => Jump(saddle));
    }

    /// <summary>
    /// In place of vanilla's controls, on the rider's client: sends where to go, whether to run, and the rider's skill
    /// to the mount's owner, through vanilla's own RPC. Returns false to skip vanilla.
    /// </summary>
    public static bool ApplyControls(Sadle saddle, Vector3 moveDir, Vector3 lookDir, bool run, bool block)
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

        int speed;
        if (direction.sqrMagnitude > 0.01f)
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

    /// <summary>When the local player gets on: tells them how jumping and getting off work now.</summary>
    public static void AfterMounted(bool granted)
    {
        Player player = Player.m_localPlayer;
        if (granted && player != null)
        {
            player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$bondedcompanion_ride_hint"));
        }
    }

    /// <summary>
    /// Before the local player's controls apply: riding, Space makes the mount jump instead of throwing you off, and
    /// crouch gets you off instead.
    /// </summary>
    public static void BeforeSetControls(Player player, ref bool jump, ref bool crouch)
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

        if (crouch)
        {
            crouch = false;
            player.StopDoodadControl();
        }
    }

    /// <summary>On the mount's owner: it jumps, if it's on the ground and has the stamina.</summary>
    private static void Jump(Sadle saddle)
    {
        Character mount = saddle.m_character;
        if (!saddle.m_nview.IsOwner() || mount == null || !mount.IsOnGround() || !saddle.HaveStamina(JumpStamina))
        {
            return;
        }

        saddle.UseStamina(JumpStamina);
        mount.Jump(force: true);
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
