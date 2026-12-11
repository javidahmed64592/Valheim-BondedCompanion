[![CI](https://img.shields.io/github/actions/workflow/status/javidahmed64592/valheim-bondedcompanion/ci.yml?branch=main&style=flat-square&label=CI&logo=github)](https://github.com/javidahmed64592/valheim-bondedcompanion/actions/workflows/ci.yml)
[![Package](https://img.shields.io/github/actions/workflow/status/javidahmed64592/valheim-bondedcompanion/package.yml?branch=main&style=flat-square&label=Package&logo=github)](https://github.com/javidahmed64592/valheim-bondedcompanion/actions/workflows/package.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

# BondedCompanion

Your own animal companion: bond with one tame that travels with your character between worlds and fights at your side. Feed it, rest it and pet it to grow your bond and make it stronger.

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
| | `/companion rest` | Go and rest on its bed |
| | `/companion status` | Where it is, what it's doing, and its care and bond |
| | `/companion release` | Let it go (type it twice); it stays where it is as an ordinary tame |

`/pet` works the same as `/companion`. You can unbind any key and use the chat commands instead.

Using your companion (E) pets it, which comforts you both (see below).

## Combat Modes

- **Passive:** never fights.
- **Defensive** (the default): only fights what attacks you or your companion, or is coming for you.
- **Offensive:** goes after any enemy it notices, like a vanilla tame.

## Keeping Up

A following companion that falls far behind, or gets stuck while you travel, appears in a clear spot beside you, so it comes with you through portals and doesn't get lost on the way. It waits on land while you're sailing, swimming or sitting down.

## Injuries

At 0 health your companion is **injured** instead of killed. It limps after you whatever it was told to do, won't fight, and enemies ignore it. Feed it to heal it straight away: use its food from your hotbar while looking at it, or drop the food nearby and it eats it, hungry or not. Otherwise it recovers by itself after a few minutes.

On worlds where dying deletes your items (the Hardcore death penalty), your companion dies for good instead, as you would.

## Caring for Your Companion

Like you, your companion gets by without care but is much better with it. Its care and bond show when you look at it, and in `/companion status`.

**Food.** Feed it from your hotbar while looking at it, or drop food nearby. Food makes it **well fed**: more health and faster healing, for longer and by more with better food. Each kind eats its vanilla food and more:

| Companion | Everyday | Good | Favourite |
| --------- | -------- | ---- | --------- |
| Boar | Raspberries, blueberries, mushrooms | Carrots, turnips, yellow mushrooms | Onions, carrot soup, turnip stew, Queen's jam |
| Wolf | Neck tails, raw meat, deer meat, raw fish | Lox and chicken meat, cooked meat, deer and fish | Sausages, cooked lox, chicken, asksvin and serpent meat |
| Lox | Barley, flax | Cloudberries | Bread, salad |
| Asksvin | Fiddlehead, vineberries | Smoke puffs | Marinated greens, sizzling berry broth, sparkling shroomshake |

**Rest.** Build your companion a bed with the hammer (Furniture), one for its kind from its biome's materials (a straw or jute rug in that kind's colour), and put it under a roof. Type `/companion rest`, or tell it to stay on the bed, and after half a minute lying there it's **rested**: it hits harder and takes less damage. Like your own Rested, it lasts longer the more comfortable the room is, and it heals quickly while it lies there. When you go to bed, your companion goes to its bed too if both are within 60 metres, and wakes up rested with you in the morning.

**Petting.** Pet your companion (E) to comfort you both: faster stamina regeneration for you, faster healing for it. You can comfort each other again once it wears off.

**Bond.** Your bond grows as you spend time together away from your base, win fights together and look after it. Each level gives your companion more health and damage, and makes petting's comfort stronger. The bond belongs to the companion: releasing it starts over.

If [HomeBubble](https://thunderstore.io/c/valheim/p/Aestelwen/HomeBubble/) is installed, your companion's care and your comfort don't wear off inside a bubble, just like your food and Rested.

## Configuration

Settings are in `BepInEx/config/javidahmed64592.bondedcompanion.cfg`: the keys, which creatures you can bond with and what they eat, how far behind a companion can fall, injuries, care and the bond. Settings marked "(Synced with server)" use the server's values.

## Compatibility

- Everyone on the server needs the mod.
- Other mods that change tames, following or creature AI may conflict with this mod.
- If a game update breaks part of the mod, that part turns off on its own and the log says which one; the rest keeps working.
- This mod has not been tested with a gamepad, only with keyboard and mouse.

## Uninstalling

Your companion is stored in your character, so log out normally before removing the mod. Without the mod it won't appear; reinstalling brings it back. Companion beds you built disappear without the mod.

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/javidahmed64592/Valheim-BondedCompanion/blob/main/LICENSE) file for details.
