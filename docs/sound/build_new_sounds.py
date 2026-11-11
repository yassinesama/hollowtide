"""Build docs/sound/new-sounds.html: choices for the sounds of the 10 Nov 2026 design batch.

Usage: build_new_sounds.py <folder from fetch_oga.py with the zip packs> <folder from fetch_oga.py with the single-file packs>
First folder: 100-cc0-sfx 80-cc0-rpg-sfx 50-rpg-sound-effects 75-cc0-breaking-falling-hit-sfx 80-cc0-creature-sfx
zombie-skeleton-monster-voice-effects ghost-monster-voice-moaning-growling bones-rattle swishes-sound-pack 30-cc0-sfx-loops,
plus two links build_bosses.py reads: bones2 (to bones-2) and bonesrattle (to bones-rattle/bones_rattle).
Second folder: saw-or-wood-impact hammer-on-anvil catching-fire fireplace-sound-loop fire-crackling
their-coming-generic-horn-sound loopable-dungeon-ambience fireball-1 blacksmiths-hammer bones-2. All CC0, in CREDITS.md.
Rows: the enemy archer's fire arrow, the shield husk's shield burning and falling, the necromancer raising the dead and
dying, the dusk call of one rift waking, the dry click of an empty tower, and three quiet working sounds (saw, forge,
fire crackle). Most cards are layers made here. A row shows the game moment clip once shift-feel's file is in moments/.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_bosses import BONES, PICK, hiss, mix, rattle, speed
from measure_steps import load

P = pathlib.Path(sys.argv[1])
S = pathlib.Path(sys.argv[2])
AUDIO = bc.AUDIO
CC0 = bc.CC0
PICKED = {"F": (2,), "S": (2,), "R": (1,), "N": (2,), "W": (3,), "E": (2,), "G": (1,), "O": (0,), "C": (2,)}   # Yassine, 10 Nov 2026, second pass 11 Nov: F2 and S2 replace F1 and S0, forge O0, fire C2
MOMENTS = {   # group: (game moment clip from shift-feel in docs/sound/moments, second the moment lands); a row shows it only once the file is there
    "F": ("fire_arrow.webm", 0.6), "S": ("shield_burn.webm", 0.2), "R": ("necro_raise.webm", 0.3), "N": ("necro_death.webm", 0.2),
    "W": ("rift_wakes.webm", 0.3), "E": ("tower_empty.webm", 0.2), "G": ("sawmill_work.webm", 0.0), "O": ("forge_work.webm", 0.0),
    "C": ("fire_work.webm", 0.0),
}


def swell(x, seconds, rise=0.4, fall=0.35):
    """Cut a long sound to a length that rises in and dies away, like a call carried on the wind."""
    x = x[: int(seconds * bc.RATE)].copy()
    t = np.arange(len(x)) / bc.RATE
    return (x * np.minimum(t / (seconds * rise), 1) * np.clip((seconds - t) / (seconds * fall), 0, 1)).astype(np.float32)


def steady(x, seconds, count):
    """The loudest stretches of a long recording that stay loud all through (no silence, no single bang), best first."""
    n = int(seconds * bc.RATE)
    step = bc.RATE // 2
    env = np.abs(x)
    scored = []
    for i in range(0, len(x) - n, step):
        parts = env[i:i + n].reshape(10, -1).mean(axis=1)
        scored.append((parts.min() / (parts.max() + 1e-9) * parts.mean(), i))
    picked = []
    for _, i in sorted(scored, reverse=True):
        if all(abs(i - j) >= n for j in picked):
            picked.append(i)
        if len(picked) == count:
            break
    return [x[i:i + n].copy() for i in picked]


def whirr(seed, seconds, centre, teeth):
    """A spinning toothed blade: a band of noise that pulses once per tooth passing, with the speed drifting a little."""
    rng = np.random.default_rng(seed)
    band = hiss(seed, seconds, centre, centre * 0.9)
    t = np.arange(len(band)) / bc.RATE
    rate = teeth * (1 + 0.06 * np.sin(2 * np.pi * t / max(seconds, 0.1) + rng.uniform(0, 6.28)))
    phase = 2 * np.pi * np.cumsum(rate) / bc.RATE
    return (band * (0.55 + 0.45 * np.sin(phase) ** 2)).astype(np.float32)


def page():
    rpg = P / "80-cc0-rpg-sfx/80-CC0-RPG-SFX_0"
    sfx = P / "100-cc0-sfx/100-CC0-SFX_0"
    brk = P / "75-cc0-breaking-falling-hit-sfx/sfx_breaking_and_falling"
    ken = P / "50-rpg-sound-effects/RPGsounds_Kenney/OGG"
    crea = P / "80-cc0-creature-sfx/80-CC0-creature-SFX_0"
    zomb = P / "zombie-skeleton-monster-voice-effects/Voice_Effects_Zombie-Skeleton-Monster_Human_Male/Voice Effects Zombie-Skeleton-Monster Human Male"
    moans = P / "ghost-monster-voice-moaning-growling/qubodup-GhostMoans/qubodup-GhostMoans/wav"
    swish = [load(P / f"swishes-sound-pack/swishes/swishes/swish-{i}.wav") for i in (3, 5, 8)]
    flare = [load(rpg / f"spell_fire_0{i}.ogg") for i in (1, 2, 3, 4)]
    catch = load(S / "catching-fire/flame.ogg")
    fireball = load(S / "fireball-1/105016__julien-matthey__jm-fx-fireball-01.wav")
    crackle = load(S / "fire-crackling/fire-1.wav")
    wood_hit = [load(brk / f"bfh1_wood_hit_0{i}.ogg") for i in (1, 2, 3)]
    wood_break = [load(brk / f"bfh1_wood_breaking_0{i}.ogg") for i in (1, 2, 3)]
    metal_fall = [load(brk / f"bfh1_metal_falling_0{i}.ogg") for i in (1, 2, 3)]
    metal_hit = [load(brk / f"bfh1_metal_hit_0{i}.ogg") for i in (1, 2, 3)]
    moan = [load(moans / f"qubodup-GhostMoan0{i}.wav") for i in (1, 4, 2)]
    yell = [load(zomb / f"zombieYell{i}.wav") for i in (3, 8)]
    zdeath = [load(zomb / f"zombieDeath{i}.wav") for i in (3, 4)]
    roar = load(crea / "roar_02.ogg")
    drone = load(S / "loopable-dungeon-ambience/dungeon_ambient_1.ogg")
    horn = load(S / "their-coming-generic-horn-sound/theircoming3.ogg")
    hammer = load(S / "blacksmiths-hammer/blacksmithhammer.wav")
    rubber = "rubberduck, 80 CC0 RPG SFX"
    breaking = "rubberduck, 75 CC0 breaking, falling and hit sfx"
    swishes = "artisticdude, Swishes Sound Pack"
    moaner = "qubodup, Ghost monster voice"
    zombie = "ArcadeParty, Zombie skeleton monster voice effects"
    bones = "AntumDeluge, Bones 2; congusbongus, Bones rattle"
    dungeon = "JaggedStone, Loopable dungeon ambience"

    fire_arrow = [
        dict(name="Whoosh and flare", line="An arrow rushes in, a burst of flame", made=[mix([(speed(swish[k], 0.7), 0, 0.7), (flare[k], 0.22, 1)], 1.1, 0.3) for k in range(3)], source=f"{swishes} (played slower); {rubber} (fire spell)", licence=CC0, note="Made here. Three takes."),
        dict(name="Thunk and catch", line="It thunks into wood, then catches", made=[mix([(speed(swish[k], 0.7), 0, 0.6), (wood_hit[k], 0.2, 0.9), (catch, 0.24, 0.8)], 1.0, 0.3) for k in range(3)], source=f"{swishes}; {breaking} (wood hit); themightyglider, Catching fire", licence=CC0, note="Made here: the hit on the building is clearer than the flame. Three takes."),
        dict(name="Fireball hit", line="A heavier flaming impact", made=[mix([(speed(swish[0], 0.7), 0, 0.5), (speed(fireball, r), 0.15, 1)], 1.3, 0.4) for r in (1.15, 1.35)], source=f"{swishes}; Julien Matthey, Fireball 1, played faster", licence=CC0, note="Made here. The biggest one: it reads as a skill, not a normal shot. Two takes."),
    ]
    shield = [
        dict(name="Flare and clatter", line="The shield flares up, then drops with a clang", made=[mix([(flare[3], 0, 0.8), (metal_fall[k], 0.6, 1)], 1.8, 0.4) for k in range(3)], source=f"{rubber} (fire spell); {breaking} (metal falling)", licence=CC0, note="Made here. Three takes."),
        dict(name="Crackle and break", line="Wood crackles, cracks apart, a rim rings", made=[mix([(crackle[k * 30000:k * 30000 + 40000], 0, 0.6), (wood_break[k], 0.45, 1), (metal_hit[k], 0.7, 0.5)], 1.6, 0.4) for k in range(3)], source=f"AntumDeluge, Fire crackling; {breaking} (wood breaking, metal hit)", licence=CC0, note="Made here: a wooden shield with an iron rim. Three takes."),
        dict(name="Catch, crack, thud", line="Short and dry: catches, cracks, hits the ground", made=[mix([(catch, 0, 0.8), (wood_hit[k], 0.4, 0.9), (metal_fall[k], 0.55, 0.6)], 1.4, 0.35) for k in range(3)], source=f"themightyglider, Catching fire; {breaking}", licence=CC0, note="Made here. The quickest of the three. Three takes."),
    ]
    raise_dead = [
        dict(name="Low moan, bones stir", line="A deep moan, then bones rattle up", made=[mix([(speed(moan[k], 0.7), 0, 1)] + rattle(k + 60, 6, 0.6, 2.0) + [(BONES, 1.2, 0.5)], 2.6, 0.5) for k in range(2)], source=f"{moaner}, played deeper; {bones}", licence=CC0, note="Made here. Two takes."),
        dict(name="Call and rising earth", line="A low shout, a rising rush, bones", made=[mix([(speed(yell[k], 0.6), 0, 1), (hiss(k + 70, 1.6, 300, 1400), 0.3, 0.5)] + rattle(k + 80, 5, 0.9, 2.0), 2.4, 0.5) for k in range(2)], source=f"{zombie}, played deeper; a rush made here from noise that rises; {bones}", licence=CC0, note="Made here: the rush rises as the bodies stand. Two takes."),
        dict(name="Drone swell", line="No voice: a dark swell under rattling bones", made=[mix([(swell(speed(d, 0.7), 2.4), 0, 1)] + rattle(k + 90, 7, 0.5, 2.2) + [(BONES, 1.0, 0.6)], 2.6, 0.5) for k, d in enumerate(steady(drone, 1.8, 2))], source=f"{dungeon}, played deeper; {bones}", licence=CC0, note="Made here. The calmest one, it will not tire after many raises. Two takes."),
    ]
    necro_death = [
        dict(name="Fading wail", line="A long wail that sinks, bones fall", made=[mix([(speed(moan[1], r), 0, 1), (BONES, 1.1, 0.8)] + rattle(k + 100, 6, 1.2, 2.4), 2.8, 0.6) for k, r in enumerate((0.8, 0.9))], source=f"{moaner}, played deeper; {bones}", licence=CC0, note="Made here. Two takes."),
        dict(name="Groan and collapse", line="A deep dying groan, a heap of bones", made=[mix([(speed(zdeath[k], 0.6), 0, 1), (BONES, 0.6, 0.9), (BONES, 0.9, 0.5)] + rattle(k + 110, 8, 0.7, 2.0), 2.4, 0.5) for k in range(2)], source=f"{zombie}, played deeper; {bones}", licence=CC0, note="Made here. Two takes."),
        dict(name="Roar and dust", line="A last roar, a rush of dust, bones", made=[mix([(speed(roar, 0.6), 0, 1), (hiss(k + 120, 1.5, 6000, 1200), 0.5, 0.5), (BONES, 0.9, 0.7)] + rattle(k + 130, 6, 1.0, 2.2), 2.6, 0.5) for k in range(2)], source=f"rubberduck, 80 CC0 creature SFX (roar), played deeper; a rush made here from noise; {bones}", licence=CC0, note="Made here. The loudest: it is the end of a boss. Two takes."),
    ]
    rift = [
        dict(name="Dusk horn today", line="What dusk plays now, from no side", files=[AUDIO / "dusk_horn.ogg"], seconds=3.4, fade=0.6, source="dusk_horn.ogg, for comparison", licence=CC0),
        dict(name="Low horn", line="The same kind of horn, deeper and further", made=[swell(speed(horn, 0.8), 4.0, 0.15, 0.4)], source="StumpyStrust, Their Coming (second take), played deeper", licence=CC0),
        dict(name="Deep drone", line="No horn: a dark drone that rises and fades, very low, a phone speaker barely plays it", made=[swell(speed(d, 0.6), 4.0, 0.45, 0.4) for d in steady(drone, 2.5, 2)], source=f"{dungeon}, played deeper", licence=CC0, note="Two takes."),
        dict(name="Horn over drone", line="The low horn with the drone under it", made=[mix([(swell(speed(steady(drone, 2.5, 1)[0], 0.6), 4.0, 0.3, 0.4), 0, 0.6), (swell(speed(horn, 0.8), 4.0, 0.15, 0.4), 0.3, 1)], 4.4, 0.6)], source=f"StumpyStrust, Their Coming; {dungeon}", licence=CC0),
    ]
    empty = [
        dict(name="Alarm today", line="What an empty hopper plays now at night", files=[AUDIO / "hopper_empty_alarm.ogg"], seconds=1.0, fade=0.2, source="hopper_empty_alarm.ogg, for comparison", licence=CC0),
        dict(name="Metal click", line="A dry trigger click, nothing fires", files=[ken / "metalClick.ogg"], seconds=0.4, fade=0.1, source="Kenney, 50 RPG sound effects", licence=CC0),
        dict(name="Catch click", line="A short lock click, a bit higher", made=[mix([(speed(load(rpg / f"lock_0{i}.ogg"), 1.2), 0, 1)], 0.35, 0.1) for i in (1, 3)], source=f"{rubber} (lock), played faster", licence=CC0, note="Two takes."),
        dict(name="Wood clack", line="A hollow wooden clack, the arm on an empty rack", made=[mix([(speed(load(sfx / "switch_01.ogg"), 0.8), 0, 0.7), (load(sfx / f"wooden_0{i}.ogg"), 0.01, 0.6)], 0.35, 0.1) for i in (1, 2)], source="rubberduck, 100 CC0 SFX (switch, wooden)", licence=CC0, note="Made here. Two takes."),
    ]
    wheel = load(S / "spinning-wheel-0/spinning.ogg")
    spokes = load(S / "bicycle-sounds/bicycle_spokes-1.ogg")
    water = load(P / "30-cc0-sfx-loops/sfx_loops/water_flowing.ogg")
    rasp = load(S / "saw-or-wood-impact/saw_-_starninjas.ogg")
    wooden = [load(P / f"100-cc0-sfx/100-CC0-SFX_0/wooden_0{i}.ogg") for i in (1, 2, 3)]
    loop = lambda x, seconds: np.tile(x, int(seconds * bc.RATE / len(x)) + 1)[: int(seconds * bc.RATE)]
    saw = [
        dict(name="Wheel and blade", line="A wooden wheel turns, a toothed blade hums", made=[mix([(loop(wheel, 3.0), 0, 0.6), (whirr(k + 150, 3.0, 2200, 38), 0, 0.7)], 3.0, 0.4) for k in range(2)],
             source="themightyglider, Spinning wheel (looped); a blade whirr made here from noise", licence=CC0, note="Made here: no motor, the blade speed rises and falls with the wheel. Two takes."),
        dict(name="Water-driven", line="Running water, paddles knocking, the blade under it", made=[mix([(loop(water, 3.0), 0, 0.5)] + [(wooden[(k + j) % 3], 0.15 + 0.85 * j, 0.45) for j in range(3)] + [(whirr(k + 160, 3.0, 1800, 30), 0, 0.6)], 3.0, 0.4) for k in range(2)],
             source="rubberduck, 30 CC0 SFX loops (water); rubberduck, 100 CC0 SFX (wooden); a blade whirr made here from noise", licence=CC0, note="Made here: a water wheel drives the blade, one paddle knock about every second. Two takes."),
        dict(name="Blade bites the log", line="The blade spins, bites into wood, spins free", made=[mix([(loop(spokes, 3.0), 0, 0.35), (whirr(k + 170, 3.0, 2000, 34), 0, 0.6), (rasp[k * 60000:k * 60000 + 70000], 0.8, 0.8)], 3.0, 0.4) for k in range(2)],
             source="AntumDeluge, Bicycle sounds (spokes, looped); StarNinjas, Saw or wood impact (the bite); a blade whirr made here from noise", licence=CC0, note="Made here: the busiest one, a log going through. Two takes."),
    ]
    forge = [
        dict(name="Hammer on anvil", line="A smith at work, a few ringing strikes", files=[S / "hammer-on-anvil/forger.ogg"], seconds=2.45, fade=0.3, source="themightyglider, Hammer on anvil", licence=CC0),
        dict(name="Three strikes", line="Clang, clang, clang, steady", made=[mix([(speed(hammer, r), t, g) for t, r, g in ((0, 1.0, 1), (0.7, 1.04, 0.8), (1.4, 0.97, 0.9))], 2.2, 0.4)], source="VishwaJai, Blacksmith's hammer, three strikes made here", licence=CC0),
        dict(name="Strike and quench", line="Two strikes and the hiss of hot iron in water", made=[mix([(hammer, 0, 1), (speed(hammer, 1.05), 0.6, 0.8), (hiss(140, 1.0, 5000, 2500), 1.1, 0.4)], 2.4, 0.5)], source="VishwaJai, Blacksmith's hammer; a hiss made here from noise", licence=CC0),
    ]
    fire = [
        dict(name="Hearth today", line="The Hearthfire crackle the game has", files=[AUDIO / "hearthfire_crackle.ogg"], seconds=3.0, fade=0.5, source="hearthfire_crackle.ogg, for comparison", licence=CC0),
        dict(name="Small crackle", line="A small fire, sparse pops", files=[S / "fire-crackling/fire-1.wav"], seconds=2.8, fade=0.5, source="AntumDeluge, Fire crackling", licence=CC0),
        dict(name="Fireplace", line="A fuller fire, steady crackle", made=[mix([(f, 0, 1)], 3.0, 0.5) for f in steady(load(S / "fireplace-sound-loop/fire.wav"), 3.0, 2)], source="PagDev, Fireplace sound loop", licence=CC0, note="Two parts of the same recording."),
    ]
    groups = [
        ("F", "Enemy archer's fire arrow hits a building", fire_arrow),
        ("S", "The shield husk's shield burns and falls", shield),
        ("R", "The necromancer raises the dead", raise_dead),
        ("N", "The necromancer dies", necro_death),
        ("W", "One rift wakes at dusk (the game plays it from that side, left or right)", rift),
        ("E", "A tower tries to shoot with nothing in it", empty),
        ("G", "A sawmill at work, round two: a spinning blade turned by a wheel, no motor (quiet, only near the camera)", saw),
        ("O", "A forge at work (quiet, only near the camera)", forge),
        ("C", "A fire in a working building (quiet, only near the camera)", fire),
    ]
    for key, _, cards in groups:
        for k in PICKED.get(key, ()):
            cards[k]["line"] += PICK
    sub = ("The sounds of the 10 Nov 2026 design batch: the enemy archer's fire arrow, the shield husk's burning shield, the necromancer, the rift that wakes at dusk, "
           "the empty tower and the working buildings. Picked on 10 and 11 Nov: F2 S2 R1 N2 W3 E2 G1 O0 C2, marked on the cards. All CC0, mostly layers made here. "
           "The page was made without listening: the words on the cards come from the pack names and from measuring each sound. "
           "A row with a short muted game clip plays it with the sound at the moment it happens. Hover or tap a name for the source.")
    then = [
        ("All CC0", "Every sound is CC0 from OpenGameArt, listed in CREDITS.md."),
        ("Side of the rift", "W plays from the side of the rift that wakes, left or right; this page plays it in the middle."),
        ("Working sounds stay quiet", "G, O and C are short loops, played soft and only for buildings near the middle of the screen, so a big base does not roar."),
        ("Empty tower", "E plays when an empty tower has an enemy in range and cannot shoot, at most once every 3 s per tower, so it nags without rattling."),
    ]
    moments = {g: (f"moments/{name}", at) for g, (name, at) in MOMENTS.items() if (bc.HERE / "moments" / name).exists()}
    return dict(title="New sounds", sub=sub, seconds=1.2, fade=0.2, then=then, groups=groups, moments=moments)


def main():
    bc.build(page(), "new-sounds.html")


if __name__ == "__main__":
    main()
