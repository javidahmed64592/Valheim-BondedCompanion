using System;
using System.Collections.Generic;
using System.Diagnostics;

using BepInEx.Configuration;

namespace BondedCompanion.Core;

/// <summary>
/// For finding frame drops (the [Debug] Log Slow Updates setting): times the mod's work that runs every frame or on a
/// timer, and logs any call slower than <see cref="SlowMs"/> and every frame slower than <see cref="HitchMs"/>, with
/// how much of that frame was this mod's and whether the garbage collector ran. Costs next to nothing while off.
/// </summary>
internal static class SlowCalls
{
    private const double SlowMs = 2.0;
    private const float HitchMs = 50f;

    /// <summary>Slow calls of the same name are summed up at most this often, so the log stays readable.</summary>
    private const float ReportSeconds = 10f;

    private static ConfigEntry<bool> _enabled;

    private static readonly Dictionary<string, Tally> Tallies = [];
    private static readonly Dictionary<string, double> FrameTotals = [];
    private static double _frameMs;
    private static int _gcCount;
    private static float _nextReport;

    public static bool Enabled => _enabled != null && _enabled.Value;

    public static void BindConfig(ConfigFile config)
    {
        _enabled = config.Bind("Debug", "Log Slow Updates", false,
            "For finding frame drops: logs the mod's calls slower than 2 ms and frames slower than 50 ms, with how much of each was this mod's.");
    }

    /// <summary>Starts timing a call; dispose the result when it ends.</summary>
    public static Timer Time(string name)
    {
        return new Timer(Enabled ? name : null);
    }

    /// <summary>Once a frame, from the local player's update: logs the previous frame if it was a hitch.</summary>
    public static void EndFrame()
    {
        if (!Enabled)
        {
            return;
        }

        int gcCount = GC.CollectionCount(0);
        float frameMs = UnityEngine.Time.unscaledDeltaTime * 1000f;
        if (frameMs > HitchMs)
        {
            string ours = FrameTotals.Count == 0 ? "none" : string.Join(", ", Describe(FrameTotals));
            BondedCompanionPlugin._log.LogWarning($"Frame hitch: {frameMs:0} ms; this mod {_frameMs:0.0} ms ({ours})"
                + (gcCount != _gcCount ? "; garbage collection ran" : ""));
        }

        _gcCount = gcCount;
        _frameMs = 0.0;
        FrameTotals.Clear();

        if (UnityEngine.Time.time >= _nextReport)
        {
            _nextReport = UnityEngine.Time.time + ReportSeconds;
            foreach (KeyValuePair<string, Tally> pair in Tallies)
            {
                Tally tally = pair.Value;
                BondedCompanionPlugin._log.LogWarning(
                    $"Slow: {pair.Key} took over {SlowMs} ms {tally.Count} times in {ReportSeconds} s (worst {tally.WorstMs:0.0} ms)");
            }

            Tallies.Clear();
        }
    }

    private static IEnumerable<string> Describe(Dictionary<string, double> totals)
    {
        foreach (KeyValuePair<string, double> pair in totals)
        {
            if (pair.Value >= 0.5)
            {
                yield return $"{pair.Key} {pair.Value:0.0}";
            }
        }
    }

    private static void Record(string name, double ms)
    {
        _frameMs += ms;
        FrameTotals[name] = (FrameTotals.TryGetValue(name, out double total) ? total : 0.0) + ms;
        if (ms < SlowMs)
        {
            return;
        }

        Tally tally = Tallies.TryGetValue(name, out Tally old) ? old : default;
        tally.Count++;
        tally.WorstMs = Math.Max(tally.WorstMs, ms);
        Tallies[name] = tally;
    }

    private struct Tally
    {
        public int Count;
        public double WorstMs;
    }

    /// <summary>Times one call, from its creation until it's disposed.</summary>
    public readonly struct Timer(string name) : IDisposable
    {
        private readonly string _name = name;
        private readonly long _start = name != null ? Stopwatch.GetTimestamp() : 0L;

        public void Dispose()
        {
            if (_name != null)
            {
                Record(_name, (Stopwatch.GetTimestamp() - _start) * 1000.0 / Stopwatch.Frequency);
            }
        }
    }
}
