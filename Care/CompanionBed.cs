using System.Collections.Generic;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>On a companion bed piece: which kind of companion it's for, and a list of the loaded beds.</summary>
internal sealed class CompanionBed : MonoBehaviour
{
    private static readonly List<CompanionBed> Loaded = [];

    /// <summary>The prefab name of the creature this bed is for, e.g. "Wolf".</summary>
    public string Species = "";

    /// <summary>Half the bed's shorter side in metres, set when the piece is made.</summary>
    public float HalfSize;

    /// <summary>
    /// How close to the bed's centre a companion must be to lie on it: anywhere on the bed, and never less than the
    /// 1.5 m a staying companion keeps to its spot.
    /// </summary>
    public float Reach => Mathf.Max(1.6f, HalfSize + 0.3f);

    private ZNetView _nview;

    /// <summary>A placed bed for this kind of companion (not the building ghost, which has no network object).</summary>
    public bool IsFor(string species)
    {
        return _nview != null && _nview.IsValid()
            && string.Equals(Species, species, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the bed has a roof over it, as the player's rested needs.</summary>
    public bool IsSheltered()
    {
        return Cover.IsUnderRoof(transform.position + (Vector3.up * 0.5f));
    }

    /// <summary>The bed for this kind of companion under <paramref name="position"/>, if it's lying on one.</summary>
    public static CompanionBed Under(Vector3 position, string species)
    {
        foreach (CompanionBed bed in Loaded)
        {
            if (bed != null && bed.IsFor(species) && Utils.DistanceXZ(bed.transform.position, position) <= bed.Reach
                && Mathf.Abs(bed.transform.position.y - position.y) < 1.5f)
            {
                return bed;
            }
        }

        return null;
    }

    /// <summary>The nearest bed for this kind of companion within <paramref name="range"/>.</summary>
    public static CompanionBed Nearest(Vector3 position, string species, float range)
    {
        CompanionBed nearest = null;
        float best = range;
        foreach (CompanionBed bed in Loaded)
        {
            if (bed == null || !bed.IsFor(species))
            {
                continue;
            }

            float distance = Vector3.Distance(bed.transform.position, position);
            if (distance < best)
            {
                best = distance;
                nearest = bed;
            }
        }

        return nearest;
    }

    private void Awake()
    {
        _nview = GetComponent<ZNetView>();
    }

    private void OnEnable()
    {
        Loaded.Add(this);
    }

    private void OnDisable()
    {
        _ = Loaded.Remove(this);
    }
}
