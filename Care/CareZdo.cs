using System;

namespace BondedCompanion.Care;

/// <summary>
/// The companion's care state in its network data: how well fed and rested it is, the boost from being petted, and
/// its bond. Timers are end times in ZNet time ticks, 0 when not active. Only the ZDO owner writes them.
/// </summary>
internal static class CareZdo
{
    private static readonly int WellFedUntilKey = "bondedcompanion_well_fed_until".GetStableHashCode();
    private static readonly int WellFedTierKey = "bondedcompanion_well_fed_tier".GetStableHashCode();
    private static readonly int RestedUntilKey = "bondedcompanion_rested_until".GetStableHashCode();
    private static readonly int RestProgressKey = "bondedcompanion_rest_progress".GetStableHashCode();
    private static readonly int ContentUntilKey = "bondedcompanion_content_until".GetStableHashCode();
    private static readonly int BondXpKey = "bondedcompanion_bond_xp".GetStableHashCode();

    /// <summary>The health factor last applied to the companion's maximum health.</summary>
    private static readonly int HealthFactorKey = "bondedcompanion_health_factor".GetStableHashCode();

    public static long WellFedUntil(ZDO zdo)
    {
        return zdo.GetLong(WellFedUntilKey);
    }

    /// <summary>The tier of the last food it ate while it's still well fed (1-3), otherwise 0.</summary>
    public static int WellFedTier(ZDO zdo)
    {
        return IsActive(zdo.GetLong(WellFedUntilKey)) ? zdo.GetInt(WellFedTierKey) : 0;
    }

    public static void SetWellFed(ZDO zdo, int tier, long until)
    {
        zdo.Set(WellFedTierKey, tier);
        zdo.Set(WellFedUntilKey, until);
    }

    public static long RestedUntil(ZDO zdo)
    {
        return zdo.GetLong(RestedUntilKey);
    }

    public static bool IsRested(ZDO zdo)
    {
        return IsActive(zdo.GetLong(RestedUntilKey));
    }

    public static void SetRestedUntil(ZDO zdo, long until)
    {
        zdo.Set(RestedUntilKey, until);
    }

    /// <summary>Seconds it has lain on its bed towards being rested.</summary>
    public static float RestProgress(ZDO zdo)
    {
        return zdo.GetFloat(RestProgressKey);
    }

    public static void SetRestProgress(ZDO zdo, float seconds)
    {
        zdo.Set(RestProgressKey, seconds);
    }

    public static long ContentUntil(ZDO zdo)
    {
        return zdo.GetLong(ContentUntilKey);
    }

    public static bool IsContent(ZDO zdo)
    {
        return IsActive(zdo.GetLong(ContentUntilKey));
    }

    public static void SetContentUntil(ZDO zdo, long until)
    {
        zdo.Set(ContentUntilKey, until);
    }

    public static float BondXp(ZDO zdo)
    {
        return zdo.GetFloat(BondXpKey);
    }

    public static void SetBondXp(ZDO zdo, float xp)
    {
        zdo.Set(BondXpKey, xp);
    }

    public static float HealthFactor(ZDO zdo)
    {
        return zdo.GetFloat(HealthFactorKey, 1f);
    }

    public static void SetHealthFactor(ZDO zdo, float factor)
    {
        zdo.Set(HealthFactorKey, factor);
    }

    /// <summary>Seconds left on a timer, 0 when it isn't running.</summary>
    public static float SecondsLeft(long until)
    {
        return until == 0L ? 0f : Math.Max(0f, (float)(new DateTime(until) - ZNet.instance.GetTime()).TotalSeconds);
    }

    /// <summary>The end time for a timer with this many seconds left, 0 for none.</summary>
    public static long Until(float secondsLeft)
    {
        return secondsLeft <= 0f ? 0L : ZNet.instance.GetTime().AddSeconds(secondsLeft).Ticks;
    }

    /// <summary>Turns the companion's care back to nothing, when it's released.</summary>
    public static void Clear(ZDO zdo)
    {
        SetWellFed(zdo, 0, 0L);
        SetRestedUntil(zdo, 0L);
        SetRestProgress(zdo, 0f);
        SetContentUntil(zdo, 0L);
        SetBondXp(zdo, 0f);
    }

    private static bool IsActive(long until)
    {
        return until != 0L && ZNet.instance != null && ZNet.instance.GetTime().Ticks < until;
    }
}
