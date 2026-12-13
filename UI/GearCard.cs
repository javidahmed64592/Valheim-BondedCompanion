using System.Collections.Generic;
using System.Globalization;
using System.Text;

using BondedCompanion.Care;
using BondedCompanion.Companion;
using BondedCompanion.Gear;
using BondedCompanion.Prefabs;

using UnityEngine;
using UnityEngine.UI;

namespace BondedCompanion.UI;

/// <summary>
/// One gear slot on the pet screen, as a card that keeps its shape: what the pet wears there and a button to take it
/// off, what it does (or, while empty, what to do about it), and everything that could go there, each with its recipe
/// on hover. Items the player hasn't come across show as "?".
/// </summary>
internal sealed class GearCard
{
    /// <summary>Room for two rows of options, so more gear can come without the card changing shape.</summary>
    public const float CardHeight = 296f;
    private const float OptionSize = 28f;
    private const float OptionGap = 3f;
    private const int OptionsPerRow = 8;
    private const int MaxOptions = OptionsPerRow * 2;

    private readonly GearSlot _slot;
    private readonly ScreenParts.ItemIcon _worn;
    private readonly Text _name;
    private readonly Button _unequip;
    private readonly Text _effect;
    private readonly ScreenParts.ItemIcon[] _options = new ScreenParts.ItemIcon[MaxOptions];

    public GearCard(Transform parent, GearSlot slot, float width, UnityEngine.Events.UnityAction unequip)
    {
        _slot = slot;
        GameObject card = ScreenParts.Group(parent, "Gear_" + slot, vertical: true, spacing: 6f, box: true, padding: 10);
        ScreenParts.Size(card, width: width, height: CardHeight);

        Text title = ScreenParts.Label(card.transform, "$bondedcompanion_slot_" + slot.ToString().ToLowerInvariant(), 20,
            Jotunn.Managers.GUIManager.Instance.ValheimOrange, TextAnchor.MiddleLeft, bold: true);
        ScreenParts.Size(title.gameObject, height: 24f);

        GameObject row = ScreenParts.Group(card.transform, "Worn", vertical: false, spacing: 8f);
        ScreenParts.Size(row, height: 40f);
        _worn = new ScreenParts.ItemIcon(row.transform, 40f);
        _name = ScreenParts.Label(row.transform, "", 16, Jotunn.Managers.GUIManager.Instance.ValheimBeige, TextAnchor.MiddleLeft);
        ScreenParts.Size(_name.gameObject, flexibleWidth: 1f);
        _unequip = ScreenParts.Button(row.transform, "$bondedcompanion_screen_unequip", unequip, width: 84f, height: 30f);

        _effect = ScreenParts.Label(card.transform, "", 14, Jotunn.Managers.GUIManager.Instance.ValheimBeige, TextAnchor.UpperLeft);
        ScreenParts.Size(_effect.gameObject, height: 96f);

        Text options = ScreenParts.Label(card.transform, "$bondedcompanion_screen_gear", 13, ScreenParts.Dim, TextAnchor.LowerLeft);
        ScreenParts.Size(options.gameObject, height: 18f);

        GameObject optionRow = new("Options", typeof(RectTransform), typeof(GridLayoutGroup));
        optionRow.transform.SetParent(card.transform, false);
        GridLayoutGroup grid = optionRow.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(OptionSize, OptionSize);
        grid.spacing = new Vector2(OptionGap, OptionGap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = OptionsPerRow;
        ScreenParts.Size(optionRow, height: (OptionSize * 2f) + OptionGap);
        for (int i = 0; i < MaxOptions; i++)
        {
            _options[i] = new ScreenParts.ItemIcon(optionRow.transform, OptionSize);
        }
    }

    public void Show(ZDO zdo)
    {
        string name = CompanionText.Name(zdo, null);
        string worn = PetGear.Get(zdo, _slot);
        ItemDrop wornDrop = Drop(worn);
        if (wornDrop != null)
        {
            _worn.Show(wornDrop, known: true, highlight: false, Tooltip(zdo, wornDrop, worn));
            _name.text = Localization.instance.Localize(wornDrop.m_itemData.m_shared.m_name);
            _effect.text = Effect(zdo, name);
        }
        else
        {
            _worn.ShowSprite(null);
            _name.text = Localization.instance.Localize("<color=#999999>$bondedcompanion_screen_empty</color>");
            _effect.text = Localization.instance.Localize("<color=" + ScreenParts.Hex(ScreenParts.Prompt) + ">$bondedcompanion_screen_prompt_"
                + _slot.ToString().ToLowerInvariant() + "</color>", name);
        }

        _unequip.interactable = wornDrop != null;

        List<string> options = GearPrefabs.Options(_slot);
        for (int i = 0; i < MaxOptions; i++)
        {
            ItemDrop drop = i < options.Count ? Drop(options[i]) : null;
            _options[i].GameObject.SetActive(drop != null);
            if (drop != null)
            {
                _options[i].Show(drop, ScreenParts.Known(drop), options[i] == worn, Tooltip(zdo, drop, options[i]));
            }
        }
    }

    /// <summary>What the worn gear does for this pet, at its bond level.</summary>
    private string Effect(ZDO zdo, string name)
    {
        switch (_slot)
        {
            case GearSlot.Collar:
                PetRole role = PetGear.Role(zdo);
                return Locked(zdo) + (CompanionZdo.IsHome(zdo) ? AtHome(zdo, role) : WithYou(zdo, role));
            case GearSlot.Armour:
                return Localization.instance.Localize("$bondedcompanion_screen_armour_effect", ScreenParts.Whole(PetGear.Armour(zdo)))
                    + Resists(PetGear.Resistance(zdo))
                    + "\n" + Localization.instance.Localize("$item_quality") + ": "
                    + PetGear.Quality(zdo, GearSlot.Armour).ToString(CultureInfo.InvariantCulture) + " / "
                    + GearPrefabs.BardingMaxQuality.ToString(CultureInfo.InvariantCulture);
            case GearSlot.Trinket:
                return Localization.instance.Localize("$bondedcompanion_screen_light_effect", name);
            case GearSlot.Charm:
                return CharmText(zdo, PetGear.Get(zdo, GearSlot.Charm), worn: true);
            default:
                return "";
        }
    }

    /// <summary>
    /// What a charm does: its resistance or specialty, or for one of the player's trinkets, its burst and (while worn)
    /// how full the pet's adrenaline is.
    /// </summary>
    private static string CharmText(ZDO zdo, string prefab, bool worn)
    {
        switch (GearPrefabs.CharmOf(prefab))
        {
            case PetCharm.Strength:
                return Localization.instance.Localize("$bondedcompanion_charm_strength_effect", ScreenParts.Whole(GearPrefabs.StrengthBonus * 100f));
            case PetCharm.Bond:
                return Localization.instance.Localize("$bondedcompanion_charm_bond_effect", ScreenParts.Whole(GearPrefabs.BondBonus * 100f));
            case PetCharm.Saddlebags:
                return Localization.instance.Localize("$bondedcompanion_charm_saddlebags_effect");
            case PetCharm.None:
                break;
            default:
                return Resists(GearPrefabs.CharmResistanceOf(prefab)).TrimStart('\n');
        }

        GameObject item = PetGear.ItemPrefab(prefab);
        ItemDrop.ItemData.SharedData trinket = item != null && item.TryGetComponent(out ItemDrop drop) ? drop.m_itemData.m_shared : null;
        if (trinket?.m_fullAdrenalineSE == null)
        {
            return "";
        }

        string max = Mathf.RoundToInt(trinket.m_maxAdrenaline).ToString(CultureInfo.InvariantCulture);
        StringBuilder text = new();
        _ = text.Append(worn
            ? Localization.instance.Localize("$bondedcompanion_charm_adrenaline") + ": "
                + Mathf.FloorToInt(PetCharms.Adrenaline(zdo)).ToString(CultureInfo.InvariantCulture) + " / " + max
            : Localization.instance.Localize("$bondedcompanion_charm_adrenaline_hint", max)).Append('\n');
        _ = text.Append(Localization.instance.Localize("$bondedcompanion_charm_burst_label")).Append(":\n")
            .Append(Localization.instance.Localize(trinket.m_fullAdrenalineSE.GetTooltipString()).Trim());
        return text.ToString();
    }

    /// <summary>A line such as "Frost: -20%" or "Pierce, Blunt: -25%" for barding's resistance, or "" for none.</summary>
    private static string Resists((HitData.DamageType Type, float Share) resistance)
    {
        return resistance.Type == 0
            ? ""
            : "\n" + Localization.instance.Localize("$bondedcompanion_screen_resist_effect", PetGear.DamageNames(resistance.Type),
                ScreenParts.Whole(resistance.Share * 100f));
    }

    /// <summary>Before the bond level that turns roles on, a line saying when the role starts working; otherwise nothing.</summary>
    private static string Locked(ZDO zdo)
    {
        return Bond.PerksUnlocked(zdo)
            ? ""
            : "<color=" + ScreenParts.Hex(ScreenParts.Prompt) + ">"
                + Localization.instance.Localize("$bondedcompanion_screen_perks_locked", Bond.PerksLevel.ToString(CultureInfo.InvariantCulture))
                + "</color>\n";
    }

    /// <summary>A role's perks while it's out with you, as a heading and a bullet each, with the numbers at this pet's bond level.</summary>
    public static string WithYou(ZDO zdo, PetRole role)
    {
        string perks = role switch
        {
            PetRole.Hunter => Localization.instance.Localize("$bondedcompanion_perks_hunter", ScreenParts.Whole(Roles.RolePerks.HunterDamage(zdo))),
            PetRole.Healer => Localization.instance.Localize("$bondedcompanion_perks_healer",
                ScreenParts.Whole(Roles.RolePerks.HealerShare(zdo)), ScreenParts.Whole(Roles.RolePerks.HealerRange(zdo)),
                ScreenParts.OneDecimal(Roles.RolePerks.HealerHeal(zdo))),
            PetRole.Forager => Localization.instance.Localize("$bondedcompanion_perks_forager",
                ScreenParts.Whole(Roles.RolePerks.ForagerRange(zdo)), ScreenParts.Whole(Roles.RolePerks.ForagerChance(zdo))),
            PetRole.Scout => Localization.instance.Localize("$bondedcompanion_perks_scout",
                ScreenParts.Whole(Roles.RolePerks.ScoutRange(zdo)), ScreenParts.Whole(Roles.RolePerks.ScoutSpeed(zdo)),
                Roles.RolePerks.ShowsTrophies(zdo)
                    ? Localization.instance.Localize("$bondedcompanion_perks_scout_trophies")
                    : Localization.instance.Localize("$bondedcompanion_perks_scout_dots", Roles.RolePerks.ScoutTrophyLevel.ToString(CultureInfo.InvariantCulture))),
            PetRole.Hauler => Localization.instance.Localize("$bondedcompanion_perks_hauler", ScreenParts.Whole(Roles.RolePerks.HaulerCarry(zdo))),
            _ => "",
        };
        return Section("$bondedcompanion_screen_with_you", perks);
    }

    /// <summary>A role's job while it's at home, as a heading and a bullet each.</summary>
    public static string AtHome(ZDO zdo, PetRole role)
    {
        return role == PetRole.None
            ? ""
            : Section("$bondedcompanion_screen_at_home", Localization.instance.Localize("$bondedcompanion_job_" + role.ToString().ToLowerInvariant(),
                ScreenParts.Whole(Roles.HomeJobs.Range(zdo)), ScreenParts.Whole(Roles.HomeJobs.LookoutRange(zdo))));
    }

    /// <summary>"Heading:" and a bullet for each line of <paramref name="lines"/>, or "" when there are none.</summary>
    private static string Section(string heading, string lines)
    {
        if (lines.Length == 0)
        {
            return "";
        }

        StringBuilder text = new();
        _ = text.Append("<b>").Append(Localization.instance.Localize(heading)).Append(":</b>");
        foreach (string line in lines.Split('\n'))
        {
            _ = text.Append("\n  \u2022 ").Append(line);
        }

        return text.ToString();
    }

    /// <summary>An item's tooltip: what it does, where it's made and from what, and how to put it on.</summary>
    private string Tooltip(ZDO zdo, ItemDrop drop, string prefab)
    {
        string does;
        switch (_slot)
        {
            case GearSlot.Collar:
                PetRole role = GearPrefabs.RoleOf(prefab);
                does = Locked(zdo) + WithYou(zdo, role) + "\n" + AtHome(zdo, role);
                break;
            case GearSlot.Armour:
                does = Localization.instance.Localize("$bondedcompanion_screen_armour_effect", ScreenParts.Whole(GearPrefabs.ArmourOf(prefab)))
                    + Resists(GearPrefabs.ResistanceOf(prefab))
                    + "\n" + Localization.instance.Localize("$bondedcompanion_screen_armour_upgrades",
                        ScreenParts.Whole(GearPrefabs.ArmourOf(prefab, GearPrefabs.BardingMaxQuality)),
                        ScreenParts.Whole(GearPrefabs.ResistanceOf(prefab, GearPrefabs.BardingMaxQuality).Share * 100f));
                break;
            case GearSlot.Charm:
                does = CharmText(zdo, prefab, worn: false);
                break;
            default:
                does = Localization.instance.Localize("$bondedcompanion_screen_light_effect", CompanionText.Name(zdo, null));
                break;
        }

        string recipe = ScreenParts.Recipe(drop);
        string text = does;
        if (recipe.Length > 0)
        {
            text += "\n\n" + recipe;
        }

        return text + "\n\n" + WhoWears.LineFor(prefab) + "\n<color=" + ScreenParts.Hex(ScreenParts.Dim) + ">"
            + Localization.instance.Localize("$bondedcompanion_screen_use_hint") + "</color>";
    }

    private static ItemDrop Drop(string prefab)
    {
        GameObject item = PetGear.ItemPrefab(prefab);
        return item != null ? item.GetComponent<ItemDrop>() : null;
    }
}
