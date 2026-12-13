using System.Collections.Generic;
using System.Globalization;
using System.Text;

using Jotunn.Managers;

using UnityEngine;
using UnityEngine.UI;

namespace BondedCompanion.UI;

/// <summary>Building blocks for the pet screen: text, boxes, bars and item icons with tooltips, laid out by Unity's layout groups.</summary>
internal static class ScreenParts
{
    public static readonly Color Box = new(0f, 0f, 0f, 0.35f);
    public static readonly Color Prompt = new(1f, 0.7f, 0.3f);
    public static readonly Color Dim = new(1f, 1f, 1f, 0.55f);
    public static readonly Color BondColour = new(0.72f, 0.5f, 1f);
    public static readonly Color HealthColour = new(0.45f, 0.8f, 0.3f);
    public static readonly Color FedColour = new(0.66f, 0.88f, 0.48f);
    public static readonly Color RestedColour = new(0.48f, 0.82f, 1f);
    public static readonly Color ComfortColour = new(1f, 0.6f, 0.66f);

    public static Text Label(Transform parent, string text, int size, Color color, TextAnchor alignment, bool bold = false)
    {
        GUIManager gui = GUIManager.Instance;
        GameObject textObject = new("Text", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        Text component = textObject.GetComponent<Text>();
        gui.ApplyTextStyle(component, bold ? gui.NorseBold : gui.AveriaSerifBold, color, size, true);
        component.alignment = alignment;
        component.supportRichText = true;
        component.horizontalOverflow = HorizontalWrapMode.Wrap;
        component.verticalOverflow = VerticalWrapMode.Truncate;
        component.text = Localization.instance.Localize(text);
        component.raycastTarget = false;
        return component;
    }

    /// <summary>An empty object holding a layout group, optionally on a dark box.</summary>
    public static GameObject Group(Transform parent, string name, bool vertical, float spacing, bool box = false, int padding = 0)
    {
        GameObject group = new(name, typeof(RectTransform));
        group.transform.SetParent(parent, false);
        if (box)
        {
            Image image = group.AddComponent<Image>();
            image.color = Box;
            image.raycastTarget = false;
        }

        HorizontalOrVerticalLayoutGroup layout = vertical ? group.AddComponent<VerticalLayoutGroup>() : group.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = vertical;
        layout.childForceExpandHeight = false;
        layout.childAlignment = vertical ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
        return group;
    }

    public static void Size(GameObject target, float width = -1f, float height = -1f, float flexibleWidth = -1f, float flexibleHeight = -1f)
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

    public static Button Button(Transform parent, string label, UnityEngine.Events.UnityAction onClick, float width = -1f, float height = 36f)
    {
        GameObject button = GUIManager.Instance.CreateButton(Localization.instance.Localize(label), parent, Vector2.zero, Vector2.zero, Vector2.zero);
        Size(button, width, height, width < 0f ? 1f : -1f);
        Button component = button.GetComponent<Button>();
        component.onClick.AddListener(onClick);
        return component;
    }

    /// <summary>"+15" or "-15".</summary>
    public static string Signed(int value)
    {
        return (value >= 0 ? "+" : "") + value.ToString(CultureInfo.InvariantCulture);
    }

    public static string Whole(float value)
    {
        return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>"2.5", or "3" when it's whole.</summary>
    public static string OneDecimal(float value)
    {
        return (Mathf.Round(value * 10f) / 10f).ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>"12 min", or "40 s" under a minute.</summary>
    public static string Duration(float seconds)
    {
        // Minutes to the nearest, so a timer set to 30 minutes a moment ago reads 30, not 31.
        return seconds >= 59.5f
            ? Mathf.RoundToInt(seconds / 60f).ToString(CultureInfo.InvariantCulture) + " min"
            : Mathf.CeilToInt(seconds).ToString(CultureInfo.InvariantCulture) + " s";
    }

    /// <summary>Hex for a colour in rich text.</summary>
    public static string Hex(Color color)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(color);
    }

    /// <summary>
    /// Whether the local player has come across an item: they know its recipe or have picked it up, as vanilla's
    /// crafting menu decides what to show.
    /// </summary>
    public static bool Known(ItemDrop drop)
    {
        Player player = Player.m_localPlayer;
        if (drop == null || player == null)
        {
            return false;
        }

        string name = drop.m_itemData.m_shared.m_name;
        return player.NoCostCheat() || player.IsRecipeKnown(name) || player.m_knownMaterial.Contains(name);
    }

    /// <summary>Where and from what an item is made: "Workbench (level 2)" and a line per material, or "" if it isn't crafted.</summary>
    public static string Recipe(ItemDrop drop)
    {
        Recipe recipe = drop != null && ObjectDB.instance != null ? ObjectDB.instance.GetRecipe(drop.m_itemData) : null;
        if (recipe == null)
        {
            return "";
        }

        StringBuilder text = new();
        if (recipe.m_craftingStation != null)
        {
            _ = text.Append(Localization.instance.Localize(recipe.m_craftingStation.m_name));
            if (recipe.m_minStationLevel > 1)
            {
                _ = text.Append(Localization.instance.Localize(" ($bondedcompanion_screen_station_level " + recipe.m_minStationLevel.ToString(CultureInfo.InvariantCulture) + ")"));
            }

            _ = text.Append('\n');
        }

        foreach (Piece.Requirement requirement in recipe.m_resources)
        {
            if (requirement.m_resItem != null && requirement.m_amount > 0)
            {
                _ = text.Append(requirement.m_amount.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(Localization.instance.Localize(requirement.m_resItem.m_itemData.m_shared.m_name)).Append('\n');
            }
        }

        return text.ToString().TrimEnd('\n');
    }

    /// <summary>A horizontal bar with a label over it, filled from the left.</summary>
    public sealed class Bar
    {
        private readonly RectTransform _fill;
        private readonly Image _fillImage;
        private readonly Text _label;

        public Bar(Transform parent, Color color, float height, int fontSize = 15)
        {
            GameObject back = new("Bar", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(parent, false);
            Image backImage = back.GetComponent<Image>();
            backImage.color = new Color(0f, 0f, 0f, 0.55f);
            backImage.raycastTarget = false;
            Size(back, height: height, flexibleWidth: 1f);

            GameObject fill = new("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(back.transform, false);
            _fill = (RectTransform)fill.transform;
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = Vector2.one;
            _fill.offsetMin = new Vector2(2f, 2f);
            _fill.offsetMax = new Vector2(-2f, -2f);
            _fill.pivot = new Vector2(0f, 0.5f);
            _fillImage = fill.GetComponent<Image>();
            _fillImage.color = color;
            _fillImage.raycastTarget = false;

            _label = Label(back.transform, "", fontSize, Color.white, TextAnchor.MiddleCenter);
            RectTransform label = (RectTransform)_label.transform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(6f, 0f);
            label.offsetMax = new Vector2(-6f, 0f);
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            GameObject = back;
        }

        public GameObject GameObject { get; }

        public void Set(float value, string label, Color? color = null)
        {
            _fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
            _fill.gameObject.SetActive(value > 0f);
            if (color is Color tint)
            {
                _fillImage.color = tint;
            }

            _label.text = label;
        }
    }

    /// <summary>
    /// An item's icon on a dark square, with a tooltip. An item the player hasn't come across shows "?" in its place,
    /// so the layout stays the same as they discover more.
    /// </summary>
    public sealed class ItemIcon
    {
        private readonly Image _back;
        private readonly Image _icon;
        private readonly Text _unknown;

        public ItemIcon(Transform parent, float size)
        {
            GameObject back = new("Item", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(parent, false);
            _back = back.GetComponent<Image>();
            _back.color = new Color(0f, 0f, 0f, 0.5f);
            _back.raycastTarget = false;
            Size(back, size, size);

            GameObject icon = new("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(back.transform, false);
            RectTransform rect = (RectTransform)icon.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(3f, 3f);
            rect.offsetMax = new Vector2(-3f, -3f);
            _icon = icon.GetComponent<Image>();
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;

            _unknown = Label(back.transform, "?", Mathf.RoundToInt(size * 0.55f), Dim, TextAnchor.MiddleCenter, bold: true);
            RectTransform unknown = (RectTransform)_unknown.transform;
            unknown.anchorMin = Vector2.zero;
            unknown.anchorMax = Vector2.one;
            unknown.offsetMin = Vector2.zero;
            unknown.offsetMax = Vector2.zero;

            HoverTip.Add(this);
        }

        public GameObject GameObject => _back.gameObject;

        public RectTransform Rect => _back.rectTransform;

        public string Topic { get; private set; } = "";

        public string Text { get; private set; } = "";

        /// <summary>
        /// Shows an item, or "?" when it's unknown; <paramref name="highlight"/> marks the one the pet wears. The
        /// tooltip has the item's name and <paramref name="text"/>.
        /// </summary>
        public void Show(ItemDrop drop, bool known, bool highlight, string text)
        {
            bool shown = drop != null && known;
            _icon.enabled = shown;
            _icon.sprite = shown ? drop.m_itemData.GetIcon() : null;
            _unknown.enabled = drop != null && !known;
            _back.color = highlight ? new Color(1f, 0.62f, 0.2f, 0.55f) : new Color(0f, 0f, 0f, 0.5f);
            if (drop == null)
            {
                Topic = "";
                Text = "";
            }
            else
            {
                Topic = shown ? Localization.instance.Localize(drop.m_itemData.m_shared.m_name) : "?";
                Text = shown ? text : Localization.instance.Localize("$bondedcompanion_screen_unknown");
            }
        }

        /// <summary>Shows a plain icon, or nothing, with no tooltip.</summary>
        public void ShowSprite(Sprite sprite)
        {
            _icon.enabled = sprite != null;
            _icon.sprite = sprite;
            _unknown.enabled = false;
            _back.color = new Color(0f, 0f, 0f, 0.5f);
            Topic = "";
            Text = "";
        }
    }

    /// <summary>
    /// The screen's own tooltip: a box that follows the mouse while it's over an item icon. It finds the icon by
    /// checking where the mouse is each frame, rather than through the game's tooltip, which doesn't show on this screen.
    /// </summary>
    public static class HoverTip
    {
        private const float Width = 300f;
        private static readonly List<ItemIcon> Icons = [];
        private static RectTransform _box;
        private static Text _topic;
        private static Text _text;

        /// <summary>Makes the box inside <paramref name="panel"/>; icons made after this show tooltips in it.</summary>
        public static void Create(Transform panel)
        {
            Icons.Clear();
            GUIManager gui = GUIManager.Instance;
            GameObject box = new("Tooltip", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter), typeof(LayoutElement));
            box.transform.SetParent(panel, false);
            box.GetComponent<LayoutElement>().ignoreLayout = true;
            Image image = box.GetComponent<Image>();
            image.color = new Color(0.1f, 0.08f, 0.06f, 0.96f);
            image.raycastTarget = false;
            Outline outline = box.GetComponent<Outline>();
            outline.effectColor = new Color(0.6f, 0.45f, 0.25f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            VerticalLayoutGroup layout = box.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 10, 10);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            box.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _box = (RectTransform)box.transform;
            _box.pivot = new Vector2(0f, 1f);
            _box.sizeDelta = new Vector2(Width, 0f);
            _topic = Label(box.transform, "", 18, gui.ValheimOrange, TextAnchor.UpperLeft, bold: true);
            _text = Label(box.transform, "", 14, gui.ValheimBeige, TextAnchor.UpperLeft);
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            box.SetActive(false);
        }

        public static void Add(ItemIcon icon)
        {
            Icons.Add(icon);
        }

        public static void Hide()
        {
            if (_box != null)
            {
                _box.gameObject.SetActive(false);
            }
        }

        /// <summary>Each frame the screen is open: shows the tooltip of the icon under the mouse, beside the mouse.</summary>
        public static void Update()
        {
            if (_box == null)
            {
                return;
            }

            RectTransform panel = (RectTransform)_box.parent;
            Canvas canvas = panel.GetComponentInParent<Canvas>();
            Camera camera = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            Vector2 pointer = ZInput.pointerPosition;
            ItemIcon hovered = null;
            foreach (ItemIcon icon in Icons)
            {
                if (icon.Topic.Length > 0 && icon.GameObject.activeInHierarchy
                    && RectTransformUtility.RectangleContainsScreenPoint(icon.Rect, pointer, camera))
                {
                    hovered = icon;
                    break;
                }
            }

            if (hovered == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, pointer, camera, out Vector2 local))
            {
                Hide();
                return;
            }

            _topic.text = hovered.Topic;
            _text.text = hovered.Text;
            _text.gameObject.SetActive(hovered.Text.Length > 0);
            _box.gameObject.SetActive(true);
            _box.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_box);

            // Beside the mouse, kept inside the screen.
            Rect bounds = panel.rect;
            Vector2 size = _box.rect.size;
            float x = Mathf.Min(local.x + 18f, bounds.xMax - size.x - 6f);
            float y = Mathf.Max(local.y - 18f, bounds.yMin + size.y + 6f);
            _box.anchorMin = panel.pivot;
            _box.anchorMax = panel.pivot;
            _box.anchoredPosition = new Vector2(x, y);
        }
    }
}
