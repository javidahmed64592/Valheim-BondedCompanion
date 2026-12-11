using System.Collections.Generic;

using BepInEx.Configuration;

using BondedCompanion.Companion;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// What a collar's role does while the pet is out with its owner (not at home, not injured). Combat modes decide
/// when a pet fights; roles decide how it helps:
/// <list type="bullet">
/// <item>Hunter: more damage to creatures, and what it kills drops at its owner's feet.</item>
/// <item>Guardian: takes a share of the damage aimed at its owner, and growls when something starts hunting them.</item>
/// <item>Forager: a chance of one more of whatever its owner picks nearby.</item>
/// </list>
/// </summary>
internal static class RolePerks
{
    /// <summary>How close the owner must be for a hunter's kills to drop at their feet.</summary>
    private const float HunterBringRange = 50f;

    /// <summary>How close a guardian must be to take damage for its owner.</summary>
    private const float GuardRange = 15f;

    /// <summary>Below this share of its health, a guardian stops taking damage for its owner.</summary>
    private const float GuardMinHealth = 0.3f;

    /// <summary>How far away an enemy hunting the owner sets a guardian growling.</summary>
    private const float WarnRange = 40f;

    /// <summary>The least time between two warnings.</summary>
    private const float WarnInterval = 20f;

    /// <summary>How close a forager must be to its owner's picking to find more.</summary>
    private const float ForageRange = 20f;

    /// <summary>On a ragdoll: the player its loot drops at, when a hunter of theirs made the kill.</summary>
    private const string BringToKey = "bondedcompanion_bring_to";

    private static ConfigEntry<int> _hunterDamage;
    private static ConfigEntry<int> _guardianShare;
    private static ConfigEntry<int> _foragerChance;

    private static readonly HashSet<ZDOID> Warned = [];
    private static float _nextWarnCheck;
    private static float _lastWarning = float.MinValue;
    private static Vector3? _dropAt;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _hunterDamage = config.Bind("Roles", "Hunter Damage Bonus", 25,
            new ConfigDescription("How much more damage, in percent, a hunter does to creatures. (Synced with server)",
                new AcceptableValueRange<int>(0, 200), synced));
        _guardianShare = config.Bind("Roles", "Guardian Damage Share", 25,
            new ConfigDescription(
                "How much of the damage aimed at you, in percent, a guardian nearby takes instead. (Synced with server)",
                new AcceptableValueRange<int>(0, 100), synced));
        _foragerChance = config.Bind("Roles", "Forager Bonus Chance", 30,
            new ConfigDescription(
                "The chance, in percent, of one more of what you pick near a forager. (Synced with server)",
                new AcceptableValueRange<int>(0, 100), synced));
    }

    /// <summary>The pet's role, if it's out with its owner and able to help: not at home and not injured.</summary>
    public static PetRole ActiveRole(ZDO zdo)
    {
        return zdo == null || !CompanionZdo.IsCompanion(zdo) || CompanionZdo.IsHome(zdo) || CompanionZdo.IsInjured(zdo)
            ? PetRole.None
            : PetGear.Role(zdo);
    }

    private static PetRole ActiveRole(Character character)
    {
        ZNetView nview = character != null ? character.m_nview : null;
        return nview != null && nview.IsValid() ? ActiveRole(nview.GetZDO()) : PetRole.None;
    }

    /// <summary>
    /// Before a character takes damage: a hunter's hit on a creature does more, and a guardian takes its share of a hit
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
            hit.ApplyModifier(1f + (_hunterDamage.Value / 100f));
        }
        else if (victim == Player.m_localPlayer && !attacker.IsTamed() && _guardianShare.Value > 0)
        {
            Guard((Player)victim, hit);
        }
    }

    private static void Guard(Player player, HitData hit)
    {
        ZDO zdo = CompanionKeeper.Current();
        if (ActiveRole(zdo) != PetRole.Guardian)
        {
            return;
        }

        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        Character pet = view != null ? view.GetComponent<Character>() : null;
        if (pet == null || pet.IsDead() || pet.GetHealth() < pet.GetMaxHealth() * GuardMinHealth
            || Vector3.Distance(pet.transform.position, player.transform.position) > GuardRange)
        {
            return;
        }

        float share = _guardianShare.Value / 100f;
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
        if (ActiveRole(zdo) != PetRole.Forager || Random.value >= _foragerChance.Value / 100f)
        {
            return;
        }

        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        if (view == null || Vector3.Distance(view.transform.position, pickable.transform.position) > ForageRange)
        {
            return;
        }

        pickable.Drop(pickable.m_itemPrefab, 0, 1);
        DamageText.instance.ShowText(DamageText.TextType.Bonus, pickable.transform.position + Vector3.up, "+1", player: true);
        player.Message(MessageHud.MessageType.TopLeft,
            Localization.instance.Localize("$bondedcompanion_forager_found", CompanionText.Name(zdo, null)));
    }

    /// <summary>Each frame for the local player: a guardian growls when an enemy starts hunting them.</summary>
    public static void Update(Player player)
    {
        if (Time.time < _nextWarnCheck)
        {
            return;
        }

        _nextWarnCheck = Time.time + 1f;
        ZDO zdo = CompanionKeeper.Current();
        if (ActiveRole(zdo) != PetRole.Guardian)
        {
            Warned.Clear();
            return;
        }

        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        BaseAI petAi = view != null ? view.GetComponent<BaseAI>() : null;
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
                Localization.instance.Localize("$bondedcompanion_guardian_warn", CompanionText.Name(zdo, null)));
        }
    }
}
