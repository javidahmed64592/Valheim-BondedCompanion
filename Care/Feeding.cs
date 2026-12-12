using BepInEx.Configuration;

using BondedCompanion.Behaviour;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// Feeding the companion, off the ground or by hand. Like the player's food, it can go without, but food makes it
/// well fed: tougher and quicker to heal, for longer and by more with better food. Food also heals an injury.
/// </summary>
internal static class Feeding
{
    private static ConfigEntry<float> _minutesPerTier;
    private static ConfigEntry<float> _healthPerTier;

    /// <summary>The food being fed by hand, for the eating hook that follows (it gets no dropped item).</summary>
    private static string _handFed;

    /// <summary>An injured companion looking for food, which counts as hungry while it looks.</summary>
    private static Tameable _injuredLooking;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _minutesPerTier = config.Bind("Care", "Well Fed Minutes Per Tier", 10f,
            new ConfigDescription("How long food keeps the companion well fed, for each tier of the food (1-3). (Synced with server)",
                new AcceptableValueRange<float>(1f, 60f), synced));
        _healthPerTier = config.Bind("Care", "Well Fed Health Per Tier", 0.1f,
            new ConfigDescription("Extra maximum health while well fed, for each tier of the food. It also heals 1 + tier times as fast. (Synced with server)",
                new AcceptableValueRange<float>(0f, 1f), synced));
    }

    /// <summary>
    /// Before a creature's AI looks for food on the ground: an injured companion looks even when it isn't hungry,
    /// since food heals its injury.
    /// </summary>
    public static void BeforeLookForFood(MonsterAI ai)
    {
        Tameable tameable = ai.m_tamable;
        ZNetView nview = tameable != null ? tameable.m_nview : null;
        _injuredLooking = nview != null && nview.IsValid() && CompanionZdo.IsCompanion(nview.GetZDO())
            && CompanionZdo.IsInjured(nview.GetZDO())
            ? tameable
            : null;
    }

    public static void AfterLookForFood()
    {
        _injuredLooking = null;
    }

    /// <summary>
    /// Whether a companion is hungry: only when it isn't well fed (vanilla keeps its own, shorter feeding timer, which
    /// would call a well-fed pet hungry, also inside HomeBubble's bubbles that hold the well fed timer). An injured
    /// companion counts as hungry while its AI looks for food, since food heals it. Null for any other creature, which
    /// keeps vanilla's answer.
    /// </summary>
    public static bool? IsHungry(Tameable tameable)
    {
        ZNetView nview = tameable.m_nview;
        ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
        return zdo == null || !CompanionZdo.IsCompanion(zdo)
            ? null
            : tameable == _injuredLooking || CareZdo.WellFedTier(zdo) == 0;
    }

    /// <summary>How long food of this tier keeps it well fed, in seconds.</summary>
    public static float WellFedSeconds(int tier)
    {
        return tier * _minutesPerTier.Value * 60f;
    }

    public static float HealthFactor(int tier)
    {
        return 1f + (_healthPerTier.Value * tier);
    }

    /// <summary>
    /// When the companion eats, from the ground or the player's hand (<paramref name="food"/> null): it becomes well
    /// fed by the food's tier, an injury heals, and the bond grows.
    /// </summary>
    public static void OnAte(Tameable tameable, ItemDrop food)
    {
        ZNetView nview = tameable.m_nview;
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || !CompanionZdo.IsCompanion(nview.GetZDO()))
        {
            return;
        }

        ZDO zdo = nview.GetZDO();
        string species = Utils.GetPrefabName(tameable.gameObject);
        string foodName = food != null ? Utils.GetPrefabName(food.gameObject) : _handFed;
        int tier = Mathf.Max(1, Diet.Tier(species, foodName));

        if (tier >= CareZdo.WellFedTier(zdo))
        {
            CareZdo.SetWellFed(zdo, tier, CareZdo.Until(tier * _minutesPerTier.Value * 60f));
        }

        if (CompanionZdo.IsInjured(zdo) && tameable.TryGetComponent(out Character character))
        {
            Injury.HealFromFood(character, zdo);
        }

        Bond.AddXp(zdo, Bond.FeedXpPerTier * tier);
    }

    /// <summary>
    /// Feeding by hand: using food from its diet on your companion (from the hotbar, or dragging it on) feeds it, even
    /// when it isn't hungry. Returns true when the item was eaten.
    /// </summary>
    public static bool Feed(Tameable tameable, Humanoid user, ItemDrop.ItemData item)
    {
        ZNetView nview = tameable.m_nview;
        MonsterAI ai = tameable.m_monsterAI;
        string species = Utils.GetPrefabName(tameable.gameObject);
        if (nview == null || !nview.IsValid() || ai == null || !CompanionZdo.IsCompanion(nview.GetZDO())
            || !Diet.Eats(ai, species, item))
        {
            return false;
        }

        nview.ClaimOwnership();
        _ = user.GetInventory().RemoveOneItem(item);
        _handFed = item.m_dropPrefab != null ? item.m_dropPrefab.name : "";
        try
        {
            tameable.OnConsumedItem(null);
        }
        finally
        {
            _handFed = null;
        }

        if (ai.m_character is Humanoid humanoid)
        {
            _ = humanoid.m_consumeItemEffects.Create(tameable.transform.position, Quaternion.identity);
        }

        ai.m_animator.SetTrigger("consume");
        int tier = Mathf.Max(1, Diet.Tier(species, item.m_dropPrefab != null ? item.m_dropPrefab.name : ""));
        user.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_ate",
            tameable.GetHoverName(), Localization.instance.Localize(item.m_shared.m_name),
            Localization.instance.Localize("$bondedcompanion_tier_" + tier)));
        return true;
    }
}
