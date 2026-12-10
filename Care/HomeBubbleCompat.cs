using System;
using System.Reflection;

using BepInEx.Bootstrap;
using BepInEx.Configuration;

using HarmonyLib;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// HomeBubble, when installed, holds the player's food and Rested timers inside its bubble so they can get ready at
/// home and leave in their own time. The companion's care timers are held the same way, read through reflection so
/// HomeBubble stays optional.
/// </summary>
internal static class HomeBubbleCompat
{
    private const string Guid = "javidahmed64592.homebubble";

    private static bool _looked;
    private static MethodInfo _findBubbleInside;
    private static ConfigEntry<bool> _pauseTimers;

    public static bool PausesTimersAt(Vector3 position)
    {
        if (!_looked)
        {
            _looked = true;
            Find();
        }

        return _findBubbleInside != null
            && (_pauseTimers == null || _pauseTimers.Value)
            && _findBubbleInside.Invoke(null, [position]) != null;
    }

    private static void Find()
    {
        if (!Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) || info.Instance == null)
        {
            return;
        }

        Assembly assembly = info.Instance.GetType().Assembly;
        try
        {
            _findBubbleInside = AccessTools.Method(assembly.GetType("HomeBubble.Bubble.HomeBubbleZone"), "FindBubbleInside", [typeof(Vector3)]);
            _pauseTimers = AccessTools.Field(assembly.GetType("HomeBubble.BubbleConfig"), "PauseTimers")?.GetValue(null) as ConfigEntry<bool>;
        }
        catch (Exception e)
        {
            BondedCompanionPlugin._log.LogWarning($"Couldn't read HomeBubble's bubbles, so they won't hold your companion's care: {e.Message}");
            _findBubbleInside = null;
        }
    }
}
