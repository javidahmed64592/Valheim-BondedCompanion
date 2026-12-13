using System.Collections.Generic;

using BepInEx.Configuration;

using BondedCompanion.Care;
using BondedCompanion.Companion;
using BondedCompanion.Gear;
using BondedCompanion.Prefabs;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// What a collar's role does while the pet is out with its owner (not at home, not injured). Combat modes decide
/// when a pet fights; roles decide how it helps:
/// <list type="bullet">
/// <item>Hunter: more damage to creatures, and what it kills drops at its owner's feet.</item>
/// <item>Healer: takes a share of the damage aimed at its owner, and heals them while they're hurt.</item>
/// <item>Forager: a chance of one more of whatever its owner picks nearby.</item>
/// <item>Scout: shows the wild creatures near it on the minimap, calm or not, quickens its owner's pace, and growls
/// when something starts hunting them.</item>
/// <item>Hauler: lets its owner carry more.</item>
/// </list>
/// Every perk grows with the bond: weak at level 1, strong at the top level. While a perk can work (its pet near
/// enough), its owner wears a status effect named after the role, so the role in use is always easy to see.
/// </summary>
internal static class RolePerks
{
    /// <summary>How close the owner must be for a hunter's kills to drop at their feet.</summary>
    private const float HunterBringRange = 50f;

    /// <summary>Below this share of its health, a healer stops taking damage for its owner.</summary>
    private const float GuardMinHealth = 0.3f;

    /// <summary>How far away an enemy hunting the owner sets a scout growling.</summary>
    private const float WarnRange = 40f;

    /// <summary>How close a scout must be for its owner's quicker pace, and a hauler for the extra carry weight.</summary>
    private const float ScoutPaceRange = 30f;
    private const float HaulerRange = 20f;

    /// <summary>How often a scout's enemy pins follow the enemies.</summary>
    private const float PinInterval = 0.5f;

    /// <summary>Each role's status effect on its owner, by name.</summary>
    private static readonly (PetRole Role, string Name)[] EffectNames =
    [
        (PetRole.Hunter, "BondedCompanion_Hunting"),
        (PetRole.Healer, "BondedCompanion_Healing"),
        (PetRole.Forager, "BondedCompanion_Foraging"),
        (PetRole.Scout, "BondedCompanion_Scouted"),
        (PetRole.Hauler, "BondedCompanion_Hauling"),
    ];

    /// <summary>The least time between two warnings.</summary>
    private const float WarnInterval = 20f;

    /// <summary>On a ragdoll: the player its loot drops at, when a hunter of theirs made the kill.</summary>
    private const string BringToKey = "bondedcompanion_bring_to";

    private static BondScaled _hunterDamage;
    private static BondScaled _healerShare;
    private static BondScaled _healerRange;
    private static BondScaled _healerHeal;
    private static BondScaled _foragerChance;
    private static BondScaled _foragerRange;
    private static BondScaled _scoutRange;
    private static BondScaled _scoutSpeed;
    private static BondScaled _haulerCarry;
    private static ConfigEntry<int> _scoutTrophyLevel;

    private static readonly HashSet<ZDOID> Warned = [];

    private static float _nextCheck;
    private static float _nextPins;
    private static float _lastWarning = float.MinValue;
    private static Vector3? _dropAt;

    public static void BindConfig(ConfigFile config)
    {
        _hunterDamage = new BondScaled(config, "Roles", "Hunter Damage Bonus",
            "How much more damage, in percent, a hunter does to creatures", 10f, 2f, 200f);
        _healerShare = new BondScaled(config, "Roles", "Healer Damage Share",
            "How much of the damage aimed at you, in percent, a healer nearby takes instead", 10f, 2.5f, 100f);
        _healerRange = new BondScaled(config, "Roles", "Healer Range",
            "How close, in metres, a healer must be to take damage for you and heal you", 10f, 1f, 50f);
        _healerHeal = new BondScaled(config, "Roles", "Healer Healing",
            "How much health a second a healer gives you while you're hurt, and its home's pets", 1f, 0.22f, 50f);
        _foragerChance = new BondScaled(config, "Roles", "Forager Bonus Chance",
            "The chance, in percent, of one more of what you pick near a forager", 15f, 3f, 100f);
        _foragerRange = new BondScaled(config, "Roles", "Forager Range",
            "How far from you, in metres, a forager gathers wild plants, and finds more of what you pick", 12f, 1f, 50f);
        _scoutRange = new BondScaled(config, "Roles", "Scout Range",
            "How far from a scout, in metres, wild creatures show on your minimap", 60f, 4f, 200f);
        _scoutSpeed = new BondScaled(config, "Roles", "Scout Speed Bonus",
            "How much faster, in percent, you move with a scout nearby", 5f, 0.55f, 100f);
        _scoutTrophyLevel = config.Bind("Roles", "Scout Trophy Icons Level", 5,
            new ConfigDescription(
                "From this bond level, a scout's minimap pins show each creature's trophy instead of a red (enemy) or green (animal) dot. (Synced with server)",
                new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { IsAdminOnly = true }));
        _haulerCarry = new BondScaled(config, "Roles", "Hauler Carry Weight",
            "How much more weight you can carry with a hauler nearby", 25f, 5f, 1000f);
    }

    /// <summary>Whether a scout's minimap pins show the creatures' trophies: from <c>Scout Trophy Icons Level</c>.</summary>
    public static bool ShowsTrophies(ZDO zdo)
    {
        return Bond.Level(zdo) >= _scoutTrophyLevel.Value;
    }

    public static int ScoutTrophyLevel => _scoutTrophyLevel.Value;

    /// <summary>Registers each role's status effect on its owner. Called from the plugin's Awake.</summary>
    public static void Register()
    {
        foreach ((PetRole role, string name) in EffectNames)
        {
            SE_Stats effect = ScriptableObject.CreateInstance<SE_Stats>();
            effect.name = name;
            effect.m_name = "$bondedcompanion_role_" + role.ToString().ToLowerInvariant();
            _ = Jotunn.Managers.ItemManager.Instance.AddStatusEffect(new Jotunn.Entities.CustomStatusEffect(effect, fixReference: false));
        }
    }

    /// <summary>A hunter's extra damage to creatures, in percent.</summary>
    public static float HunterDamage(ZDO zdo)
    {
        return _hunterDamage.At(zdo);
    }

    /// <summary>A healer's share of the damage aimed at its owner, in percent.</summary>
    public static float HealerShare(ZDO zdo)
    {
        return _healerShare.At(zdo);
    }

    public static float HealerRange(ZDO zdo)
    {
        return _healerRange.At(zdo);
    }

    /// <summary>The health a healer gives each second.</summary>
    public static float HealerHeal(ZDO zdo)
    {
        return _healerHeal.At(zdo);
    }

    /// <summary>How far from a scout wild creatures show on the minimap, in metres.</summary>
    public static float ScoutRange(ZDO zdo)
    {
        return _scoutRange.At(zdo);
    }

    /// <summary>A scout's owner's extra speed, in percent.</summary>
    public static float ScoutSpeed(ZDO zdo)
    {
        return _scoutSpeed.At(zdo);
    }

    /// <summary>A hauler's owner's extra carry weight.</summary>
    public static float HaulerCarry(ZDO zdo)
    {
        return _haulerCarry.At(zdo);
    }

    /// <summary>A forager's chance of one more of what its owner picks, in percent.</summary>
    public static float ForagerChance(ZDO zdo)
    {
        return _foragerChance.At(zdo);
    }

    public static float ForagerRange(ZDO zdo)
    {
        return _foragerRange.At(zdo);
    }

    /// <summary>
    /// The pet's role, if it's out with its owner and able to help: not at home, not injured, and bonded to level 1.
    /// </summary>
    public static PetRole ActiveRole(ZDO zdo)
    {
        return zdo == null || !CompanionZdo.IsCompanion(zdo) || CompanionZdo.IsHome(zdo) || CompanionZdo.IsInjured(zdo)
            || !Bond.PerksUnlocked(zdo)
            ? PetRole.None
            : PetGear.Role(zdo);
    }

    private static PetRole ActiveRole(Character character)
    {
        ZNetView nview = character != null ? character.m_nview : null;
        return nview != null && nview.IsValid() ? ActiveRole(nview.GetZDO()) : PetRole.None;
    }

    /// <summary>
    /// Before a character takes damage: a hunter's hit on a creature does more, and a healer takes its share of a hit
    /// on its owner.
    /// </summary>
    public static void BeforeApplyDamage(Character victim, HitData hit)
    {
        Character attacker = hit.GetAttacker();
        if (attacker == null || attacker == victim)
        {
            return;
        }

        if (!victim.IsPlayer() && !victim.IsTamed() && ActiveRole(attacker) == PetRole.Hunter)
        {
            hit.ApplyModifier(1f + (HunterDamage(attacker.m_nview.GetZDO()) / 100f));
        }
        else if (victim == Player.m_localPlayer && !attacker.IsTamed())
        {
            Guard((Player)victim, hit);
        }
    }

    private static void Guard(Player player, HitData hit)
    {
        ZDO zdo = CompanionKeeper.Current();
        if (ActiveRole(zdo) != PetRole.Healer)
        {
            return;
        }

        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        Character pet = view != null ? view.GetComponent<Character>() : null;
        if (pet == null || pet.IsDead() || pet.GetHealth() < pet.GetMaxHealth() * GuardMinHealth
            || Vector3.Distance(pet.transform.position, player.transform.position) > HealerRange(zdo))
        {
            return;
        }

        float share = HealerShare(zdo) / 100f;
        float taken = hit.GetTotalDamage() * share;
        if (taken < 1f)
        {
            return;
        }

        hit.ApplyModifier(1f - share);
        HitData petHit = new()
        {
            m_point = pet.GetCenterPoint(),
            m_dir = hit.m_dir,
        };
        petHit.m_damage.m_damage = taken;
        petHit.SetAttacker(hit.GetAttacker());
        pet.Damage(petHit);
    }

    /// <summary>Before a creature without a ragdoll drops its loot: if a hunter killed it, it drops at the owner.</summary>
    public static void BeforeDrop(CharacterDrop drop)
    {
        _dropAt = DropSpot(HunterOwner(drop), drop.transform.position);
    }

    /// <summary>A creature's ragdoll keeps its loot until it vanishes: remember whose hunter made the kill.</summary>
    public static void AfterRagdollSetup(Ragdoll ragdoll, CharacterDrop drop)
    {
        long owner = HunterOwner(drop);
        if (owner != 0L && ragdoll.m_nview != null && ragdoll.m_nview.IsValid())
        {
            ragdoll.m_nview.GetZDO().Set(BringToKey, owner);
        }
    }

    /// <summary>Before a ragdoll drops its loot: at the owner of the hunter that made the kill.</summary>
    public static void BeforeRagdollLoot(Ragdoll ragdoll)
    {
        _dropAt = ragdoll.m_nview != null && ragdoll.m_nview.IsValid()
            ? DropSpot(ragdoll.m_nview.GetZDO().GetLong(BringToKey), ragdoll.transform.position)
            : null;
    }

    /// <summary>The player whose hunter killed this creature, or 0.</summary>
    private static long HunterOwner(CharacterDrop drop)
    {
        Character killer = drop != null && drop.m_character != null ? drop.m_character.m_lastHit?.GetAttacker() : null;
        return ActiveRole(killer) == PetRole.Hunter ? CompanionZdo.Owner(killer.m_nview.GetZDO()) : 0L;
    }

    /// <summary>Just in front of the player, when they're alive and close enough to the kill.</summary>
    private static Vector3? DropSpot(long owner, Vector3 kill)
    {
        if (owner == 0L)
        {
            return null;
        }

        foreach (Player player in Player.GetAllPlayers())
        {
            if (player.GetPlayerID() == owner && !player.IsDead()
                && Vector3.Distance(player.transform.position, kill) <= HunterBringRange)
            {
                return player.transform.position + player.transform.forward + Vector3.up;
            }
        }

        return null;
    }

    public static void AfterDrop()
    {
        _dropAt = null;
    }

    /// <summary>Where a hunter's kill drops, when it's being dropped now.</summary>
    public static void RedirectDrop(ref Vector3 centerPos)
    {
        if (_dropAt.HasValue)
        {
            centerPos = _dropAt.Value;
        }
    }

    /// <summary>Whether this pick could count: the same checks vanilla makes before picking.</summary>
    public static bool CanPick(Pickable pickable, Humanoid user)
    {
        if (user != Player.m_localPlayer || pickable.m_nview == null || !pickable.m_nview.IsValid()
            || pickable.m_enabled == 0 || pickable.m_picked || pickable.m_respawnTimeMinutes <= 0f)
        {
            return false;
        }

        Floating floating = pickable.m_tarPreventsPicking ? pickable.GetComponent<Floating>() : null;
        return floating == null || !floating.IsInTar();
    }

    /// <summary>After the local player picks something wild that grows back: a forager nearby may find one more.</summary>
    public static void AfterPick(Pickable pickable, Player player)
    {
        ZDO zdo = CompanionKeeper.Current();
        if (ActiveRole(zdo) != PetRole.Forager || Random.value >= ForagerChance(zdo) / 100f)
        {
            return;
        }

        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        if (view == null || Vector3.Distance(view.transform.position, pickable.transform.position) > ForagerRange(zdo))
        {
            return;
        }

        pickable.Drop(pickable.m_itemPrefab, 0, 1);
        DamageText.instance.ShowText(DamageText.TextType.Bonus, pickable.transform.position + Vector3.up, "+1", player: true);
        player.Message(MessageHud.MessageType.TopLeft,
            Localization.instance.Localize("$bondedcompanion_forager_found", CompanionText.Name(zdo, null)));
    }

    /// <summary>
    /// Each frame for the local player, once a second: each role's status effect goes on or off, a healer heals them, a
    /// scout quickens their pace and growls when an enemy starts hunting them, and a hauler lets them carry more. The
    /// scouts' pins move more often.
    /// </summary>
    public static void Update(Player player)
    {
        bool pins = Time.time >= _nextPins;
        bool check = Time.time >= _nextCheck;
        if (!pins && !check)
        {
            return;
        }

        ZDO zdo = CompanionKeeper.Current();
        PetRole role = ActiveRole(zdo);
        ZNetView view = role != PetRole.None ? ZNetScene.instance.FindInstance(zdo) : null;
        Character pet = view != null ? view.GetComponent<Character>() : null;
        if (pet == null || pet.IsDead())
        {
            role = PetRole.None;
        }

        if (pins)
        {
            _nextPins = Time.time + PinInterval;
            UpdatePins(role == PetRole.Scout ? pet : null, zdo);
        }

        if (!check)
        {
            return;
        }

        _nextCheck = Time.time + 1f;
        float distance = role != PetRole.None ? Vector3.Distance(pet.transform.position, player.transform.position) : float.MaxValue;
        foreach ((PetRole effectRole, string name) in EffectNames)
        {
            SetEffect(player, name.GetStableHashCode(), effectRole, role == effectRole && distance <= PerkRange(role, zdo),
                stats => SetStats(stats, effectRole, zdo));
        }

        if (role == PetRole.Healer && distance <= HealerRange(zdo) && player.GetHealth() < player.GetMaxHealth())
        {
            player.Heal(HealerHeal(zdo), showText: false);
        }

        if (role == PetRole.Scout)
        {
            Warn(player, pet, zdo);
        }
        else
        {
            Warned.Clear();
        }
    }

    /// <summary>How close the pet must be for its role's perk to work, and its status effect to show.</summary>
    private static float PerkRange(PetRole role, ZDO zdo)
    {
        return role switch
        {
            PetRole.Hunter => HunterBringRange,
            PetRole.Healer => HealerRange(zdo),
            PetRole.Forager => ForagerRange(zdo),
            PetRole.Scout => ScoutPaceRange,
            _ => HaulerRange,
        };
    }

    /// <summary>The numbers of a role's status effect: the scout's pace and the hauler's carry weight; none for the rest.</summary>
    private static void SetStats(SE_Stats stats, PetRole role, ZDO zdo)
    {
        if (role == PetRole.Scout)
        {
            stats.m_speedModifier = ScoutSpeed(zdo) / 100f;
        }
        else if (role == PetRole.Hauler)
        {
            stats.m_addMaxCarryWeight = HaulerCarry(zdo);
        }
    }

    /// <summary>Puts a role's status effect on the player, or takes it off, and sets its numbers.</summary>
    private static void SetEffect(Player player, int hash, PetRole role, bool on, System.Action<SE_Stats> set)
    {
        SEMan seman = player.GetSEMan();
        StatusEffect current = seman.GetStatusEffect(hash);
        if (!on)
        {
            if (current != null)
            {
                _ = seman.RemoveStatusEffect(hash, quiet: true);
            }

            return;
        }

        if (current == null)
        {
            // Its icon is its collar's, which only exists once the items are made.
            StatusEffect registered = ObjectDB.instance.GetStatusEffect(hash);
            if (registered != null && registered.m_icon == null)
            {
                ItemDrop collar = ObjectDB.instance.GetItemPrefab(GearPrefabs.CollarPrefab(role))?.GetComponent<ItemDrop>();
                registered.m_icon = collar != null ? collar.m_itemData.GetIcon() : null;
            }

            current = seman.AddStatusEffect(hash);
        }

        if (current is SE_Stats stats)
        {
            set(stats);
        }
    }

    /// <summary>
    /// Shows a pin on the minimap where each creature near the scout is now, calm or alerted, and each enemy a scout at
    /// home spotted around its home; none without either. From <c>Scout Trophy Icons Level</c>, a scout's pins show
    /// the creatures' trophies.
    /// </summary>
    private static void UpdatePins(Character scout, ZDO zdo)
    {
        Dictionary<Character, bool> creatures = [];
        if (scout != null)
        {
            float range = ScoutRange(zdo);
            bool trophies = ShowsTrophies(zdo);
            foreach (BaseAI ai in BaseAI.m_instances)
            {
                Character creature = ai.m_character;
                if (creature != null && !creature.IsDead() && !creature.IsPlayer() && !creature.IsTamed()
                    && Vector3.Distance(creature.transform.position, scout.transform.position) <= range)
                {
                    creatures[creature] = trophies;
                }
            }
        }

        foreach ((Character creature, bool trophies) in ScoutLookout.Spotted())
        {
            creatures[creature] = (creatures.TryGetValue(creature, out bool already) && already) || trophies;
        }

        ScoutPins.Show(creatures);
    }

    /// <summary>A scout growls when an enemy starts hunting its owner.</summary>
    private static void Warn(Player player, Character pet, ZDO zdo)
    {
        BaseAI petAi = pet.GetComponent<BaseAI>();
        if (petAi == null)
        {
            return;
        }

        bool newThreat = false;
        HashSet<ZDOID> hunting = [];
        foreach (BaseAI ai in BaseAI.m_instances)
        {
            Character enemy = ai.m_character;
            if (enemy == null || enemy.IsDead() || enemy.IsTamed() || ai.GetTargetCreature() != player
                || Vector3.Distance(enemy.transform.position, player.transform.position) > WarnRange)
            {
                continue;
            }

            ZDOID id = enemy.GetZDOID();
            _ = hunting.Add(id);
            newThreat |= !Warned.Contains(id);
        }

        Warned.IntersectWith(hunting);
        Warned.UnionWith(hunting);
        if (newThreat && Time.time - _lastWarning >= WarnInterval)
        {
            _lastWarning = Time.time;
            _ = petAi.m_alertedEffects.Create(petAi.transform.position, Quaternion.identity);
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize("$bondedcompanion_scout_warn", CompanionText.Name(zdo, null)));
        }
    }
}
