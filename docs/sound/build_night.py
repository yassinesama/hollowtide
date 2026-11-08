"""Build docs/sound/night.html: the night with no music, a very quiet bed and a sound every 10 to 30 s.

Usage: build_night.py <folder with the night packs> <folder with the fire packs>
Night packs: Luke.RUSTLTD wind1 to wind5, JaggedStone loopable dungeon ambience, Aj_ bird, cricket, frog and
mosquito sounds, AntumDeluge tree creaking, Kenney 50 RPG sound effects (creaks). The fire pack folder gives
AntumDeluge, Fire crackling. Some sounds are already in the game: night_howl.ogg, night_crickets_loop.mp3,
winter_wind_loop.ogg. All CC0, listed in CREDITS.md.
The bed and sound cards are levelled like every choice page. The two mix cards are not: they are 45 s of a night
at the levels the game would play, then turned up together so a phone can play them; the gaps between bed and
sounds are the game's.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_footsteps import loudest_tenth
from measure_steps import RATE, load

N = pathlib.Path(sys.argv[1])
F = pathlib.Path(sys.argv[2])
AUDIO = bc.AUDIO
CC0 = bc.CC0
PICKED = {"B": (1, 4), "S": (0, 1, 2, 3, 4)}   # 8 Nov 2026: B1, B4 in winter, all five sounds, one at a time
BED_DB = -34.0        # the bed in the game: very quiet
SOUND_DB = -24.0      # a night sound in the game: near, but well under a tower shot (-20) and a boss (-12)
FAR_DB = -28.0        # the howl and the crickets, further off
MIX_SECONDS = 45.0
MIX_LOUDEST_DB = -14.0   # the mix cards are turned up together to this, so a phone can play them


def speed(x, rate):
    n = int(len(x) / rate)
    return np.interp(np.arange(n) * rate, np.arange(len(x)), x).astype(np.float32)


def piece(x, first, seconds, fade=0.5):
    """A piece of a long recording with soft ends."""
    y = x[int(first * RATE):int((first + seconds) * RATE)].copy()
    n = int(fade * RATE)
    y[:n] *= np.linspace(0, 1, n)
    y[-n:] *= np.linspace(1, 0, n)
    return y


def at_db(x, db):
    return x * (10 ** (db / 20) / (loudest_tenth(x) + 1e-9))


def night(bed, sounds, seed):
    """45 s of night: the bed under everything, then one sound every 10 to 30 s, never the same twice running."""
    rng = np.random.default_rng(seed)
    out = np.zeros(int(MIX_SECONDS * RATE), np.float32)
    b = at_db(bed, BED_DB)
    reps = int(np.ceil(len(out) / len(b)))
    out += np.tile(b, reps)[:len(out)]
    t, last = float(rng.uniform(3, 8)), -1
    while t < MIX_SECONDS - 2:
        k = int(rng.integers(len(sounds)))
        if k == last:
            k = (k + 1) % len(sounds)
        last = k
        x, db = sounds[k]
        x = at_db(x, db)
        i = int(t * RATE)
        n = min(len(x), len(out) - i)
        out[i:i + n] += x[:n]
        t += float(rng.uniform(10, 30))
    fade = int(2 * RATE)
    out[:fade] *= np.linspace(0, 1, fade)
    out[-fade:] *= np.linspace(1, 0, fade)
    gain = 10 ** (MIX_LOUDEST_DB / 20) / (loudest_tenth(out) + 1e-9)
    return np.clip(out * gain, -0.98, 0.98)


def page():
    wind = load(N / "wind2/wind2.wav")
    wind_b = load(N / "wind4/wind4.wav")
    drone = load(N / "dungeon/dungeon.ogg")
    winter = load(AUDIO / "winter_wind_loop.ogg")
    crickets_bed = load(AUDIO / "night_crickets_loop.mp3")
    owl = load(N / "birdnight/birdnight.ogg")
    howl = load(AUDIO / "night_howl.ogg")
    tree = load(N / "treecreak/treecreak.flac")
    door = [load(N / f"kenneyrpg/OGG/creak{i}.ogg") for i in (1, 2)]
    chirp = load(N / "cricket2/cricket2.ogg")
    crackle = load(F / "crackling/crackling.wav")
    wind_and_drone = 0.8 * wind[:int(30 * RATE)] / (loudest_tenth(wind[:int(30 * RATE)]) + 1e-9) + 0.5 * drone[:int(30 * RATE)] / (loudest_tenth(drone[:int(30 * RATE)]) + 1e-9)
    luke = "Luke.RUSTLTD, wind1 (wind2 and wind4 of its five recordings)"
    beds = [
        dict(name="Crickets today", line="The night bed in the game now", made=[piece(crickets_bed, 0, 10)], source="night_crickets_loop.mp3, Wolfgang_, Crickets Ambient Noise, the night bed today, for comparison", licence=CC0),
        dict(name="Soft wind", line="A thin, steady wind, nothing else", made=[piece(wind, 5, 10), piece(wind_b, 20, 10)], source=luke, licence=CC0, note="Two of its five 60 s recordings."),
        dict(name="Cave drone", line="A low, slow hum, uneasy", made=[piece(drone, 20, 10)], source="JaggedStone, Loopable dungeon ambience", licence=CC0, note="Mostly under 250 Hz, so a phone plays little of it."),
        dict(name="Wind over a drone", line="The wind, with the hum under it", made=[piece(wind_and_drone, 5, 10)], source=f"{luke}; JaggedStone, Loopable dungeon ambience", licence=CC0, note="Made here: the two beds together, the hum quieter."),
        dict(name="Winter wind", line="The winter wind already in the game", made=[piece(winter, 0, 10)], source="winter_wind_loop.ogg, Sketchman3, wind whoosh loop, the winter bed today", licence=CC0, note="Winter keeps this one: the game plays the season's own bed first."),
    ]
    sounds = [
        dict(name="Owl", line="A single night bird call, 2 takes", made=[bc.trim(owl, 1.2, 0.2), bc.trim(speed(owl, 0.75), 1.4, 0.2)], source="Aj_, Bird, cricket, frog and mosquito sounds (birdNight); the second take played slower, deeper", licence=CC0),
        dict(name="Distant howl", line="The howl already in the game", made=[bc.trim(speed(howl, 0.7), 3.0, 0.5)], source="night_howl.ogg, rubberduck, 80 CC0 creature SFX, played at 0.7 as the game does", licence=CC0),
        dict(name="Creaks", line="A slow tree creak, then two short wood creaks", made=[piece(tree, 0, 4.9, 0.3)] + [bc.trim(speed(d, 0.8), 1.0, 0.2) for d in door], source="AntumDeluge, Tree creaking (take 1); Kenney, 50 RPG sound effects, creak1 and creak2 played slower (takes 2 and 3)", licence=CC0, note="Three takes: the long one sounds like the woods, the short ones like a hut settling."),
        dict(name="Crickets", line="A short chirp from the grass", made=[bc.trim(chirp, 2.0, 0.3)], source="Aj_, Bird, cricket, frog and mosquito sounds (cricket2)", licence=CC0),
        dict(name="Fire pops", line="A few crackles, the fire at the core", made=[piece(crackle, 0.4, 1.6, 0.2)], source="AntumDeluge, Fire crackling (the Hearthfire loop comes from the same recording)", licence=CC0),
    ]
    pool = [(owl, SOUND_DB), (speed(owl, 0.75), SOUND_DB), (speed(howl, 0.7), FAR_DB), (tree, SOUND_DB), (speed(door[0], 0.8), SOUND_DB), (chirp, FAR_DB), (piece(crackle, 0.4, 1.6, 0.2), SOUND_DB)]
    mixes = [
        dict(name="Night on soft wind", line="45 s: soft wind, a sound every 10 to 30 s", made=[night(wind, pool, 3)], raw=True, seconds=MIX_SECONDS, source="Mixed here at the game's levels: the bed at -34 dB, owl, creaks and fire at -24, howl and crickets at -28 (a tower shot is -20, a boss roar -12)", licence=CC0),
        dict(name="Night on wind and drone", line="45 s: the same night over the hum", made=[night(wind_and_drone, pool, 3)], raw=True, seconds=MIX_SECONDS, source="Same night as the first mix, same sounds at the same times, only the bed differs", licence=CC0),
    ]
    for cards, keys in ((beds, PICKED.get("B", ())), (sounds, PICKED.get("S", ())), (mixes, PICKED.get("M", ()))):
        for k in keys:
            cards[k]["line"] += " (picked)"
    sub = "Night with no music: a very quiet bed and one sound every 10 to 30 s. Picked on 8 Nov 2026: bed B1 soft wind, B4 winter wind in winter, and all five sounds, one at a time at random (crickets not in winter); cut into game clips by build_night_picks.py. The words come from the pack names and from measuring each sound, since the page was made without listening."
    then = [
        ("All CC0", "Every sound here is CC0, free with no credit line. Read on each pack page on 8 Nov 2026."),
        ("Boss and wave sounds stay on top", "The dusk horn, the boss roars and the fight play over this as today. The night sounds sit 4 to 8 dB under a tower shot, so they never cover the fight."),
        ("Fades with the night", "The bed fades in over the 20 s of dusk and out at dawn. The sounds only come at night."),
        ("No music at night", "The day music fades out at dusk as today. There is no night music row to remove: the night never had music."),
        ("Mix cards are turned up", "The two M cards are made louder as a whole so a phone plays them; the gap between the bed and the sounds is the game's."),
    ]
    return dict(title="Night sounds", sub=sub, seconds=10.0, fade=0.5, then=then, groups=[
        ("M", "A whole night, 45 s", mixes),
        ("B", "The bed under everything", beds),
        ("S", "The sounds, one every 10 to 30 s", sounds),
    ])


def main():
    bc.build(page(), "night.html")


if __name__ == "__main__":
    main()
