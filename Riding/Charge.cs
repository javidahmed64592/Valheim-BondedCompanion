using System.Collections;
using System.Collections.Generic;

using BondedCompanion.Care;

using UnityEngine;

namespace BondedCompanion.Riding;

/// <summary>
/// A lox doesn't jump: its weight is its strength. Space makes it charge instead, a short low lunge forward that
/// tramples what it runs into with its stomp's damage: enemies, and walls and gates that weren't built by players
/// (a fuling camp's palisade, say). Players, tames and anything a player built are left alone.
/// </summary>
internal static class Charge
{
    /// <summary>Mount stamina a charge costs, out of 100.</summary>
    public const float Stamina = 25f;

    /// <summary>How fast the lunge carries it forward and up, in metres a second.</summary>
    private const float ForwardSpeed = 11f;
    private const float UpSpeed = 3.5f;

    /// <summary>How long it tramples what it runs into, at most.</summary>
    private const float Seconds = 0.9f;

    /// <summary>After this long it stops trampling as soon as it's back on the ground.</summary>
    private const float MinSeconds = 0.25f;

    /// <summary>The weapon whose damage a charge deals, and its damage if the lox doesn't have it.</summary>
    private const string Weapon = "lox_stomp";
    private static readonly HitData.DamageTypes FallbackDamage = new() { m_blunt = 120f, m_chop = 100f, m_pickaxe = 100f };
    private const float PushForce = 100f;

    private static readonly int Mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece",
        "piece_nonsolid", "character", "character_net", "character_ghost", "hitbox", "character_noenv", "vehicle");

    private static readonly Collider[] Hits = new Collider[64];

    /// <summary>Whether this mount charges instead of jumping.</summary>
    public static bool Charges(Character mount)
    {
        return mount != null && Utils.GetPrefabName(mount.gameObject) == "Lox";
    }

    /// <summary>On the mount's owner: the lox lunges forward, trampling what's in its way.</summary>
    public static void Start(Sadle saddle)
    {
        Character mount = saddle.m_character;
        Vector3 forward = mount.transform.forward;
        forward.y = 0f;
        mount.ForceJump((forward.normalized * ForwardSpeed) + (Vector3.up * UpSpeed));
        _ = saddle.StartCoroutine(Trample(mount));
    }

    private static IEnumerator Trample(Character mount)
    {
        HashSet<IDestructible> hit = [];
        float started = Time.time;
        while (mount != null && !mount.IsDead() && Time.time - started < Seconds
            && (Time.time - started < MinSeconds || !mount.IsOnGround()))
        {
            HitAhead(mount, hit);
            yield return new WaitForFixedUpdate();
        }

        // One last look as it lands, for what it ran into on the way down.
        if (mount != null && !mount.IsDead())
        {
            HitAhead(mount, hit);
        }
    }

    private static void HitAhead(Character mount, HashSet<IDestructible> hit)
    {
        float radius = mount.GetRadius();
        Vector3 forward = mount.transform.forward;
        Vector3 centre = mount.transform.position + (forward * (radius + 0.5f)) + (Vector3.up * radius);
        int count = Physics.OverlapSphereNonAlloc(centre, radius + 0.5f, Hits, Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider collider = Hits[i];
            IDestructible target = collider.GetComponentInParent<IDestructible>();
            if (target == null || hit.Contains(target) || !MayHit(mount, target))
            {
                continue;
            }

            _ = hit.Add(target);
            Vector3 point = collider.ClosestPoint(centre);
            HitData hitData = new()
            {
                m_damage = Damage(mount),
                m_point = point,
                m_dir = forward,
                m_pushForce = PushForce,
                m_attacker = mount.GetZDOID(),
                m_hitCollider = collider,
                m_hitType = HitData.HitType.EnemyHit,
            };
            target.Damage(hitData);
        }
    }

    private static bool MayHit(Character mount, IDestructible target)
    {
        switch (target)
        {
            case Character character:
                // Not enemies of a tame: players, its rider and other tames.
                return character != mount && BaseAI.IsEnemy(mount, character);
            case WearNTear wear:
                Piece piece = wear.GetComponent<Piece>();
                return piece == null || !piece.IsPlacedByPlayer();
            default:
                return false;
        }
    }

    /// <summary>The stomp's damage, made stronger by the bond and rest like the pet's other attacks.</summary>
    private static HitData.DamageTypes Damage(Character mount)
    {
        HitData.DamageTypes damage = FallbackDamage;
        if (mount is Humanoid humanoid)
        {
            foreach (GameObject item in humanoid.m_defaultItems)
            {
                if (item != null && item.name == Weapon && item.TryGetComponent(out ItemDrop drop))
                {
                    damage = drop.m_itemData.m_shared.m_damages;
                    break;
                }
            }
        }

        ZDO zdo = mount.m_nview != null && mount.m_nview.IsValid() ? mount.m_nview.GetZDO() : null;
        if (zdo != null && Companion.CompanionZdo.IsCompanion(zdo))
        {
            damage.Modify(CompanionCare.DamageFactor(zdo));
        }

        return damage;
    }
}
