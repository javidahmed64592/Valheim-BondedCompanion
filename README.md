[![CI](https://img.shields.io/github/actions/workflow/status/javidahmed64592/valheim-bondedcompanion/ci.yml?branch=main&style=flat-square&label=CI&logo=github)](https://github.com/javidahmed64592/valheim-bondedcompanion/actions/workflows/ci.yml)
[![Package](https://img.shields.io/github/actions/workflow/status/javidahmed64592/valheim-bondedcompanion/package.yml?branch=main&style=flat-square&label=Package&logo=github)](https://github.com/javidahmed64592/valheim-bondedcompanion/actions/workflows/package.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

# BondedCompanion

Your own animal companions: bond with your tames, keep them at home and choose one to travel with your character between worlds and fight at your side. Feed, rest and pet them to grow your bond.

Vanilla tames are livestock: they live in one world, get lost when you travel, and die for good. BondedCompanion lets each character keep a few tames as pets that belong to them and are worth looking after, and take one of them wherever they go. Taming itself is unchanged: you still tame the animal the vanilla way first.

## Bonding

Look at one of your tames and press **H** to make it your pet. You can bond with a boar, wolf, lox, asksvin or moose, and keep up to 5 pets (`Max Pets` under `[Bonding]`).

One pet at a time is your **companion**: it follows you, and it's saved with your character, not the world. When you log out it leaves with you, and when you join any world or server with that character it appears beside you.

## Taming

Tame animals the vanilla way, by feeding them. A bar above each animal being tamed nearby (up to 40 m away, so you can keep your distance) shows how far along it is and why it's slow or stopped:

- **Hungry:** taming carries on at half speed instead of stopping, once it has eaten at least once (`Hungry Speed` under `[Taming]`). Put out more food to get back to full speed: a hungry animal goes straight for food on the ground within 10 m, even with you watching from a distance.
- **Frightened:** taming stops while it's scared, for example when you stand too close (a wolf hears you within 20 m). Step back.
- **Your pet helps:** with your follower of the same kind nearby, taming goes twice as fast (`Pet Helps Speed`). Your pets leave an animal being tamed alone.

Turn it off with `Taming` in `DisabledFeatures`.

## Babies

A baby born to one of your pets bonds to you when it grows up: the adult becomes one of your pets at home, at bond level 1, if you have room for another pet. An egg laid by your asksvin counts too, if it hatches where it was laid. Babies themselves stay ordinary livestock until then, as in vanilla. Looking at a tame baby shows how far it has grown and whether it will bond to you. It bonds the next time you're near it after it grows up.

Turn it off with `Babies` in `DisabledFeatures`.

## Pets at Home

Your other pets stay at home. Build them beds (see Rest below) and press **E** on a free bed to claim it for your character; press E again to give it up. Anyone can see whose bed it is, and nobody else can claim it. You can claim as many beds as you like.

- **Leaving a pet at home:** near one of your beds for its kind, holding H on your companion (or `/companion release`, or Release on the pet screen) leaves it at home instead of letting it go.
- **Taking one along:** look at one of your pets at home and press **H**. It becomes your companion, and your current companion stays at home at the nearest of your beds for its kind: near the companion if it's already by one (so you can leave it at its bed and walk off to fetch another pet), or else near you. Bonding with a new tame works the same way.
- **At home**, a pet roams around its nearest bed by day. At night it goes to sleep in a bed until morning: one of yours, or else a free one, never a bed claimed by someone else or that another pet is using. Pets at home live in the world you left them in, and are only there while you are: they're saved with your character, appear at home when you arrive and leave with you, so nothing can happen to them while you're away. `/companion status` lists them.
- **Safe around your base:** tame animals, bonded or not, do no damage to anything a player built or planted, even with stray swings and stomps, and the open flames of a player's hearth, campfire or brazier don't burn them. Turn it off with `Base safety` in `DisabledFeatures`.

## Main Menu

On the character select screen, your companion stands beside your character, away from the fire; bigger animals stand further back. On the world select screen, a world where you have pets at home shows how many after its name, and hovering it lists them.

To show your companion, the mod asks the game at startup to make its full list of assets loadable, so creature models can be loaded at the menu. If you'd rather it didn't, add `Select screen` to `DisabledFeatures` under `[Debug]`.

## Commands

| Key | Chat | What it does |
| --- | ---- | ------------ |
| H | `/companion follow`, `/companion stay` | Follow you, or stay where it is |
| Alt + H | `/companion guard` | Go to the spot you're looking at and guard it |
| U | `/companion mode`, or `passive`, `defensive`, `offensive` | Change when it fights |
| | `/companion rest` | Go and rest on a free bed |
| | `/companion status` | Where it is, what it's doing, its care and bond, and your pets at home |
| H on a pet at home | `/companion bond` | Take it along; your companion stays at home |
| Alt + U, or Alt + E on any of your pets | `/companion screen` | Open the pet screen |
| Hold H on one of your pets (2 s) | `/companion release` | Near one of your beds for it: leave your companion at home. Anywhere else, or for a pet already at home: let it go for good; it stays where it is as an ordinary tame. Typed, it needs typing twice; on the pet screen, Release needs a second click |
| Shift + H | `/companion find` | Light up your pets nearby for 10 seconds, with an arrow on screen showing each one's name and distance, through walls |

`/pet` works the same as `/companion`. You can unbind any key and use the chat commands instead.

Using your companion (E) pets it, which comforts you both (see below).

## Pet Screen

The pet screen shows one of your pets, with everything in a fixed place:

- **Health and bond** as bars, with the damage, damage taken and armour they add up to, and its orders.
- **A card for each gear slot** (collar, barding, head, charm): what it wears and what that does at its bond level (a collar's perks while it's with you, or its job while it's at home), with a button to take it off. An empty slot says what to do about it. Below are all the items that could go there; hover one for what it does and its recipe. Items you haven't come across yet show as "?", as in the crafting menu.
- **Care:** a bar for well fed, rested and comforted, each saying what to do once it runs out, and a box for each tier of food saying how long it keeps your pet well fed and how much health it adds, with the foods in it (hover a food for where to get it).

Rename it, open its pouch, or release it from here too. Open it with Alt + U for your companion, or Alt + E on any of your pets, including those at home. Escape or Alt + U closes it.

A thin purple bar under the health bar above your pet shows how close its bond is to the next level.

## Gear

Make gear for your pets and use it on a pet, from your hotbar while looking at it, to put it on. Each pet wears one of each; putting on another gives you back the old one. Every item's tooltip says who wears it: "Worn by: your pets" for pet gear, or "you and your pets" for your trinkets and helmets with a light.

- **Collars** (workbench): a hunter's, healer's, forager's, scout's or hauler's collar gives your pet that role (see Roles below).
- **Barding** (workbench, forge and black forge): armour for your pet, from leather (6 armour) to gilded (62), one for each biome's metal or hide. Each also resists the danger of its biome: leather slash, bronze blunt, iron poison, silver frost and padded pierce (20% off that damage), then carapace pierce and blunt (25%), flametal pierce and fire (30%) and gilded frost and blunt (35%). Upgrade it at its station like your own armour, up to quality 4, for 2 more armour and 10% more resistance each time. An older barding can still be the right choice for the biome you're heading to.
- **Head:** any helmet with a light, such as the dvergr circlet, makes your pet carry that light.
- **Charm:** one charm per pet, so each is a choice for where you're going:
  - **Elements** (40% less of that damage), for one your barding doesn't cover: **ember** (fire; forge), **bog** (poison; workbench), **frost** (workbench) and **storm** (lightning; forge). With barding that resists the same element, the two stack.
  - **Strength charm** (forge): 10% more health and damage.
  - **Bond charm** (workbench): your bond grows 25% faster.
  - **Saddlebags** (workbench): one more row in its pouch, on top of a hauler's. Empty that row before taking them off.
  - **Your own trinkets:** the health, stamina, resist and swim trinkets. The pet fills with adrenaline as it hits and is hit (`Charm Adrenaline Per Hit` under `[Gear]`), and when full the trinket's burst starts on it, as it does for you. The pet screen shows how full it is. Stamina bursts refill and speed up a mount's stamina. Eitr and damage trinkets don't work on pets.

A pet's gear and pouch stay with it at home and between worlds. Releasing a pet gives its gear and what's in its pouch back to you; a pet that dies for good drops them.

## Roles

Combat modes decide when your companion fights; its collar's role decides how it helps while it's out with you (not at home, and not injured). Roles start working at bond level 1, and every perk grows with your bond; the numbers below go from bond level 1 to level 10:

- **Hunter:** does 10% to 28% more damage to creatures, and what it kills drops at your feet if you're within 50 metres. In Offensive mode it seeks out prey and enemies up to 30 metres from you.
- **Healer:** takes 10% to 32% of the damage aimed at you while within 10 to 19 metres, until it's down to 30% health, and in that range heals you 1 to 3 health a second while you're hurt. It stays within that range of you, charging what's after you first.
- **Forager:** gathers the wild plants, mushrooms, flint and stones that grow back within 12 to 21 metres of you into its pouch, and tells you when the pouch is full. Open the pouch from the pet screen. In that range, it also gives a 15% to 42% chance of one more of what you pick yourself.
- **Scout:** every wild creature within 60 to 96 metres of it shows on your minimap, calm or not, and while it's within 30 metres you move 5% to 10% faster. It growls when something starts hunting you.
- **Hauler:** while it's within 20 metres you can carry 25 to 70 more weight, and its pouch has one more row (empty that row before swapping the collar).

While a perk is working, you get a status effect named after the role (its collar is the icon), so you can always see which role your pet has. The pet screen shows each perk's numbers at your pet's level. The amounts are settings under `[Roles]`.

**Jobs at home:** a pet you leave at home works around its bed, within 20 metres at bond level 1 and up to 40 at level 10:

- **Hunter:** by day, hunts wild deer, hares, necks, boars and chickens (`Hunter Prey`; never tames) and carries what they drop into its pouch.
- **Healer:** day and night, heals your hurt pets at home around its bed, and their injuries heal twice as fast.
- **Forager:** by day, gathers wild plants, mushrooms, flint and stones that grow back into its pouch.
- **Scout:** day and night, keeps watch for 40 to 76 metres around its bed (`Scout Lookout Range`): enemies there show on your minimap, it growls when a new one comes near, and it rallies your pets at home, which defend against them together.
- **Hauler:** by day, every 30 seconds, puts what's in the pouches of your pets at home around its bed into chests there that you can open, a chest that already holds the same item first. With a hauler, a hunter or forager there rarely stops with a full pouch.

Empty the pouch from the pet screen (Alt + E on the pet). When it's full, a hunter or forager stops working and lazes around its bed. Pets at home are only in the world while you are, so they only work while you're there. Kills they make on their own don't grow the bond.

**Pouch:** each species' pouch starts with its own rows of 5 slots: 1 for a boar or wolf, 2 for an asksvin, 3 for a lox or moose. It gains a row at bond levels 4, 7 and 10, so a boar's pouch grows from 5 to 20 slots and a lox's from 15 to 30. Settings under `[Pouch]`.

## Combat Modes

- **Passive:** only fights back against what attacks it.
- **Defensive** (the default): also fights what attacks you or another of your pets, or is coming for you.
- **Offensive:** also goes after any enemy it notices within 20 metres of you, leaving harmless animals like deer and hares alone.

Whatever its mode, a companion picks one target and stays on it until it's dead, it loses it for a few seconds, or it would have to go too far from you (or the spot it's guarding). A hunter looks up to 30 metres out, prey included, and chases further; a healer stays within its healing range of you and drops anything else for what's coming for you.

## Health

A companion can't block or dodge, so it lasts longer than you in a fight in its biome. At bond level 1 a boar has 150 health, a wolf 350, an asksvin 850, and a lox or moose 1000 (`Health By Species` under `[Health]`), and each bond level adds 10%. It heals 5% of its health a minute at bond level 1, up to 14% at level 10, before food, petting and rest speed that up. Like you, it can't be sneak attacked and doesn't take double damage while staggered.

## Riding

Saddled lox, asksvin and moose, bonded or not, ride the way you walk. Hold W, A, S or D and your mount goes that way from the camera, turning to face it; let go and it stops. Hold Shift to run, using the mount's stamina. Press Q (auto run) and it walks on by itself toward where you look, running while you hold Shift, until you press a movement key or Q again. Space makes it jump (it costs a little stamina) instead of throwing you off; a moose jumps about twice as high, and a lox, too heavy to jump, charges instead: a short lunge forward that tramples enemies and walls not built by players in its way, with its stomp's damage, for a quarter of its stamina. Left click makes your mount attack where you look, and middle click does its heavy attack: a lox bites or stomps, an asksvin bites or headbutts, a moose rears and stamps with its hooves or sweeps with its horns (8 and 18 stamina; your attack and secondary attack buttons, so a gamepad works too). While running, the asksvin and moose are agile enough for a running attack instead of the light one: the asksvin pounces and the moose charges with its horns (15 stamina). A lox is too heavy to fight on the move: it stops while it attacks. They hit as hard as its own attacks, bond and rest included. E gets you off. Block while standing still to turn it on the spot. While you ride, the riding keys show at the bottom right in place of the game's combat key hints, naming your mount's attacks (they change while it runs) and following the game's key hints setting; with a gamepad, they show at the top left when you get on.

Only you can ride your pets, and only as your follower: getting on one of your pets at home takes it along, as H does, and keeps your current follower at home, so you can't get on when the follower can't be left at home: it must be near one of your beds for its kind, or with you near one. When you get off, a follower told to follow carries on following, and one told to stay or guard does so where you left it.

When you stop, your companion fights from where it stands as if you weren't on it, but never further than 12 metres from that spot. Start steering again and it goes where you say, so you can always ride away.

## Keeping Up

A following companion keeps a distance that suits its size, so a lox or moose doesn't crowd you. One that falls far behind, or gets stuck while you travel, appears in a clear spot beside you, so it comes with you through portals and doesn't get lost on the way. It waits on land while you're sailing, swimming or sitting down.

Pets stay out of water: they wade into the shallows but stop at about belly deep, whether following, fighting, working or walking to a spot. When you swim or sail away, your companion waits on the shore and joins you as soon as you're back on land with water between you, and it never appears in the water. A mount you're riding still goes where you steer it. Turn it off with `Water` in `DisabledFeatures`.

## Injuries

At 0 health your companion is **injured** instead of killed. It limps after you whatever it was told to do, won't fight, and enemies ignore it. Feed it to heal it straight away: use its food from your hotbar while looking at it, or drop the food nearby and it eats it, hungry or not. Otherwise it recovers by itself after a few minutes.

On worlds where dying deletes your items (the Hardcore death penalty), your companion dies for good instead, as you would.

## Caring for Your Companion

Like you, your companion gets by without care but is much better with it. Its care and bond show when you look at it, and in `/companion status`.

**Food.** Feed it from your hotbar while looking at it, or drop food nearby. Food makes it **well fed**: more health and faster healing, for longer and by more with better food. Each kind eats its vanilla food and more:

| Companion | Everyday | Good | Favourite |
| --------- | -------- | ---- | --------- |
| Boar | Raspberries, blueberries, mushrooms | Carrots, turnips, yellow mushrooms | Onions, carrot soup, turnip stew, Queen's jam |
| Wolf | Neck tails, raw meat, deer meat, raw fish | Lox, chicken and moose meat, cooked meat, deer and fish | Sausages, cooked lox, chicken, asksvin, serpent and moose meat |
| Lox | Barley, flax | Cloudberries | Bread, salad |
| Asksvin | Fiddlehead, vineberries | Smoke puffs | Marinated greens, sizzling berry broth, sparkling shroomshake |
| Moose | Lingonberries, oats | Kale, potatoes | Oatmeal with lingonberry jam, lingondricka |

**Rest.** Build your companion a bed with the hammer (Furniture), one for its kind from its biome's materials (a straw or jute rug in that kind's colour), and put it under a roof. Type `/companion rest` (it picks your nearest bed, or else a free one), or aim Guard at a bed, and after half a minute lying there it's **rested**: it hits harder and takes less damage. Like your own Rested, it lasts longer the more comfortable the room is, and it heals quickly while it lies there. When you go to bed, your companion goes to a bed too if one is within 60 metres, and wakes up rested with you in the morning.

**Petting.** Pet your companion (E) to comfort you both: faster stamina regeneration for you, faster healing for it. It lasts 5 minutes at bond level 1 and 2 minutes longer for each level after (`Petting Minutes` and `Petting Minutes Per Level` under `[Care]`). Each pet can be comforted again once its comfort wears off; petting several of your pets keeps your own comfort going as long as the longest.

**Bond.** Your bond grows as you spend time together away from your base, win fights together and look after it. A new bond starts at level 0, where the pet is still getting to know you: its collar's role does nothing yet, out with you or at home. A first adventure together (about 10-15 minutes of travelling, fighting, feeding and petting) brings it to level 1 and switches the role on. After that, each level gives your companion more health and damage, makes petting's comfort stronger, strengthens its role's perks and, every few levels, grows its pouch. The bond belongs to the companion: releasing it starts over.

If [HomeBubble](https://thunderstore.io/c/valheim/p/Aestelwen/HomeBubble/) is installed, your companion's care and your comfort don't wear off inside a bubble, just like your food and Rested.

## Configuration

Settings are in `BepInEx/config/javidahmed64592.bondedcompanion.cfg`: the keys, which creatures you can bond with and what they eat, how far behind a companion can fall, health and healing, injuries, care and the bond. Settings marked "(Synced with server)" use the server's values.

## Compatibility

- Everyone on the server needs the mod.
- Other mods that change tames, following or creature AI may conflict with this mod.
- If a game update breaks part of the mod, that part turns off on its own and the log says which one; the rest keeps working.
- This mod has not been tested with a gamepad, only with keyboard and mouse.

## Uninstalling

Your companion is stored in your character, so log out normally before removing the mod. Without the mod it won't appear; reinstalling brings it back. Pets at home are saved with your character too and come back when you reinstall. Companion beds you built disappear without the mod, and so does pet gear in inventories and chests. Gear your pets wear stays with them and comes back when you reinstall.

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/javidahmed64592/Valheim-BondedCompanion/blob/main/LICENSE) file for details.
