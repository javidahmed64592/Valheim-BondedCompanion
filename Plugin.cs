using BepInEx;
using BepInEx.Logging;

using BondedCompanion.Behaviour;
using BondedCompanion.Care;
using BondedCompanion.Commands;
using BondedCompanion.Companion;
using BondedCompanion.Core;
using BondedCompanion.Patches;
using BondedCompanion.Prefabs;

using HarmonyLib;

using Jotunn.Managers;
using Jotunn.Utils;

namespace BondedCompanion;

/// <summary>
/// One animal companion per character. The player bonds with one of their tames; the companion is saved with the
/// character, so it comes along to every world and server. While its owner plays it keeps up with them, takes
/// commands, fights by the chosen combat mode and is injured instead of killed.
/// </summary>
[BepInPlugin(PluginGUID, PluginName, PluginVersion)]
[BepInDependency(Jotunn.Main.ModGuid)]
[NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
public class BondedCompanionPlugin : BaseUnityPlugin
{
    public const string PluginGUID = "javidahmed64592.bondedcompanion";
    public const string PluginName = "Bonded Companion";
    public const string PluginVersion = "0.2.0";

    internal static ManualLogSource _log;

    private Harmony _harmony;

    private void Awake()
    {
        _log = Logger;
        SlowCalls.BindConfig(Config);
        Bonding.BindConfig(Config);
        Taming.TameProgress.BindConfig(Config);
        CompanionKeeper.BindConfig(Config);
        Injury.BindConfig(Config);
        CompanionCommands.BindConfig(Config);
        Feeding.BindConfig(Config);
        Diet.BindConfig(Config);
        Resting.BindConfig(Config);
        Petting.BindConfig(Config);
        Bond.BindConfig(Config);
        Toughness.BindConfig(Config);
        Roles.RolePerks.BindConfig(Config);
        Roles.Pouch.BindConfig(Config);
        Roles.HomeJobs.BindConfig(Config);
        Gear.PetCharms.BindConfig(Config);
        Translations.Load();
        Petting.Register();
        Roles.RolePerks.Register();
        PrefabManager.OnVanillaPrefabsAvailable += BedPrefabs.Register;
        PrefabManager.OnVanillaPrefabsAvailable += GearPrefabs.Register;

        _harmony = new Harmony(PluginGUID);
        _ = SafePatcher.PatchAll(_harmony, Config, Logger);
        if (SafePatcher.IsOn(Features.SelectScreen))
        {
            MainMenu.MenuPreview.PrepareAssets();
        }

        ConfigReload.Watch(this, Logger);
    }

    private void OnDestroy()
    {
        ConfigReload.Stop();
        _harmony?.UnpatchSelf();
    }
}
