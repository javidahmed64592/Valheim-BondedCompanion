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
/// A pet's gear, kept in its network data so every client sees it: one item per slot, by prefab name, with its
/// quality. Its owner puts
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

    private static readonly int[] QualityKeys =
    [
        "bondedcompanion_gear_collar_quality".GetStableHashCode(),
        "bondedcompanion_gear_armour_quality".GetStableHashCode(),
        "bondedcompanion_gear_trinket_quality".GetStableHashCode(),
    ];

    /// <summary>The suffix of a slot's quality in saved gear, as in "ArmourQuality".</summary>
    private const string QualitySuffix = "Quality";

    public static string Get(ZDO zdo, GearSlot slot)
    {
        return zdo.GetString(Keys[(int)slot]);
    }

    /// <summary>The quality of the gear in a slot, 1 for gear from before qualities were kept.</summary>
    public static int Quality(ZDO zdo, GearSlot slot)
    {
        return Mathf.Max(1, zdo.GetInt(QualityKeys[(int)slot], 1));
    }

    /// <summary>Puts <paramref name="prefab"/> in the slot, or empties it with "". The caller owns the ZDO.</summary>
    public static void Set(ZDO zdo, GearSlot slot, string prefab, int quality = 1)
    {
        zdo.Set(Keys[(int)slot], prefab ?? "");
        zdo.Set(QualityKeys[(int)slot], Mathf.Max(1, quality));
    }

    public static float Armour(ZDO zdo)
    {
        return GearPrefabs.ArmourOf(Get(zdo, GearSlot.Armour), Quality(zdo, GearSlot.Armour));
    }

    /// <summary>The damage its barding resists (0 for none) and the share of it taken away.</summary>
    public static (HitData.DamageType Type, float Share) Resistance(ZDO zdo)
    {
        return GearPrefabs.ResistanceOf(Get(zdo, GearSlot.Armour), Quality(zdo, GearSlot.Armour));
    }

    /// <summary>Takes its barding's resistance off a hit, before its armour as vanilla resists before armour.</summary>
    public static void Resist(ZDO zdo, HitData hit)
    {
        (HitData.DamageType type, float share) = Resistance(zdo);
        float keep = 1f - share;
        switch (type)
        {
            case HitData.DamageType.Blunt:
                hit.m_damage.m_blunt *= keep;
                break;
            case HitData.DamageType.Slash:
                hit.m_damage.m_slash *= keep;
                break;
            case HitData.DamageType.Pierce:
                hit.m_damage.m_pierce *= keep;
                break;
            case HitData.DamageType.Fire:
                hit.m_damage.m_fire *= keep;
                break;
            case HitData.DamageType.Frost:
                hit.m_damage.m_frost *= keep;
                break;
            case HitData.DamageType.Lightning:
                hit.m_damage.m_lightning *= keep;
                break;
            case HitData.DamageType.Poison:
                hit.m_damage.m_poison *= keep;
                break;
            case HitData.DamageType.Spirit:
                hit.m_damage.m_spirit *= keep;
                break;
        }
    }

    /// <summary>The vanilla token for a damage type's name, such as "$inventory_frost".</summary>
    public static string DamageName(HitData.DamageType type)
    {
        return "$inventory_" + type.ToString().ToLowerInvariant();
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
        int oldQuality = Quality(zdo, slot);
        Set(zdo, slot, prefab, item.m_quality);
        Give(player, old, oldQuality);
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
        int quality = Quality(zdo, slot);
        Set(zdo, slot, "");
        Give(player, old, quality);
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
            ItemDrop.ItemData item = Item(Get(zdo, slot), Quality(zdo, slot));
            if (item != null)
            {
                _ = ItemDrop.DropItem(item, 1, position + Vector3.up, Quaternion.identity);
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
                int quality = Quality(zdo, slot);
                if (quality > 1)
                {
                    gear[slot + QualitySuffix] = quality.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
        }

        return gear;
    }

    /// <summary>Puts saved gear back on a pet being placed in the world. The caller owns the ZDO.</summary>
    public static void Load(ZDO zdo, Dictionary<string, string> gear)
    {
        foreach (GearSlot slot in Slots)
        {
            string prefab = gear != null && gear.TryGetValue(slot.ToString(), out string saved) ? saved : "";
            int quality = gear != null && gear.TryGetValue(slot + QualitySuffix, out string text)
                && int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value)
                ? value
                : 1;
            Set(zdo, slot, prefab, quality);
        }
    }

    public static GameObject ItemPrefab(string prefab)
    {
        return string.IsNullOrEmpty(prefab) || ObjectDB.instance == null ? null : ObjectDB.instance.GetItemPrefab(prefab);
    }

    /// <summary>One of an item at a quality, ready to give or drop, or null if there's no such item.</summary>
    private static ItemDrop.ItemData Item(string prefab, int quality)
    {
        GameObject itemPrefab = ItemPrefab(prefab);
        if (itemPrefab == null || !itemPrefab.TryGetComponent(out ItemDrop drop))
        {
            return null;
        }

        ItemDrop.ItemData item = drop.m_itemData.Clone();
        item.m_dropPrefab = itemPrefab;
        item.m_stack = 1;
        item.m_quality = Mathf.Clamp(quality, 1, Mathf.Max(1, item.m_shared.m_maxQuality));
        item.m_durability = item.GetMaxDurability();
        return item;
    }

    private static void Give(Player player, string prefab, int quality)
    {
        ItemDrop.ItemData item = Item(prefab, quality);
        if (item == null)
        {
            return;
        }

        if (!player.GetInventory().AddItem(item))
        {
            // No room: it lands at their feet.
            _ = ItemDrop.DropItem(item, 1, player.transform.position + Vector3.up, Quaternion.identity);
        }
    }
}
