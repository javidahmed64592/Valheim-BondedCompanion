using System.Collections.Generic;

using BepInEx;
using BepInEx.Configuration;

using BondedCompanion.Care;
using BondedCompanion.Companion;
using BondedCompanion.Core;

using UnityEngine;

namespace BondedCompanion.Commands;

/// <summary>
/// Telling the companion what to do, by key or by chat command (/companion or /pet), so players without a free key can
/// still use every command.
/// </summary>
internal static class CompanionCommands
{
    /// <summary>The furthest point the companion can be sent to guard.</summary>
    private const float GuardRange = 60f;

    /// <summary>How far from the player /companion rest looks for a bed.</summary>
    private const float BedRange = 60f;

    /// <summary>How long a first /companion release waits for the second one that confirms it.</summary>
    private const float ReleaseConfirmSeconds = 10f;

    /// <summary>How long the bond key is held on one of your pets to release it.</summary>
    public const float HoldSeconds = 2f;

    private static readonly List<string> Options =
        ["follow", "stay", "guard", "rest", "passive", "defensive", "offensive", "mode", "status", "bond", "release", "screen", "find"];
    private static KeyBinding _followKey;
    private static KeyBinding _guardKey;
    private static KeyBinding _combatKey;

    private static float _releaseAskedAt = float.MinValue;

    /// <summary>The pet the bond key went down on, while it's held; a tap acts on release, a long hold releases it.</summary>
    private static Tameable _held;
    private static float _heldSince;
    private static int _aimMask;

    public static KeyBinding BondKey { get; private set; }

    public static KeyBinding ScreenKey { get; private set; }

    public static KeyBinding FindKey { get; private set; }

    public static void BindConfig(ConfigFile config)
    {
        BondKey = KeyBinding.Bind(config, "Keybinds", "Bond", KeyCode.H, KeyModifier.None,
            "While looking at one of your tames, makes it your companion; while looking at one of your pets at home, takes it along. Your follower stays at home at your nearest bed for it.");
        _followKey = KeyBinding.Bind(config, "Keybinds", "Follow Or Stay", KeyCode.H, KeyModifier.None,
            "Tells your companion to follow you, or to stay where it is.");
        _guardKey = KeyBinding.Bind(config, "Keybinds", "Guard", KeyCode.H, KeyModifier.Alt,
            "Sends your companion to guard the spot you're looking at.");
        _combatKey = KeyBinding.Bind(config, "Keybinds", "Combat Mode", KeyCode.U, KeyModifier.None,
            "Changes when your companion fights: passive, defensive or offensive.");
        ScreenKey = KeyBinding.Bind(config, "Keybinds", "Pet Screen", KeyCode.U, KeyModifier.Alt,
            "Opens the pet screen for your companion: its stats, gear and name. Alt+E on any of your pets opens it for that pet.");
        FindKey = KeyBinding.Bind(config, "Keybinds", "Find Pets", KeyCode.H, KeyModifier.Shift,
            "Highlights your pets nearby for a few seconds, through walls, with their name and distance.");
    }

    /// <summary>Each frame for the local player: reads the keys.</summary>
    public static void Update(Player player)
    {
        if (_held != null && UpdateHold(player))
        {
            return;
        }

        if (!player.TakeInput())
        {
            return;
        }

        if (FindKey.IsDown())
        {
            UI.PetFinder.Show(player);
            return;
        }

        if (BondKey.IsDown())
        {
            Tameable tameable = Bonding.Bondable(player);
            if (tameable != null)
            {
                Bonding.Bond(player, tameable);
                return;
            }

            // On one of your own pets the key waits: a tap does what it always did, a long hold releases the pet.
            Tameable pet = Bonding.OwnPet(player);
            if (pet != null)
            {
                _held = pet;
                _heldSince = Time.time;
                return;
            }
        }

        if (_guardKey.IsDown())
        {
            Guard(player);
        }
        else if (_followKey.IsDown())
        {
            ToggleFollow(player);
        }

        if (_combatKey.IsDown())
        {
            SetCombat(player, null);
        }

        if (ScreenKey.IsDown() && !UI.PetScreen.Visible)
        {
            OpenScreen(player);
        }
    }

    /// <summary>
    /// While the bond key is held on one of the player's pets: let go early, it's a tap (take a pet at home along, or
    /// tell the companion to follow or stay); held long enough, it releases the pet. Returns true while still held.
    /// </summary>
    private static bool UpdateHold(Player player)
    {
        Tameable pet = _held;
        bool alive = pet != null && pet.m_nview != null && pet.m_nview.IsValid() && Bonding.IsOwnPet(player, pet.m_nview.GetZDO());
        bool held = BondKey.Key != KeyCode.None && UnityInput.Current.GetKey(BondKey.Key);
        if (!alive || !player.TakeInput())
        {
            // Gone, or a menu or chat opened while holding: nothing happens.
            _held = null;
            return held;
        }

        if (held && Time.time - _heldSince < HoldSeconds)
        {
            return true;
        }

        _held = null;
        if (held)
        {
            _releaseAskedAt = float.MinValue;
            Bonding.ReleaseOrSendHome(player, pet.m_nview);
            return true;
        }

        if (CompanionZdo.IsHome(pet.m_nview.GetZDO()))
        {
            Bonding.TakeAlong(player, pet);
        }
        else if (_followKey.Key == BondKey.Key && _followKey.Modifier == BondKey.Modifier)
        {
            ToggleFollow(player);
        }

        return false;
    }

    /// <summary>How long the bond key has been held on this pet, from 0 to 1; 0 when it isn't.</summary>
    public static float HoldProgress(Tameable pet)
    {
        return _held != null && _held == pet ? Mathf.Clamp01((Time.time - _heldSince) / HoldSeconds) : 0f;
    }

    /// <summary>Adds the chat commands; called once the game has set up its own.</summary>
    public static void RegisterChatCommands()
    {
        const string help = "[follow|stay|guard|rest|passive|defensive|offensive|status|bond|release|screen|find] commands your companion";
        _ = new Terminal.ConsoleCommand("companion", help, Run, optionsFetcher: () => Options);
        _ = new Terminal.ConsoleCommand("pet", help, Run, optionsFetcher: () => Options);
        _ = new Terminal.ConsoleCommand("companion_bond", "[level] Sets your companion's bond level, for testing. Needs devcommands.",
            SetBond, isCheat: true);
    }

    /// <summary>Testing aid: sets the companion's bond to the start of a level.</summary>
    private static void SetBond(Terminal.ConsoleEventArgs args)
    {
        ZDO zdo = CompanionKeeper.Current();
        if (zdo == null)
        {
            args.Context.AddString("You have no companion with you.");
            return;
        }

        if (args.Length < 2 || !int.TryParse(args[1], out int level) || level < 0)
        {
            args.Context.AddString($"Bond level {Bond.Level(zdo)}. Usage: companion_bond <level>");
            return;
        }

        CompanionKeeper.TakeOwnership(zdo);
        CareZdo.SetBondXp(zdo, Bond.XpForLevel(level));
        args.Context.AddString($"Bond level {Bond.Level(zdo)}.");
    }

    private static void Run(Terminal.ConsoleEventArgs args)
    {
        Player player = Player.m_localPlayer;
        if (player == null)
        {
            return;
        }

        string command = args.Length > 1 ? args[1].ToLowerInvariant() : "status";
        if (command != "release")
        {
            _releaseAskedAt = float.MinValue;
        }

        switch (command)
        {
            case "follow":
                SetOrder(player, CompanionOrder.Follow);
                break;
            case "stay":
                SetOrder(player, CompanionOrder.Stay);
                break;
            case "guard":
                Guard(player);
                break;
            case "rest":
                Rest(player);
                break;
            case "passive":
                SetCombat(player, CombatMode.Passive);
                break;
            case "defensive":
                SetCombat(player, CombatMode.Defensive);
                break;
            case "offensive":
                SetCombat(player, CombatMode.Offensive);
                break;
            case "mode":
                SetCombat(player, null);
                break;
            case "bond":
                BondLookedAt(player);
                break;
            case "release":
                Release(player);
                break;
            case "screen":
                OpenScreen(player);
                break;
            case "find":
                UI.PetFinder.Show(player);
                break;
            default:
                Status(player);
                break;
        }
    }

    /// <summary>Opens the pet screen for the follower.</summary>
    private static void OpenScreen(Player player)
    {
        ZDO zdo = Companion(player);
        if (zdo != null)
        {
            UI.PetScreen.Open(zdo);
        }
    }

    private static void ToggleFollow(Player player)
    {
        ZDO zdo = Companion(player);
        if (zdo != null)
        {
            SetOrder(player, CompanionZdo.Order(zdo) == CompanionOrder.Follow ? CompanionOrder.Stay : CompanionOrder.Follow);
        }
    }

    /// <summary>Follow, or stay where it is now.</summary>
    private static void SetOrder(Player player, CompanionOrder order)
    {
        ZDO zdo = Companion(player);
        if (zdo == null)
        {
            return;
        }

        GameObject instance = CompanionKeeper.CurrentInstance();
        Vector3 here = instance != null ? instance.transform.position : zdo.GetPosition();
        Order(player, zdo, order, here);
    }

    private static void Guard(Player player)
    {
        ZDO zdo = Companion(player);
        if (zdo == null)
        {
            return;
        }

        if (!AimPoint(player, out Vector3 point))
        {
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_guard_nowhere");
            return;
        }

        // Aimed at a bed of its kind that it may use: it goes to that bed, as with /companion rest.
        GameObject prefab = ZNetScene.instance.GetPrefab(zdo.GetPrefab());
        CompanionBed bed = prefab != null ? CompanionBed.Under(point, prefab.name) : null;
        long claimedBy = bed != null ? bed.ClaimedBy : 0L;
        if (bed != null && (claimedBy == 0L || claimedBy == CompanionZdo.Owner(zdo)) && !bed.IsInUse(zdo))
        {
            Order(player, zdo, CompanionOrder.Stay, bed.transform.position);
            CompanionZdo.SetBed(zdo, bed.transform.position);
            return;
        }

        Order(player, zdo, CompanionOrder.Guard, point);
    }

    /// <summary>Sends the companion to lie on the nearest bed for its kind, to rest.</summary>
    private static void Rest(Player player)
    {
        ZDO zdo = Companion(player);
        if (zdo == null)
        {
            return;
        }

        CompanionBed bed = CompanionBed.FindFree(zdo, player.transform.position, BedRange, sheltered: true);
        if (bed == null)
        {
            player.Message(MessageHud.MessageType.Center,
                CompanionBed.FindFree(zdo, player.transform.position, BedRange, sheltered: false) != null
                    ? "$bondedcompanion_rest_no_roof"
                    : "$bondedcompanion_rest_no_bed");
            return;
        }

        Order(player, zdo, CompanionOrder.Stay, bed.transform.position);
        CompanionZdo.SetBed(zdo, bed.transform.position);
    }

    private static void Order(Player player, ZDO zdo, CompanionOrder order, Vector3 point)
    {
        CompanionKeeper.TakeOwnership(zdo);
        CompanionZdo.SetOrder(zdo, order, point);
        string message = CompanionZdo.IsInjured(zdo) && order != CompanionOrder.Follow
            ? "$bondedcompanion_injured_follows"
            : CompanionText.Order(order);
        player.Message(MessageHud.MessageType.TopLeft,
            Localization.instance.Localize("$bondedcompanion_said", CompanionText.Name(zdo, null), Localization.instance.Localize(message)));
    }

    /// <summary>Sets the combat mode, or moves to the next one when <paramref name="mode"/> is null.</summary>
    private static void SetCombat(Player player, CombatMode? mode)
    {
        ZDO zdo = Companion(player);
        if (zdo == null)
        {
            return;
        }

        CombatMode next = mode ?? (CombatMode)(((int)CompanionZdo.Combat(zdo) + 1) % 3);
        CompanionKeeper.TakeOwnership(zdo);
        CompanionZdo.SetCombat(zdo, next);
        player.Message(MessageHud.MessageType.TopLeft,
            Localization.instance.Localize("$bondedcompanion_said", CompanionText.Name(zdo, null),
                Localization.instance.Localize(CompanionText.Combat(next))));
    }

    /// <summary>The follower's orders, distance and care, and the pets at home.</summary>
    private static void Status(Player player)
    {
        List<CompanionRecord> home = PetRoster.Pets(player);
        if (CompanionKeeper.Record(player) == null && home.Count > 0)
        {
            player.Message(MessageHud.MessageType.Center, HomeLine(home));
            return;
        }

        ZDO zdo = Companion(player);
        if (zdo == null)
        {
            return;
        }

        GameObject instance = CompanionKeeper.CurrentInstance();
        Vector3 position = instance != null ? instance.transform.position : zdo.GetPosition();
        int distance = Mathf.RoundToInt(Vector3.Distance(position, player.transform.position));
        string order = CompanionZdo.IsInjured(zdo) ? "$bondedcompanion_status_injured" : CompanionText.Order(CompanionZdo.Order(zdo));
        player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$bondedcompanion_status",
            CompanionText.Name(zdo, null),
            Localization.instance.Localize(order),
            Localization.instance.Localize(CompanionText.Combat(CompanionZdo.Combat(zdo))),
            distance.ToString(System.Globalization.CultureInfo.InvariantCulture))
            + "\n" + Localization.instance.Localize(BondProgress(zdo))
            + (home.Count > 0 ? "\n" + HomeLine(home) : ""));
    }

    /// <summary>"At home: Rex, Fluffy (in Other World)".</summary>
    private static string HomeLine(List<CompanionRecord> pets)
    {
        long world = ZNet.instance.GetWorldUID();
        List<string> names = [];
        foreach (CompanionRecord pet in pets)
        {
            string name = CompanionText.Name(null, pet);
            names.Add(pet.HomeWorld == world
                ? name
                : Localization.instance.Localize("$bondedcompanion_status_in_world", name, pet.HomeWorldName));
        }

        return Localization.instance.Localize("$bondedcompanion_status_home", string.Join(", ", names));
    }

    /// <summary>"Bond 3 · Well fed (tier 2) · 120/283 to the next level".</summary>
    private static string BondProgress(ZDO zdo)
    {
        int level = Bond.Level(zdo);
        string line = UI.CompanionHoverText.CareLine(zdo);
        if (Bond.IsMaxLevel(level))
        {
            return line;
        }

        float xp = CareZdo.BondXp(zdo);
        string progress = Mathf.FloorToInt(xp).ToString(System.Globalization.CultureInfo.InvariantCulture) + "/"
            + Mathf.CeilToInt(Bond.XpForLevel(level + 1)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return line + " · " + Localization.instance.Localize("$bondedcompanion_next_level", progress);
    }

    private static void BondLookedAt(Player player)
    {
        Tameable tameable = Bonding.Bondable(player);
        if (tameable != null)
        {
            Bonding.Bond(player, tameable);
            return;
        }

        Tameable pet = Bonding.OwnHomePet(player);
        if (pet != null)
        {
            Bonding.TakeAlong(player, pet);
            return;
        }

        player.Message(MessageHud.MessageType.Center, "$bondedcompanion_bond_how");
    }

    /// <summary>
    /// Near one of the player's beds for it, the follower stays at home; anywhere else, a second release within a few
    /// seconds lets it go for good.
    /// </summary>
    private static void Release(Player player)
    {
        if (Companion(player) == null)
        {
            return;
        }

        if (Bonding.HasHomeBed(player))
        {
            _releaseAskedAt = float.MinValue;
            _ = Bonding.SendFollowerHome(player);
            return;
        }

        if (Time.time - _releaseAskedAt > ReleaseConfirmSeconds)
        {
            _releaseAskedAt = Time.time;
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_release_confirm");
            return;
        }

        _releaseAskedAt = float.MinValue;
        Bonding.Release(player);
    }

    /// <summary>The companion's ZDO, or null with a message saying why there isn't one.</summary>
    private static ZDO Companion(Player player)
    {
        if (CompanionKeeper.Record(player) == null)
        {
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_none");
            return null;
        }

        ZDO zdo = CompanionKeeper.Current();
        if (zdo == null)
        {
            player.Message(MessageHud.MessageType.Center, "$bondedcompanion_not_here");
        }

        return zdo;
    }

    /// <summary>Where the crosshair points on the ground or a building, within reach for guarding.</summary>
    private static bool AimPoint(Player player, out Vector3 point)
    {
        if (_aimMask == 0)
        {
            _aimMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
        }

        Transform camera = GameCamera.instance != null ? GameCamera.instance.transform : null;
        if (camera != null
            && Physics.Raycast(camera.position, camera.forward, out RaycastHit hit, GuardRange + 10f, _aimMask)
            && Vector3.Distance(hit.point, player.transform.position) <= GuardRange)
        {
            point = hit.point;
            return true;
        }

        point = Vector3.zero;
        return false;
    }
}
