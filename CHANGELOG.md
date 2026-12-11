# Changelog

## Unreleased

- **Releasing on the spot:** hold H for 2 seconds on any of your pets, or press Release on the pet screen (a second click confirms). Near one of your beds for its kind your companion stays at home, as with `/companion release`; elsewhere, or for a pet already at home, it goes for good. A quick tap on H does what it did before.
- **Finding your pets:** Shift+H (`Find Pets` under `[Keybinds]`) or `/companion find` makes your pets nearby glow for 10 seconds, each with an arrow on screen showing its name and distance, through walls.
- **Pet screen:** Alt+U (`Pet Screen` under `[Keybinds]`), `/companion screen` or Alt+E on any of your pets opens a screen with its bond progress, health, damage, armour, role, orders, care and gear, with buttons to take gear off and to rename it. Alt+E on your pet now opens this screen instead of renaming it straight away.
- **Pet gear:** collars for the hunter, guardian and forager roles, barding from leather to gilded (6 to 62 armour), and any helmet with a light, which your pet then carries. Use it on your pet to put it on. Gear stays on the pet at home and between worlds, comes back to you when you release the pet, and drops where a pet dies for good.
- **Roles:** while out with you, a hunter does more damage to creatures and its kills drop at your feet; a guardian takes a share of the damage aimed at you and growls when something starts hunting you; a forager gathers wild plants, mushrooms and stones near you into its pouch (open it from the pet screen) and gives a chance of one more when you pick. Every perk grows with the bond, from bond level 1 to 10: hunter damage +10% to +28%, guardian share 10% to 32% within 10 to 19 m, forager chance 15% to 42% within 12 to 21 m. Settings under `[Roles]`. The pet screen shows the perks with their numbers at the pet's level.
- **Pouch grows with the bond:** rows of 5 slots, starting at 1 row for a boar or wolf, 2 for an asksvin and 3 for a lox or moose, plus a row at bond levels 4, 7 and 10. Settings under `[Pouch]`.
- **Moose** from the Deep North can be bonded too, with its own diet (lingonberries to lingondricka) and a lingonberry-red bed of frostwood and norn thread. Wolves also eat moose meat. Configs that still have the old defaults for `Creatures` and the wolf's diet are moved to the new ones; changed values are kept.
- **Several pets:** bond with up to 5 tames (`Max Pets` under `[Bonding]`). One is your companion and travels with you; the rest stay at home in the world you left them in. Pets at home are saved with your character and are only in their world while you are, so they can't die while you're away.
- **Claiming beds:** press E on a free companion bed to claim it for your character, and again to give it up. The hover text shows whose it is.
- **Pets at home** roam around their nearest claimed bed by day and sleep in a bed at night until morning. Near one of your beds for it, `/companion release` leaves your companion at home; elsewhere it still lets it go for good. Press H on a pet at home to take it along; your companion stays at home at your nearest bed.
- **Sharing beds:** a pet only uses a bed that isn't claimed by another character and that no other pet is using, for bedtime, `/companion rest` and sleeping at home. Guard aimed at a bed sends your companion to that bed.
- **Food:** feeding your companion makes it well fed, with more health and faster healing. Better food (three tiers per kind, including cooked and later-biome food) lasts longer and helps more. Each kind's diet is a setting under `[Diet]`.
- **Rest:** a bed for each kind of companion (Furniture, built from its biome's materials): a straw or jute rug sized for the animal, each in its own colour. Sent to a sheltered bed with `/companion rest` or told to stay on it, the companion becomes rested after half a minute: more damage and less damage taken, for longer in a more comfortable room. It heals fast while lying there. When you go to bed, a companion nearby goes to a sheltered bed too and wakes up rested with you in the morning, then carries on with what it was doing.
- **Petting** your own companion comforts you both: faster stamina regeneration for you and faster healing for it, until it wears off.
- **Bond level:** grows with time together away from your base, fights won together and care. Each level gives the companion more health and damage and makes petting's comfort stronger. Settings under `[Bond]`; care settings under `[Care]`.
- Care and bond show in the companion's hover text and `/companion status`, and travel with your character. HomeBubble's bubbles hold the companion's care timers and your comfort as they do your food and Rested.
- **Staying and guarding:** a companion sent to guard runs straight to the spot instead of zigzagging and stopping short, and a staying or guarding companion now holds its spot instead of wandering up to 10-20 metres around it.
- **Keeping up:** a companion only counts as stuck while you're on the move and it's more than 20 metres away (`Stuck Distance` under `[Following]`), so it no longer jumps to you while you stand still or around your base. When it does catch up it appears in a clear spot beside you, never inside a wall.
- **Room to walk:** a following companion stops further from you the bigger it is: about 3 metres for a boar or wolf, 5 for a lox or asksvin and 6 for a moose, instead of 3 for all of them.
- **Injuries:** an injured companion eats food on the ground nearby even when it isn't hungry, since food heals it.

## 0.1.0

- **Bonding:** look at one of your tames (boar, wolf, lox or asksvin) and press H to make it your companion. One per character. Setting: `Creatures` under `[Bonding]`.
- **Travels with your character:** the companion is saved with the character, leaves the world when you log out and appears beside you in any world or server you join.
- **Commands** by key or chat (`/companion` or `/pet`): follow or stay (H), guard the spot you're looking at (Alt+H), combat mode (U), status, and release.
- **Combat modes:** Passive, Defensive (the default: only fights what attacks you or it) and Offensive.
- **Keeping up:** a following companion that falls far behind or gets stuck appears behind you, including after portals. Settings: `Catch Up Distance` and `Stuck Seconds` under `[Following]`.
- **Injuries:** at 0 health a companion is injured instead of killed: slower, always following, not fighting and ignored by enemies. Feeding it heals it; otherwise it recovers after a few minutes. On Hardcore worlds it dies for good. Settings under `[Injury]`.
- **Feeding by hand:** use your companion's food on it from the hotbar.
