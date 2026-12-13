using System.Collections.Generic;

using BondedCompanion.Gear;

using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;

using UnityEngine;
using UnityEngine.Rendering;

namespace BondedCompanion.Prefabs;

/// <summary>
/// The pet gear: a collar for each role, barding for each biome's armour tier and charms, crafted at the usual
/// stations. Each is a clone of a vanilla item for its look and icon, made into a plain item so a player can't wear
/// it. A pet can also wear the player's own vanilla trinkets as its charm, and helmets with a light, such as the
/// Dvergr circlet.
/// </summary>
internal static class GearPrefabs
{
    private readonly struct Item(string prefab, string copyOf, GearSlot slot, PetRole role, float armour, HitData.DamageType resists,
        float resistance, string station, int level, Color? colour, RequirementConfig[] requirements, PetCharm charm = PetCharm.None)
    {
        public string Prefab { get; } = prefab;
        public string CopyOf { get; } = copyOf;
        public GearSlot Slot { get; } = slot;
        public PetRole Role { get; } = role;
        public float Armour { get; } = armour;

        /// <summary>The damage of its biome that barding resists (one or two types, as flags), or 0 for none.</summary>
        public HitData.DamageType Resists { get; } = resists;

        /// <summary>The share of that damage it takes away at quality 1; later barding resists more.</summary>
        public float Resistance { get; } = resistance;

        public string Station { get; } = station;
        public int Level { get; } = level;

        /// <summary>The icon is repainted in this colour, as the beds are; null keeps the copied icon.</summary>
        public Color? Colour { get; } = colour;

        public RequirementConfig[] Requirements { get; } = requirements;

        /// <summary>For a charm, which one it is.</summary>
        public PetCharm Charm { get; } = charm;
    }

    private const string Workbench = "piece_workbench";
    private const string Forge = "forge";
    private const string BlackForge = "blackforge";

    private static readonly Item[] Items =
    [
        Collar(PetRole.Hunter, new Color(0.85f, 0.28f, 0.2f), new RequirementConfig("BoneFragments", 4)),
        // The healer took the guardian's place and keeps its prefab name, so collars already made still work.
        Collar(PetRole.Healer, new Color(0.3f, 0.5f, 0.95f), new RequirementConfig("Raspberry", 4), "guardian"),
        Collar(PetRole.Forager, new Color(0.45f, 0.8f, 0.3f), new RequirementConfig("Dandelion", 4)),
        Collar(PetRole.Scout, new Color(0.95f, 0.8f, 0.25f), new RequirementConfig("Feathers", 4)),
        Collar(PetRole.Hauler, new Color(0.6f, 0.4f, 0.25f), new RequirementConfig("DeerHide", 2)),
        // Each barding resists the danger of the biome its materials come from: the first five one type, the last three
        // two, and each later one a little more, so flametal beats carapace against the Ashlands' piercing.
        Barding("leather", "ArmorLeatherChest", 6f, HitData.DamageType.Slash, 0.2f, Workbench, 2, new("LeatherScraps", 10), new("DeerHide", 4)),
        Barding("bronze", "ArmorBronzeChest", 14f, HitData.DamageType.Blunt, 0.2f, Forge, 1, new("Bronze", 6), new("DeerHide", 4)),
        Barding("iron", "ArmorIronChest", 22f, HitData.DamageType.Poison, 0.2f, Forge, 2, new("Iron", 8), new("LeatherScraps", 6)),
        Barding("silver", "ArmorWolfChest", 30f, HitData.DamageType.Frost, 0.2f, Forge, 2, new("Silver", 8), new("LeatherScraps", 6)),
        Barding("padded", "ArmorPaddedCuirass", 38f, HitData.DamageType.Pierce, 0.2f, Forge, 2, new("BlackMetal", 8), new("LinenThread", 8)),
        Barding("carapace", "ArmorCarapaceChest", 46f, HitData.DamageType.Pierce | HitData.DamageType.Blunt, 0.25f, BlackForge, 1, new("Carapace", 12), new("ScaleHide", 4)),
        Barding("flametal", "ArmorFlametalChest", 54f, HitData.DamageType.Pierce | HitData.DamageType.Fire, 0.3f, BlackForge, 3, new("FlametalNew", 8), new("AskHide", 4)),
        Barding("gold", "ArmorDeepNorthHeavyChest", 62f, HitData.DamageType.Frost | HitData.DamageType.Blunt, 0.35f, BlackForge, 4, new("Gold", 10), new("SealHide", 4)),

        // Charms: an element its barding may lack, or a specialty. A pet wears one, so each is a choice.
        Charm(PetCharm.Ember, HitData.DamageType.Fire, new Color(1f, 0.45f, 0.15f), Forge, 1, new("SurtlingCore", 2), new("Bronze", 2)),
        Charm(PetCharm.Bog, HitData.DamageType.Poison, new Color(0.45f, 0.75f, 0.25f), Workbench, 2, new("Bloodbag", 3), new("Guck", 2)),
        Charm(PetCharm.Frost, HitData.DamageType.Frost, new Color(0.55f, 0.85f, 1f), Workbench, 3, new("FreezeGland", 3), new("WolfPelt", 2)),
        Charm(PetCharm.Storm, HitData.DamageType.Lightning, new Color(1f, 0.9f, 0.3f), Forge, 3, new("Thunderstone", 1), new("Silver", 4)),
        Charm(PetCharm.Strength, 0, new Color(0.85f, 0.2f, 0.2f), Forge, 2, new("TrollHide", 4), new("Iron", 4)),
        Charm(PetCharm.Bond, 0, new Color(0.72f, 0.5f, 1f), Workbench, 2, new("Honey", 4), new("LeatherScraps", 2)),
        new("bondedcompanion_charm_saddlebags", "SaddleLox", GearSlot.Charm, PetRole.None, 0f, 0, 0f, Workbench, 2, null,
            [new("LeatherScraps", 10), new("DeerHide", 4), new("BronzeNails", 10)], PetCharm.Saddlebags),
    ];

    /// <summary>
    /// The player's trinkets a pet can wear as its charm, firing their burst when its adrenaline fills in a fight. Not
    /// the eitr ones (pets have none), nor those that add damage, which the strength charm covers.
    /// </summary>
    private static readonly string[] VanillaCharms =
    [
        "TrinketBronzeHealth", "TrinketIronHealth", "TrinketBloodGoldHealth", "TrinketFlametalStaminaHealth",
        "TrinketSilverResist", "TrinketChitinSwim", "TrinketBronzeStamina", "TrinketIronStamina", "TrinketBloodGoldStamina",
    ];

    /// <summary>What a charm resists, and how much.</summary>
    public const float CharmResistance = 0.4f;

    /// <summary>The strength charm's extra health and damage, and the bond charm's extra bond experience.</summary>
    public const float StrengthBonus = 0.1f;

    public const float BondBonus = 0.25f;

    /// <summary>Whether a prefab is a vanilla trinket a pet can wear as its charm.</summary>
    public static bool IsVanillaCharm(string prefab)
    {
        return System.Array.IndexOf(VanillaCharms, prefab) >= 0;
    }

    /// <summary>Which of our charms a prefab is, or None.</summary>
    public static PetCharm CharmOf(string prefab)
    {
        return ByPrefab.TryGetValue(prefab ?? "", out Item item) ? item.Charm : PetCharm.None;
    }

    /// <summary>The element a charm resists (0 for none) and the share taken away.</summary>
    public static (HitData.DamageType Type, float Share) CharmResistanceOf(string prefab)
    {
        return ByPrefab.TryGetValue(prefab ?? "", out Item item) && item.Charm != PetCharm.None && item.Resists != 0
            ? (item.Resists, CharmResistance)
            : (0, 0f);
    }

    private static readonly Dictionary<string, Item> ByPrefab = [];
    private static readonly Dictionary<string, bool> Trinkets = [];

    public static bool TrySlot(string prefab, out GearSlot slot)
    {
        bool found = ByPrefab.TryGetValue(prefab ?? "", out Item item);
        slot = item.Slot;
        return found;
    }

    /// <summary>Barding upgrades like the player's chest armour: up to this quality, each level adding ArmourPerLevel.</summary>
    public const int BardingMaxQuality = 4;

    public const float ArmourPerLevel = 2f;

    /// <summary>The armour a piece of barding gives at a quality.</summary>
    public static float ArmourOf(string prefab, int quality = 1)
    {
        return ByPrefab.TryGetValue(prefab ?? "", out Item item) && item.Armour > 0f
            ? item.Armour + (ArmourPerLevel * (Mathf.Clamp(quality, 1, BardingMaxQuality) - 1))
            : 0f;
    }

    /// <summary>How much more of its biome's damage barding takes away with each upgrade.</summary>
    private const float ResistancePerLevel = 0.1f;

    /// <summary>The damage a piece of barding resists (flags, 0 for none) and the share of each taken away at a quality.</summary>
    public static (HitData.DamageType Type, float Share) ResistanceOf(string prefab, int quality = 1)
    {
        return ByPrefab.TryGetValue(prefab ?? "", out Item item) && item.Slot == GearSlot.Armour && item.Resists != 0
            ? (item.Resists, item.Resistance + (ResistancePerLevel * (Mathf.Clamp(quality, 1, BardingMaxQuality) - 1)))
            : (0, 0f);
    }

    public static PetRole RoleOf(string prefab)
    {
        return ByPrefab.TryGetValue(prefab ?? "", out Item item) ? item.Role : PetRole.None;
    }

    /// <summary>The prefab name of a role's collar.</summary>
    public static string CollarPrefab(PetRole role)
    {
        foreach (Item item in Items)
        {
            if (item.Slot == GearSlot.Collar && item.Role == role)
            {
                return item.Prefab;
            }
        }

        return "";
    }

    /// <summary>The most lights the pet screen shows; more could come from other mods.</summary>
    private const int MaxLights = 16;

    private static List<string> _lights;

    /// <summary>
    /// Everything that can go in a slot, in a fixed order for the pet screen: the collars, the barding from the first
    /// tier to the last, or the vanilla helmets with a light (found once the game's items are loaded).
    /// </summary>
    public static List<string> Options(GearSlot slot)
    {
        if (slot != GearSlot.Trinket)
        {
            List<string> options = [];
            foreach (Item item in Items)
            {
                if (item.Slot == slot)
                {
                    options.Add(item.Prefab);
                }
            }

            if (slot == GearSlot.Charm && ObjectDB.instance != null)
            {
                foreach (string charm in VanillaCharms)
                {
                    if (ObjectDB.instance.GetItemPrefab(charm) != null)
                    {
                        options.Add(charm);
                    }
                }
            }

            return options;
        }

        if (_lights == null && ObjectDB.instance != null && ObjectDB.instance.m_items.Count > 0)
        {
            _lights = [];
            foreach (GameObject item in ObjectDB.instance.m_items)
            {
                if (item != null && _lights.Count < MaxLights && IsTrinket(item.name))
                {
                    _lights.Add(item.name);
                }
            }
        }

        return _lights ?? [];
    }

    /// <summary>Whether an item a player can wear on their head gives light, like the Dvergr circlet.</summary>
    public static bool IsTrinket(string prefab)
    {
        if (string.IsNullOrEmpty(prefab))
        {
            return false;
        }

        if (!Trinkets.TryGetValue(prefab, out bool trinket))
        {
            GameObject item = PetGear.ItemPrefab(prefab);
            trinket = item != null && item.TryGetComponent(out ItemDrop drop)
                && drop.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Helmet
                && item.GetComponentInChildren<Light>(includeInactive: true) != null;
            Trinkets[prefab] = trinket;
        }

        return trinket;
    }

    public static void Register()
    {
        PrefabManager.OnVanillaPrefabsAvailable -= Register;
        foreach (Item item in Items)
        {
            string token = "$item_" + item.Prefab;
            ItemConfig config = new()
            {
                Name = token,
                Description = token + "_description",
                CraftingStation = item.Station,
                MinStationLevel = item.Level,
                Requirements = item.Slot == GearSlot.Armour ? Upgradable(item.Requirements) : item.Requirements,
            };

            CustomItem custom = new(item.Prefab, item.CopyOf, config);
            if (custom.ItemDrop == null)
            {
                BondedCompanionPlugin._log.LogWarning($"Couldn't make {item.Prefab}: there's no {item.CopyOf} to copy.");
                continue;
            }

            MakePlain(custom.ItemDrop.m_itemData.m_shared);
            if (item.Slot == GearSlot.Armour)
            {
                custom.ItemDrop.m_itemData.m_shared.m_maxQuality = BardingMaxQuality;
            }

            if (item.Colour is Color colour)
            {
                ItemDrop.ItemData.SharedData shared = custom.ItemDrop.m_itemData.m_shared;
                if (shared.m_icons is { Length: > 0 })
                {
                    shared.m_icons = [Repaint(shared.m_icons[0], colour, item.Prefab)];
                }
            }

            _ = ItemManager.Instance.AddItem(custom);
            ByPrefab[item.Prefab] = item;
        }
    }

    private static Item Collar(PetRole role, Color colour, RequirementConfig extra, string id = null)
    {
        return new Item("bondedcompanion_collar_" + (id ?? role.ToString().ToLowerInvariant()), "BeltStrength", GearSlot.Collar,
            role, 0f, 0, 0f, Workbench, 1, colour, [new RequirementConfig("LeatherScraps", 4), extra]);
    }

    private static Item Charm(PetCharm charm, HitData.DamageType resists, Color colour, string station, int level,
        params RequirementConfig[] requirements)
    {
        return new Item("bondedcompanion_charm_" + charm.ToString().ToLowerInvariant(), "TrinketBronzeHealth", GearSlot.Charm,
            PetRole.None, 0f, resists, resists != 0 ? CharmResistance : 0f, station, level, colour, requirements, charm);
    }

    private static Item Barding(string tier, string copyOf, float armour, HitData.DamageType resists, float resistance, string station,
        int level, params RequirementConfig[] requirements)
    {
        return new Item("bondedcompanion_barding_" + tier, copyOf, GearSlot.Armour, PetRole.None, armour, resists, resistance, station, level,
            null, requirements);
    }

    /// <summary>Barding's materials with half as much again for each upgrade, as the player's armour has.</summary>
    private static RequirementConfig[] Upgradable(RequirementConfig[] requirements)
    {
        RequirementConfig[] upgradable = new RequirementConfig[requirements.Length];
        for (int i = 0; i < requirements.Length; i++)
        {
            RequirementConfig requirement = requirements[i];
            upgradable[i] = new RequirementConfig(requirement.Item, requirement.Amount, Mathf.Max(1, requirement.Amount / 2), true);
        }

        return upgradable;
    }

    /// <summary>
    /// A plain item that only pets wear: not equippable, no armour or effects for a player, one quality level, and
    /// light enough to carry.
    /// </summary>
    private static void MakePlain(ItemDrop.ItemData.SharedData shared)
    {
        shared.m_itemType = ItemDrop.ItemData.ItemType.Misc;
        shared.m_armor = 0f;
        shared.m_armorPerLevel = 0f;
        shared.m_maxQuality = 1;
        shared.m_maxStackSize = 1;
        shared.m_setName = "";
        shared.m_setSize = 0;
        shared.m_setStatusEffect = null;
        shared.m_equipStatusEffect = null;
        shared.m_movementModifier = 0f;
        shared.m_damageModifiers = [];
        shared.m_weight = Mathf.Min(shared.m_weight, 5f);
    }

    /// <summary>The icon in <paramref name="colour"/>, keeping its light and dark shading, as the beds are painted.</summary>
    private static Sprite Repaint(Sprite icon, Color colour, string name)
    {
        if (icon == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            return icon;
        }

        Rect rect = icon.textureRect;
        Texture2D source = icon.texture;
        RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default);
        Graphics.Blit(source, target);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        Texture2D pixels = new((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
        pixels.ReadPixels(rect, 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);

        Color[] data = pixels.GetPixels();
        float sum = 0f;
        int count = 0;
        foreach (Color pixel in data)
        {
            if (pixel.a > 0.1f)
            {
                sum += pixel.grayscale;
                count++;
            }
        }

        float average = count > 0 ? Mathf.Max(sum / count, 0.05f) : 1f;
        for (int i = 0; i < data.Length; i++)
        {
            float light = data[i].grayscale / average;
            data[i] = new Color(Mathf.Clamp01(light * colour.r), Mathf.Clamp01(light * colour.g),
                Mathf.Clamp01(light * colour.b), data[i].a);
        }

        pixels.SetPixels(data);
        pixels.Apply();
        Sprite sprite = Sprite.Create(pixels, new Rect(0f, 0f, pixels.width, pixels.height), new Vector2(0.5f, 0.5f),
            icon.pixelsPerUnit);
        sprite.name = name;
        return sprite;
    }
}
