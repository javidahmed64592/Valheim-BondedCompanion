using System.Collections.Generic;

using BondedCompanion.Companion;
using BondedCompanion.Prefabs;

using UnityEngine;

namespace BondedCompanion.Gear;

/// <summary>Where a piece of gear goes on a pet.</summary>
internal enum GearSlot
{
    /// <summary>Sets the pet's role.</summary>
    Collar = 0,

    /// <summary>Barding: protects it.</summary>
    Armour = 1,

    /// <summary>Something it wears for its effect, such as a light.</summary>
    Trinket = 2,
}

/// <summary>What a pet's collar makes it good at.</summary>
internal enum PetRole
{
    None = 0,
    Hunter = 1,
    Guardian = 2,
    Forager = 3,
}

/// <summary>
/// A pet's gear, kept in its network data so every client sees it: one item per slot, by prefab name. Its owner puts
/// gear on by using the item on it, like a saddle, and takes it off from the pet screen; whatever comes off goes back
/// to their inventory.
/// </summary>
internal static class PetGear
{
    public static readonly GearSlot[] Slots = [GearSlot.Collar, GearSlot.Armour, GearSlot.Trinket];

    private static readonly int[] Keys =
    [
        "bondedcompanion_gear_collar".GetStableHashCode(),
        "bondedcompanion_gear_armour".GetStableHashCode(),
        "bondedcompanion_gear_trinket".GetStableHashCode(),
    ];

    public static string Get(ZDO zdo, GearSlot slot)
    {
        return zdo.GetString(Keys[(int)slot]);
    }

    /// <summary>Puts <paramref name="prefab"/> in the slot, or empties it with "". The caller owns the ZDO.</summary>
    public static void Set(ZDO zdo, GearSlot slot, string prefab)
    {
        zdo.Set(Keys[(int)slot], prefab ?? "");
    }

    public static float Armour(ZDO zdo)
    {
        return GearPrefabs.ArmourOf(Get(zdo, GearSlot.Armour));
    }

    public static PetRole Role(ZDO zdo)
    {
        return GearPrefabs.RoleOf(Get(zdo, GearSlot.Collar));
    }

    /// <summary>The slot an item goes in, if it's pet gear.</summary>
    public static bool TrySlot(string prefab, out GearSlot slot)
    {
        if (GearPrefabs.TrySlot(prefab, out slot))
        {
            return true;
        }

        slot = GearSlot.Trinket;
        return GearPrefabs.IsTrinket(prefab);
    }

    /// <summary>
    /// Using an item on one of your pets: if it's pet gear, the pet wears it, and what was in that slot goes back to
    /// you. Returns true when the item was used.
    /// </summary>
    public static bool Equip(Tameable tameable, Humanoid user, ItemDrop.ItemData item)
    {
        ZNetView nview = tameable.m_nview;
        string prefab = item?.m_dropPrefab != null ? item.m_dropPrefab.name : "";
        if (user is not Player player || player != Player.m_localPlayer || nview == null || !nview.IsValid()
            || !TrySlot(prefab, out GearSlot slot))
        {
            return false;
        }

        ZDO zdo = nview.GetZDO();
        if (!CompanionZdo.IsCompanion(zdo) || CompanionZdo.Owner(zdo) != player.GetPlayerID()
            || !player.GetInventory().RemoveOneItem(item))
        {
            return false;
        }

        nview.ClaimOwnership();
        string old = Get(zdo, slot);
        Set(zdo, slot, prefab);
        Give(player, old);
        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_gear_on",
            CompanionText.Name(zdo, null), item.m_shared.m_name));
        return true;
    }

    /// <summary>Takes the gear in a slot off one of the local player's pets and gives it back to them.</summary>
    public static void Unequip(Player player, ZDO zdo, GearSlot slot)
    {
        string old = Get(zdo, slot);
        if (old.Length == 0 || CompanionZdo.Owner(zdo) != player.GetPlayerID())
        {
            return;
        }

        CompanionKeeper.TakeOwnership(zdo);
        Set(zdo, slot, "");
        Give(player, old);
    }

    /// <summary>Takes all its gear off and gives it to the player, when they release it.</summary>
    public static void UnequipAll(Player player, ZDO zdo)
    {
        foreach (GearSlot slot in Slots)
        {
            Unequip(player, zdo, slot);
        }
    }

    /// <summary>Drops all its gear where it is, when it dies for good.</summary>
    public static void DropAll(ZDO zdo, Vector3 position)
    {
        foreach (GearSlot slot in Slots)
        {
            GameObject prefab = ItemPrefab(Get(zdo, slot));
            if (prefab != null)
            {
                _ = Object.Instantiate(prefab, position + Vector3.up, Quaternion.identity);
            }
        }
    }

    /// <summary>The gear in each slot, for saving the pet with its owner's character.</summary>
    public static Dictionary<string, string> Save(ZDO zdo)
    {
        Dictionary<string, string> gear = [];
        foreach (GearSlot slot in Slots)
        {
            string prefab = Get(zdo, slot);
            if (prefab.Length > 0)
            {
                gear[slot.ToString()] = prefab;
            }
        }

        return gear;
    }

    /// <summary>Puts saved gear back on a pet being placed in the world. The caller owns the ZDO.</summary>
    public static void Load(ZDO zdo, Dictionary<string, string> gear)
    {
        foreach (GearSlot slot in Slots)
        {
            Set(zdo, slot, gear != null && gear.TryGetValue(slot.ToString(), out string prefab) ? prefab : "");
        }
    }

    public static GameObject ItemPrefab(string prefab)
    {
        return string.IsNullOrEmpty(prefab) || ObjectDB.instance == null ? null : ObjectDB.instance.GetItemPrefab(prefab);
    }

    private static void Give(Player player, string prefab)
    {
        GameObject item = ItemPrefab(prefab);
        if (item == null)
        {
            return;
        }

        if (!player.GetInventory().AddItem(item, 1))
        {
            // No room: it lands at their feet.
            _ = Object.Instantiate(item, player.transform.position + Vector3.up, Quaternion.identity);
        }
    }
}
