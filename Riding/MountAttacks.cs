using System.Collections.Generic;

using UnityEngine;

namespace BondedCompanion.Riding;

/// <summary>
/// Riding, the attack button (left click) makes the mount do its light attack and the secondary attack button (middle
/// click) its heavy one, toward where you look: a lox bites or stomps, an asksvin bites or headbutts, a moose gores
/// or sweeps with its horns. Each costs the mount's stamina, a heavy attack more. The attacks are the animal's own,
/// so they hit as hard as when it fights on its own, bond and rest included.
/// </summary>
internal static class MountAttacks
{
    public const string AttackRpc = "BondedCompanion_RideAttack";

    /// <summary>Mount stamina an attack costs, out of 100.</summary>
    private const float LightStamina = 8f;
    private const float HeavyStamina = 18f;

    /// <summary>Each mount's light and heavy attack: the item names of its natural weapons.</summary>
    private static readonly Dictionary<string, (string Light, string Heavy)> Weapons = new()
    {
        ["Lox"] = ("lox_bite", "lox_stomp"),
        ["Asksvin"] = ("Asksvin_Bite", "Asksvin_Headbutt"),
        ["Moose"] = ("moose_horns", "moose_horns_sweep"),
    };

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

    /// <summary>On the mount's owner: it turns to where its rider looks and attacks, if it isn't already and has the stamina.</summary>
    private static void Attack(Sadle saddle, bool heavy, Vector3 look)
    {
        Character mount = saddle.m_character;
        if (!saddle.m_nview.IsOwner() || mount is not Humanoid humanoid || mount.IsDead() || mount.InAttack()
            || !Weapons.TryGetValue(Utils.GetPrefabName(mount.gameObject), out (string Light, string Heavy) names))
        {
            return;
        }

        float stamina = heavy ? HeavyStamina : LightStamina;
        ItemDrop.ItemData weapon = Find(humanoid, heavy ? names.Heavy : names.Light);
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
