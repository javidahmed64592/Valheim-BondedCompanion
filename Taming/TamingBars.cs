using System.Collections.Generic;
using System.Globalization;

using TMPro;

using UnityEngine;

namespace BondedCompanion.Taming;

/// <summary>
/// A bar above every animal being tamed nearby, showing how far along it is and why it's slow or stopped: hungry,
/// frightened, or helped by your pet. It's a copy of vanilla's creature bar, shown further away (you have to keep your
/// distance while taming) and without hovering, above vanilla's own bar when that shows too.
/// </summary>
internal static class TamingBars
{
    /// <summary>Further than this, no bar.</summary>
    private const float ShowDistance = 40f;

    /// <summary>The bar sits this far above the creature's head on screen, clear of vanilla's own bar.</summary>
    private const float ScreenOffset = 42f;

    private const float RescanInterval = 0.5f;

    private static readonly Color Tint = new(0.95f, 0.75f, 0.35f);

    private static readonly Dictionary<Tameable, Bar> Bars = [];
    private static readonly List<Tameable> Gone = [];
    private static float _nextScan;

    private sealed class Bar
    {
        public GameObject Gui;
        public GuiBar Fill;
        public TextMeshProUGUI Label;

        /// <summary>Just made: its label is written on the next frame rather than at the next rescan.</summary>
        public bool Fresh = true;
    }

    /// <summary>After vanilla's creature bars move, each frame: adds, updates, places and removes taming bars.</summary>
    public static void AfterEnemyHud(EnemyHud hud)
    {
        Player player = Player.m_localPlayer;
        Camera camera = Utils.GetMainCamera();
        if (player == null || camera == null || hud.m_baseHud == null)
        {
            Clear();
            return;
        }

        bool rescan = Time.time >= _nextScan;
        if (rescan)
        {
            _nextScan = Time.time + RescanInterval;
            Scan(hud, player);
        }

        foreach (KeyValuePair<Tameable, Bar> pair in Bars)
        {
            Tameable tameable = pair.Key;
            Bar bar = pair.Value;
            if (tameable == null || TameProgress.StateOf(tameable) == TameProgress.State.None
                || Vector3.Distance(tameable.transform.position, player.transform.position) > ShowDistance)
            {
                Gone.Add(tameable);
                continue;
            }

            Place(camera, tameable, bar);
            bar.Fill?.SetValue(TameProgress.Progress(tameable));
            if (rescan || bar.Fresh)
            {
                bar.Fresh = false;
                Refresh(tameable, bar);
            }
        }

        foreach (Tameable tameable in Gone)
        {
            Remove(tameable);
        }

        Gone.Clear();
    }

    private static void Scan(EnemyHud hud, Player player)
    {
        foreach (Character character in Character.GetAllCharacters())
        {
            if (character.IsPlayer() || character.IsTamed() || character.m_hideHud
                || !character.TryGetComponent(out Tameable tameable) || Bars.ContainsKey(tameable)
                || Vector3.Distance(character.transform.position, player.transform.position) > ShowDistance
                || TameProgress.StateOf(tameable) == TameProgress.State.None)
            {
                continue;
            }

            Bars[tameable] = Create(hud);
        }
    }

    private static Bar Create(EnemyHud hud)
    {
        GameObject gui = Object.Instantiate(hud.m_baseHud, hud.m_hudRoot.transform);
        gui.name = "BondedCompanion_TamingBar";
        foreach (string hidden in new[] { "level_2", "level_3", "Alerted", "Aware", "Health/health_fast", "Health/health_slow" })
        {
            Transform child = gui.transform.Find(hidden);
            if (child != null)
            {
                child.gameObject.SetActive(false);
            }
        }

        Transform fill = gui.transform.Find("Health/health_fast_friendly") ?? gui.transform.Find("Health/health_fast");
        Bar bar = new()
        {
            Gui = gui,
            Fill = fill != null ? fill.GetComponent<GuiBar>() : null,
            Label = gui.transform.Find("Name")?.GetComponent<TextMeshProUGUI>(),
        };
        if (bar.Label != null)
        {
            // One line above the bar: wrapped, the reasons would run down over it.
            bar.Label.textWrappingMode = TextWrappingModes.NoWrap;
            bar.Label.overflowMode = TextOverflowModes.Overflow;
        }

        if (bar.Fill != null)
        {
            bar.Fill.gameObject.SetActive(true);
            bar.Fill.SetColor(Tint);
        }

        gui.SetActive(true);
        return bar;
    }

    private static void Place(Camera camera, Tameable tameable, Bar bar)
    {
        Character character = tameable.m_character;
        Vector3 screen = camera.WorldToScreenPointScaled(character != null ? character.GetTopPoint() : tameable.transform.position);
        bool onScreen = screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
        bar.Gui.SetActive(onScreen);
        if (onScreen)
        {
            bar.Gui.transform.position = screen + (Vector3.up * ScreenOffset);
        }
    }

    /// <summary>The label: how far along, and why it's slow or stopped. Twice a second, as finding a helping pet costs.</summary>
    private static void Refresh(Tameable tameable, Bar bar)
    {
        float progress = TameProgress.Progress(tameable);
        if (bar.Label == null)
        {
            return;
        }

        TameProgress.State state = TameProgress.StateOf(tameable);
        string percent = Mathf.FloorToInt(progress * 100f).ToString(CultureInfo.InvariantCulture);
        string why = state switch
        {
            TameProgress.State.Hungry => " · <color=#ffb060>$bondedcompanion_taming_hungry</color>",
            TameProgress.State.Frightened => " · <color=#ff8080>$bondedcompanion_taming_frightened</color>",
            _ => "",
        };
        if (state != TameProgress.State.Frightened && TameProgress.PetHelps(tameable))
        {
            why += " · <color=#a0e0ff>$bondedcompanion_taming_pet_helps</color>";
        }

        bar.Label.text = Localization.instance.Localize("$bondedcompanion_taming " + percent + "%" + why);
    }

    private static void Remove(Tameable tameable)
    {
        if (Bars.TryGetValue(tameable, out Bar bar))
        {
            if (bar.Gui != null)
            {
                Object.Destroy(bar.Gui);
            }

            _ = Bars.Remove(tameable);
        }
    }

    private static void Clear()
    {
        foreach (Bar bar in Bars.Values)
        {
            if (bar.Gui != null)
            {
                Object.Destroy(bar.Gui);
            }
        }

        Bars.Clear();
    }
}
