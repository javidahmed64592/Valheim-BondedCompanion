using System.Collections.Generic;

using UnityEngine;

namespace BondedCompanion.UI;

/// <summary>
/// Where an item comes from, for the pet screen's food tooltips: the station and materials it's made from, what it's
/// cooked from, the creatures that drop it, or picking and fishing. Found once from the game's prefabs.
/// </summary>
internal static class ItemSources
{
    /// <summary>The most creatures named as dropping an item.</summary>
    private const int MaxCreatures = 3;

    private static readonly Dictionary<string, List<(string From, string Station)>> Cooked = [];
    private static readonly Dictionary<string, List<string>> DroppedBy = [];
    private static readonly HashSet<string> Picked = [];
    private static readonly Dictionary<string, string> Described = [];
    private static bool _scanned;

    /// <summary>A few lines on where to get an item, in the player's language.</summary>
    public static string Describe(ItemDrop drop)
    {
        if (drop == null)
        {
            return "";
        }

        string prefab = drop.gameObject.name;
        if (Described.TryGetValue(prefab, out string text))
        {
            return text;
        }

        Scan();
        List<string> lines = [];
        string recipe = ScreenParts.Recipe(drop);
        if (recipe.Length > 0)
        {
            string[] parts = recipe.Split('\n');
            lines.Add(Localization.instance.Localize("$bondedcompanion_screen_made_at", parts[0]));
            for (int i = 1; i < parts.Length; i++)
            {
                lines.Add("  " + parts[i]);
            }
        }

        if (Cooked.TryGetValue(prefab, out List<(string From, string Station)> cooked))
        {
            foreach ((string from, string station) in cooked)
            {
                lines.Add(Localization.instance.Localize("$bondedcompanion_screen_cooked_from", from, station));
            }
        }

        if (DroppedBy.TryGetValue(prefab, out List<string> creatures))
        {
            string names = string.Join(", ", creatures.GetRange(0, Mathf.Min(MaxCreatures, creatures.Count)));
            lines.Add(Localization.instance.Localize("$bondedcompanion_screen_dropped_by", creatures.Count > MaxCreatures ? names + "…" : names));
        }

        if (Picked.Contains(prefab))
        {
            lines.Add(Localization.instance.Localize("$bondedcompanion_screen_picked"));
        }

        if (drop.GetComponent<Fish>() != null)
        {
            lines.Add(Localization.instance.Localize("$bondedcompanion_screen_fished"));
        }

        if (lines.Count == 0)
        {
            lines.Add(Localization.instance.Localize("$bondedcompanion_screen_found"));
        }

        text = string.Join("\n", lines);
        if (_scanned)
        {
            Described[prefab] = text;
        }

        return text;
    }

    /// <summary>Looks through every prefab once for cooking stations, creature drops and things to pick.</summary>
    private static void Scan()
    {
        if (_scanned || ZNetScene.instance == null)
        {
            return;
        }

        _scanned = true;
        foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
        {
            if (prefab == null)
            {
                continue;
            }

            if (prefab.TryGetComponent(out CookingStation station))
            {
                string stationName = Localization.instance.Localize(station.m_name);
                foreach (CookingStation.ItemConversion conversion in station.m_conversion)
                {
                    if (conversion?.m_from != null && conversion.m_to != null)
                    {
                        string from = Localization.instance.Localize(conversion.m_from.m_itemData.m_shared.m_name);
                        List<(string From, string Station)> list = Get(Cooked, conversion.m_to.gameObject.name);
                        if (!list.Contains((from, stationName)))
                        {
                            list.Add((from, stationName));
                        }
                    }
                }
            }

            if (prefab.TryGetComponent(out CharacterDrop drops) && prefab.TryGetComponent(out Character character)
                && !prefab.GetComponent<Player>())
            {
                string name = Localization.instance.Localize(character.m_name);
                foreach (CharacterDrop.Drop drop in drops.m_drops)
                {
                    if (drop?.m_prefab != null && name.Length > 0)
                    {
                        List<string> list = Get(DroppedBy, drop.m_prefab.name);
                        if (!list.Contains(name))
                        {
                            list.Add(name);
                        }
                    }
                }
            }

            if (prefab.TryGetComponent(out Pickable pickable) && pickable.m_itemPrefab != null)
            {
                _ = Picked.Add(pickable.m_itemPrefab.name);
            }
        }
    }

    private static List<T> Get<T>(Dictionary<string, List<T>> map, string key)
    {
        if (!map.TryGetValue(key, out List<T> list))
        {
            list = [];
            map[key] = list;
        }

        return list;
    }
}
