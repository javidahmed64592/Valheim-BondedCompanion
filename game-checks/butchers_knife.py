"""The butcher's knife doesn't hurt pets or their babies, and still slaughters other tames.

Run it in the real game with DevHarness (https://github.com/javidahmed64592/Valheim-DevHarness), in its runner/ folder:
    uv run devharness --profile Dev check ../../Valheim-BondedCompanion/game-checks/butchers_knife.py
"""

import time

MODS = ["BondedCompanion"]

KNIFE = "KnifeButcher"
BED = "bondedcompanion_bed_boar"


def before_each(game):
    """Start in daylight, unseen by enemies, with the knife in hand and no creatures or pets around."""
    game.console("tod 0.5")
    game.console("env Clear")
    game.cheat("god", True)
    game.cheat("ghost", True)
    for bed in game.find(BED):
        game.remove(bed)
    # A companion that a failed check left. Without a bed it's released for good, after asking once more.
    game.console("companion release")
    game.console("companion release")
    for prefab in ("Boar", "Boar_piggy", "Greydwarf", "Neck", "Deer"):
        for thing in game.find(prefab, radius=60):
            game.remove(thing)
    held = [item["prefab"] for item in game.state()["inventory"] if item["equipped"]]
    if KNIFE not in held:
        game.give(KNIFE, equip=True)


def bond(game):
    """Bond a new tame boar with H, and return it."""
    boar = game.spawn("Boar", tamed=True)
    game.stand_by(boar)
    since = game.now()
    game.press("H")
    game.wait_for_message("is now your companion", since)
    return boar


def let_go(game, pet):
    """Hold H on a pet until it's an ordinary tame again."""
    game.stand_by(pet)
    since = game.now()
    game.press("H", seconds=2.3)
    game.wait_for_message("is no longer your companion", since)


def strike(game, target):
    """Swing the knife at a creature until it hits it."""
    since = game.now()

    def has_hit():
        hits = [
            hit for hit in game.events(since, "hit") if hit["id"] == target["id"] and hit["attackerPrefab"] == "Player"
        ]
        if not hits and not game.state()["swinging"]:
            game.stand_by(target)
            game.controls.click("left")
        return hits

    game.wait_until(has_hit, f"the knife to hit the {target['name']}", timeout=20)
    game.wait_until(lambda: not game.state()["swinging"], "the swing to end")


def expect_unhurt(game, creature):
    """Hit a creature three times, and expect it to keep all its health."""
    for _ in range(3):
        before = game.thing(creature)["health"]
        strike(game, creature)
        time.sleep(0.3)
        after = game.thing(creature)["health"]
        game.expect(after >= before, f"the knife shouldn't hurt it, but its health went from {before:g} to {after:g}")


def meat(game):
    """Count the boar meat on the ground and in the inventory, as the character picks it up."""
    carried = sum(item["count"] for item in game.state()["inventory"] if item["prefab"] == "RawMeat")
    return carried + sum(drop["count"] for drop in game.find("RawMeat"))


def expect_slaughtered(game, creature):
    """Hit a creature until it dies, and expect meat."""
    before = meat(game)
    for _ in range(10):
        if not game.exists(creature):
            break
        strike(game, creature)
        time.sleep(0.3)
    game.expect(not game.exists(creature), "the knife should have killed it")
    game.wait_until(lambda: meat(game) > before, "meat to drop")


def birth(game, mother):
    """Make a boar give birth now, and return the piglet."""
    game.save_on(mother, "pregnant", "long", 1)
    return game.wait_until(lambda: game.find("Boar_piggy"), "a piglet to be born", timeout=90)[0]


def check_companion(game):
    """The companion isn't hurt."""
    pet = bond(game)
    expect_unhurt(game, pet)
    let_go(game, pet)


def check_ordinary_tame(game):
    """A tame that isn't bonded is slaughtered and drops meat."""
    expect_slaughtered(game, game.spawn("Boar", tamed=True))


def check_pet_at_home(game):
    """A pet at home isn't hurt."""
    bed = game.spawn(BED, distance=3)
    game.stand_by(bed)
    since = game.now()
    game.press("E")
    game.wait_for_message("claim", since)
    pet = bond(game)
    game.stand_by(pet)
    since = game.now()
    game.press("H", seconds=2.3)
    game.wait_for_message("stays at home", since)
    expect_unhurt(game, pet)
    let_go(game, pet)


def check_piglet_of_pet(game):
    """A piglet born to a pet isn't hurt."""
    pet = bond(game)
    piglet = birth(game, pet)
    game.expect(
        "Born to your pet" in piglet["hover"], f"its hover text should say whose it is, not {piglet['hover']!r}"
    )
    # Otherwise the mother gets in the way of the knife.
    let_go(game, pet)
    game.remove(pet)
    expect_unhurt(game, piglet)


def check_ordinary_piglet(game):
    """A piglet born to an ordinary boar is slaughtered."""
    mother = game.spawn("Boar", tamed=True)
    piglet = birth(game, mother)
    game.remove(mother)
    game.expect("Born to your pet" not in piglet["hover"], "it shouldn't belong to a pet")
    strike(game, piglet)
    game.wait_until(lambda: not game.exists(piglet), "the piglet to die")


def check_enemies_still_hurt(game):
    """A greydwarf still hurts the companion."""
    pet = bond(game)
    since = game.now()
    game.spawn("Greydwarf", distance=3)

    def is_hurt():
        hits = game.events(since, "hit")
        bitten = any(hit["id"] == pet["id"] and hit["attackerPrefab"] == "Greydwarf" for hit in hits)
        health = game.thing(pet)
        return bitten and health["health"] < health["maxHealth"]

    game.wait_until(is_hurt, "the greydwarf to hurt the pet", timeout=60)
    for greydwarf in game.find("Greydwarf"):
        game.remove(greydwarf)
    let_go(game, pet)


def check_released_pet(game):
    """A pet that was released is slaughtered."""
    pet = bond(game)
    let_go(game, pet)
    expect_slaughtered(game, pet)
