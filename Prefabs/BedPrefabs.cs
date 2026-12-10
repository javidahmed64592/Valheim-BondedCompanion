using BondedCompanion.Care;

using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;

using UnityEngine;

namespace BondedCompanion.Prefabs;

/// <summary>
/// One bed per kind of companion, built with the hammer from its own biome's materials, each a clone of a vanilla
/// rug sized for the animal. A companion only rests in a bed made for its kind.
/// </summary>
internal static class BedPrefabs
{
    private readonly struct Bed(string species, string rug, float scale, RequirementConfig[] requirements)
    {
        public string Species { get; } = species;
        public string Rug { get; } = rug;
        public float Scale { get; } = scale;
        public RequirementConfig[] Requirements { get; } = requirements;
    }

    private static readonly Bed[] Beds =
    [
        new("Boar", "rug_deer", 1f,
        [
            new RequirementConfig("LeatherScraps", 6, 0, true),
            new RequirementConfig("DeerHide", 2, 0, true),
            new RequirementConfig("Dandelion", 4, 0, true),
        ]),
        new("Wolf", "rug_wolf", 1.1f,
        [
            new RequirementConfig("WolfPelt", 4, 0, true),
            new RequirementConfig("WolfFang", 2, 0, true),
        ]),
        new("Lox", "rug_straw", 2.5f,
        [
            new RequirementConfig("Barley", 10, 0, true),
            new RequirementConfig("Flax", 10, 0, true),
            new RequirementConfig("LoxPelt", 2, 0, true),
        ]),
        new("Asksvin", "rug_asksvin", 1.6f,
        [
            new RequirementConfig("AskHide", 4, 0, true),
            new RequirementConfig("Blackwood", 4, 0, true),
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
            prefab.AddComponent<CompanionBed>().Species = bed.Species;
            _ = PieceManager.Instance.AddPiece(piece);
        }
    }
}
