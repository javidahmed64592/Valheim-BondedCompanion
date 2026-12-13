using System.Collections.Generic;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// The minimap pins a scout shows: a red dot for each enemy and a green one for each animal, or, from a set bond level,
/// the creature's own trophy at double size, so you can tell exactly what's nearby. A creature without a trophy keeps its dot.
/// </summary>
internal static class ScoutPins
{
    private const int DotSize = 32;
    private static readonly Color EnemyColour = new(0.9f, 0.18f, 0.12f);
    private static readonly Color AnimalColour = new(0.45f, 0.85f, 0.3f);

    /// <summary>The pin shown for each creature.</summary>
    private static readonly Dictionary<Character, Minimap.PinData> Pins = [];

    /// <summary>Each creature kind's trophy icon, by prefab name; null when it has none.</summary>
    private static readonly Dictionary<string, Sprite> Trophies = [];

    private static Sprite _enemyDot;
    private static Sprite _animalDot;

    /// <summary>
    /// Shows a pin where each of these creatures is now, as its trophy where the value is true, and takes away the
    /// pins of creatures no longer in the list.
    /// </summary>
    public static void Show(Dictionary<Character, bool> creatures)
    {
        Minimap minimap = Minimap.instance;
        Player player = Player.m_localPlayer;
        if (minimap == null || player == null)
        {
            return;
        }

        foreach (KeyValuePair<Character, bool> entry in creatures)
        {
            Character creature = entry.Key;
            if (!Pins.TryGetValue(creature, out Minimap.PinData pin))
            {
                pin = minimap.AddPin(creature.transform.position, Minimap.PinType.Icon3, "", save: false, isChecked: false);
                Pins[creature] = pin;
            }

            pin.m_pos = creature.transform.position;
            Sprite icon = Icon(player, creature, entry.Value);
            if (pin.m_icon != icon)
            {
                // The minimap only sets the sprite and size when it makes the pin's marker (and tints it white every
                // frame), so the marker is dropped for the next update to make again. Trophies show at double size.
                pin.m_icon = icon;
                pin.m_doubleSize = icon != _enemyDot && icon != _animalDot;
                minimap.DestroyPinMarker(pin);
            }
        }

        if (Pins.Count == creatures.Count)
        {
            return;
        }

        foreach (Character creature in new List<Character>(Pins.Keys))
        {
            if (creature == null || !creatures.ContainsKey(creature))
            {
                minimap.RemovePin(Pins[creature]);
                _ = Pins.Remove(creature);
            }
        }
    }

    private static Sprite Icon(Player player, Character creature, bool trophy)
    {
        if (trophy)
        {
            Sprite icon = Trophy(creature);
            if (icon != null)
            {
                return icon;
            }
        }

        bool enemy = creature.GetFaction() != Character.Faction.AnimalsVeg && BaseAI.IsEnemy(player, creature);
        return enemy ? _enemyDot ??= Dot(EnemyColour) : _animalDot ??= Dot(AnimalColour);
    }

    /// <summary>The icon of the trophy this kind of creature drops, if it drops one.</summary>
    private static Sprite Trophy(Character creature)
    {
        string name = Utils.GetPrefabName(creature.gameObject);
        if (Trophies.TryGetValue(name, out Sprite icon))
        {
            return icon;
        }

        icon = null;
        if (creature.TryGetComponent(out CharacterDrop drops))
        {
            foreach (CharacterDrop.Drop drop in drops.m_drops)
            {
                ItemDrop item = drop.m_prefab != null ? drop.m_prefab.GetComponent<ItemDrop>() : null;
                if (item != null && item.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy)
                {
                    icon = item.m_itemData.GetIcon();
                    break;
                }
            }
        }

        Trophies[name] = icon;
        return icon;
    }

    /// <summary>A round dot in this colour with a dark rim, drawn once.</summary>
    private static Sprite Dot(Color colour)
    {
        Texture2D texture = new(DotSize, DotSize, TextureFormat.RGBA32, mipChain: false) { filterMode = FilterMode.Bilinear };
        Color rim = colour * 0.35f;
        rim.a = 1f;
        const float centre = (DotSize - 1) / 2f;
        const float outer = DotSize / 2f * 0.62f;
        const float inner = outer - 2.5f;
        for (int y = 0; y < DotSize; y++)
        {
            for (int x = 0; x < DotSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(centre, centre));
                Color pixel = distance <= inner ? colour : rim;
                pixel.a = Mathf.Clamp01(outer - distance + 0.5f);
                texture.SetPixel(x, y, pixel);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, DotSize, DotSize), new Vector2(0.5f, 0.5f));
    }
}
