using System.Collections.Generic;

using BondedCompanion.Companion;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// A pet's pouch: a small vanilla container on a hidden child of the pet that keeps its items in the pet's own network
/// data, so it travels with the pet. A forager fills it with what it gathers; its owner empties it from the pet screen.
/// </summary>
internal static class Pouch
{
    public const int Width = 4;
    public const int Height = 2;

    private const string ChildName = "BondedCompanion_Pouch";
    private const float CheckInterval = 1f;

    /// <summary>Further than this from the pet, an open pouch closes (vanilla closes containers at 4 metres).</summary>
    private const float OpenRange = 12f;

    private static float _nextCheck;

    /// <summary>Each frame for the local player: once a second, gives every loaded companion its pouch.</summary>
    public static void Update()
    {
        if (Time.time < _nextCheck)
        {
            return;
        }

        _nextCheck = Time.time + CheckInterval;
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            if (!character.IsPlayer() && nview != null && nview.IsValid() && CompanionZdo.IsCompanion(nview.GetZDO()))
            {
                _ = Of(character);
            }
        }
    }

    /// <summary>The companion's pouch, made if it hasn't one yet.</summary>
    public static Container Of(Character character)
    {
        Transform child = character.transform.Find(ChildName);
        if (child != null)
        {
            return child.GetComponent<Container>();
        }

        // Made inactive so its fields are set before Awake reads them.
        GameObject go = new(ChildName);
        go.SetActive(false);
        go.transform.SetParent(character.transform, false);
        Container container = go.AddComponent<Container>();
        container.m_name = "$bondedcompanion_pouch";
        container.m_width = Width;
        container.m_height = Height;
        container.m_checkGuardStone = false;
        container.m_rootObjectOverride = character.m_nview;
        go.SetActive(true);
        return container;
    }

    /// <summary>Whether this container is a pet's pouch.</summary>
    public static bool IsPouch(Container container)
    {
        return container != null && container.gameObject.name == ChildName;
    }

    /// <summary>Lets an open pouch stay open while its pet keeps its distance.</summary>
    public static float CloseDistance(Container container, float vanilla)
    {
        return IsPouch(container) ? OpenRange : vanilla;
    }

    /// <summary>Whether the pet has anything in its pouch, from its network data.</summary>
    public static bool HasItems(ZDO zdo)
    {
        return Items(zdo).Count > 0;
    }

    /// <summary>The items in the pouch, read from the network data.</summary>
    public static List<ItemDrop.ItemData> Items(ZDO zdo)
    {
        string data = zdo != null ? zdo.GetString(ZDOVars.s_items) : "";
        Inventory inventory = new("", null, Width, Height);
        if (data.Length > 0)
        {
            inventory.Load(new ZPackage(data));
        }

        return inventory.GetAllItems();
    }

    public static string Save(ZDO zdo)
    {
        return zdo.GetString(ZDOVars.s_items);
    }

    public static void Load(ZDO zdo, string data)
    {
        if (!string.IsNullOrEmpty(data))
        {
            zdo.Set(ZDOVars.s_items, data);
        }
    }

    /// <summary>Opens the pouch for the local player.</summary>
    public static void Open(Character character, Player player)
    {
        _ = Of(character).Interact(player, false, false);
    }

    /// <summary>
    /// Empties the pouch: into the player's inventory when given (anything that doesn't fit drops at their feet), or
    /// onto the ground at <paramref name="position"/>.
    /// </summary>
    public static void Empty(ZDO zdo, Player player, Vector3 position)
    {
        List<ItemDrop.ItemData> items = Items(zdo);
        if (items.Count == 0)
        {
            return;
        }

        zdo.Set(ZDOVars.s_items, "");
        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        Container container = view != null ? view.transform.Find(ChildName)?.GetComponent<Container>() : null;
        container?.GetInventory()?.RemoveAll();

        foreach (ItemDrop.ItemData item in items)
        {
            if (player == null || !player.GetInventory().AddItem(item))
            {
                Vector3 at = player != null ? player.transform.position + Vector3.up : position;
                _ = ItemDrop.DropItem(item, item.m_stack, at, Quaternion.identity);
            }
        }
    }

    /// <summary>Puts what a forager picked in its pouch. Returns false when there's no room.</summary>
    public static bool Add(Character character, GameObject prefab, int amount)
    {
        Inventory inventory = Of(character).GetInventory();
        if (inventory == null || !inventory.CanAddItem(prefab, amount))
        {
            return false;
        }

        _ = inventory.AddItem(prefab, amount);
        return true;
    }

    /// <summary>Whether the pouch could take one more of this item.</summary>
    public static bool HasRoom(Character character, GameObject prefab)
    {
        Inventory inventory = Of(character).GetInventory();
        return inventory != null && inventory.CanAddItem(prefab, 1);
    }

    /// <summary>The pouch can be opened when the pet is a forager, or when something is still in it.</summary>
    public static bool CanOpen(ZDO zdo)
    {
        return PetGear.Role(zdo) == PetRole.Forager || HasItems(zdo);
    }
}
