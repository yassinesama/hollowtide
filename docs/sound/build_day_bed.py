#!/usr/bin/env python3
"""A quiet nature bed for the day, under the day music (26 Nov 2026, card day-nature-bed, his yes to "Sound gap: agreed on
all": outside winter the day is music only), and its pick page.

Usage: build_day_bed.py <folder from fetch_oga.py> [write]
The folder holds these OpenGameArt packs, all CC0 (in CREDITS.md): park-ambiences ambient-bird-sounds bird-chirping-sounds
crows-singing crow-caw. The made takes mix those with the night wind already in the game. Without "write" it builds
docs/sound/day-bed.html; with "write" it also writes the first card of each season to Art/Audio (day_bed_warm.ogg for spring
and summer, day_bed_autumn.ogg), 30 s loops at the night bed's level, the names content/sounds.json is pointed at.
Winter days keep their wind (ambience.wind). Not picked by ear: the calm stretches were found with calm_spans.py.

Levels: the night bed's file is at -20 dB and its row volume 0.2, so it is heard at -34 dB; the day music's file is at
-11 dB and its row volume 0.35, heard at -20 dB. The day bed copies the night bed: file -20 dB, row 0.2, 14 dB under the music.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_footsteps import loudest_tenth
from build_steps import report, write_clip
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
AUDIO = bc.AUDIO
CC0 = bc.CC0
MADE = ("Made here", "made here")
PARK = P / "park-ambiences"
BED_FILE_DB, BED_ROW, MUSIC_ROW = -20.0, 0.2, 0.35
LOOP_SECONDS, JOIN = 30.0, 1.5
MOMENT_SECONDS = 20.0


def at_db(x, db):
    return (x * (10 ** (db / 20) / (loudest_tenth(x) + 1e-9))).astype(np.float32)


def highpass(x, hz):
    """Take out the rumble under `hz` (the park recordings carry a city hum)."""
    s = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    s[f < hz] *= (f[f < hz] / hz) ** 2
    return np.fft.irfft(s, len(x)).astype(np.float32)


def loop(x, first):
    """LOOP_SECONDS from `first`, its end faded into the sound just before `first`, so it runs round with no seam."""
    j, a = int(JOIN * RATE), int(first * RATE)
    body = x[a:a + int(LOOP_SECONDS * RATE)].copy()
    ramp = np.linspace(0, 1, j)
    body[-j:] = body[-j:] * (1 - ramp) + x[a - j:a] * ramp
    return body


def fit(x):
    """Repeat a shorter sound to the loop's length."""
    return np.tile(x, int(np.ceil(LOOP_SECONDS * RATE / len(x))))[:int(LOOP_SECONDS * RATE)]


def sprinkle(calls, rng, every, seconds=LOOP_SECONDS):
    """Single calls placed every `every` seconds or so, each a bit softer or louder, none across the loop's end."""
    out = np.zeros(int(seconds * RATE), np.float32)
    t = rng.uniform(0.5, every)
    while t < seconds - 3:
        c = calls[int(rng.integers(len(calls)))]
        i = int(t * RATE)
        n = min(len(c), len(out) - i)
        out[i:i + n] += c[:n] * rng.uniform(0.5, 1.0)
        t += rng.uniform(every * 0.6, every * 1.4)
    return out


def calls(path, count, seconds):
    return [c / (np.abs(c).max() + 1e-9) for c in bc.slices(path, count, seconds, 0.15, gap=seconds)]


def beds(rng):
    birds = highpass(load(PARK / "park_ambience_birds.wav"), 220)
    wind = highpass(load(PARK / "park_ambience_wind.wav"), 120)
    river = highpass(load(PARK / "park_ambience_river.wav"), 150)
    night_wind = load(AUDIO / "night_wind_loop.ogg")
    chorus = load(P / "ambient-bird-sounds/birds-isaiah658.ogg")
    chirps = calls(P / "bird-chirping-sounds/birdchirping071414.wav", 3, 0.8)
    crows = calls(P / "crows-singing/Crows.ogg", 3, 1.2) + calls(P / "crow-caw/crow_caw.wav", 1, 0.6)
    park_birds = loop(birds, 75.0)
    breeze = fit(night_wind)
    warm = {
        "made": at_db(at_db(park_birds, -20) + at_db(breeze, -27), -20),
        "park": at_db(park_birds, -20),
        "chorus": at_db(fit(loop(np.tile(chorus, 2), 2.0)[:len(chorus)]), -20),
        "brook": at_db(at_db(park_birds, -20) + at_db(loop(river, 435.0), -26) + at_db(breeze, -30), -20),
        "sparse": at_db(at_db(breeze, -24) + at_db(sprinkle(chirps, rng, 4.0), -22), -20),
    }
    autumn = {
        "made": at_db(at_db(loop(wind, 210.0), -22) + at_db(park_birds, -30) + at_db(sprinkle(crows, rng, 9.0), -24), -20),
        "crows": at_db(at_db(breeze, -22) + at_db(sprinkle(crows, rng, 6.0), -22), -20),
        "wind": at_db(loop(wind, 210.0), -20),
        "warm": warm["made"],
    }
    return warm, autumn


def piece(x, seconds=10.0, fade=0.8):
    y = x[:int(seconds * RATE)].copy()
    n = int(fade * RATE)
    y[:n] *= np.linspace(0, 1, n)
    y[-n:] *= np.linspace(1, 0, n)
    return y


def with_music(bed, music):
    """MOMENT_SECONDS of the day: the music and the bed at the levels the game plays them, turned up together for a phone."""
    n = int(MOMENT_SECONDS * RATE)
    out = music[:n] * MUSIC_ROW + np.tile(at_db(bed, BED_FILE_DB), 2)[:n] * BED_ROW
    return piece(at_db(out, -14), MOMENT_SECONDS, 1.5)


def card(name, line, x, source, licence):
    return dict(name=name, line=line, made=[piece(x)], source=source, licence=licence)


PARK_SRC = "Thimras, Park ambiences, https://opengameart.org/content/park-ambiences"


def page(warm, autumn, moments):
    groups = [
        ("W", "Spring and summer days (pick one)", [
            card("Birds and breeze (made)", "Birds in the trees over a soft breeze.", warm["made"], "Made from Thimras' park birds and the game's night wind", MADE),
            card("Park birds (found)", "Birdsong in a park, nothing else.", warm["park"], PARK_SRC, CC0),
            card("Bird chorus (found)", "A busier chorus of small birds.", warm["chorus"], "isaiah658, Ambient bird sounds, https://opengameart.org/content/ambient-bird-sounds", CC0),
            card("Brook and birds (made)", "Birds with a small stream running somewhere near.", warm["brook"], "Made from Thimras' park birds and river and the game's night wind", MADE),
            card("Breeze and a few chirps (made)", "Mostly breeze, a bird now and then: the calmest.", warm["sparse"], "Made from syncopika's bird chirping and the game's night wind", MADE)]),
        ("WM", "The moment: a summer day with the music", [
            dict(name=n, line="20 s of the day music with the bed under it, at the game's levels.", made=[x], source=s, licence=l, raw=True) for n, x, s, l in moments["warm"]]),
        ("A", "Autumn days (pick one)", [
            card("Wind, few birds, far crows (made)", "A stronger wind, a few birds left, a crow now and then.", autumn["made"], "Made from Thimras' park wind and birds, IgnasD's crows and zeroisnotnull's crow", MADE),
            card("Crows over breeze (made)", "Breeze and crows calling, no small birds.", autumn["crows"], "Made from IgnasD's crows, zeroisnotnull's crow and the game's night wind", MADE),
            card("Park wind (found)", "Wind in the trees, nothing else.", autumn["wind"], PARK_SRC, CC0),
            card("Same as summer", "No autumn of its own: the summer bed all year but winter.", autumn["warm"], "The first summer card", MADE)]),
        ("AM", "The moment: an autumn day with the music", [
            dict(name=n, line="20 s of the day music with the bed under it, at the game's levels.", made=[x], source=s, licence=l, raw=True) for n, x, s, l in moments["autumn"]]),
    ]
    sub = ("A quiet nature bed under the day music, so the day is not music only. Made beds (labelled made) mix free sounds with "
           "the night wind already in the game; found ones (labelled found) are free CC0 recordings from OpenGameArt. The cards "
           "play 10 s of the bed alone; the moments play it under the day music at the game's levels. The first card of each is "
           "what goes in if you pick nothing else. Winter days keep their wind. Nobody has listened yet. Hover or tap a name for the source.")
    then = [
        ("Spring and summer", "The bed plays all day under the music, fades in at dawn and out at dusk, when the night wind takes over."),
        ("Autumn", "Its own bed if you pick one, else the summer one. The falling leaves rustle on top as today."),
        ("Winter", "No change: winter days keep their wind."),
        ("Loudness", "As quiet as the night wind: about 14 dB under the music, so it sits behind it."),
        ("Free to use", "Every found sound is CC0, listed in CREDITS.md and the game's LICENSES.md."),
    ]
    return dict(title="Day nature sounds", sub=sub, seconds=10, fade=0.8, then=then, groups=groups)


def main():
    rng = np.random.default_rng(1126)
    warm, autumn = beds(rng)
    music = load(AUDIO / "music_day.ogg")[int(30 * RATE):]
    moments = {
        "warm": [("Birds and breeze (made)", with_music(warm["made"], music), "Made", MADE),
                 ("Park birds", with_music(warm["park"], music), PARK_SRC, CC0),
                 ("Brook and birds (made)", with_music(warm["brook"], music), "Made", MADE),
                 ("Music only, today", piece(at_db(music[:int(MOMENT_SECONDS * RATE)] * MUSIC_ROW, -14), MOMENT_SECONDS, 1.5), "The day music as it plays now", ("In the game today", "today"))],
        "autumn": [("Wind, few birds, far crows (made)", with_music(autumn["made"], music), "Made", MADE),
                   ("Crows over breeze (made)", with_music(autumn["crows"], music), "Made", MADE),
                   ("Park wind", with_music(autumn["wind"], music), PARK_SRC, CC0)],
    }
    bc.build(page(warm, autumn, moments), "day-bed.html")
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        # His picks on FTT-267 (26 Nov): W0, W4, W2 for spring and summer, A0, A1, A2 for autumn. A loop row with several
        # clips plays them one after another (SoundPlayer NextTrack), so each gets soft ends: no click where two meet.
        picks = [("day_bed_warm_%d.ogg" % (i + 1), warm[k]) for i, k in enumerate(("made", "sparse", "chorus"))]
        picks += [("day_bed_autumn_%d.ogg" % (i + 1), autumn[k]) for i, k in enumerate(("made", "crows", "wind"))]
        for name, x in picks:
            report(name, write_clip(piece(x, LOOP_SECONDS, 1.0), AUDIO / name, BED_FILE_DB))


if __name__ == "__main__":
    main()
