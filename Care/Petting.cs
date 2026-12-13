using System.IO;
using System.Reflection;

using BepInEx.Configuration;

using BondedCompanion.Companion;

using Jotunn.Entities;
using Jotunn.Managers;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// Petting one of your own pets comforts you both: you get faster stamina regeneration for a while, and it heals
/// faster. Each pet can be comforted again once its comfort has worn off, so it's a habit, not something to spam;
/// petting several pets keeps your own comfort going as long as the longest of theirs.
/// </summary>
internal static class Petting
{
    private const string EffectName = "SE_BondedCompanion_Comfort";

    /// <summary>
    /// ImageConversion.LoadImage's other overload takes a ReadOnlySpan, which net472's reference assemblies lack, so
    /// the byte[] overload is called through reflection (as in HalfBeam's IconLoader).
    /// </summary>
    private static readonly MethodInfo LoadImageMethod = typeof(ImageConversion).GetMethod(
        "LoadImage", [typeof(Texture2D), typeof(byte[])]);

    private static readonly int EffectHash = EffectName.GetStableHashCode();

    private static ConfigEntry<float> _minutes;
    private static ConfigEntry<float> _minutesPerLevel;
    private static ConfigEntry<float> _staminaRegen;

    public static void BindConfig(ConfigFile config)
    {
        ConfigurationManagerAttributes synced = new() { IsAdminOnly = true };
        _minutes = config.Bind("Care", "Petting Minutes", 5f,
            new ConfigDescription("How long petting your companion comforts you both at bond level 1; you can comfort each other again once it's over. (Synced with server)",
                new AcceptableValueRange<float>(1f, 60f), synced));
        _minutesPerLevel = config.Bind("Care", "Petting Minutes Per Level", 2f,
            new ConfigDescription("How many minutes longer petting comforts you both for each bond level above 1. (Synced with server)",
                new AcceptableValueRange<float>(0f, 10f), synced));
        _staminaRegen = config.Bind("Care", "Petting Stamina Regen", 0.1f,
            new ConfigDescription("Extra stamina regeneration while comforted at bond level 1; it grows with the bond. (Synced with server)",
                new AcceptableValueRange<float>(0f, 1f), synced));
    }

    /// <summary>How long petting comforts you both at a bond level, in seconds.</summary>
    public static float ComfortSeconds(int level)
    {
        return (_minutes.Value + (_minutesPerLevel.Value * Mathf.Max(0, level - 1))) * 60f;
    }

    /// <summary>Registers the player's status effect. Called from the plugin's Awake.</summary>
    public static void Register()
    {
        SE_Stats effect = ScriptableObject.CreateInstance<SE_Stats>();
        effect.name = EffectName;
        effect.m_name = "$bondedcompanion_se_comfort";
        effect.m_tooltip = "$bondedcompanion_se_comfort_tooltip";
        effect.m_startMessageType = MessageHud.MessageType.TopLeft;
        effect.m_startMessage = "$bondedcompanion_se_comfort_start";
        effect.m_icon = LoadIcon();
        effect.m_ttl = 300f;
        effect.m_staminaRegenMultiplier = 1.1f;
        _ = ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(effect, fixReference: false));
    }

    /// <summary>When a player pets one of their pets that isn't comforted already: comforts both.</summary>
    public static void OnPetted(Tameable tameable, Humanoid user)
    {
        ZNetView nview = tameable.m_nview;
        if (user is not Player player || player != Player.m_localPlayer || nview == null || !nview.IsValid())
        {
            return;
        }

        ZDO zdo = nview.GetZDO();
        if (!CompanionZdo.IsCompanion(zdo) || CompanionZdo.Owner(zdo) != player.GetPlayerID() || CareZdo.IsContent(zdo))
        {
            return;
        }

        int level = Bond.Level(zdo);
        float seconds = ComfortSeconds(level);
        float regen = 1f + (_staminaRegen.Value * Bond.BuffScale(level));

        // Already comforted by another pet: keep whichever lasts longer and the stronger regeneration.
        StatusEffect current = player.GetSEMan().GetStatusEffect(EffectHash);
        float left = current != null ? current.GetRemaningTime() : 0f;
        float oldRegen = current is SE_Stats old ? old.m_staminaRegenMultiplier : 1f;
        // AddStatusEffect returns null when the effect is already there (after resetting its time), so that one is changed.
        current?.ResetTime();
        StatusEffect effect = current ?? player.GetSEMan().AddStatusEffect(EffectHash, resetTime: true);
        if (effect is SE_Stats stats)
        {
            stats.m_ttl = Mathf.Max(seconds, left);
            stats.m_staminaRegenMultiplier = Mathf.Max(regen, oldRegen);
        }

        nview.ClaimOwnership();
        CareZdo.SetContentUntil(zdo, CareZdo.Until(seconds));
        Bond.AddXp(zdo, Bond.PetXp);
    }

    /// <summary>
    /// After a status effect's timer moved on: inside a HomeBubble that pauses timers, the Comforted effect is held
    /// like the player's food and Rested.
    /// </summary>
    public static void AfterUpdateEffect(StatusEffect effect, float dt)
    {
        if (effect.NameHash() == EffectHash && effect.m_character is Player player
            && HomeBubbleCompat.PausesTimersAt(player.transform.position))
        {
            effect.m_time = Mathf.Max(0f, effect.m_time - dt);
        }
    }

    private static Sprite LoadIcon()
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BondedCompanion.Icons.comfort.png");
        if (stream == null || LoadImageMethod == null)
        {
            return null;
        }

        using MemoryStream memory = new();
        stream.CopyTo(memory);
        Texture2D texture = new(2, 2, TextureFormat.RGBA32, false) { name = "bondedcompanion_comfort" };
        return (bool)LoadImageMethod.Invoke(null, [texture, memory.ToArray()])
            ? Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f))
            : null;
    }
}
