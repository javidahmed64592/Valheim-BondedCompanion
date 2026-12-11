using System.Collections.Generic;
using System.Globalization;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.UI;

/// <summary>
/// Lights up the local player's pets for a few seconds so they can find them: each loaded pet, their companion and
/// those at home, glows and gets a marker on the HUD, through walls, with its name and distance. Started with Shift+H
/// or <c>/companion find</c>. Only the player who asked sees it.
/// </summary>
internal static class PetFinder
{
    /// <summary>The rose of the mod's paw-and-heart glyph.</summary>
    internal static readonly Color Colour = new(0.95f, 0.6f, 0.66f);

    private const float Seconds = 10f;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private static readonly List<Character> Lit = [];
    private static readonly List<PetMarker> Markers = [];
    private static float _until;
    private static float _glowRefresh;

    public static void Show(Player player)
    {
        Stop();
        long me = player.GetPlayerID();
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            if (!character.IsPlayer() && !character.IsDead() && nview != null && nview.IsValid()
                && CompanionZdo.IsCompanion(nview.GetZDO()) && CompanionZdo.Owner(nview.GetZDO()) == me)
            {
                Lit.Add(character);
            }
        }

        if (Lit.Count == 0)
        {
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_find_none");
            return;
        }

        _until = Time.time + Seconds;
        _glowRefresh = 0f;
        player.Message(MessageHud.MessageType.TopLeft,
            Localization.instance.Localize("$bondedcompanion_find_showing", Lit.Count.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Each frame: keeps the pets glowing and their markers in place until the time is up.</summary>
    public static void Tick()
    {
        if (Lit.Count == 0)
        {
            return;
        }

        Player player = Player.m_localPlayer;
        Camera camera = Utils.GetMainCamera();
        if (player == null || camera == null || Time.time >= _until)
        {
            Stop();
            return;
        }

        // Gear such as a light or barding can change the renderers, so their list is refreshed now and then.
        _glowRefresh -= Time.deltaTime;
        bool refresh = _glowRefresh <= 0f;
        if (refresh)
        {
            _glowRefresh = 1f;
        }

        float pulse = Mathf.Lerp(0.3f, 0.7f, (Mathf.Sin(Time.time * 5f) + 1f) * 0.5f);
        Vector3 from = player.transform.position;
        for (int i = 0; i < Lit.Count; i++)
        {
            PetMarker marker = MarkerAt(i);
            Character pet = Lit[i];
            if (pet == null || pet.IsDead())
            {
                marker.Hide();
                continue;
            }

            MaterialMan.instance.SetValue(pet.gameObject, EmissionColor, Colour * pulse, refresh);
            Vector3 above = pet.GetTopPoint() + (Vector3.up * 0.5f);
            marker.Show(camera, above, pet.GetHoverName(), Vector3.Distance(from, pet.transform.position));
        }
    }

    public static void Stop()
    {
        if (MaterialMan.instance != null)
        {
            foreach (Character pet in Lit)
            {
                if (pet != null)
                {
                    MaterialMan.instance.ResetValue(pet.gameObject, EmissionColor);
                }
            }
        }

        foreach (PetMarker marker in Markers)
        {
            marker.Hide();
        }

        Lit.Clear();
    }

    private static PetMarker MarkerAt(int index)
    {
        while (Markers.Count <= index)
        {
            Markers.Add(new PetMarker());
        }

        return Markers[index];
    }
}
