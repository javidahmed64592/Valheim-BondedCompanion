using System;
using System.Collections.Generic;

using Newtonsoft.Json;

namespace BondedCompanion.Companion;

/// <summary>
/// The character's pets left at home, saved in the character's custom data. A pet at home lives in the world it was
/// left in; this list is only for counting pets and telling the player where they are. The pet that follows the
/// character is kept in its <see cref="CompanionRecord"/> instead.
/// </summary>
internal static class PetRoster
{
    private const string SaveKey = "bondedcompanion_roster";

    [Serializable]
    internal sealed class HomePet
    {
        public string Id = "";
        public string Prefab = "";
        public string Name = "";
        public long World;
        public string WorldName = "";
    }

    public static List<HomePet> Load(Player player)
    {
        if (player == null || !player.m_customData.TryGetValue(SaveKey, out string json) || string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonConvert.DeserializeObject<List<HomePet>>(json) ?? [];
        }
        catch (JsonException e)
        {
            BondedCompanionPlugin._log.LogWarning($"Couldn't read the list of pets at home: {e.Message}");
            return [];
        }
    }

    /// <summary>How many pets the character has: those at home and the one following them.</summary>
    public static int Count(Player player)
    {
        return Load(player).Count + (CompanionKeeper.Record(player) != null ? 1 : 0);
    }

    /// <summary>Adds or updates a pet at home in this world.</summary>
    public static void Set(Player player, string id, string prefab, string name)
    {
        List<HomePet> pets = Load(player);
        HomePet pet = pets.Find(p => p.Id == id);
        if (pet == null)
        {
            pet = new HomePet { Id = id };
            pets.Add(pet);
        }
        else if (pet.Prefab == prefab && pet.Name == name && pet.World == ZNet.instance.GetWorldUID())
        {
            return;
        }

        pet.Prefab = prefab;
        pet.Name = name;
        pet.World = ZNet.instance.GetWorldUID();
        pet.WorldName = ZNet.instance.GetWorldName();
        Save(player, pets);
    }

    /// <summary>Takes a pet off the list: it follows the player now, was released or died.</summary>
    public static bool Remove(Player player, string id)
    {
        List<HomePet> pets = Load(player);
        if (pets.RemoveAll(p => p.Id == id) == 0)
        {
            return false;
        }

        Save(player, pets);
        return true;
    }

    private static void Save(Player player, List<HomePet> pets)
    {
        player.m_customData[SaveKey] = JsonConvert.SerializeObject(pets);
    }
}
