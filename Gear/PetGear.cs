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

    /// <summary>On its head: a helmet with a light. (Named Trinket in saves from before charms.)</summary>
    Trinket = 2,

    /// <summary>One charm: an element its barding lacks, a specialty, or one of the player's own trinkets.</summary>
    Charm = 3,
}

/// <summary>Our own charms.</summary>
internal enum PetCharm
{
    None = 0,
    Ember = 1,
    Bog = 2,
    Frost = 3,
    Storm = 4,
    Strength = 5,
    Bond = 6,
    Saddlebags = 7,
}

/// <summary>What a pet's collar makes it good at.</summary>
internal enum PetRole
{
    None = 0,
    Hunter = 1,

    /// <summary>Was the guardian: its collars keep their prefab name, so old ones become healer's collars.</summary>
    Healer = 2,
    Forager = 3,
    Scout = 4,
    Hauler = 5,
}

/// <summary>
/// A pet's gear, kept in its network data so every client sees it: one item per slot, by prefab name, with its
/// quality. Its owner puts
/// gear on by using the item on it, like a saddle, and takes it off from the pet screen; whatever comes off goes back
/// to their inventory.
/// </summary>
internal static class PetGear
{
    public static readonly GearSlot[] Slots = [GearSlot.Collar, GearSlot.Armour, GearSlot.Trinket, GearSlot.Charm];

    private static readonly int[] Keys =
    [
        "bondedcompanion_gear_collar".GetStableHashCode(),
        "bondedcompanion_gear_armour".GetStableHashCode(),
        "bondedcompanion_gear_trinket".GetStableHashCode(),
        "bondedcompanion_gear_charm".GetStableHashCode(),
    ];

    private static readonly int[] QualityKeys =
    [
        "bondedcompanion_gear_collar_quality".GetStableHashCode(),
        "bondedcompanion_gear_armour_quality".GetStableHashCode(),
        "bondedcompanion_gear_trinket_quality".GetStableHashCode(),
        "bondedcompanion_gear_charm_quality".GetStableHashCode(),
    ];

    /// <summary>The suffix of a slot's quality in saved gear, as in "ArmourQuality".</summary>
    private const string QualitySuffix = "Quality";

    /// <summary>
    /// Dvergr Headlamp keeps the brightness of a pet's headlamp in the pet's network data under this key (0 dim,
    /// 1 normal, 2 bright, 3 off). It's saved with the gear, so a companion's headlamp keeps its level from world to
    /// world. Read by name, so that mod isn't needed.
    /// </summary>
    private static readonly int HeadlampBrightnessKey = "dvergrheadlamp_brightness".GetStableHashCode();

    /// <summary>Where the head slot's headlamp brightness goes in saved gear.</summary>
    private const string BrightnessName = "TrinketBrightness";

    /// <summary>A headlamp's normal brightness, which isn't saved.</summary>
    private const int NormalBrightness = 1;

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

    /// <summary>The damage its barding resists (flags, 0 for none) and the share of each taken away.</summary>
    public static (HitData.DamageType Type, float Share) Resistance(ZDO zdo)
    {
        return GearPrefabs.ResistanceOf(Get(zdo, GearSlot.Armour), Quality(zdo, GearSlot.Armour));
    }

    /// <summary>The damage types barding can resist, in the order they're named.</summary>
    public static readonly HitData.DamageType[] ResistTypes =
    [
        HitData.DamageType.Blunt, HitData.DamageType.Slash, HitData.DamageType.Pierce, HitData.DamageType.Fire,
        HitData.DamageType.Frost, HitData.DamageType.Lightning, HitData.DamageType.Poison, HitData.DamageType.Spirit,
    ];

    /// <summary>Takes its barding's resistances off a hit, then its charm's, before its armour as vanilla resists before armour.</summary>
    public static void Resist(ZDO zdo, HitData hit)
    {
        Resist(hit, Resistance(zdo));
        Resist(hit, PetCharms.Resistance(zdo));
    }

    private static void Resist(HitData hit, (HitData.DamageType Types, float Share) resistance)
    {
        (HitData.DamageType types, float share) = resistance;
        if (types == 0)
        {
            return;
        }

        float keep = 1f - share;
        ref HitData.DamageTypes damage = ref hit.m_damage;
        if ((types & HitData.DamageType.Blunt) != 0)
        {
            damage.m_blunt *= keep;
        }

        if ((types & HitData.DamageType.Slash) != 0)
        {
            damage.m_slash *= keep;
        }

        if ((types & HitData.DamageType.Pierce) != 0)
        {
            damage.m_pierce *= keep;
        }

        if ((types & HitData.DamageType.Fire) != 0)
        {
            damage.m_fire *= keep;
        }

        if ((types & HitData.DamageType.Frost) != 0)
        {
            damage.m_frost *= keep;
        }

        if ((types & HitData.DamageType.Lightning) != 0)
        {
            damage.m_lightning *= keep;
        }

        if ((types & HitData.DamageType.Poison) != 0)
        {
            damage.m_poison *= keep;
        }

        if ((types & HitData.DamageType.Spirit) != 0)
        {
            damage.m_spirit *= keep;
        }
    }

    /// <summary>The localised names of the damage types in <paramref name="types"/>, as "Pierce, Blunt".</summary>
    public static string DamageNames(HitData.DamageType types)
    {
        List<string> names = [];
        foreach (HitData.DamageType type in ResistTypes)
        {
            if ((types & type) != 0)
            {
                names.Add(Localization.instance.Localize(DamageName(type)));
            }
        }

        return string.Join(", ", names);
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

        if (GearPrefabs.IsVanillaCharm(prefab))
        {
            slot = GearSlot.Charm;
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
        if (!CompanionZdo.IsCompanion(zdo) || CompanionZdo.Owner(zdo) != player.GetPlayerID())
        {
            return false;
        }

        // Swapping its saddlebags or hauler's collar for something else needs their row of the pouch empty first.
        if (!Roles.Pouch.CanSwap(player, zdo, slot, prefab))
        {
            return true;
        }

        if (!player.GetInventory().RemoveOneItem(item))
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
        if (old.Length == 0 || CompanionZdo.Owner(zdo) != player.GetPlayerID()
            || !Roles.Pouch.CanSwap(player, zdo, slot, ""))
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

        int brightness = zdo.GetInt(HeadlampBrightnessKey, NormalBrightness);
        if (brightness != NormalBrightness && Get(zdo, GearSlot.Trinket).Length > 0)
        {
            gear[BrightnessName] = brightness.ToString(System.Globalization.CultureInfo.InvariantCulture);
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

        if (gear != null && gear.TryGetValue(BrightnessName, out string level)
            && int.TryParse(level, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int brightness))
        {
            zdo.Set(HeadlampBrightnessKey, brightness);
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
