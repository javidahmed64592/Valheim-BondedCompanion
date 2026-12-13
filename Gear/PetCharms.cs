using BepInEx.Configuration;

using BondedCompanion.Companion;
using BondedCompanion.Prefabs;

using UnityEngine;

namespace BondedCompanion.Gear;

/// <summary>
/// What a pet's charm does. Our charms resist an element (ember fire, bog poison, frost, storm lightning), make it
/// stronger, grow the bond faster, or add a pouch row (saddlebags). One of the player's own vanilla trinkets instead
/// fills with adrenaline as the pet fights, hitting and being hit, and when full fires the trinket's burst on the pet,
/// as it does for a player.
/// </summary>
internal static class PetCharms
{
    private static readonly int AdrenalineKey = "bondedcompanion_adrenaline".GetStableHashCode();

    private static ConfigEntry<float> _adrenalinePerHit;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _adrenalinePerHit = config.Bind("Gear", "Charm Adrenaline Per Hit", 4f,
            new ConfigDescription("Adrenaline a pet wearing one of your trinkets gains each time it hits or is hit; the trinket fires its burst when it's full (50 to 100). (Synced with server)",
                new AcceptableValueRange<float>(0.5f, 50f), synced));
    }

    public static PetCharm Kind(ZDO zdo)
    {
        return GearPrefabs.CharmOf(PetGear.Get(zdo, GearSlot.Charm));
    }

    /// <summary>The element its charm resists (0 for none) and the share taken away.</summary>
    public static (HitData.DamageType Type, float Share) Resistance(ZDO zdo)
    {
        return GearPrefabs.CharmResistanceOf(PetGear.Get(zdo, GearSlot.Charm));
    }

    /// <summary>The strength charm's extra health and damage, as a factor.</summary>
    public static float StrengthFactor(ZDO zdo)
    {
        return Kind(zdo) == PetCharm.Strength ? 1f + GearPrefabs.StrengthBonus : 1f;
    }

    /// <summary>The bond charm's extra bond experience, as a factor.</summary>
    public static float BondFactor(ZDO zdo)
    {
        return Kind(zdo) == PetCharm.Bond ? 1f + GearPrefabs.BondBonus : 1f;
    }

    /// <summary>The saddlebags' extra pouch row.</summary>
    public static int ExtraRows(ZDO zdo)
    {
        return zdo != null && Kind(zdo) == PetCharm.Saddlebags ? 1 : 0;
    }

    /// <summary>
    /// Whether its charm can come off: saddlebags only while their row of the pouch is empty, so nothing in it is lost.
    /// Tells the player when it can't.
    /// </summary>
    public static bool CanTakeOff(Player player, ZDO zdo)
    {
        if (ExtraRows(zdo) == 0)
        {
            return true;
        }

        int lastRow = Roles.Pouch.Rows(zdo) - 1;
        foreach (ItemDrop.ItemData item in Roles.Pouch.Items(zdo))
        {
            if (item.m_gridPos.y >= lastRow)
            {
                player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_charm_saddlebags_full"));
                return false;
            }
        }

        return true;
    }

    /// <summary>The vanilla trinket it wears as its charm, or null.</summary>
    public static ItemDrop.ItemData.SharedData Trinket(ZDO zdo)
    {
        string prefab = PetGear.Get(zdo, GearSlot.Charm);
        if (!GearPrefabs.IsVanillaCharm(prefab))
        {
            return null;
        }

        GameObject item = PetGear.ItemPrefab(prefab);
        return item != null && item.TryGetComponent(out ItemDrop drop) && drop.m_itemData.m_shared.m_fullAdrenalineSE != null
            ? drop.m_itemData.m_shared
            : null;
    }

    public static float Adrenaline(ZDO zdo)
    {
        return zdo.GetFloat(AdrenalineKey);
    }

    /// <summary>
    /// A pet wearing a trinket gains adrenaline from a fight (amount 1 is one ordinary hit); when it's full, the
    /// trinket's burst starts on the pet. Only on the pet's owner.
    /// </summary>
    public static void AddAdrenaline(Character pet, float amount)
    {
        ZNetView nview = pet.m_nview;
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || amount <= 0f)
        {
            return;
        }

        ZDO zdo = nview.GetZDO();
        ItemDrop.ItemData.SharedData trinket = CompanionZdo.IsCompanion(zdo) ? Trinket(zdo) : null;
        if (trinket == null)
        {
            return;
        }

        float adrenaline = Adrenaline(zdo) + (amount * _adrenalinePerHit.Value);
        if (adrenaline < trinket.m_maxAdrenaline)
        {
            zdo.Set(AdrenalineKey, adrenaline);
            return;
        }

        zdo.Set(AdrenalineKey, 0f);
        Burst(pet, zdo, trinket);
    }

    /// <summary>Its trinket's burst: the status effect a player gets, and for a mount, the stamina up front.</summary>
    private static void Burst(Character pet, ZDO zdo, ItemDrop.ItemData.SharedData trinket)
    {
        StatusEffect effect = trinket.m_fullAdrenalineSE;
        SEMan seman = pet.GetSEMan();
        StatusEffect current = seman.GetStatusEffect(effect.NameHash());
        if (current != null)
        {
            current.ResetTime();
        }
        else
        {
            _ = seman.AddStatusEffect(effect, resetTime: false);
        }

        // A mount's stamina is its saddle's, which the effect doesn't reach.
        if (effect is SE_Stats stats && stats.m_staminaUpFront > 0f && pet.TryGetComponent(out Tameable tameable)
            && tameable.m_saddle != null)
        {
            Sadle saddle = tameable.m_saddle;
            saddle.SetStamina(Mathf.Min(saddle.GetMaxStamina(), saddle.GetStamina() + stats.m_staminaUpFront));
        }

        Player owner = Player.m_localPlayer;
        if (owner != null && CompanionZdo.Owner(zdo) == owner.GetPlayerID())
        {
            owner.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$bondedcompanion_charm_burst",
                CompanionText.Name(zdo, null), trinket.m_name));
        }
    }

    /// <summary>Armour its trinket's burst adds, such as the iron health trinket's 20.</summary>
    public static float ExtraArmour(Character pet)
    {
        float armour = 0f;
        foreach (StatusEffect effect in pet.GetSEMan().GetStatusEffects())
        {
            effect.ModifyArmorMods(ref armour);
        }

        return armour;
    }

    /// <summary>Its healing while a trinket's burst speeds it up, as a factor.</summary>
    public static float HealthRegen(Character pet)
    {
        float regen = 1f;
        pet.GetSEMan().ModifyHealthRegen(ref regen);
        return regen;
    }

    /// <summary>A mount's stamina comes back faster while a trinket's burst speeds up stamina regeneration.</summary>
    public static void RegenerateMountStamina(Character pet, float seconds)
    {
        if (!pet.TryGetComponent(out Tameable tameable) || tameable.m_saddle == null)
        {
            return;
        }

        float regen = 1f;
        pet.GetSEMan().ModifyStaminaRegen(ref regen);
        Sadle saddle = tameable.m_saddle;
        if (regen > 1f && saddle.GetStamina() < saddle.GetMaxStamina())
        {
            saddle.SetStamina(Mathf.Min(saddle.GetMaxStamina(), saddle.GetStamina() + (saddle.m_staminaRegen * (regen - 1f) * seconds)));
        }
    }
}
