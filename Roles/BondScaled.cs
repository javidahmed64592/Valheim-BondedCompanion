using BepInEx.Configuration;

using BondedCompanion.Care;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// A perk's strength that grows with the bond: its value at bond level 1, plus a step for each level above it. Both
/// are synced settings.
/// </summary>
internal sealed class BondScaled
{
    private readonly ConfigEntry<float> _atLevel1;
    private readonly ConfigEntry<float> _perLevel;

    public BondScaled(ConfigFile config, string section, string name, string description, float atLevel1, float perLevel,
        float max)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _atLevel1 = config.Bind(section, name + " At Level 1", atLevel1,
            new ConfigDescription(description + " at bond level 1. (Synced with server)",
                new AcceptableValueRange<float>(0f, max), synced));
        _perLevel = config.Bind(section, name + " Per Level", perLevel,
            new ConfigDescription("How much that grows for each bond level above 1. (Synced with server)",
                new AcceptableValueRange<float>(0f, max), synced));
    }

    /// <summary>The value at a bond level, no more than the setting's maximum.</summary>
    public float At(int level)
    {
        float max = ((AcceptableValueRange<float>)_atLevel1.Description.AcceptableValues).MaxValue;
        return Mathf.Min(max, _atLevel1.Value + (_perLevel.Value * Mathf.Max(0, level - 1)));
    }

    /// <summary>The value for this pet's bond level.</summary>
    public float At(ZDO zdo)
    {
        return At(Bond.Level(zdo));
    }
}
