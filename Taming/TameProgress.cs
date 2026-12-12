using BepInEx.Configuration;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Taming;

/// <summary>
/// Taming a wild animal. Vanilla counts its 30 minutes only while the animal is fed and calm, and stops dead whenever
/// it's hungry, so running out of food easily doubles the time. Here a hungry animal that has eaten at least once
/// keeps taming at half speed, and a follower of the same kind nearby calms it, taming twice as fast, as vanilla's
/// taming-boost mead does. A frightened animal still stops.
/// </summary>
internal static class TameProgress
{
    /// <summary>How often vanilla's taming ticks, in seconds of taming each.</summary>
    private const float TickSeconds = 3f;

    private static ConfigEntry<float> _hungrySpeed;
    private static ConfigEntry<float> _petHelpSpeed;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _hungrySpeed = config.Bind("Taming", "Hungry Speed", 0.5f,
            new ConfigDescription("How fast taming goes on while the animal is hungry, once it has eaten at least once (vanilla stops: 0). (Synced with server)",
                new AcceptableValueRange<float>(0f, 1f), synced));
        _petHelpSpeed = config.Bind("Taming", "Pet Helps Speed", 2f,
            new ConfigDescription("How much faster taming goes while a follower of the same kind is near the animal. (Synced with server)",
                new AcceptableValueRange<float>(1f, 5f), synced));
    }

    /// <summary>What's happening to an animal's taming right now.</summary>
    public enum State
    {
        /// <summary>Not being tamed: tame already, or never fed.</summary>
        None = 0,
        Calm = 1,
        Hungry = 2,
        Frightened = 3,
    }

    public static State StateOf(Tameable tameable)
    {
        if (tameable.IsTamed() || tameable.m_nview == null || !tameable.m_nview.IsValid() || !HasEaten(tameable))
        {
            return State.None;
        }

        bool frightened = tameable.m_monsterAI != null && tameable.m_monsterAI.IsAlerted();
        return (frightened, tameable.IsHungry()) switch
        {
            (true, _) => State.Frightened,
            (false, true) => State.Hungry,
            _ => State.Calm,
        };
    }

    /// <summary>How fast taming goes now, against vanilla's fed and calm speed; 0 when it's stopped.</summary>
    public static float Speed(Tameable tameable, State state)
    {
        float speed = state switch
        {
            State.Calm => 1f,
            State.Hungry => _hungrySpeed.Value,
            _ => 0f,
        };
        return speed > 0f && PetHelps(tameable) ? speed * _petHelpSpeed.Value : speed;
    }

    /// <summary>Whether a follower of the same kind is near enough to calm the animal.</summary>
    public static bool PetHelps(Tameable tameable)
    {
        string species = Utils.GetPrefabName(tameable.gameObject);
        float range = tameable.m_tamingSpeedMultiplierRange;
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            if (zdo != null && CompanionZdo.IsCompanion(zdo) && !CompanionZdo.IsHome(zdo)
                && Utils.GetPrefabName(character.gameObject) == species
                && Vector3.Distance(character.transform.position, tameable.transform.position) <= range)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How far along the taming is, from 0 to 1.</summary>
    public static float Progress(Tameable tameable)
    {
        return tameable.GetTameness() / 100f;
    }

    /// <summary>
    /// In place of vanilla's taming tick, on the animal's owner. Returns false to skip vanilla.
    /// </summary>
    public static bool BeforeTamingUpdate(Tameable tameable)
    {
        ZNetView nview = tameable.m_nview;
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || tameable.IsTamed() || tameable.m_monsterAI == null)
        {
            return false;
        }

        float speed = Speed(tameable, StateOf(tameable));
        if (speed <= 0f)
        {
            return false;
        }

        tameable.m_monsterAI.SetDespawnInDay(despawn: false);
        tameable.m_monsterAI.SetEventCreature(despawn: false);
        tameable.DecreaseRemainingTime(TickSeconds * speed);
        if (tameable.GetRemainingTime() <= 0f)
        {
            tameable.Tame();
        }
        else
        {
            _ = tameable.m_sootheEffect.Create(tameable.transform.position, tameable.transform.rotation);
        }

        return false;
    }

    /// <summary>Whether the animal has eaten since it was born: vanilla's feeding clock is still unset otherwise.</summary>
    private static bool HasEaten(Tameable tameable)
    {
        return tameable.m_nview.GetZDO().GetLong(ZDOVars.s_tameLastFeeding, 0L) != 0L;
    }
}
