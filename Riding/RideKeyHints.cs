using System;
using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

using Object = UnityEngine.Object;

namespace BondedCompanion.Riding;

/// <summary>
/// The key hints while riding: every riding key in one stack at the bottom right, built from clones of the vanilla
/// build hint parts (as BetterCamera's photo mode hints are), in place of vanilla's combat hints, which don't apply
/// on a mount. The attack rows name the mount's own attacks and change while it runs; rows for what a mount can't
/// do are hidden.
/// </summary>
internal static class RideKeyHints
{
    private const string ContainerName = "BondedCompanion_RideHints";

    private const float LabelFontSize = 16f;
    private const float IconHeight = 32f;
    private const float RowSpacing = 12f;

    private sealed class Hint
    {
        public string[] Keys;

        /// <summary>Shown between the keys: "+" for keys held together, "/" for either key, none for a set.</summary>
        public string Separator = "+";

        /// <summary>The label for the mount being ridden, or null to hide the row.</summary>
        public Func<Character, string> Label;
        public TextMeshProUGUI LabelText;
        public string ShownLabel;
        public GameObject Row;
    }

    /// <summary>Top to bottom, with moving at the bottom, next to the screen edge.</summary>
    private static readonly List<Hint> Hints =
    [
        new Hint { Keys = ["$KEY_Use"], Label = _ => "$bondedcompanion_ride_hint_get_off" },
        new Hint
        {
            Keys = ["$KEY_Jump"],
            Label = mount => Charge.Charges(mount) ? "$bondedcompanion_ride_hint_charge" : "$bondedcompanion_ride_hint_jump",
        },
        new Hint
        {
            Keys = ["$KEY_AutoRun"],
            Label = _ => RideControls.AutoWalking ? "$bondedcompanion_ride_hint_auto_walk_stop" : "$bondedcompanion_ride_hint_auto_walk",
        },
        new Hint { Keys = ["$KEY_Block"], Label = _ => "$bondedcompanion_ride_hint_turn" },
        new Hint { Keys = ["$KEY_SecondaryAttack"], Label = mount => MountAttacks.Label(mount, heavy: true, RideControls.Running) },
        new Hint { Keys = ["$KEY_Attack"], Label = mount => MountAttacks.Label(mount, heavy: false, RideControls.Running) },
        new Hint { Keys = ["$KEY_Run"], Label = _ => "$bondedcompanion_ride_hint_run" },
        new Hint
        {
            Keys = ["$KEY_Forward", "$KEY_Left", "$KEY_Backward", "$KEY_Right"],
            Separator = null,
            Label = _ => "$bondedcompanion_ride_hint_move",
        },
    ];

    /// <summary>Every label a row can show, to size the label column once for all of them.</summary>
    private static readonly string[] OtherLabels =
    [
        "$bondedcompanion_ride_hint_get_off", "$bondedcompanion_ride_hint_charge", "$bondedcompanion_ride_hint_jump",
        "$bondedcompanion_ride_hint_auto_walk", "$bondedcompanion_ride_hint_auto_walk_stop", "$bondedcompanion_ride_hint_turn",
        "$bondedcompanion_ride_hint_run", "$bondedcompanion_ride_hint_move",
    ];

    private static GameObject _container;
    private static RectTransform _stack;
    private static RectTransform _keyboard;
    private static bool _createFailed;
    private static bool _layoutDirty;

    /// <summary>Called after vanilla's KeyHints.UpdateHints.</summary>
    public static void AfterUpdateHints(KeyHints keyHints)
    {
        // The hints live under the HUD, which is rebuilt with each world load.
        if (!ReferenceEquals(_container, null) && _container == null)
        {
            Reset();
        }

        // Like vanilla's, they follow the game's key hints setting, and the inventory's own hints apply while it's open.
        Player player = Player.m_localPlayer;
        Character mount = player != null && player.GetDoodadController() is Sadle saddle && saddle.IsValid() ? saddle.m_character : null;
        if (mount == null || player.IsDead() || ZInput.IsGamepadActive() || !keyHints.m_keyHintsEnabled || InventoryGui.IsVisible()
            || Hud.instance.m_radialMenu.Active || Game.IsPaused() || Chat.instance.IsChatDialogWindowVisible())
        {
            SetContainerActive(false);
            return;
        }

        if (_container == null && (_createFailed || !Create(keyHints)))
        {
            return;
        }

        // Vanilla's combat hints are for fighting on foot; it sets them again every update.
        keyHints.m_combatHints.SetActive(false);
        keyHints.m_fishingHints.SetActive(false);

        foreach (Hint hint in Hints)
        {
            string label = hint.Label(mount);
            if (label == hint.ShownLabel)
            {
                continue;
            }

            hint.ShownLabel = label;
            if (label != null)
            {
                hint.LabelText.text = Localization.instance.Localize(label);
            }

            if (hint.Row.activeSelf != (label != null))
            {
                hint.Row.SetActive(label != null);
                _layoutDirty = true;
            }
        }

        SetContainerActive(true);
        if (_layoutDirty)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_stack);
            _layoutDirty = false;
        }

        Align();
    }

    private static void SetContainerActive(bool active)
    {
        if (_container != null && _container.activeSelf != active)
        {
            _container.SetActive(active);
            _layoutDirty |= active;
        }
    }

    /// <summary>The stack's bottom right corner sits where vanilla's build hint row ends.</summary>
    private static void Align()
    {
        Vector3[] corners = new Vector3[4];
        _keyboard.GetWorldCorners(corners); // 0 = bottom left, 1 = top left, 2 = top right, 3 = bottom right
        HorizontalLayoutGroup layout = _keyboard.GetComponent<HorizontalLayoutGroup>();
        float right = layout != null ? layout.padding.right * _keyboard.lossyScale.x : 0f;
        float bottom = layout != null ? layout.padding.bottom * _keyboard.lossyScale.y : 0f;
        _stack.position = new Vector3(corners[3].x - right, corners[3].y + bottom, corners[3].z);
    }

    private static bool Create(KeyHints keyHints)
    {
        Transform keyboard = keyHints.m_buildHints.transform.Find("Keyboard");
        Transform copy = keyboard != null ? keyboard.Find("Copy") : null;
        Transform labelTemplate = copy != null ? copy.Find("Text") : null;
        Transform plusTemplate = copy != null ? copy.Find("Text (1)") : null;
        Transform keyTemplate = copy != null ? copy.Find("key_bkg") : null;
        HorizontalLayoutGroup rowLayout = copy != null ? copy.GetComponent<HorizontalLayoutGroup>() : null;

        if (labelTemplate == null || plusTemplate == null || keyTemplate == null || rowLayout == null)
        {
            _createFailed = true;
            Jotunn.Logger.LogWarning("Vanilla key hints layout not as expected, not showing riding key hints.");
            return false;
        }

        // Under KeyHints itself rather than the build hints, which are off while riding.
        RectTransform container = new GameObject(ContainerName, typeof(RectTransform)).GetComponent<RectTransform>();
        container.SetParent(keyHints.transform, false);
        RectTransform stack = CreateStack(container);

        foreach (Hint hint in Hints)
        {
            // A vanilla multi-key hint (for its row settings), emptied: a label, then a group with the keys.
            GameObject item = Object.Instantiate(copy.gameObject, stack, false);
            item.name = "BondedCompanion_RideHint";
            item.SetActive(true);
            for (int i = item.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(item.transform.GetChild(i).gameObject);
            }

            hint.LabelText = AddText(labelTemplate, item.transform, "");
            hint.LabelText.alignment = TextAlignmentOptions.Right;
            hint.ShownLabel = null;
            hint.Row = item;

            Transform keys = CreateKeyGroup(item.transform, rowLayout);
            for (int i = 0; i < hint.Keys.Length; i++)
            {
                if (i > 0 && hint.Separator != null)
                {
                    _ = AddText(plusTemplate, keys, hint.Separator);
                }

                GameObject key = Object.Instantiate(keyTemplate.gameObject, keys, false);
                key.SetActive(true);
                key.GetComponentInChildren<TextMeshProUGUI>().text = Localization.instance.Localize(hint.Keys[i]);
            }
        }

        // Sized with the widest label first, so the column fits every label.
        string widest = WidestLabel(Hints[0].LabelText);
        foreach (Hint hint in Hints)
        {
            hint.LabelText.text = widest;
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(stack);
        EqualiseWidths();
        foreach (Hint hint in Hints)
        {
            hint.LabelText.text = "";
        }

        _container = container.gameObject;
        _stack = stack;
        _keyboard = (RectTransform)keyboard;
        _layoutDirty = true;
        return true;
    }

    /// <summary>
    /// The label that renders widest in this label's font: measured, not counted, as letters differ in width ("Rear and
    /// stamp" is wider than "Stop auto walk", with as many letters).
    /// </summary>
    private static string WidestLabel(TextMeshProUGUI measure)
    {
        string widest = "";
        float width = -1f;
        foreach (string token in AllLabels())
        {
            string text = Localization.instance.Localize(token);
            float textWidth = measure.GetPreferredValues(text).x;
            if (textWidth > width)
            {
                width = textWidth;
                widest = text;
            }
        }

        return widest;
    }

    private static IEnumerable<string> AllLabels()
    {
        foreach (string token in OtherLabels)
        {
            yield return token;
        }

        foreach (string token in MountAttacks.AllLabels())
        {
            yield return token;
        }
    }

    private static RectTransform CreateStack(RectTransform parent)
    {
        RectTransform stack = new GameObject(ContainerName + "_Stack", typeof(RectTransform)).GetComponent<RectTransform>();
        stack.SetParent(parent, false);
        stack.pivot = new Vector2(1f, 0f);

        VerticalLayoutGroup layout = stack.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = RowSpacing;
        layout.childAlignment = TextAnchor.LowerRight;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = stack.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return stack;
    }

    /// <summary>The keys of a row in their own group, laid out like a vanilla hint, starting from the left.</summary>
    private static Transform CreateKeyGroup(Transform row, HorizontalLayoutGroup template)
    {
        GameObject group = new("Keys", typeof(RectTransform));
        group.transform.SetParent(row, false);
        HorizontalLayoutGroup layout = group.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = template.spacing;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = template.childControlWidth;
        layout.childControlHeight = template.childControlHeight;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ((RectTransform)group.transform).sizeDelta = new Vector2(0f, IconHeight);
        LayoutElement size = group.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = IconHeight;
        return group.transform;
    }

    /// <summary>
    /// Gives every row's label and key group the same widths, so labels line up on the right and keys on the left,
    /// like a form.
    /// </summary>
    private static void EqualiseWidths()
    {
        for (int part = 0; part < 2; part++)
        {
            float width = 0f;
            foreach (Hint hint in Hints)
            {
                width = Mathf.Max(width, LayoutUtility.GetPreferredWidth((RectTransform)hint.Row.transform.GetChild(part)));
            }

            foreach (Hint hint in Hints)
            {
                GameObject child = hint.Row.transform.GetChild(part).gameObject;
                LayoutElement layout = child.GetComponent<LayoutElement>() ?? child.AddComponent<LayoutElement>();
                layout.minWidth = width;
                layout.preferredWidth = width;
            }
        }
    }

    private static TextMeshProUGUI AddText(Transform template, Transform parent, string text)
    {
        GameObject clone = Object.Instantiate(template.gameObject, parent, false);
        clone.SetActive(true);

        // Vanilla labels can have a fixed width sized for their own text.
        LayoutElement fixedSize = clone.GetComponent<LayoutElement>();
        if (fixedSize != null)
        {
            Object.DestroyImmediate(fixedSize);
        }

        TextMeshProUGUI label = clone.GetComponent<TextMeshProUGUI>();
        label.enableAutoSizing = false;
        label.fontSize = LabelFontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = text;
        return label;
    }

    private static void Reset()
    {
        _container = null;
        _stack = null;
        _keyboard = null;
        _createFailed = false;
        foreach (Hint hint in Hints)
        {
            hint.LabelText = null;
            hint.ShownLabel = null;
            hint.Row = null;
        }
    }
}
