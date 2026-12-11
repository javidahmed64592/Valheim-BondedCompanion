using System;
using System.Collections.Generic;

using Newtonsoft.Json;

using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>
/// A pet as the character remembers it, saved in the character's custom data. A pet lives in a world only while its
/// owner plays there: the follower in any world they join, a pet at home only in its own world. This record is what
/// puts it back.
/// </summary>
[Serializable]
internal sealed class CompanionRecord
{
    private const string SaveKey = "bondedcompanion_companion";

    /// <summary>The companion's lasting ID.</summary>
    public string Id = "";

    /// <summary>Which spawn is the real one; changes each time the companion is placed in a world.</summary>
    public string Spawn = "";

    /// <summary>The animal's prefab, e.g. "Wolf".</summary>
    public string Prefab = "";

    public string Name = "";
    public string NameAuthor = "";
    public int Level = 1;

    /// <summary>Health when last seen; 0 or less means full.</summary>
    public float Health;

    public bool Saddle;

    public int Order;
    public int Combat = (int)CombatMode.Defensive;

    /// <summary>Where it stays or guards, in <see cref="GuardWorld"/>; elsewhere it starts out following.</summary>
    public float[] GuardPoint = [0f, 0f, 0f];

    public long GuardWorld;

    /// <summary>Seconds of injury left; 0 when not injured.</summary>
    public float InjuredSeconds;

    /// <summary>Seconds since it last ate, so a world with a different clock doesn't feed or starve it.</summary>
    public float SecondsSinceFed = float.MaxValue;

    /// <summary>The bond's experience; the level follows from it.</summary>
    public float BondXp;

    /// <summary>The tier of the food it's well fed on, and the seconds left; 0 when not well fed.</summary>
    public int WellFedTier;

    public float WellFedSeconds;
    public float RestedSeconds;

    /// <summary>Seconds left of the comfort from being petted.</summary>
    public float ContentSeconds;

    /// <summary>Its gear by slot name (Collar, Armour, Trinket): item prefab names.</summary>
    public Dictionary<string, string> Gear = [];

    /// <summary>What's in its pouch, as the game saves a container's items.</summary>
    public string Pouch = "";

    /// <summary>For a pet at home: the world it lives in (0 for the follower), and that world's name.</summary>
    public long HomeWorld;

    public string HomeWorldName = "";

    /// <summary>For a pet at home: the spot it lives around, where it appears when its owner arrives.</summary>
    public float[] HomePoint = [0f, 0f, 0f];

    [JsonIgnore]
    public Vector3 HomePosition
    {
        get => HomePoint is { Length: 3 } ? new Vector3(HomePoint[0], HomePoint[1], HomePoint[2]) : Vector3.zero;
        set => HomePoint = [value.x, value.y, value.z];
    }

    [JsonIgnore]
    public Vector3 GuardPosition
    {
        get => GuardPoint is { Length: 3 } ? new Vector3(GuardPoint[0], GuardPoint[1], GuardPoint[2]) : Vector3.zero;
        set => GuardPoint = [value.x, value.y, value.z];
    }

    public static CompanionRecord Load(Player player)
    {
        if (player == null || !player.m_customData.TryGetValue(SaveKey, out string json) || string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            CompanionRecord record = JsonConvert.DeserializeObject<CompanionRecord>(json);
            return record != null && !string.IsNullOrEmpty(record.Id) && !string.IsNullOrEmpty(record.Prefab) ? record : null;
        }
        catch (JsonException e)
        {
            BondedCompanionPlugin._log.LogWarning($"Couldn't read the saved companion: {e.Message}");
            return null;
        }
    }

    public void Save(Player player)
    {
        player.m_customData[SaveKey] = JsonConvert.SerializeObject(this);
    }

    public static void Delete(Player player)
    {
        _ = player.m_customData.Remove(SaveKey);
    }
}
