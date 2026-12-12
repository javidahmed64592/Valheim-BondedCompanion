using BondedCompanion.Care;
using BondedCompanion.Commands;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.UI;

/// <summary>
/// The text shown when looking at a tame: a companion shows its orders (to its owner) or whose it is (to anyone
/// else), and a tame you could bond with shows the key for it.
/// </summary>
internal static class CompanionHoverText
{
    public static string For(Tameable tameable, string vanilla)
    {
        ZNetView nview = tameable.m_nview;
        if (nview == null || !nview.IsValid())
        {
            return vanilla;
        }

        ZDO zdo = nview.GetZDO();
        Player player = Player.m_localPlayer;
        if (!CompanionZdo.IsCompanion(zdo))
        {
            return player != null && Bonding.Bondable(player) == tameable
                ? vanilla + Localization.instance.Localize($"\n[<color=yellow><b>{CompanionCommands.BondKey}</b></color>] $bondedcompanion_bond")
                : vanilla;
        }

        string name = tameable.GetHoverName();
        bool mine = player != null && CompanionZdo.Owner(zdo) == player.GetPlayerID();
        bool home = CompanionZdo.IsHome(zdo);
        string order = home ? "$bondedcompanion_hover_home" : CompanionText.Order(CompanionZdo.Order(zdo));
        string state = CompanionZdo.IsInjured(zdo) switch
        {
            true => "<color=#ff8080>$bondedcompanion_status_injured</color>",
            false when mine => order + ", " + CompanionText.Combat(CompanionZdo.Combat(zdo)),
            false => "$bondedcompanion_hover_owner " + CompanionZdo.OwnerName(zdo),
        };
        if (tameable.IsHungry())
        {
            state += ", $hud_tamehungry";
        }

        string text = name + " ( " + state + " )\n" + CareLine(zdo)
            + "\n[<color=yellow><b>$KEY_Use</b></color>] $hud_pet";
        if (mine)
        {
            text += "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] $bondedcompanion_open_screen";
            if (home)
            {
                text += $"\n[<color=yellow><b>{CompanionCommands.BondKey}</b></color>] $bondedcompanion_take_along";
            }

            text += "\n" + ReleaseHint(tameable, player, zdo);
        }

        return Localization.instance.Localize(text);
    }

    /// <summary>"[Hold H] Release" (or "Send home" near its bed), with how far along the hold is while it's held.</summary>
    private static string ReleaseHint(Tameable tameable, Player player, ZDO zdo)
    {
        string action = Bonding.WouldSendHome(player, zdo, thorough: false) ? "$bondedcompanion_send_home" : "$bondedcompanion_release";
        float progress = CompanionCommands.HoldProgress(tameable);
        string hint = $"[<color=yellow><b>$bondedcompanion_hold {CompanionCommands.BondKey}</b></color>] {action}";
        return progress > 0f
            ? hint + " <color=#f29aa8>" + Mathf.RoundToInt(progress * 100f).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%</color>"
            : hint;
    }

    /// <summary>Its bond level and care: "Bond 3 · Well fed · Rested".</summary>
    public static string CareLine(ZDO zdo)
    {
        return "$bondedcompanion_bond_level " + Bond.Level(zdo).ToString(System.Globalization.CultureInfo.InvariantCulture)
            + CareStates(zdo);
    }

    /// <summary>Its care states, each after " · ", or nothing when it has none.</summary>
    public static string CareStates(ZDO zdo)
    {
        string line = "";
        int tier = CareZdo.WellFedTier(zdo);
        if (tier > 0)
        {
            line += " · <color=#a8e07a>$bondedcompanion_well_fed</color> ($bondedcompanion_tier_" + tier + ")";
        }

        if (CareZdo.IsRested(zdo))
        {
            line += " · <color=#7ac8e0>$bondedcompanion_status_rested</color>";
        }

        if (CareZdo.IsContent(zdo))
        {
            line += " · <color=#e0a07a>$bondedcompanion_status_content</color>";
        }

        return line;
    }

    /// <summary>
    /// Using a companion pets it; it doesn't toggle following like a vanilla wolf, since its owner commands it with keys.
    /// Returns false to skip vanilla's handling.
    /// </summary>
    public static bool BeforeInteract(Tameable tameable, Humanoid user, bool hold, bool alt)
    {
        ZNetView nview = tameable.m_nview;
        if (hold || nview == null || !nview.IsValid() || !CompanionZdo.IsCompanion(nview.GetZDO()))
        {
            return true;
        }

        if (alt)
        {
            // The owner opens the pet screen, which has the rename button; nobody else can rename it.
            if (user is Player player && CompanionZdo.Owner(nview.GetZDO()) == player.GetPlayerID() && player == Player.m_localPlayer)
            {
                PetScreen.Open(nview.GetZDO());
            }

            return false;
        }

        if (Time.time - tameable.m_lastPetTime > 1f)
        {
            tameable.m_lastPetTime = Time.time;
            Petting.OnPetted(tameable, user);
            _ = tameable.m_petEffect.Create(tameable.transform.position, tameable.transform.rotation);
            user.Message(MessageHud.MessageType.Center, tameable.GetHoverName() + " " + Localization.instance.Localize(tameable.m_tameText));
        }

        return false;
    }
}
