using System.Collections.Generic;
using System.Globalization;

using BepInEx.Configuration;

using BondedCompanion.Care;
using BondedCompanion.Companion;
using BondedCompanion.Gear;
using BondedCompanion.Prefabs;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// A pet's pouch: a small vanilla container on a hidden child of the pet that keeps its items in the pet's own network
/// data, so it travels with the pet. A forager fills it with what it gathers; its owner empties it from the pet screen.
/// Its size grows with the bond: each species starts with its own number of rows, and gains a row every few levels.
/// </summary>
internal static class Pouch
{
    public const int Width = 5;

    private const string ChildName = "BondedCompanion_Pouch";

    /// <summary>On the pet: the most rows its pouch has had, so it never shrinks under the items in it.</summary>
    private const string RowsKey = "bondedcompanion_pouch_rows";

    private const string DefaultRows = "Boar:1, Wolf:1, Asksvin:2, Lox:3, Moose:3";
    private const int MaxRows = 12;
    private const float CheckInterval = 1f;

    /// <summary>Further than this from the pet, an open pouch closes (vanilla closes containers at 4 metres).</summary>
    private const float OpenRange = 12f;

    private static float _nextCheck;
    private static ConfigEntry<string> _baseRows;
    private static ConfigEntry<int> _levelsPerRow;
    private static string _parsedText;
    private static Dictionary<string, int> _parsedRows = [];

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _baseRows = config.Bind("Pouch", "Rows By Species", DefaultRows,
            new ConfigDescription(
                "How many rows of " + Width.ToString(CultureInfo.InvariantCulture) + " slots each species' pouch has at bond level 1, "
                + "as Species:Rows. Others get 1. (Synced with server)", null, synced));
        _levelsPerRow = config.Bind("Pouch", "Levels Per Extra Row", 3,
            new ConfigDescription(
                "The pouch gains a row every this many bond levels: at levels 4, 7 and 10 by default. 0 turns it off. (Synced with server)",
                new AcceptableValueRange<int>(0, 30), synced));
    }

    /// <summary>The rows a species' pouch has at bond level 1.</summary>
    private static int BaseRows(string species)
    {
        string text = _baseRows.Value;
        if (text != _parsedText)
        {
            _parsedText = text;
            _parsedRows = [];
            foreach (string part in text.Split(','))
            {
                string[] pair = part.Split(':');
                if (pair.Length == 2 && int.TryParse(pair[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rows))
                {
                    _parsedRows[pair[0].Trim().ToLowerInvariant()] = rows;
                }
            }
        }

        return _parsedRows.TryGetValue(species.ToLowerInvariant(), out int found) ? Mathf.Clamp(found, 1, MaxRows) : 1;
    }

    /// <summary>The rows a species' pouch has at a bond level.</summary>
    public static int Rows(string species, int level)
    {
        int extra = _levelsPerRow.Value > 0 ? Mathf.Max(0, level - 1) / _levelsPerRow.Value : 0;
        return Mathf.Clamp(BaseRows(species) + extra, 1, MaxRows);
    }

    /// <summary>
    /// The rows this pet's pouch has now: from its species and bond, never fewer than it had before, and one more for
    /// each of saddlebags and a hauler's collar.
    /// </summary>
    public static int Rows(ZDO zdo)
    {
        return Mathf.Min(MaxRows, BaseRows(zdo) + ExtraRows(zdo));
    }

    /// <summary>The rows its gear adds: saddlebags and a hauler's collar give one each.</summary>
    private static int ExtraRows(ZDO zdo)
    {
        return zdo == null ? 0 : ExtraRows(GearSlot.Collar, PetGear.Get(zdo, GearSlot.Collar))
            + ExtraRows(GearSlot.Charm, PetGear.Get(zdo, GearSlot.Charm));
    }

    /// <summary>The rows one piece of gear adds in a slot.</summary>
    private static int ExtraRows(GearSlot slot, string prefab)
    {
        return slot switch
        {
            GearSlot.Collar => GearPrefabs.RoleOf(prefab) == PetRole.Hauler ? 1 : 0,
            GearSlot.Charm => GearPrefabs.CharmOf(prefab) == PetCharm.Saddlebags ? 1 : 0,
            _ => 0,
        };
    }

    /// <summary>
    /// Whether the gear in a slot can be swapped for <paramref name="prefab"/> (empty to take it off): when that leaves
    /// the pouch smaller, only while the rows it loses are empty, so nothing in them is lost. Tells the player when not.
    /// </summary>
    public static bool CanSwap(Player player, ZDO zdo, GearSlot slot, string prefab)
    {
        int lost = ExtraRows(slot, PetGear.Get(zdo, slot)) - ExtraRows(slot, prefab);
        if (lost <= 0)
        {
            return true;
        }

        int rows = Mathf.Min(MaxRows, BaseRows(zdo) + ExtraRows(zdo) - lost);
        foreach (ItemDrop.ItemData item in Items(zdo))
        {
            if (item.m_gridPos.y >= rows)
            {
                player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_pouch_row_full"));
                return false;
            }
        }

        return true;
    }

    /// <summary>Its rows without saddlebags, which is what's remembered on the pet.</summary>
    private static int BaseRows(ZDO zdo)
    {
        GameObject prefab = zdo != null && ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(zdo.GetPrefab()) : null;
        int rows = prefab != null ? Rows(prefab.name, Bond.Level(zdo)) : 1;
        return zdo != null ? Mathf.Max(rows, zdo.GetInt(RowsKey)) : rows;
    }

    public static int Slots(ZDO zdo)
    {
        return Width * Rows(zdo);
    }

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
                Grow(Of(character), nview.GetZDO());
            }
        }
    }

    /// <summary>
    /// Gives an existing pouch the rows its bond has earned. The owner remembers the size on the pet, so no client
    /// ever loads its items into a smaller grid (vanilla drops items that don't fit the grid when loading).
    /// </summary>
    private static void Grow(Container container, ZDO zdo)
    {
        Inventory inventory = container.GetInventory();
        int rows = Rows(zdo);
        int baseRows = BaseRows(zdo);
        if (zdo.IsOwner() && zdo.GetInt(RowsKey) < baseRows)
        {
            zdo.Set(RowsKey, baseRows);
        }

        // Grows with the bond or gear; shrinks only when that gear comes off, which needs its row empty.
        if (inventory != null && (inventory.m_height < rows || (inventory.m_height > rows && Fits(inventory, rows))))
        {
            container.m_height = rows;
            inventory.m_height = rows;
            inventory.Changed();
        }
    }

    private static bool Fits(Inventory inventory, int rows)
    {
        foreach (ItemDrop.ItemData item in inventory.GetAllItems())
        {
            if (item.m_gridPos.y >= rows)
            {
                return false;
            }
        }

        return true;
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
        container.m_height = Rows(character.m_nview.GetZDO());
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

    /// <summary>
    /// The pouch's saved items: a container keeps them as a byte array in its network data, or as text from before the
    /// game changed that. Null when it's empty.
    /// </summary>
    private static byte[] Data(ZDO zdo)
    {
        if (zdo == null)
        {
            return null;
        }

        byte[] data = zdo.GetByteArray(ZDOVars.s_items);
        if (data is { Length: > 0 })
        {
            return data;
        }

        string text = zdo.GetString(ZDOVars.s_items);
        return text.Length > 0 ? new ZPackage(text).GetArray() : null;
    }

    /// <summary>Saves an inventory as the pouch's items, as a container does.</summary>
    private static void SetData(ZDO zdo, Inventory inventory)
    {
        ZPackage package = new();
        inventory.Save(package);
        zdo.Set(ZDOVars.s_items, package.GetArray());
        zdo.Set(ZDOVars.s_items, "");
    }

    /// <summary>The items in the pouch, read from the network data.</summary>
    public static List<ItemDrop.ItemData> Items(ZDO zdo)
    {
        byte[] data = Data(zdo);
        Inventory inventory = new("", null, Width, Rows(zdo));
        if (data != null)
        {
            inventory.Load(new ZPackage(data));
        }

        return inventory.GetAllItems();
    }

    /// <summary>The pouch's items as text, for saving the pet with its owner's character.</summary>
    public static string Save(ZDO zdo)
    {
        byte[] data = Data(zdo);
        return data != null ? new ZPackage(data).GetBase64() : "";
    }

    /// <summary>Puts saved items back in the pouch, keeping at least as many rows as they fill.</summary>
    public static void Load(ZDO zdo, string data)
    {
        if (string.IsNullOrEmpty(data))
        {
            return;
        }

        Inventory inventory = new("", null, Width, MaxRows);
        inventory.Load(new ZPackage(data));
        SetData(zdo, inventory);
        int used = 0;
        foreach (ItemDrop.ItemData item in inventory.GetAllItems())
        {
            used = Mathf.Max(used, item.m_gridPos.y + 1);
        }

        // Its gear was put back on first; the rows it adds aren't remembered as the pouch's own.
        used -= ExtraRows(zdo);
        if (used > zdo.GetInt(RowsKey))
        {
            zdo.Set(RowsKey, used);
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

        SetData(zdo, new Inventory("", null, Width, 1));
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

    /// <summary>Puts an item from the ground in the pouch, whole. Returns false when there's no room for all of it.</summary>
    public static bool Add(Character character, ItemDrop.ItemData item)
    {
        Inventory inventory = Of(character).GetInventory();
        return inventory != null && inventory.CanAddItem(item) && inventory.AddItem(item);
    }

    /// <summary>Whether the pouch has an empty slot.</summary>
    public static bool HasEmptySlot(Character character)
    {
        Inventory inventory = Of(character).GetInventory();
        return inventory != null && inventory.GetEmptySlots() > 0;
    }

    /// <summary>Whether the pouch could take one more of this item.</summary>
    public static bool HasRoom(Character character, GameObject prefab)
    {
        Inventory inventory = Of(character).GetInventory();
        return inventory != null && inventory.CanAddItem(prefab, 1);
    }

    /// <summary>
    /// The pouch can be opened when the pet fills it (a forager or hunter), carries things (a hauler, or saddlebags),
    /// or when something is still in it.
    /// </summary>
    public static bool CanOpen(ZDO zdo)
    {
        PetRole role = PetGear.Role(zdo);
        return role is PetRole.Forager or PetRole.Hunter or PetRole.Hauler || ExtraRows(zdo) > 0 || HasItems(zdo);
    }
}
