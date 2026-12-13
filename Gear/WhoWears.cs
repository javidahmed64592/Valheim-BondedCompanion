using System.Collections.Generic;

using BondedCompanion.Prefabs;

using UnityEngine;

namespace BondedCompanion.Gear;

/// <summary>
/// A line for item tooltips saying who can wear an item: only pets (collars, barding, our charms), or you and your
/// pets (your trinkets and helmets with a light), so it's always clear which gear is whose.
/// </summary>
internal static class WhoWears
{
    /// <summary>Each wearable item's line, by its name token, found once the game's items are loaded.</summary>
    private static Dictionary<string, string> _lines;

    /// <summary>"Worn by: your pets", "Worn by: you and your pets", or "" for an item pets don't wear.</summary>
    public static string Line(ItemDrop.ItemData item)
    {
        if (item?.m_shared == null)
        {
            return "";
        }

        if (item.m_dropPrefab != null)
        {
            return LineFor(item.m_dropPrefab.name);
        }

        Find();
        return _lines != null && _lines.TryGetValue(item.m_shared.m_name, out string line) ? line : "";
    }

    /// <summary>The line for an item prefab.</summary>
    public static string LineFor(string prefab)
    {
        if (!PetGear.TrySlot(prefab, out GearSlot _))
        {
            return "";
        }

        string who = GearPrefabs.TrySlot(prefab, out GearSlot _) ? "$bondedcompanion_worn_pets" : "$bondedcompanion_worn_both";
        return Localization.instance.Localize("$bondedcompanion_worn_by: <color=orange>" + who + "</color>");
    }

    /// <summary>Crafting tooltips come from item prefabs without their own prefab set, so those are found by name.</summary>
    private static void Find()
    {
        if (_lines != null || ObjectDB.instance == null || ObjectDB.instance.m_items.Count == 0)
        {
            return;
        }

        _lines = [];
        foreach (GameObject prefab in ObjectDB.instance.m_items)
        {
            if (prefab != null && prefab.TryGetComponent(out ItemDrop drop) && PetGear.TrySlot(prefab.name, out GearSlot _))
            {
                _lines[drop.m_itemData.m_shared.m_name] = LineFor(prefab.name);
            }
        }
    }
}
