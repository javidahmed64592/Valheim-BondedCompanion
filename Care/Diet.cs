using System.Collections.Generic;
using System.Globalization;

using BepInEx.Configuration;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// What each kind of companion eats, and how good each food is for it: tier 1 is everyday food, 2 is better and 3 is
/// the best (cooked or from later biomes). A companion also eats these foods off the ground, as a vanilla tame eats
/// its own.
/// </summary>
internal static class Diet
{
    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["Boar"] = "Raspberry:1, Blueberries:1, Mushroom:1, Carrot:2, Turnip:2, MushroomYellow:2, Onion:3, CarrotSoup:3, TurnipStew:3, QueensJam:3",
        ["Wolf"] = "NeckTail:1, RawMeat:1, DeerMeat:1, FishRaw:1, LoxMeat:2, ChickenMeat:2, MooseMeat:2, CookedMeat:2, CookedDeerMeat:2, NeckTailGrilled:2, FishCooked:2, Sausages:3, CookedLoxMeat:3, CookedChickenMeat:3, CookedAsksvinMeat:3, CookedBoneMawSerpentMeat:3, CookedMooseMeat:3",
        ["Lox"] = "Barley:1, Flax:1, Cloudberry:2, Bread:3, Salad:3",
        ["Asksvin"] = "Fiddleheadfern:1, Vineberry:1, MushroomSmokePuff:2, MarinatedGreens:3, SizzlingBerryBroth:3, SparklingShroomshake:3",
        ["Moose"] = "Lingonberry:1, Oat:1, Kale:2, Poteitr:2, OatmealLingonberryJam:3, Lingondricka:3",
    };

    /// <summary>Earlier defaults, moved to the current ones when a config still has them unchanged.</summary>
    private static readonly Dictionary<string, string> OldDefaults = new()
    {
        ["Wolf"] = "NeckTail:1, RawMeat:1, DeerMeat:1, FishRaw:1, LoxMeat:2, ChickenMeat:2, CookedMeat:2, CookedDeerMeat:2, NeckTailGrilled:2, FishCooked:2, Sausages:3, CookedLoxMeat:3, CookedChickenMeat:3, CookedAsksvinMeat:3, CookedBoneMawSerpentMeat:3",
    };

    /// <summary>Settings by lower-case species name.</summary>
    private static readonly Dictionary<string, ConfigEntry<string>> Entries = [];

    /// <summary>Each setting's text when it was last read, and the foods read from it.</summary>
    private static readonly Dictionary<string, (string Text, Dictionary<string, int> Foods)> Parsed = [];

    /// <summary>Companions whose food list already has their diet added, by instance ID.</summary>
    private static readonly HashSet<int> Extended = [];

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        foreach (KeyValuePair<string, string> diet in Defaults)
        {
            ConfigEntry<string> entry = config.Bind("Diet", diet.Key, diet.Value,
                new ConfigDescription(
                    $"What a {diet.Key.ToLowerInvariant()} companion eats: food prefab names with a tier from 1 (everyday) to 3 (best), separated by commas. Better food keeps it well fed for longer and makes it stronger. (Synced with server)",
                    null, synced));
            if (OldDefaults.TryGetValue(diet.Key, out string old) && entry.Value == old)
            {
                entry.Value = diet.Value;
            }

            Entries[diet.Key.ToLowerInvariant()] = entry;
        }
    }

    /// <summary>The tier of a food for a kind of companion: 1-3, or 0 when it's not in its diet.</summary>
    public static int Tier(string species, string food)
    {
        return Foods(species).TryGetValue((food ?? "").ToLowerInvariant(), out int tier) ? tier : 0;
    }

    /// <summary>The foods in a kind of companion's diet with their tiers, lowest tier first, for the pet screen.</summary>
    public static List<(GameObject Prefab, int Tier)> Menu(string species)
    {
        List<(GameObject Prefab, int Tier)> menu = [];
        if (ObjectDB.instance == null)
        {
            return menu;
        }

        foreach (KeyValuePair<string, int> food in Foods(species))
        {
            GameObject prefab = ItemPrefab(food.Key);
            if (prefab != null && prefab.GetComponent<ItemDrop>() != null)
            {
                menu.Add((prefab, food.Value));
            }
        }

        menu.Sort((a, b) => a.Tier.CompareTo(b.Tier));
        return menu;
    }

    /// <summary>Whether the companion eats this item, from its diet or vanilla's list.</summary>
    public static bool Eats(MonsterAI ai, string species, ItemDrop.ItemData item)
    {
        string food = item.m_dropPrefab != null ? item.m_dropPrefab.name : "";
        if (Tier(species, food) > 0)
        {
            return true;
        }

        foreach (ItemDrop vanilla in ai.m_consumeItems ?? [])
        {
            if (vanilla != null && vanilla.m_itemData.m_shared.m_name == item.m_shared.m_name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Adds the companion's diet to what it looks for on the ground. Once per companion.</summary>
    public static void Extend(MonsterAI ai, string species)
    {
        if (ObjectDB.instance == null || !Extended.Add(ai.GetInstanceID()))
        {
            return;
        }

        ai.m_consumeItems ??= [];
        foreach (string food in Foods(species).Keys)
        {
            GameObject prefab = ItemPrefab(food);
            if (prefab != null && prefab.TryGetComponent(out ItemDrop drop) && !ai.m_consumeItems.Contains(drop))
            {
                ai.m_consumeItems.Add(drop);
            }
        }
    }

    /// <summary>An item prefab by name, ignoring case (the diet keeps names in lower case).</summary>
    private static GameObject ItemPrefab(string lowerName)
    {
        foreach (GameObject item in ObjectDB.instance.m_items)
        {
            if (item != null && string.Equals(item.name, lowerName, System.StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    private static Dictionary<string, int> Foods(string species)
    {
        species = (species ?? "").ToLowerInvariant();
        if (!Entries.TryGetValue(species, out ConfigEntry<string> entry))
        {
            return [];
        }

        string text = entry.Value ?? "";
        if (Parsed.TryGetValue(species, out (string Text, Dictionary<string, int> Foods) cached) && cached.Text == text)
        {
            return cached.Foods;
        }

        // Food names are kept in lower case.
        Dictionary<string, int> foods = [];
        foreach (string part in text.Split(','))
        {
            string[] pair = part.Split(':');
            string name = pair[0].Trim().ToLowerInvariant();
            if (name.Length == 0)
            {
                continue;
            }

            foods[name] = pair.Length > 1 && int.TryParse(pair[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? Mathf.Clamp(value, 1, 3)
                : 1;
        }

        Parsed[species] = (text, foods);
        return foods;
    }
}
