using BondedCompanion.Care;
using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.UI;

/// <summary>
/// A thin bar under the health bar above each of your pets, showing how far its bond is from the next level. It's
/// part of vanilla's creature bar, so it shows when that does (when you look at the pet, or while you ride it).
/// </summary>
internal static class BondBars
{
    private const string BarName = "BondedCompanion_Bond";
    private const float Gap = 3f;
    private const float BarHeight = 3f;

    public static void AfterEnemyHud(EnemyHud hud)
    {
        Player player = Player.m_localPlayer;
        if (player == null)
        {
            return;
        }

        long me = player.GetPlayerID();
        foreach (EnemyHud.HudData data in hud.m_huds.Values)
        {
            if (data.m_gui == null || !data.m_gui.activeSelf || data.m_isMount || data.m_character == null)
            {
                continue;
            }

            ZNetView nview = data.m_character.m_nview;
            ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            if (zdo == null || !CompanionZdo.IsCompanion(zdo) || CompanionZdo.Owner(zdo) != me)
            {
                continue;
            }

            GuiBar bar = Find(data.m_gui.transform) ?? Create(data.m_gui.transform);
            bar?.SetValue(Bond.LevelProgress(zdo));
        }
    }

    private static GuiBar Find(Transform gui)
    {
        Transform bar = gui.Find(BarName + "/fill");
        return bar != null ? bar.GetComponent<GuiBar>() : null;
    }

    /// <summary>A copy of the health bar, without its red and slow parts, set just under it.</summary>
    private static GuiBar Create(Transform gui)
    {
        if (gui.Find("Health") is not RectTransform health)
        {
            return null;
        }

        RectTransform copy = Object.Instantiate(health, gui);
        copy.name = BarName;
        copy.anchoredPosition = health.anchoredPosition - new Vector2(0f, (health.sizeDelta.y / 2f) + Gap + (BarHeight / 2f));
        copy.sizeDelta = new Vector2(health.sizeDelta.x, BarHeight);
        foreach (string unused in new[] { "health_slow", "health_fast", "HealthText" })
        {
            Transform child = copy.Find(unused);
            if (child != null)
            {
                Object.Destroy(child.gameObject);
            }
        }

        Transform fill = copy.Find("health_fast_friendly");
        if (fill == null || !fill.TryGetComponent(out GuiBar bar))
        {
            Object.Destroy(copy.gameObject);
            return null;
        }

        fill.name = "fill";
        fill.gameObject.SetActive(true);
        if (bar.m_bar != null)
        {
            bar.m_bar.sizeDelta = new Vector2(bar.m_bar.sizeDelta.x, BarHeight);
        }

        // The copy took the health bar's current, drained width as its full width.
        bar.SetWidth(copy.sizeDelta.x);
        bar.SetColor(ScreenParts.BondColour);
        return bar;
    }
}
