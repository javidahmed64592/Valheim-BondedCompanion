using System.Globalization;

using BondedCompanion.Care;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Taming;

/// <summary>
/// Babies born to your pets bond to you when they grow up. Vanilla babies aren't tames you can keep (no taming, no
/// following, no orders): they're livestock that turns into a tame adult when grown. So a baby born to a pet, or hatched
/// from an egg a pet laid, is marked with the pet's owner; the mark passes to the adult it grows into, and the owner's
/// game bonds that adult as a pet at home, at bond level 1, as soon as it's nearby, if they have room.
/// </summary>
internal static class Breeding
{
    private static readonly int BornToKey = "bondedcompanion_born_to".GetStableHashCode();

    /// <summary>How close to where it was born, laid or grown a newborn appears; vanilla's offsets are up to 2 m.</summary>
    private const float BirthRange = 4f;

    /// <summary>A newborn is at most this old when it's looked for, in seconds.</summary>
    private const double NewbornSeconds = 2.0;

    /// <summary>Seconds between looks for grown-up babies of the local player's pets.</summary>
    private const float AdoptSeconds = 2f;

    private static long _bornTo;
    private static Vector3 _bornAt;
    private static float _nextAdopt;

    /// <summary>Whether this is the baby of a player's pet, or one that has grown up but isn't bonded yet.</summary>
    public static bool IsBornToPet(ZDO zdo)
    {
        return zdo.GetLong(BornToKey) != 0L;
    }

    /// <summary>Before a tame's breeding tick: notes the owner of a pet that's about to give birth.</summary>
    public static void BeforeProcreate(Procreation procreation)
    {
        _bornTo = 0L;
        ZDO zdo = OwnedZdo(procreation.m_nview);
        if (zdo != null && CompanionZdo.IsCompanion(zdo) && procreation.IsPregnant() && procreation.IsDue())
        {
            _bornTo = CompanionZdo.Owner(zdo);
            _bornAt = procreation.transform.position;
        }
    }

    /// <summary>After it: marks the newborn, or the egg an asksvin laid, with the pet's owner.</summary>
    public static void AfterProcreate()
    {
        long owner = Take();
        if (owner == 0L)
        {
            return;
        }

        ZNetView newborn = Newborn(young: true);
        if (newborn != null)
        {
            newborn.GetZDO().Set(BornToKey, owner);
            return;
        }

        foreach (ItemDrop item in ItemDrop.s_instances)
        {
            ZNetView view = item != null ? item.m_nview : null;
            if (view != null && view.IsValid() && view.IsOwner() && item.GetComponent<EggGrow>() != null
                && view.GetZDO().GetLong(BornToKey) == 0L && Vector3.Distance(item.transform.position, _bornAt) <= BirthRange)
            {
                view.GetZDO().Set(BornToKey, owner);
                return;
            }
        }
    }

    /// <summary>Before an egg's growing tick: notes a marked egg that may hatch now.</summary>
    public static void BeforeEggGrow(EggGrow egg)
    {
        Note(egg.m_nview, egg.transform.position);
    }

    /// <summary>After it: if the egg hatched, the hatchling carries its mark.</summary>
    public static void AfterEggGrow()
    {
        PassOn(young: true);
    }

    /// <summary>Before a baby's growing tick: notes a marked baby that may grow up now.</summary>
    public static void BeforeGrowUpdate(Growup growup)
    {
        Note(growup.m_nview, growup.transform.position);
    }

    /// <summary>After it: if the baby grew up, the adult carries its mark.</summary>
    public static void AfterGrowUpdate()
    {
        PassOn(young: false);
    }

    /// <summary>Every frame for the local player: bonds a grown-up baby of one of their pets that's loaded here.</summary>
    public static void Update(Player player)
    {
        if (Time.time < _nextAdopt)
        {
            return;
        }

        _nextAdopt = Time.time + AdoptSeconds;
        long me = player.GetPlayerID();
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            if (nview == null || !nview.IsValid() || nview.GetZDO().GetLong(BornToKey) != me || !character.IsTamed()
                || !character.TryGetComponent(out Tameable tameable) || CompanionZdo.IsCompanion(nview.GetZDO()))
            {
                continue;
            }

            string name = tameable.GetHoverName();
            bool bonded = Bonding.BondAtHome(player, tameable, Bond.XpForLevel(1));
            nview.ClaimOwnership();
            nview.GetZDO().Set(BornToKey, 0L);
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize(bonded ? "$bondedcompanion_born_bonded" : "$bondedcompanion_born_no_room", name));
            return;
        }
    }

    /// <summary>A young tame's hover text, which vanilla leaves empty: its name, how far it's grown, and whose it'll be.</summary>
    public static string HoverText(Character character, string vanilla)
    {
        if (!string.IsNullOrEmpty(vanilla) || !character.IsTamed() || !Species.IsYoung(character.gameObject))
        {
            return vanilla;
        }

        string percent = Mathf.FloorToInt(Species.Growth(character.gameObject) * 100f).ToString(CultureInfo.InvariantCulture);
        string text = character.GetHoverName() + "\n" + Localization.instance.Localize("$bondedcompanion_growing", percent);
        Player player = Player.m_localPlayer;
        ZNetView nview = character.m_nview;
        if (player != null && nview != null && nview.IsValid() && nview.GetZDO().GetLong(BornToKey) == player.GetPlayerID())
        {
            text += "\n" + Localization.instance.Localize("<color=#a0e0ff>$bondedcompanion_born_to_you</color>");
        }

        return text;
    }

    private static void Note(ZNetView nview, Vector3 at)
    {
        ZDO zdo = OwnedZdo(nview);
        _bornTo = zdo != null ? zdo.GetLong(BornToKey) : 0L;
        _bornAt = at;
    }

    private static void PassOn(bool young)
    {
        long owner = Take();
        ZNetView newborn = owner != 0L ? Newborn(young) : null;
        if (newborn != null)
        {
            newborn.GetZDO().Set(BornToKey, owner);
        }
    }

    private static long Take()
    {
        long owner = _bornTo;
        _bornTo = 0L;
        return owner;
    }

    /// <summary>A tame that has just appeared near <see cref="_bornAt"/>, still young or already grown, not yet marked.</summary>
    private static ZNetView Newborn(bool young)
    {
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            BaseAI ai = character.GetBaseAI();
            if (nview != null && nview.IsValid() && nview.IsOwner() && ai != null && character.IsTamed()
                && Species.IsYoung(character.gameObject) == young
                && nview.GetZDO().GetLong(BornToKey) == 0L && !CompanionZdo.IsCompanion(nview.GetZDO())
                && Vector3.Distance(character.transform.position, _bornAt) <= BirthRange
                && ai.GetTimeSinceSpawned().TotalSeconds <= NewbornSeconds)
            {
                return nview;
            }
        }

        return null;
    }

    private static ZDO OwnedZdo(ZNetView nview)
    {
        return nview != null && nview.IsValid() && nview.IsOwner() ? nview.GetZDO() : null;
    }
}
