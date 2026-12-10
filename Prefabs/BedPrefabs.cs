using BondedCompanion.Care;

using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;

using UnityEngine;

namespace BondedCompanion.Prefabs;

/// <summary>
/// One bed per kind of companion, built with the hammer from its own biome's materials. Each is a clone of a straw
/// or jute rug (never a hide), sized for the animal and dyed its own colour. A companion only rests in a bed made for
/// its kind.
/// </summary>
internal static class BedPrefabs
{
    private readonly struct Bed(string species, string rug, float scale, Color tint, RequirementConfig[] requirements)
    {
        public string Species { get; } = species;
        public string Rug { get; } = rug;
        public float Scale { get; } = scale;

        /// <summary>Multiplies the rug's colour; above 1 brightens it.</summary>
        public Color Tint { get; } = tint;

        public RequirementConfig[] Requirements { get; } = requirements;
    }

    private static readonly Bed[] Beds =
    [
        // Meadows: a mossy green nest of straw.
        new("Boar", "rug_straw", 0.9f, new Color(0.85f, 1.05f, 0.7f),
        [
            new RequirementConfig("Wood", 4, 0, true),
            new RequirementConfig("Dandelion", 6, 0, true),
        ]),

        // Mountain: a round rug in icy blue, lined with feathers.
        new("Wolf", "jute_carpet_blue", 0.65f, new Color(1.2f, 1.6f, 1.7f),
        [
            new RequirementConfig("FineWood", 2, 0, true),
            new RequirementConfig("Feathers", 6, 0, true),
        ]),

        // Plains: a deep bed of golden barley straw.
        new("Lox", "rug_straw", 2.2f, new Color(1.35f, 1.15f, 0.55f),
        [
            new RequirementConfig("Wood", 4, 0, true),
            new RequirementConfig("Barley", 10, 0, true),
            new RequirementConfig("Flax", 10, 0, true),
        ]),

        // Ashlands: an ember-red jute rug.
        new("Asksvin", "jute_carpet", 0.75f, new Color(1.5f, 1f, 0.6f),
        [
            new RequirementConfig("Blackwood", 4, 0, true),
            new RequirementConfig("JuteRed", 4, 0, true),
        ]),
    ];

    public static string PrefabName(string species)
    {
        return "bondedcompanion_bed_" + species.ToLowerInvariant();
    }

    public static void Register()
    {
        PrefabManager.OnVanillaPrefabsAvailable -= Register;
        foreach (Bed bed in Beds)
        {
            string token = "$piece_" + PrefabName(bed.Species);
            PieceConfig config = new()
            {
                Name = token,
                Description = token + "_description",
                PieceTable = "Hammer",
                Category = "Furniture",
                CraftingStation = "piece_workbench",
                Requirements = bed.Requirements,
            };

            CustomPiece piece = new(PrefabName(bed.Species), bed.Rug, config);
            GameObject prefab = piece.PiecePrefab;
            if (prefab == null)
            {
                BondedCompanionPlugin._log.LogWarning($"Couldn't make the {bed.Species} bed: there's no {bed.Rug} to copy.");
                continue;
            }

            prefab.transform.localScale = Vector3.one * bed.Scale;
            Dye(prefab, bed.Tint);
            CompanionBed component = prefab.AddComponent<CompanionBed>();
            component.Species = bed.Species;
            component.HalfSize = HalfSize(prefab);
            _ = PieceManager.Instance.AddPiece(piece);
        }
    }

    /// <summary>Gives the clone its own copies of the rug's materials, tinted, so the vanilla rug keeps its colour.</summary>
    private static void Dye(GameObject prefab, Color tint)
    {
        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(includeInactive: true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || !materials[i].HasProperty("_Color"))
                {
                    continue;
                }

                materials[i] = new Material(materials[i]) { name = materials[i].name + "_bondedcompanion" };
                materials[i].color *= tint;
            }

            renderer.sharedMaterials = materials;
        }
    }

    /// <summary>Half the scaled rug's shorter side, in metres, from its collider.</summary>
    private static float HalfSize(GameObject prefab)
    {
        BoxCollider box = prefab.GetComponentInChildren<BoxCollider>();
        if (box == null)
        {
            return 0f;
        }

        Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
        return Mathf.Min(size.x, size.z) * 0.5f;
    }
}
