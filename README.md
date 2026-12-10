[![CI](https://img.shields.io/github/actions/workflow/status/javidahmed64592/valheim-bondedcompanion/ci.yml?branch=main&style=flat-square&label=CI&logo=github)](https://github.com/javidahmed64592/valheim-bondedcompanion/actions/workflows/ci.yml)
[![Package](https://img.shields.io/github/actions/workflow/status/javidahmed64592/valheim-bondedcompanion/package.yml?branch=main&style=flat-square&label=Package&logo=github)](https://github.com/javidahmed64592/valheim-bondedcompanion/actions/workflows/package.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

# BondedCompanion

Your own animal companion: bond with one tame that travels with your character between worlds, keeps up with you, takes commands, and is injured instead of killed.

Vanilla tames are livestock: they live in one world, get lost when you travel, and die for good. BondedCompanion lets each character pick **one** of their tames as a companion that belongs to them, goes wherever they go, and is worth looking after. Taming itself is unchanged: you still tame the animal the vanilla way first.

## Bonding

Look at one of your tames and press **H** to make it your companion. You can bond with a boar, wolf, lox or asksvin. Each character has one companion at a time.

Your companion is saved with your character, not the world. When you log out it leaves with you, and when you join any world or server with that character it appears beside you.

## Commands

| Key | Chat | What it does |
| --- | ---- | ------------ |
| H | `/companion follow`, `/companion stay` | Follow you, or stay where it is |
| Alt + H | `/companion guard` | Go to the spot you're looking at and guard it |
| U | `/companion mode`, or `passive`, `defensive`, `offensive` | Change when it fights |
| | `/companion status` | Where it is and what it's doing |
| | `/companion release` | Let it go (type it twice); it stays where it is as an ordinary tame |

`/pet` works the same as `/companion`. You can unbind any key and use the chat commands instead.

Using your companion (E) pets it.

## Combat Modes

- **Passive:** never fights.
- **Defensive** (the default): only fights what attacks you or your companion, or is coming for you.
- **Offensive:** goes after any enemy it notices, like a vanilla tame.

## Keeping Up

A following companion that falls far behind or gets stuck appears behind you, so it comes with you through portals and doesn't get lost on the way. It waits on land while you're sailing, swimming or sitting down.

## Injuries

At 0 health your companion is **injured** instead of killed. It limps after you whatever it was told to do, won't fight, and enemies ignore it. Feed it to heal it straight away: use its food from your hotbar while looking at it, or drop the food nearby. Otherwise it recovers by itself after a few minutes.

On worlds where dying deletes your items (the Hardcore death penalty), your companion dies for good instead, as you would.

## Configuration

Settings are in `BepInEx/config/javidahmed64592.bondedcompanion.cfg`: the keys, which creatures you can bond with, how far behind a companion can fall, and how injuries work. Settings marked "(Synced with server)" use the server's values.

## Compatibility

- Everyone on the server needs the mod.
- Other mods that change tames, following or creature AI may conflict with this mod.
- If a game update breaks part of the mod, that part turns off on its own and the log says which one; the rest keeps working.
- This mod has not been tested with a gamepad, only with keyboard and mouse.

## Uninstalling

Your companion is stored in your character, so log out normally before removing the mod. Without the mod it won't appear; reinstalling brings it back.

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/javidahmed64592/Valheim-BondedCompanion/blob/main/LICENSE) file for details.
