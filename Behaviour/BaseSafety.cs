using BondedCompanion.Companion;
using BondedCompanion.Taming;

using UnityEngine;

namespace BondedCompanion.Behaviour;

/// <summary>
/// Tame animals and players' bases leave each other alone. A tame's attacks, stray swings and stomps included, do no
/// damage to anything a player built or planted, and a tame isn't burnt by the open flames of a player's hearth,
/// campfire or brazier, so pets can live around the fire. The butcher's knife only slaughters livestock, not pets.
/// </summary>
internal static class BaseSafety
{
    /// <summary>Whether a hit on this player-built piece or plant should be dropped, because a tame dealt it.</summary>
    public static bool IsTameHitOnBuilt(Piece piece, HitData hit)
    {
        return piece != null && piece.IsPlacedByPlayer() && IsTame(hit.m_attacker);
    }

    /// <summary>Whether this area attack is a player-built piece's fire and the character it would hit is a tame.</summary>
    public static bool IsBuiltFireOnTame(Aoe aoe, Collider collider)
    {
        if (aoe.m_damage.m_fire <= 0f)
        {
            return false;
        }

        GameObject hit = Projectile.FindHitObject(collider);
        if (hit == null || !hit.TryGetComponent(out Character character) || !character.IsTamed())
        {
            return false;
        }

        Piece piece = aoe.GetComponentInParent<Piece>();
        return piece != null && piece.IsPlacedByPlayer();
    }

    /// <summary>
    /// Whether a hit should be dropped because it's a player's butcher's knife on a pet, or on a baby born to one. The
    /// knife is the only weapon that hits tames without PvP, and any player's pet is safe from it.
    /// </summary>
    public static bool IsButcheringPet(Character target, HitData hit)
    {
        if (!target.IsTamed() || hit.GetAttacker() is not Player attacker)
        {
            return false;
        }

        ItemDrop.ItemData weapon = attacker.GetCurrentWeapon();
        if (weapon == null || !weapon.m_shared.m_tamedOnly)
        {
            return false;
        }

        ZNetView nview = target.m_nview;
        return nview != null && nview.IsValid()
            && (CompanionZdo.IsCompanion(nview.GetZDO()) || Breeding.IsBornToPet(nview.GetZDO()));
    }

    /// <summary>The attacker by its network data, so it's known even where its body isn't loaded.</summary>
    private static bool IsTame(ZDOID attacker)
    {
        ZDO zdo = attacker.IsNone() ? null : ZDOMan.instance.GetZDO(attacker);
        return zdo != null && zdo.GetBool(ZDOVars.s_tamed);
    }
}
