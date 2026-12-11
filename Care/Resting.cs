using BepInEx.Configuration;

using BondedCompanion.Companion;

namespace BondedCompanion.Care;

/// <summary>
/// Resting: a companion told to stay on a sheltered bed made for its kind lies there, and after a while is rested,
/// for longer the more comfortable the spot, as the player's Rested is. Rested, it hits harder and takes less damage.
/// </summary>
internal static class Resting
{
    private static ConfigEntry<float> _restSeconds;
    private static ConfigEntry<float> _baseMinutes;
    private static ConfigEntry<float> _minutesPerComfort;
    private static ConfigEntry<float> _damageBonus;
    private static ConfigEntry<float> _protection;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _restSeconds = config.Bind("Care", "Rest Seconds", 30f,
            new ConfigDescription("How long the companion lies on its bed before it's rested. (Synced with server)",
                new AcceptableValueRange<float>(5f, 300f), synced));
        _baseMinutes = config.Bind("Care", "Rested Minutes", 5f,
            new ConfigDescription("How long being rested lasts, before comfort. (Synced with server)",
                new AcceptableValueRange<float>(1f, 60f), synced));
        _minutesPerComfort = config.Bind("Care", "Rested Minutes Per Comfort", 1f,
            new ConfigDescription("Extra minutes of rest for each comfort level around the bed, counted as for the player. (Synced with server)",
                new AcceptableValueRange<float>(0f, 10f), synced));
        _damageBonus = config.Bind("Care", "Rested Damage", 0.15f,
            new ConfigDescription("Extra damage while rested. (Synced with server)", new AcceptableValueRange<float>(0f, 1f), synced));
        _protection = config.Bind("Care", "Rested Protection", 0.15f,
            new ConfigDescription("Less damage taken while rested. (Synced with server)", new AcceptableValueRange<float>(0f, 0.9f), synced));
    }

    public static float DamageFactor(bool rested)
    {
        return rested ? 1f + _damageBonus.Value : 1f;
    }

    public static float DamageTakenFactor(bool rested)
    {
        return rested ? 1f - _protection.Value : 1f;
    }

    /// <summary>
    /// Each care tick on the simulating client: rests the companion while it's staying on a sheltered bed of its
    /// kind. Returns whether it's resting now.
    /// </summary>
    public static bool Update(MonsterAI ai, ZDO zdo, float seconds)
    {
        CompanionBed bed = CompanionZdo.IsInjured(zdo) || CompanionZdo.Order(zdo) == CompanionOrder.Follow || ai.m_targetCreature != null
            ? null
            : CompanionBed.Under(ai.transform.position, Utils.GetPrefabName(ai.gameObject));
        if (bed == null || !bed.IsSheltered())
        {
            if (CareZdo.RestProgress(zdo) > 0f)
            {
                CareZdo.SetRestProgress(zdo, 0f);
            }

            return false;
        }

        float progress = CareZdo.RestProgress(zdo) + seconds;
        if (progress < _restSeconds.Value)
        {
            CareZdo.SetRestProgress(zdo, progress);
            return true;
        }

        // Rested, and kept topped up for as long as it lies there.
        CareZdo.SetRestProgress(zdo, _restSeconds.Value);
        MakeRested(zdo, bed);
        return true;
    }

    /// <summary>Makes the companion rested from <paramref name="bed"/>, for as long as the comfort around it allows.</summary>
    public static void MakeRested(ZDO zdo, CompanionBed bed)
    {
        int comfort = SE_Rested.CalculateComfortLevel(true, bed.transform.position);
        float minutes = _baseMinutes.Value + (comfort * _minutesPerComfort.Value);
        if (!CareZdo.IsRested(zdo))
        {
            Bond.AddXp(zdo, Bond.RestXp);
        }

        CareZdo.SetRestedUntil(zdo, CareZdo.Until(minutes * 60f));
    }

    /// <summary>The nearest bed for the companion's kind, for sending it there.</summary>
    public static CompanionBed FindBed(ZDO zdo, UnityEngine.Vector3 near, float range)
    {
        UnityEngine.GameObject prefab = ZNetScene.instance.GetPrefab(zdo.GetPrefab());
        return prefab == null ? null : CompanionBed.Nearest(near, prefab.name, range);
    }
}
