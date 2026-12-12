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
/// The pet screen, where a player looks after one of their pets: its bond, health, damage, armour, role, care and
/// orders, the gear it wears (with a button to take each piece off) and its name. Opened with the pet screen key for
/// the follower, /companion screen, or Alt+E on any of their pets. It's the place for each new feature of a pet.
/// </summary>
internal static class PetScreen
{
    private const float Width = 460f;
    private const float Height = 600f;
    private const int Padding = 18;
    private const float RowHeight = 44f;
    private const float RefreshInterval = 0.5f;

    private static readonly Dictionary<GearSlot, GearRow> Rows = [];

    private static GameObject _panel;
    private static Text _title;
    private static Text _stats;
    private static Button _rename;
    private static Button _pouch;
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
        _stats.text = Localization.instance.Localize(Stats(zdo, character));

        foreach (GearSlot slot in PetGear.Slots)
        {
            Rows[slot].Show(PetGear.Get(zdo, slot));
        }

        _rename.interactable = view != null;
        _pouch.interactable = view != null && Roles.Pouch.CanOpen(zdo);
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

    /// <summary>The lines of numbers and states under the name.</summary>
    private static string Stats(ZDO zdo, Character character)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        int level = Bond.Level(zdo);
        string bond = "$bondedcompanion_bond_level " + level.ToString(culture);
        if (!Bond.IsMaxLevel(level))
        {
            bond += "  <color=#bbbbbb>" + Mathf.FloorToInt(CareZdo.BondXp(zdo)).ToString(culture) + " / "
                + Mathf.CeilToInt(Bond.XpForLevel(level + 1)).ToString(culture) + "</color>";
        }

        float health = character != null ? character.GetHealth() : zdo.GetFloat(ZDOVars.s_health, 0f);
        float maxHealth = character != null ? character.GetMaxHealth() : health;
        int damage = Mathf.RoundToInt((CompanionCare.DamageFactor(zdo) - 1f) * 100f);
        int taken = Mathf.RoundToInt((1f - CompanionCare.DamageTakenFactor(zdo)) * 100f);
        PetRole role = PetGear.Role(zdo);

        string state = CompanionZdo.IsHome(zdo) ? "$bondedcompanion_hover_home" : CompanionText.Order(CompanionZdo.Order(zdo));
        if (CompanionZdo.IsInjured(zdo))
        {
            state = "<color=#ff8080>$bondedcompanion_status_injured</color>";
        }

        List<string> lines =
        [
            bond,
            "$bondedcompanion_screen_health " + Mathf.CeilToInt(health).ToString(culture) + " / " + Mathf.CeilToInt(maxHealth).ToString(culture),
            "$bondedcompanion_screen_damage " + Signed(damage) + "%   $bondedcompanion_screen_armour " + Mathf.RoundToInt(PetGear.Armour(zdo)).ToString(culture)
                + (taken != 0 ? "   $bondedcompanion_screen_protection " + Signed(-taken) + "%" : ""),
            "$bondedcompanion_screen_role " + (role == PetRole.None
                ? "<color=#bbbbbb>$bondedcompanion_role_none</color>"
                : "$bondedcompanion_role_" + role.ToString().ToLowerInvariant() + "  <color=#bbbbbb><size=14>" + Perks(zdo, role) + "</size></color>"),
            state + " · " + CompanionText.Combat(CompanionZdo.Combat(zdo)),
        ];
        if (Roles.Pouch.CanOpen(zdo))
        {
            lines.Add("$bondedcompanion_pouch " + Roles.Pouch.Items(zdo).Count.ToString(culture) + " / "
                + Roles.Pouch.Slots(zdo).ToString(culture));
        }

        string care = CompanionHoverText.CareStates(zdo);
        if (care.Length > 0)
        {
            lines.Add(care.Substring(3));
        }

        return string.Join("\n", lines);
    }

    /// <summary>What the role does, with its numbers at the pet's bond level, or the level that unlocks it.</summary>
    private static string Perks(ZDO zdo, PetRole role)
    {
        return Bond.PerksUnlocked(zdo)
            ? UnlockedPerks(zdo, role)
            : Localization.instance.Localize("$bondedcompanion_perks_locked", Bond.PerksLevel.ToString(CultureInfo.InvariantCulture));
    }

    private static string UnlockedPerks(ZDO zdo, PetRole role)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        string Whole(float value)
        {
            return Mathf.RoundToInt(value).ToString(culture);
        }

        return CompanionZdo.IsHome(zdo)
            ? Localization.instance.Localize("$bondedcompanion_job_" + role.ToString().ToLowerInvariant(), Whole(Roles.HomeJobs.Range(zdo)))
            : role switch
            {
                PetRole.Hunter => Localization.instance.Localize("$bondedcompanion_perks_hunter",
                    Whole(Roles.RolePerks.HunterDamage(zdo))),
                PetRole.Guardian => Localization.instance.Localize("$bondedcompanion_perks_guardian",
                    Whole(Roles.RolePerks.GuardianShare(zdo)), Whole(Roles.RolePerks.GuardianRange(zdo))),
                PetRole.Forager => Localization.instance.Localize("$bondedcompanion_perks_forager",
                    Whole(Roles.RolePerks.ForagerRange(zdo)), Whole(Roles.RolePerks.ForagerChance(zdo))),
                _ => "",
            };
    }

    private static string Signed(int value)
    {
        return (value >= 0 ? "+" : "") + value.ToString(CultureInfo.InvariantCulture);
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
        layout.spacing = 8f;
        SetControl(layout);

        _title = CreateText(_panel.transform, "", gui.NorseBold, 30, gui.ValheimOrange, TextAnchor.MiddleCenter);
        AddLayout(_title.gameObject, height: 40f);

        _stats = CreateText(_panel.transform, "", gui.AveriaSerifBold, 17, gui.ValheimBeige, TextAnchor.UpperLeft);
        _stats.supportRichText = true;
        AddLayout(_stats.gameObject, height: 195f);

        Text gearTitle = CreateText(_panel.transform, "$bondedcompanion_screen_gear", gui.NorseBold, 22, gui.ValheimOrange, TextAnchor.MiddleLeft);
        AddLayout(gearTitle.gameObject, height: 28f);
        foreach (GearSlot slot in PetGear.Slots)
        {
            Rows[slot] = new GearRow(_panel.transform, slot);
        }

        Text hint = CreateText(_panel.transform, "$bondedcompanion_screen_gear_hint", gui.AveriaSerifBold, 14, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft);
        hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        AddLayout(hint.gameObject, height: 36f);

        GameObject spacer = new("Spacer", typeof(RectTransform));
        spacer.transform.SetParent(_panel.transform, false);
        AddLayout(spacer, flexibleHeight: 1f);

        GameObject buttons = new("Buttons", typeof(RectTransform));
        buttons.transform.SetParent(_panel.transform, false);
        HorizontalLayoutGroup row = buttons.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 10f;
        SetControl(row);
        row.childForceExpandWidth = true;
        AddLayout(buttons, height: 40f);
        _rename = CreateButton(buttons.transform, "$hud_rename", Rename);
        _pouch = CreateButton(buttons.transform, "$bondedcompanion_pouch", OpenPouch);
        _release = CreateButton(buttons.transform, "$bondedcompanion_release", Release);
        _releaseLabel = _release.GetComponentInChildren<Text>();
        _ = CreateButton(buttons.transform, "$bondedcompanion_screen_close", Close);

        _panel.SetActive(false);
        return true;
    }

    private static Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
    {
        GameObject button = GUIManager.Instance.CreateButton(Localization.instance.Localize(label), parent, Vector2.zero, Vector2.zero, Vector2.zero);
        AddLayout(button, height: 38f, flexibleWidth: 1f);
        Button component = button.GetComponent<Button>();
        component.onClick.AddListener(onClick);
        return component;
    }

    private static Text CreateText(Transform parent, string text, Font font, int size, Color color, TextAnchor alignment)
    {
        GameObject textObject = new("Text", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        Text component = textObject.GetComponent<Text>();
        GUIManager.Instance.ApplyTextStyle(component, font, color, size, true);
        component.alignment = alignment;
        component.text = Localization.instance.Localize(text);
        component.raycastTarget = false;
        return component;
    }

    private static void SetControl(HorizontalOrVerticalLayoutGroup layout)
    {
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = layout is VerticalLayoutGroup;
        layout.childForceExpandHeight = false;
    }

    private static void AddLayout(GameObject target, float width = -1f, float height = -1f,
        float flexibleWidth = -1f, float flexibleHeight = -1f)
    {
        if (!target.TryGetComponent(out LayoutElement element))
        {
            element = target.AddComponent<LayoutElement>();
        }

        element.minWidth = width;
        element.preferredWidth = width;
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleWidth = flexibleWidth;
        element.flexibleHeight = flexibleHeight;
    }

    /// <summary>One gear slot: its name, the icon and name of what's in it, and a button to take it off.</summary>
    private sealed class GearRow
    {
        private readonly Image _icon;
        private readonly Text _item;
        private readonly GameObject _button;

        public GearRow(Transform parent, GearSlot slot)
        {
            GUIManager gui = GUIManager.Instance;
            GameObject row = new("Gear_" + slot, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            SetControl(layout);
            layout.childAlignment = TextAnchor.MiddleLeft;
            AddLayout(row, height: RowHeight);

            Text label = CreateText(row.transform, "$bondedcompanion_slot_" + slot.ToString().ToLowerInvariant(), gui.AveriaSerifBold, 17, gui.ValheimOrange, TextAnchor.MiddleLeft);
            AddLayout(label.gameObject, width: 80f);

            GameObject icon = new("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(row.transform, false);
            _icon = icon.GetComponent<Image>();
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            AddLayout(icon, width: 38f, height: 38f);

            _item = CreateText(row.transform, "", gui.AveriaSerifBold, 17, gui.ValheimBeige, TextAnchor.MiddleLeft);
            AddLayout(_item.gameObject, flexibleWidth: 1f);

            _button = GUIManager.Instance.CreateButton(Localization.instance.Localize("$bondedcompanion_screen_unequip"), row.transform, Vector2.zero, Vector2.zero, Vector2.zero);
            AddLayout(_button, width: 110f, height: 34f);
            _button.GetComponent<Button>().onClick.AddListener(() => Unequip(slot));
        }

        public void Show(string prefab)
        {
            GameObject item = PetGear.ItemPrefab(prefab);
            ItemDrop drop = item != null ? item.GetComponent<ItemDrop>() : null;
            if (drop == null)
            {
                _icon.enabled = false;
                _item.text = Localization.instance.Localize("<color=#999999>$bondedcompanion_screen_empty</color>");
                _button.SetActive(false);
                return;
            }

            _icon.enabled = true;
            _icon.sprite = drop.m_itemData.GetIcon();
            _item.text = Localization.instance.Localize(drop.m_itemData.m_shared.m_name);
            _button.SetActive(true);
        }
    }
}
