using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>Young creatures: vanilla's babies, which grow into adults with their <see cref="Growup"/>.</summary>
internal static class Species
{
    public static bool IsYoung(GameObject creature)
    {
        return creature != null && creature.GetComponent<Growup>() != null;
    }

    /// <summary>How far a young creature has grown, 0 to 1; 1 for an adult.</summary>
    public static float Growth(GameObject creature)
    {
        Growup growup = creature != null ? creature.GetComponent<Growup>() : null;
        BaseAI ai = creature != null ? creature.GetComponent<BaseAI>() : null;
        return growup == null || ai == null || growup.m_growTime <= 0f
            ? 1f
            : Mathf.Clamp01((float)ai.GetTimeSinceSpawned().TotalSeconds / growup.m_growTime);
    }
}
