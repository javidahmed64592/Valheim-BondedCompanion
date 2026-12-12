using UnityEngine;

namespace BondedCompanion.Taming;

/// <summary>
/// A hungry wild animal goes for food on the ground near it. Vanilla looks for food only every 10 seconds, and a wary
/// animal like a boar keeps backing away from a player it can see (beyond its alert range) before it gets to eating,
/// so it could stand hungry next to the food it's being tamed with. Now it looks every 2 seconds while hungry, and
/// once it has found food it goes and eats instead of backing away. A player within its alert range still frightens
/// it off as before.
/// </summary>
internal static class GoForFood
{
    /// <summary>Seconds between looks for food while hungry.</summary>
    private const float SearchSeconds = 2f;

    /// <summary>Before a wild animal's AI update; returns whether its backing away was put off, for <see cref="After"/>.</summary>
    public static bool Before(MonsterAI ai)
    {
        Tameable tameable = ai.m_tamable;
        Character character = ai.m_character;
        if (tameable == null || character == null || character.IsTamed() || ai.m_consumeItems == null
            || ai.m_consumeItems.Count == 0 || ai.IsAlerted() || !tameable.IsHungry())
        {
            return false;
        }

        if (ai.m_consumeTarget == null)
        {
            ai.m_consumeSearchTimer = Mathf.Max(ai.m_consumeSearchTimer, ai.m_consumeSearchInterval - SearchSeconds);
            return false;
        }

        if (!ai.m_fleeIfNotAlerted)
        {
            return false;
        }

        ai.m_fleeIfNotAlerted = false;
        return true;
    }

    public static void After(MonsterAI ai, bool putOff)
    {
        if (putOff)
        {
            ai.m_fleeIfNotAlerted = true;
        }
    }
}
