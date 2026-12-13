using System.Collections.Generic;

using UnityEngine;

namespace BondedCompanion.Riding;

/// <summary>
/// Riding, the attack button (left click) makes the mount do its light attack and the secondary attack button (middle
/// click) its heavy one, toward where you look: a lox bites or stomps, an asksvin bites or headbutts, a moose rears
/// and stamps or sweeps with its horns. While running, the light attack of the agile mounts becomes a running one: an asksvin
/// pounces, a moose charges with its horns. A lox has none: too heavy to fight on the move, it stops to attack.
/// Each costs the mount's stamina, a heavy or running attack more. The attacks are the animal's own, so they hit as
/// hard as when it fights on its own, bond and rest included.
/// </summary>
internal static class MountAttacks
{
    public const string AttackRpc = "BondedCompanion_RideAttack";

    /// <summary>Mount stamina an attack costs, out of 100.</summary>
    private const float LightStamina = 8f;
    private const float RunningStamina = 15f;
    private const float HeavyStamina = 18f;

    /// <summary>Vanilla's Sadle.Speed for running.</summary>
    private const int Run = 2;

    /// <summary>Each mount's light, heavy and running attack: the item names of its natural weapons; a lox has no running one.</summary>
    private static readonly Dictionary<string, (string Light, string Heavy, string Running)> Weapons = new()
    {
        ["Lox"] = ("lox_bite", "lox_stomp", null),
        ["Asksvin"] = ("Asksvin_Bite", "Asksvin_Headbutt", "Asksvin_Pounce"),
        ["Moose"] = ("moose_hooves", "moose_horns_sweep", "moose_horns"),
    };

    /// <summary>Each attack's name in the key hints.</summary>
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["lox_bite"] = "$bondedcompanion_ride_hint_bite",
        ["lox_stomp"] = "$bondedcompanion_ride_hint_stomp",
        ["Asksvin_Bite"] = "$bondedcompanion_ride_hint_bite",
        ["Asksvin_Headbutt"] = "$bondedcompanion_ride_hint_headbutt",
        ["Asksvin_Pounce"] = "$bondedcompanion_ride_hint_pounce",
        ["moose_hooves"] = "$bondedcompanion_ride_hint_hooves",
        ["moose_horns_sweep"] = "$bondedcompanion_ride_hint_horn_sweep",
        ["moose_horns"] = "$bondedcompanion_ride_hint_horn_charge",
    };

    /// <summary>
    /// The key hint label of the attack a button does on this mount now (a light attack while running is the running
    /// one, where it has one), or null when it has no attacks.
    /// </summary>
    public static string Label(Character mount, bool heavy, bool running)
    {
        if (mount == null || !Weapons.TryGetValue(Utils.GetPrefabName(mount.gameObject), out (string Light, string Heavy, string Running) names))
        {
            return null;
        }

        string weapon = heavy ? names.Heavy : names.Light;
        if (!heavy && running && names.Running != null)
        {
            weapon = names.Running;
        }

        return Labels[weapon];
    }

    /// <summary>Every attack label, to size the key hints.</summary>
    public static IEnumerable<string> AllLabels()
    {
        return Labels.Values;
    }

    /// <summary>After a saddle wakes: it listens for its rider's attacks.</summary>
    public static void AfterAwake(Sadle saddle)
    {
        saddle.m_nview.Register<bool, Vector3>(AttackRpc, (_, heavy, look) => Attack(saddle, heavy, look));
    }

    /// <summary>
    /// On the rider's client, before their controls apply: a press of either attack button becomes the mount's attack,
    /// and neither reaches the rider.
    /// </summary>
    public static void BeforeSetControls(Player player, Sadle saddle, ref bool attack, ref bool attackHold,
        ref bool secondaryAttack, ref bool secondaryAttackHold)
    {
        if (attack || secondaryAttack)
        {
            saddle.m_nview.InvokeRPC(AttackRpc, secondaryAttack && !attack, player.GetLookDir());
        }

        attack = false;
        attackHold = false;
        secondaryAttack = false;
        secondaryAttackHold = false;
    }

    /// <summary>
    /// On the mount's owner: it turns to where its rider looks and attacks, if it isn't already and has the stamina; a
    /// light attack while running is the running one, where the mount has one.
    /// </summary>
    private static void Attack(Sadle saddle, bool heavy, Vector3 look)
    {
        Character mount = saddle.m_character;
        if (!saddle.m_nview.IsOwner() || mount is not Humanoid humanoid || mount.IsDead() || mount.InAttack()
            || !Weapons.TryGetValue(Utils.GetPrefabName(mount.gameObject), out (string Light, string Heavy, string Running) names))
        {
            return;
        }

        bool running = !heavy && names.Running != null && (int)saddle.m_speed == Run && saddle.m_controlDir != Vector3.zero;
        (string name, float stamina) = (heavy, running) switch
        {
            (true, _) => (names.Heavy, HeavyStamina),
            (_, true) => (names.Running, RunningStamina),
            _ => (names.Light, LightStamina),
        };
        ItemDrop.ItemData weapon = Find(humanoid, name);
        if (weapon == null || !saddle.HaveStamina(stamina))
        {
            return;
        }

        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            look.Normalize();
            mount.transform.rotation = Quaternion.LookRotation(look);
            mount.SetLookDir(look);
        }

        if (humanoid.GetCurrentWeapon() != weapon)
        {
            _ = humanoid.EquipItem(weapon, triggerEquipEffects: false);
        }

        if (humanoid.StartAttack(null, secondaryAttack: false))
        {
            saddle.UseStamina(stamina);
        }
    }

    private static ItemDrop.ItemData Find(Humanoid humanoid, string name)
    {
        foreach (ItemDrop.ItemData item in humanoid.GetInventory().GetAllItems())
        {
            if (item.m_dropPrefab != null && item.m_dropPrefab.name == name)
            {
                return item;
            }
        }

        return null;
    }
}
