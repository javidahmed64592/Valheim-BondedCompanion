using System.Collections.Generic;
using System.Globalization;

using BondedCompanion.Care;
using BondedCompanion.Commands;
using BondedCompanion.Companion;
using BondedCompanion.Gear;

using Jotunn.Managers;

using UnityEngine;
using UnityEngine.UI;

namespace BondedCompanion.UI;

/// <summary>
/// The pet screen, where a player looks after one of their pets. Everything keeps its place: its bond and health
/// bars and the numbers they make, a card per gear slot (what it wears and does, or what to do while it's empty, and
/// everything that could go there), its care with what to do when it runs out, and the foods it eats. Opened with the pet screen key for
/// the follower, /companion screen, or Alt+E on any of their pets. It's the place for each new feature of a pet.
/// </summary>
internal static class PetScreen
{
    private const float Width = 1140f;
    private const float Height = 730f;

    /// <summary>The space between boxes, and the width of each of the four columns the gear cards and stats line up on.</summary>
    private const float Gap = 10f;
    private const float Column = (Width - (2 * Padding) - (3 * Gap)) / 4f;

    /// <summary>The care box's own padding, and the width of the columns inside it.</summary>
    private const int CarePadding = 10;
    private const float CareColumn = (Width - (2 * Padding) - (2 * CarePadding) - (2 * Gap)) / 3f;
    private const int Padding = 20;
    private const float StatsHeight = 106f;
    private const float CareHeight = 146f;
    private const float FoodSize = 28f;
    private const int FoodsPerTier = 8;
    private const float RefreshInterval = 0.5f;

    private static readonly Dictionary<GearSlot, GearCard> Cards = [];
    private static readonly FoodGroup[] Foods = new FoodGroup[3];

    private static GameObject _panel;
    private static Text _title;
    private static ScreenParts.Bar _bond;
    private static ScreenParts.Bar _health;
    private static Text _bondHint;
    private static Text _numbers;
    private static ScreenParts.Bar _fed;
    private static ScreenParts.Bar _rested;
    private static ScreenParts.Bar _comforted;
    private static Button _rename;
    private static Button _pouch;
    private static Text _pouchLabel;
    private static Button _release;
    private static Text _releaseLabel;

    /// <summary>When the release button was first clicked; a second click before ReleaseConfirmSeconds lets the pet go.</summary>
    private static float _releaseAskedAt = float.MinValue;

    private const float ReleaseConfirmSeconds = 5f;

    private static ZDOID _pet = ZDOID.None;
    private static bool _blocking;
    private static bool _renaming;
    private static int _openedFrame = -1;
    private static int _closedFrame = -1;
    private static float _nextRefresh;

    /// <summary>Open, including while it's hidden for the rename box, which the game draws underneath it.</summary>
    public static bool Visible => _panel != null && (_panel.activeSelf || _renaming);

    /// <summary>While the screen is open, and in the frame it closed, Escape belongs to it, not the game menu.</summary>
    public static bool HoldsEscape => Visible || _closedFrame == Time.frameCount;

    /// <summary>Opens the screen for one of the local player's pets.</summary>
    public static void Open(ZDO zdo)
    {
        if (zdo == null || (_panel == null && !Create()))
        {
            return;
        }

        _pet = zdo.m_uid;
        _releaseAskedAt = float.MinValue;
        _openedFrame = Time.frameCount;
        _panel.SetActive(true);
        SetBlocking(true);
        Refresh();
    }

    public static void Close()
    {
        if (!Visible)
        {
            return;
        }

        ScreenParts.HoverTip.Hide();
        _panel.SetActive(false);
        _renaming = false;
        SetBlocking(false);
        _pet = ZDOID.None;
        _closedFrame = Time.frameCount;
    }

    /// <summary>Each frame for the local player: closes on Escape or the key, and keeps the numbers current.</summary>
    public static void Update(Player player)
    {
        if (!Visible)
        {
            return;
        }

        if (_renaming)
        {
            if (TextInput.IsVisible())
            {
                return;
            }

            // The rename box closed, perhaps with Escape this frame: come back without closing.
            _renaming = false;
            _panel.SetActive(true);
            SetBlocking(true);
            _openedFrame = Time.frameCount;
            Refresh();
            return;
        }

        bool closeKey = Time.frameCount != _openedFrame && CompanionCommands.ScreenKey.IsDown();
        if (player.IsDead() || closeKey || (ZInput.GetKeyDown(KeyCode.Escape) && !TextInput.IsVisible()))
        {
            Close();
            return;
        }

        if (Time.time >= _nextRefresh)
        {
            Refresh();
        }

        ScreenParts.HoverTip.Update();
    }

    private static void Refresh()
    {
        _nextRefresh = Time.time + RefreshInterval;
        ZDO zdo = _pet.IsNone() ? null : ZDOMan.instance.GetZDO(_pet);
        Player player = Player.m_localPlayer;
        if (zdo == null || !zdo.IsValid() || !CompanionZdo.IsCompanion(zdo) || player == null
            || CompanionZdo.Owner(zdo) != player.GetPlayerID())
        {
            Close();
            return;
        }

        GameObject prefab = ZNetScene.instance.GetPrefab(zdo.GetPrefab());
        Character kind = prefab != null ? prefab.GetComponent<Character>() : null;
        ZNetView view = ZNetScene.instance.FindInstance(zdo);
        Character character = view != null ? view.GetComponent<Character>() : null;

        string name = CompanionText.Name(zdo, null);
        string species = kind != null ? Localization.instance.Localize(kind.m_name) : "";
        _title.text = species.Length > 0 && species != name ? $"{name} <size=20>({species})</size>" : name;

        ShowStats(zdo, character);
        foreach (GearSlot slot in PetGear.Slots)
        {
            Cards[slot].Show(zdo);
        }

        ShowCare(zdo);
        ShowDiet(zdo, prefab != null ? prefab.name : "");

        CultureInfo culture = CultureInfo.InvariantCulture;
        _rename.interactable = view != null;
        _pouch.interactable = view != null && Roles.Pouch.CanOpen(zdo);
        _pouchLabel.text = Localization.instance.Localize("$bondedcompanion_pouch") + "  " + Roles.Pouch.Items(zdo).Count.ToString(culture)
            + " / " + Roles.Pouch.Slots(zdo).ToString(culture);
        _release.interactable = view != null;
        string label = Time.time - _releaseAskedAt <= ReleaseConfirmSeconds
            ? "$bondedcompanion_screen_release_confirm"
            : "$bondedcompanion_release";
        if (Bonding.WouldSendHome(player, zdo, thorough: false))
        {
            label = "$bondedcompanion_send_home";
        }

        _releaseLabel.text = Localization.instance.Localize(label);
    }

    /// <summary>The bond and health bars, and the numbers that come from the bond, food, rest and gear together.</summary>
    private static void ShowStats(ZDO zdo, Character character)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        int level = Bond.Level(zdo);
        string bond = Localization.instance.Localize("$bondedcompanion_bond_level") + " " + level.ToString(culture);
        bond += Bond.IsMaxLevel(level)
            ? "  ·  " + Localization.instance.Localize("$bondedcompanion_screen_max_level")
            : "  ·  " + Mathf.FloorToInt(CareZdo.BondXp(zdo)).ToString(culture) + " / " + Mathf.CeilToInt(Bond.XpForLevel(level + 1)).ToString(culture);
        _bond.Set(Bond.LevelProgress(zdo), bond);

        float health = character != null ? character.GetHealth() : zdo.GetFloat(ZDOVars.s_health, 0f);
        float maxHealth = character != null ? character.GetMaxHealth() : Mathf.Max(health, 1f);
        _health.Set(maxHealth > 0f ? health / maxHealth : 0f, Localization.instance.Localize("$bondedcompanion_screen_health") + "  "
            + Mathf.CeilToInt(health).ToString(culture) + " / " + Mathf.CeilToInt(maxHealth).ToString(culture));

        _bondHint.text = Localization.instance.Localize(Bond.IsMaxLevel(level) ? "$bondedcompanion_screen_bond_max" : "$bondedcompanion_screen_bond_hint");

        int damage = Mathf.RoundToInt((CompanionCare.DamageFactor(zdo) - 1f) * 100f);
        int taken = Mathf.RoundToInt((CompanionCare.DamageTakenFactor(zdo) - 1f) * 100f);
        string state = CompanionZdo.IsInjured(zdo)
            ? "<color=#ff8080>$bondedcompanion_status_injured</color>"
            : (CompanionZdo.IsHome(zdo) ? "$bondedcompanion_hover_home" : CompanionText.Order(CompanionZdo.Order(zdo)))
                + " · " + CompanionText.Combat(CompanionZdo.Combat(zdo));
        _numbers.text = Localization.instance.Localize(
            "$bondedcompanion_screen_damage  <b>" + ScreenParts.Signed(damage) + "%</b>\n"
            + "$bondedcompanion_screen_protection  <b>" + ScreenParts.Signed(taken) + "%</b>\n"
            + "$bondedcompanion_screen_armour  <b>" + ScreenParts.Whole(PetGear.Armour(zdo)) + "</b>\n"
            + state);
    }

    /// <summary>Its care, each a bar while it lasts, or what to do for it when it's run out.</summary>
    private static void ShowCare(ZDO zdo)
    {
        string prompt = "<color=" + ScreenParts.Hex(ScreenParts.Prompt) + ">";
        int tier = CareZdo.WellFedTier(zdo);
        if (tier > 0)
        {
            float left = CareZdo.SecondsLeftShown(zdo, CareZdo.WellFedUntil(zdo));
            _fed.Set(left / Mathf.Max(1f, Feeding.WellFedSeconds(tier)), Localization.instance.Localize(
                "$bondedcompanion_well_fed ($bondedcompanion_tier_" + tier + ")") + " · " + ScreenParts.Duration(left));
        }
        else
        {
            _fed.Set(0f, prompt + Localization.instance.Localize("$bondedcompanion_screen_fed_prompt") + "</color>");
        }

        if (CareZdo.IsRested(zdo))
        {
            float left = CareZdo.SecondsLeftShown(zdo, CareZdo.RestedUntil(zdo));
            _rested.Set(left / Mathf.Max(left, Resting.BaseRestedSeconds), Localization.instance.Localize("$bondedcompanion_status_rested")
                + " · " + ScreenParts.Duration(left));
        }
        else if (CareZdo.RestProgress(zdo) > 0f)
        {
            float progress = CareZdo.RestProgress(zdo) / Mathf.Max(1f, Resting.RestSeconds);
            _rested.Set(progress, Localization.instance.Localize("$bondedcompanion_screen_resting") + " "
                + Mathf.FloorToInt(progress * 100f).ToString(CultureInfo.InvariantCulture) + "%", ScreenParts.RestedColour * 0.7f);
        }
        else
        {
            _rested.Set(0f, prompt + Localization.instance.Localize("$bondedcompanion_screen_rested_prompt") + "</color>");
        }

        if (CareZdo.IsContent(zdo))
        {
            float left = CareZdo.SecondsLeftShown(zdo, CareZdo.ContentUntil(zdo));
            _comforted.Set(left / Mathf.Max(1f, Petting.ComfortSeconds(Bond.Level(zdo))), Localization.instance.Localize(
                "$bondedcompanion_status_content") + " · " + ScreenParts.Duration(left));
        }
        else
        {
            _comforted.Set(0f, prompt + Localization.instance.Localize("$bondedcompanion_screen_comfort_prompt") + "</color>");
        }
    }

    /// <summary>The foods it eats, a box per tier saying what that tier does, each food with where to get it on hover.</summary>
    private static void ShowDiet(ZDO zdo, string species)
    {
        List<(GameObject Prefab, int Tier)> menu = Diet.Menu(species);
        int eating = CareZdo.WellFedTier(zdo);
        for (int tier = 1; tier <= 3; tier++)
        {
            FoodGroup group = Foods[tier - 1];
            string name = Localization.instance.Localize("$bondedcompanion_tier_" + tier);
            name = name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : name;
            group.Label.text = new string('\u2605', tier) + "  " + name;
            group.Label.color = tier == eating ? ScreenParts.FedColour : GUIManager.Instance.ValheimBeige;
            group.Effect.text = Localization.instance.Localize("$bondedcompanion_screen_tier_effect",
                ScreenParts.Duration(Feeding.WellFedSeconds(tier)), ScreenParts.Whole((Feeding.HealthFactor(tier) - 1f) * 100f));

            int shown = 0;
            foreach ((GameObject prefab, int foodTier) in menu)
            {
                if (foodTier != tier || shown >= FoodsPerTier)
                {
                    continue;
                }

                ItemDrop drop = prefab.GetComponent<ItemDrop>();
                group.Icons[shown].GameObject.SetActive(true);
                group.Icons[shown].Show(drop, ScreenParts.Known(drop), false, ItemSources.Describe(drop));
                shown++;
            }

            for (int i = shown; i < FoodsPerTier; i++)
            {
                group.Icons[i].GameObject.SetActive(false);
            }
        }
    }

    private static void Rename()
    {
        ZDO zdo = _pet.IsNone() ? null : ZDOMan.instance.GetZDO(_pet);
        ZNetView view = zdo != null ? ZNetScene.instance.FindInstance(zdo) : null;
        if (view != null && view.TryGetComponent(out Tameable tameable))
        {
            TextInput.instance.RequestText(tameable, "$hud_rename", 10);
            _renaming = true;
            _panel.SetActive(false);
            SetBlocking(false);
        }
    }

    private static void OpenPouch()
    {
        ZDO zdo = _pet.IsNone() ? null : ZDOMan.instance.GetZDO(_pet);
        ZNetView view = zdo != null ? ZNetScene.instance.FindInstance(zdo) : null;
        Player player = Player.m_localPlayer;
        if (view != null && player != null && view.TryGetComponent(out Character character))
        {
            Close();
            Roles.Pouch.Open(character, player);
        }
    }

    /// <summary>
    /// Near one of the player's beds for its kind, sends their companion home; otherwise lets the pet go for good,
    /// which takes a second click to confirm.
    /// </summary>
    private static void Release()
    {
        ZDO zdo = _pet.IsNone() ? null : ZDOMan.instance.GetZDO(_pet);
        ZNetView view = zdo != null ? ZNetScene.instance.FindInstance(zdo) : null;
        Player player = Player.m_localPlayer;
        if (view == null || player == null)
        {
            return;
        }

        if (!Bonding.WouldSendHome(player, zdo) && Time.time - _releaseAskedAt > ReleaseConfirmSeconds)
        {
            _releaseAskedAt = Time.time;
            Refresh();
            return;
        }

        _releaseAskedAt = float.MinValue;
        Close();
        Bonding.ReleaseOrSendHome(player, view);
    }

    private static void Unequip(GearSlot slot)
    {
        ZDO zdo = _pet.IsNone() ? null : ZDOMan.instance.GetZDO(_pet);
        if (zdo != null && Player.m_localPlayer != null)
        {
            PetGear.Unequip(Player.m_localPlayer, zdo, slot);
            Refresh();
        }
    }

    /// <summary>Stops the player moving, attacking and turning the camera while the screen is open, and shows the cursor.</summary>
    private static void SetBlocking(bool block)
    {
        if (block != _blocking)
        {
            _blocking = block;
            GUIManager.BlockInput(block);
        }
    }

    private static bool Create()
    {
        GUIManager gui = GUIManager.Instance;
        if (gui == null || gui.AveriaSerifBold == null || GUIManager.CustomGUIFront == null)
        {
            BondedCompanionPlugin._log.LogWarning("Jotunn GUI resources not ready, not showing the pet screen.");
            return false;
        }

        _panel = gui.CreateWoodpanel(GUIManager.CustomGUIFront.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Width, Height, false);
        _panel.name = "BondedCompanion_PetScreen";

        VerticalLayoutGroup layout = _panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(Padding, Padding, Padding, Padding);
        layout.spacing = Gap;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ScreenParts.HoverTip.Create(_panel.transform);

        _title = ScreenParts.Label(_panel.transform, "", 30, gui.ValheimOrange, TextAnchor.MiddleCenter, bold: true);
        ScreenParts.Size(_title.gameObject, height: 38f);

        CreateStats(_panel.transform);

        GameObject gear = ScreenParts.Group(_panel.transform, "Gear", vertical: false, spacing: Gap);
        gear.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
        ScreenParts.Size(gear, height: GearCard.CardHeight);
        foreach (GearSlot slot in PetGear.Slots)
        {
            Cards[slot] = new GearCard(gear.transform, slot, Column, () => Unequip(slot));
        }

        CreateCare(_panel.transform);

        GameObject spacer = new("Spacer", typeof(RectTransform));
        spacer.transform.SetParent(_panel.transform, false);
        ScreenParts.Size(spacer, flexibleHeight: 1f);

        GameObject buttons = ScreenParts.Group(_panel.transform, "Buttons", vertical: false, spacing: 12f);
        buttons.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
        ScreenParts.Size(buttons, height: 40f);
        _rename = ScreenParts.Button(buttons.transform, "$hud_rename", Rename, height: 38f);
        _pouch = ScreenParts.Button(buttons.transform, "$bondedcompanion_pouch", OpenPouch, height: 38f);
        _pouchLabel = _pouch.GetComponentInChildren<Text>();
        _release = ScreenParts.Button(buttons.transform, "$bondedcompanion_release", Release, height: 38f);
        _releaseLabel = _release.GetComponentInChildren<Text>();
        _ = ScreenParts.Button(buttons.transform, "$bondedcompanion_screen_close", Close, height: 38f);

        _panel.SetActive(false);
        return true;
    }

    /// <summary>The bond and health bars on the left, the numbers they make on the right.</summary>
    private static void CreateStats(Transform parent)
    {
        GameObject stats = ScreenParts.Group(parent, "Stats", vertical: false, spacing: Gap);
        ScreenParts.Size(stats, height: StatsHeight);
        stats.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;

        // The bars span the first three columns and the numbers the fourth, lining up with the gear cards below.
        GameObject bars = ScreenParts.Group(stats.transform, "Bars", vertical: true, spacing: 8f, box: true, padding: 10);
        ScreenParts.Size(bars, width: (3 * Column) + (2 * Gap), height: StatsHeight);
        // Health above the bond, as the bars over its head are.
        _health = new ScreenParts.Bar(bars.transform, ScreenParts.HealthColour, 26f, 16);
        _bond = new ScreenParts.Bar(bars.transform, ScreenParts.BondColour, 26f, 16);
        _bondHint = ScreenParts.Label(bars.transform, "", 14, ScreenParts.Dim, TextAnchor.MiddleLeft);
        ScreenParts.Size(_bondHint.gameObject, height: 18f);

        GameObject numbers = ScreenParts.Group(stats.transform, "Numbers", vertical: true, spacing: 0f, box: true, padding: 10);
        ScreenParts.Size(numbers, width: Column, height: StatsHeight);
        _numbers = ScreenParts.Label(numbers.transform, "", 16, GUIManager.Instance.ValheimBeige, TextAnchor.UpperLeft);
        _numbers.lineSpacing = 1.05f;
        ScreenParts.Size(_numbers.gameObject, flexibleHeight: 1f);
    }

    /// <summary>A bar for each kind of care, and the foods it eats.</summary>
    private static void CreateCare(Transform parent)
    {
        GUIManager gui = GUIManager.Instance;
        GameObject care = ScreenParts.Group(parent, "Care", vertical: true, spacing: 6f, box: true, padding: CarePadding);
        ScreenParts.Size(care, height: CareHeight);

        Text title = ScreenParts.Label(care.transform, "$bondedcompanion_screen_care", 20, gui.ValheimOrange, TextAnchor.MiddleLeft, bold: true);
        ScreenParts.Size(title.gameObject, height: 24f);

        GameObject bars = ScreenParts.Group(care.transform, "CareBars", vertical: false, spacing: Gap);
        bars.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
        ScreenParts.Size(bars, height: 26f);
        _fed = new ScreenParts.Bar(bars.transform, ScreenParts.FedColour, 26f, 14);
        _rested = new ScreenParts.Bar(bars.transform, ScreenParts.RestedColour, 26f, 14);
        _comforted = new ScreenParts.Bar(bars.transform, ScreenParts.ComfortColour, 26f, 14);
        foreach (Transform bar in bars.transform)
        {
            ScreenParts.Size(bar.gameObject, width: CareColumn, height: 26f);
        }

        // A box per tier of food: its name, what it does, and the foods in it.
        GameObject diet = ScreenParts.Group(care.transform, "Diet", vertical: false, spacing: Gap);
        diet.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
        ScreenParts.Size(diet, height: 62f);
        for (int tier = 1; tier <= 3; tier++)
        {
            GameObject group = ScreenParts.Group(diet.transform, "Tier" + tier, vertical: true, spacing: 3f, box: true, padding: 6);
            ScreenParts.Size(group, width: CareColumn, height: 62f);

            // The tier's name, and on the same line how long it keeps the pet well fed and its health bonus.
            GameObject heading = ScreenParts.Group(group.transform, "Heading", vertical: false, spacing: 6f);
            ScreenParts.Size(heading, height: 18f);
            Text label = ScreenParts.Label(heading.transform, "", 15, ScreenParts.Dim, TextAnchor.MiddleLeft, bold: true);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            ScreenParts.Size(label.gameObject, flexibleWidth: 1f);
            Text effect = ScreenParts.Label(heading.transform, "", 13, ScreenParts.Dim, TextAnchor.MiddleRight);
            effect.horizontalOverflow = HorizontalWrapMode.Overflow;
            ScreenParts.Size(effect.gameObject, width: 130f);
            GameObject row = ScreenParts.Group(group.transform, "Foods", vertical: false, spacing: 3f);
            ScreenParts.Size(row, height: FoodSize);
            ScreenParts.ItemIcon[] icons = new ScreenParts.ItemIcon[FoodsPerTier];
            for (int i = 0; i < FoodsPerTier; i++)
            {
                icons[i] = new ScreenParts.ItemIcon(row.transform, FoodSize);
            }

            Foods[tier - 1] = new FoodGroup(label, effect, icons);
        }
    }

    /// <summary>The foods of one tier: its stars and name, what it does, and a fixed row of icons.</summary>
    private sealed class FoodGroup(Text label, Text effect, ScreenParts.ItemIcon[] icons)
    {
        public Text Label { get; } = label;
        public Text Effect { get; } = effect;
        public ScreenParts.ItemIcon[] Icons { get; } = icons;
    }
}
