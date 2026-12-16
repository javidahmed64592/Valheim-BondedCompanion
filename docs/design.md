# Bonded Companion: Design

What the mod is meant to be, how its parts fit together, and what was decided on the way. How each part works in detail is in the comments of its class.

## Aim

Make animals matter for the whole game, without replacing how they're tamed or turning Valheim into another game. One animal you invest in is worth more than a pen full of them.

The bond is the main progression. A benefit should grow with the bond rather than come from a flat bonus or another item.

## How It Works

1. **A pet belongs to a character** (`Companion/`), not to a world. The character saves a full record of each pet. `CompanionKeeper` and `HomeKeeper` run in the owner's game: they put pets into the world on arrival, copy their state back every 2 seconds, and take them out on leaving.
2. **One follows, the others are at home.** The follower comes along to every world. A pet at home is only in its own world, and only while its owner is there.
3. **While a pet is in the world**, its state is in its network data (ZDO), so everyone sees it. Other players' games read it; the owner writes it.
4. **Its AI is ours** (`Behaviour/CompanionCombat.cs`). The game's tames drop targets, circle and wander off. A pet takes one target and stays on it.
5. **The combat mode decides when it fights, its collar decides how it helps** (`Roles/`): a perk out with you, and a job at home.
6. **Care** (`Care/`) works like the player's own food and rest: a pet gets by without it, and is much better with it.
7. **The pet screen** (`UI/PetScreen.cs`) is the one place for everything about a pet.

### What Happens to a Pet That Is Left Over

After a crash, a copy of a pet can stay in a world. Each time a pet is placed it gets a new spawn ID. Whoever simulates a pet removes it when its owner isn't there, or when the owner's character has another spawn ID. A pet at home with the same ID as the save is taken back instead.

## Saved Data

| Where | What |
|---|---|
| The character, `bondedcompanion_companion` | The follower |
| The character, `bondedcompanion_roster` | The pets at home, each with its world and place |
| A pet in the world, `bondedcompanion_...` | Its owner, orders, care, bond and gear |
| A bed, `bondedcompanion_bed_owner...` | The character who claimed it |

Everyone needs the mod (`EveryoneMustHaveMod`). **Never rename a key, a gear item or a role's number:** players would lose pets or gear. The healer's collar still has the guardian's prefab name for that reason.

## Decisions

### Pets

- **Up to 5 pets per character, one at your side.** Pets are for a character, so beds are claimed by characters too.
- **Nobody rides, bonds or slaughters another player's pet.** An ordinary tame can still be ridden and slaughtered by anyone.
- **At 0 health a pet is injured, not killed.** In worlds where dying deletes your items, it dies for good.
- **Pets at home leave with their owner**, so nothing can happen to them meanwhile. They don't work while you're away.
- **Pets stay out of water** and join you when you're back on land. Pets on boats were planned and dropped.
- **A pet that falls behind appears beside you**, but not while you're standing still.
- **Tames never damage what players built**, and a hearth doesn't burn them.

### Bond

- **Level 0 is for getting to know each other.** The role does nothing until level 1, after 10 to 15 minutes together.
- **It grows with time away from base, fights and care**, not with exploring. Kills at home don't count.
- **Perks start weak and end strong.** Each has a value at level 1 and a step per level.

### Fighting

- **Every pet fights back when attacked**, whatever its mode or role.
- **Health keeps the game's order between animals**, with the small ones lifted. Keeping a pet alive shouldn't be a chore, and it shouldn't be unbeatable either.
- **Pets can't be backstabbed**, as they can't turn or dodge like a player.

### Gear and Roles

- **Four slots:** collar, barding, head and charm.
- **Five roles:** hunter, healer, forager, scout and hauler. The healer replaced a guardian that felt too much like the hunter. A mount role was dropped, and riding made better for every animal instead.
- **Each barding resists its biome's danger**, so an older one can be the right choice.
- **Charms don't upgrade.** Your own trinkets work as charms, apart from the eitr and damage ones.
- **A bed's materials come from its animal's biome, and never from a hide.**

### Riding

- **The mount goes where you hold the keys.** Let go and it stops, and then it fights by itself.
- **A lox charges instead of jumping.** Its weight is its strength.
- **Light attacks are cheap, heavy ones cost more** of the mount's stamina.

### Taming

- **A bar says how far it is and why it's slow.** The game's 30 minutes often took an hour, because it stops whenever the animal is hungry.
- **Hungry means half speed, not a stop.** Frightened still stops it.
- **A pet of the same kind nearby doubles the speed.**
- **Babies of your pets bond to you when they grow up.**

### Screens and Keys

- **Nothing moves on the pet screen.** Every card has its place, and unknown gear shows as "?".
- **Show the current state, in few words.** An empty slot says what to do about it.
- **The README explains the ideas in the screen's order.** The screen has the numbers.
- **Every command has a chat version**, so keys can be unbound.

## Other Mods

- **Dvergr Headlamp:** a pet's light is a copy of the helmet's own light, so its brightness works on pets. That mod reads `bondedcompanion_owner`.
- **HomeBubble** holds care timers inside a bubble. It's found through reflection, so it isn't needed.

## Good to Know

- The game applies armour to players only, so barding is worked out in `Character.ApplyDamage`.
- `Custom/Rug`, the beds' shader, ignores a colour. The beds' texture is repainted instead.
- `HitData` doesn't say which weapon hit, so the butcher's knife is stopped in the attacker's game.
- The main menu has no creatures loaded. `MenuPreview` makes them loadable at startup.

## Planned

- A workbench for pet gear
- More animals, such as bears and drakes
- A buff of its own for each kind of animal

## Ideas, Not Planned

- Attacking with your own weapon while riding, which needs new animations
