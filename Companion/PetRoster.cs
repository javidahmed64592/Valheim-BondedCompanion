using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BondedCompanion.Companion;

/// <summary>
/// The character's pets at home, saved in the character's custom data with everything needed to put them back in their
/// world. The pet that follows the character is kept in its own <see cref="CompanionRecord"/>.
/// </summary>
internal static class PetRoster
{
    private const string SaveKey = "bondedcompanion_roster";

    private static Player _player;
    private static List<CompanionRecord> _pets = [];

    /// <summary>The character's pets at home, in every world.</summary>
    public static List<CompanionRecord> Pets(Player player)
    {
        if (player != _player)
        {
            _player = player;
            _pets = Load(player);
        }

        return _pets;
    }

    /// <summary>How many pets the character has: those at home and the one following them.</summary>
    public static int Count(Player player)
    {
        return Pets(player).Count + (CompanionKeeper.Record(player) != null ? 1 : 0);
    }

    public static CompanionRecord Find(Player player, string id)
    {
        return Pets(player).Find(p => p.Id == id);
    }

    /// <summary>Adds a pet at home, or replaces the one with the same ID.</summary>
    public static void Add(Player player, CompanionRecord record)
    {
        List<CompanionRecord> pets = Pets(player);
        _ = pets.RemoveAll(p => p.Id == record.Id);
        pets.Add(record);
        Save(player);
    }

    /// <summary>Takes a pet off the list: it follows the player now, was released or died.</summary>
    public static bool Remove(Player player, string id)
    {
        if (Pets(player).RemoveAll(p => p.Id == id) == 0)
        {
            return false;
        }

        Save(player);
        return true;
    }

    public static void Save(Player player)
    {
        player.m_customData[SaveKey] = JsonConvert.SerializeObject(Pets(player));
    }

    /// <summary>The pets at home saved in a character that isn't the one playing, such as the menu's preview.</summary>
    public static List<CompanionRecord> Read(Player player)
    {
        return Load(player);
    }

    private static List<CompanionRecord> Load(Player player)
    {
        List<CompanionRecord> pets = [];
        if (player == null || !player.m_customData.TryGetValue(SaveKey, out string json) || string.IsNullOrEmpty(json))
        {
            return pets;
        }

        try
        {
            foreach (JToken token in JArray.Parse(json))
            {
                CompanionRecord record = token.ToObject<CompanionRecord>();
                if (record == null || string.IsNullOrEmpty(record.Id) || string.IsNullOrEmpty(record.Prefab))
                {
                    continue;
                }

                // Lists from 0.1 named the world "World"; those pets still live in the world and are taken in when seen.
                if (record.HomeWorld == 0L && token["World"] != null)
                {
                    record.HomeWorld = token.Value<long>("World");
                    record.HomeWorldName = token.Value<string>("WorldName") ?? "";
                }

                pets.Add(record);
            }
        }
        catch (JsonException e)
        {
            BondedCompanionPlugin._log.LogWarning($"Couldn't read the list of pets at home: {e.Message}");
        }

        return pets;
    }
}
