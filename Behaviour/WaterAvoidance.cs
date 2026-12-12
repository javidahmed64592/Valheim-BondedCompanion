using BondedCompanion.Riding;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// Pets stay out of water. Vanilla's "avoid water" only keeps a creature's random wandering on land; following,
/// chasing and walking to a spot lead it straight in, so a pet swims after a boat or across a lake behind you. A
/// companion now stops at the water's edge, wading in no deeper than its belly, and a follower left on the shore
/// joins you once you're back on land (see CompanionKeeper). One already in deep water may still head for shallower.
/// A ridden mount goes where its rider steers it.
/// </summary>
internal static class WaterAvoidance
{
    /// <summary>How far ahead of its body a pet looks for deep water.</summary>
    private const float LookAhead = 1f;

    /// <summary>
    /// How deep it may wade, as a share of its body's height: about belly deep. Vanilla only makes a lox, asksvin or
    /// moose swim at 2.7 m, by which time an asksvin is under water.
    /// </summary>
    private const float WadeShare = 0.35f;

    /// <summary>Between two points, deep water is looked for every this many metres.</summary>
    private const float CrossingStep = 2f;

    /// <summary>After the AI picks a move: a companion doesn't step into water too deep to stand in.</summary>
    public static void AfterMoveTowards(BaseAI ai)
    {
        Character character = ai.m_character;
        Vector3 direction = character.GetMoveDir();
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f || RideControls.IsRidden(ai) || CompanionBrain.CompanionZdoOf(ai) == null)
        {
            return;
        }

        Vector3 position = character.transform.position;
        Vector3 ahead = position + (direction.normalized * (character.GetRadius() + LookAhead));
        float depthAhead = Depth(ahead);
        if (depthAhead > WadeDepth(character) && depthAhead > Depth(position))
        {
            ai.StopMoving();
        }
    }

    /// <summary>Whether water too deep to wade lies between two points on land, e.g. a lake between a pet and you.</summary>
    public static bool IsWaterBetween(Vector3 from, Vector3 to, Character character)
    {
        float wade = character != null ? WadeDepth(character) : 1.4f;
        int steps = Mathf.CeilToInt(Utils.DistanceXZ(from, to) / CrossingStep);
        for (int i = 1; i < steps; i++)
        {
            if (Depth(Vector3.Lerp(from, to, (float)i / steps)) > wade)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a spot on the ground is under water deep enough to wade in.</summary>
    public static bool IsWet(Vector3 ground)
    {
        return Floating.GetLiquidLevel(ground + (Vector3.up * 0.1f)) > ground.y + 0.3f;
    }

    private static float WadeDepth(Character character)
    {
        float height = character.m_collider != null ? character.m_collider.height : 1.5f;
        return Mathf.Clamp(height * WadeShare, 0.3f, Mathf.Max(0.3f, character.m_swimDepth - 0.6f));
    }

    /// <summary>How deep the water is at <paramref name="point"/>'s spot, from the ground (or a dock) up; 0 if dry.</summary>
    private static float Depth(Vector3 point)
    {
        float ground = ZoneSystem.instance.GetSolidHeight(point);
        float level = Floating.GetLiquidLevel(new Vector3(point.x, ground + 0.1f, point.z));
        return Mathf.Max(0f, level - ground);
    }
}
