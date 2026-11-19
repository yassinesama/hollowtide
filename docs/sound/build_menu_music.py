#!/usr/bin/env python3
"""Build docs/sound/menu-music.html: the start menu's music, for Yassine's pick (19 Nov 2026, game design: calm and a
little ominous, loopable, found ones first, the stand-in The Britons among them, each heard over the menu's picture).

Usage: build_menu_music.py <folder with the downloaded tracks> [--land <card>]
The folder holds Teller_of_the_Tales.mp3, Angevin.mp3 and Willow_and_the_Light.mp3 from incompetech.com (Kevin MacLeod,
CC-BY 4.0, like every track in the game). The Britons is read from the game's own file. Each card plays the first 45 s,
as the menu would from a cold start, and the loop join: the last 8 s running straight into the first 8 s, which is what
the menu plays each time the track comes round (a single clip loops in SoundPlayer). The made card is a bed of the
game's own night sounds. --land writes the picked card as music_menu.ogg at the day music's loudness.
Nobody has listened: the tracks were chosen from the composer's catalogue by mood and instruments.
"""
import base64
import html
import pathlib
import subprocess
import sys

import numpy as np

import build_music as BM
from build_choices import COLOURS, PAGE, drawing
from build_more_music import TARGET_LUFS, land, loudness
from build_wall_hits import mix
from measure_steps import RATE, load

HERE = pathlib.Path(__file__).resolve().parent
AUDIO = HERE.parents[1] / "unity/Assets/Hollowtide/Art/Audio"
PICTURE = HERE.parents[1] / "unity/Logs/menubackdrop/menu_backdrop.png"
FIRST = 45     # seconds from the start
SEAM = 8       # seconds each side of the loop join
# key, file (None: made here), name, what plays, track code, the composer's words, note
CARDS = [
    ("F0", "Teller_of_the_Tales.mp3", "Teller of the Tales", "Lute and guitar duet, 130 beats a minute, 3:32", "USUAN1400020",
     "Calming, mysterious, somber: a simple subtle plucked duet of ancient-inspired origins", "My first choice: the quiet lute sound of the day music, in a minor, uneasy mood. Its 6.5 s of silence at the end is cut, so it comes round with no gap."),
    ("F1", "Angevin.mp3", "Angevin", "Flute, lute, choir, soft percussion, 70 beats a minute, 4:41", "USUAN1200110",
     "Calming, dark, mystical, somber: a slow Renaissance-like piece", "The most ominous: a low choir under the flute. Its 3 s of silence at the end is cut."),
    ("F2", "Willow_and_the_Light.mp3", "Willow and the Light", "Harp, flute, voice, percussion, 90 beats a minute, 3:12", "USUAN1100591",
     "Mysterious, mystical: a dark overgrown forest with overtones of magic; the composer says it loops perfectly if cut right", "The most magical, a little less dark. Ends as loud as it starts (measured), so it loops with no gap."),
    ("F3", AUDIO / "music_day_the_britons.ogg", "The Britons (the stand-in now)", "Lute, recorder, flute, guitar, drums, 180 beats a minute, 5:07", "USUAN2600004",
     "Ren Faire, medieval: tavern music like from the olden days", "In the game now as the stand-in. Bright and quick: it is also one of the six day tracks, so the menu would sound like daytime."),
]
MADE = ("M0", None, "Night at the camp (made)", "The game's own night wind and crickets, the fire crackling, a far bell every 12 s, 60 s that loop",
        None, "Made here from sounds already in the game", "Not music: the camp at night. Adds the option of no tune at all.")


def made_bed(seconds=60.0):
    """The camp at night: wind and crickets under the fire, a far low bell every 12 s. Sixty seconds that loop."""
    wind = load(AUDIO / "night_wind_loop.ogg")
    crick = load(AUDIO / "night_crickets.ogg")
    fire = load(AUDIO / "night_fire_pops.ogg")
    n = int(seconds * RATE)
    tile = lambda x: np.resize(x, n).astype(np.float32)
    t = np.arange(int(4 * RATE)) / RATE
    bell = sum(a * np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, a, d in ((110, 1, 1.6), (220.7, 0.5, 1.0), (331.8, 0.3, 0.7), (553, 0.15, 0.4))).astype(np.float32)
    parts = [(tile(wind), 0, 0.5), (tile(crick), 0, 0.35), (tile(fire), 0, 0.45)]
    parts += [(bell, at, 0.25) for at in range(2, int(seconds) - 4, 12)]
    return mix(parts, seconds)


def to_wav(x, path):
    """Write the made bed as a wav so it goes through the same steps as the tracks."""
    import wave
    y = np.clip(x / max(1e-9, np.max(np.abs(x))) * 0.8, -1, 1)
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
        f.writeframes((y * 32767).astype("<i2").tobytes())


def clip(path, start, seconds, fade_in=0.03, fade_out=2.0):
    """A stretch of the track in stereo, at the same loudness as every card, as an mp3 inside the page."""
    out = subprocess.run(["ffmpeg", "-v", "error", "-ss", str(start), "-t", str(seconds), "-i", str(path),
                          "-af", f"loudnorm=I=-18:TP=-1.5,afade=t=in:d={fade_in},afade=t=out:st={max(0, seconds - fade_out)}:d={fade_out}",
                          "-map_metadata", "-1", "-ar", "44100", "-ac", "2", "-c:a", "libmp3lame", "-b:a", BM.BITRATE, "-f", "mp3", "-"],
                         capture_output=True, check=True).stdout
    return out


def seam(path, length):
    """The loop join: the last SEAM s straight into the first SEAM s, no fade at the join."""
    end = subprocess.run(["ffmpeg", "-v", "error", "-ss", str(length - SEAM), "-i", str(path), "-ar", "44100", "-ac", "2", "-f", "s16le", "-"], capture_output=True, check=True).stdout
    beg = subprocess.run(["ffmpeg", "-v", "error", "-t", str(SEAM), "-i", str(path), "-ar", "44100", "-ac", "2", "-f", "s16le", "-"], capture_output=True, check=True).stdout
    out = subprocess.run(["ffmpeg", "-v", "error", "-f", "s16le", "-ar", "44100", "-ac", "2", "-i", "-",
                          "-af", f"loudnorm=I=-18:TP=-1.5,afade=t=in:d=0.5,afade=t=out:st={2 * SEAM - 1}:d=1",
                          "-c:a", "libmp3lame", "-b:a", BM.BITRATE, "-f", "mp3", "-"], input=end + beg, capture_output=True, check=True).stdout
    return out


def trimmed(path, folder):
    """The track with its silent end cut (measured 19 Nov: Teller of the Tales ends in 6.5 s of silence, Angevin in 3 s),
    so it comes round with no gap. Everything after this, page and game file, uses the trimmed copy."""
    out = folder / ("trimmed_" + pathlib.Path(path).stem + ".wav")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(path), "-af", "areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse",
                    "-ar", "44100", "-ac", "2", str(out)], check=True)
    return out


def length_of(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)], capture_output=True, text=True, check=True).stdout
    return float(out.strip())


def b64(mp3):
    return "data:audio/mpeg;base64," + base64.b64encode(mp3).decode()


def card(i, c, path):
    key, _, name, plays, code, feel, note = c
    colour = COLOURS[i % len(COLOURS)]
    whole = length_of(path)
    x = load(path)
    first, join = clip(path, 0, FIRST), seam(path, whole)
    src = f'<a class="src" href="{BM.PAGE_OF}{code}" target="_blank" rel="noopener">Source page</a>' if code else ""
    lic = "CC-BY 4.0" if code else "made here"
    who = f"By Kevin MacLeod, incompetech.com. {BM.LICENCE} " if code else ""
    detail = html.escape(f"{who}{feel}. {note}")
    print(f"{key} {name}: {whole:.0f} s whole", flush=True)
    return f'''<section class="card" style="border-color:{colour}">
  <div class="top"><span class="num" style="background:{colour}">{key}</span><span class="tip nm" tabindex="0">{html.escape(name)}<span class="pop">{detail}</span></span></div>
  <p class="ln">{html.escape(plays)}</p>
  <div class="btns"><button data-track="t{key}a" data-label="{chr(9654)} First {FIRST} s">&#9654; First {FIRST} s</button><button data-track="t{key}b" data-label="{chr(9654)} Loop join">&#9654; Loop join</button></div>
  {drawing(x[: int(FIRST * RATE)], colour, FIRST)}
  <div class="bar"><i></i></div>
  <div class="chips"><span class="chip">{BM.minutes(whole)} then it starts again</span><span class="chip">{lic}</span>{src}</div>
  <script type="text/plain" id="t{key}a">{b64(first)}</script>
  <script type="text/plain" id="t{key}b">{b64(join)}</script>
</section>'''


def picture(folder):
    small = folder / "menu_backdrop_small.jpg"
    subprocess.run(["sips", "-Z", "720", "-s", "format", "jpeg", "-s", "formatOptions", "70", str(PICTURE), "--out", str(small)], capture_output=True, check=True)
    return "data:image/jpeg;base64," + base64.b64encode(small.read_bytes()).decode()


STYLE = """<style>
.menu { position:sticky; top:0; z-index:5; background:#14171c; padding:8px 0; }
.menu img { display:block; width:100%; max-width:720px; border-radius:8px; }
.menu p { margin:6px 0 0; font-size:13px; color:#aeb4bb; }
.card .btns { display:flex; gap:8px; }
</style>"""


def main():
    folder = pathlib.Path(sys.argv[1])
    bed = folder / "night_at_the_camp.wav"
    to_wav(made_bed(), bed)
    paths = [trimmed(c[1] if isinstance(c[1], pathlib.Path) else folder / c[1], folder) for c in CARDS] + [bed]
    if "--land" in sys.argv:
        pick = sys.argv[sys.argv.index("--land") + 1]
        k = [c[0] for c in CARDS + [MADE]].index(pick)
        land(paths[k], "music_menu.ogg")
        return
    cards = [card(i, c, p) for i, (c, p) in enumerate(zip(CARDS + [MADE], paths))]
    body = (f'<div class="menu"><img src="{picture(folder)}" alt="The start menu\'s picture"><p>The start menu\'s picture: press play below and look here.</p></div>\n'
            f'<h3>Found, the composer of the day music</h3>\n<div class="cards">\n' + "\n".join(cards[:4]) + "\n</div>\n"
            f'<h3>Made here</h3>\n<div class="cards">\n' + cards[4] + "\n</div>")
    notes = [
        ("How it plays", "From its start when the menu opens, round and round while it stays open; it fades out when a game starts (world's change)."),
        ("Loop join", "The track's last 8 s running straight into its first 8 s: what you hear each time it comes round. A jump there means a bad loop."),
        ("Same loudness", "Every card here is at the same loudness; the pick goes in the game as loud as the day music (%.1f LUFS)." % TARGET_LUFS),
        ("Not heard by anyone", "Chosen from the composer's catalogue by mood (calm, dark, mysterious) and old instruments."),
        ("Credit lines", "Kevin MacLeod, CC-BY 4.0: the picked title gets its credit line in the game and on the itch page."),
    ]
    then = '<h3>Good to know</h3>\n<div class="then">\n' + "\n".join(f'<div class="t"><span class="tip" tabindex="0">{a}<span class="pop">{html.escape(b)}</span></span></div>' for a, b in notes) + "\n</div>"
    sub = ("The start menu's music: calm and a little ominous, it loops while the menu is open. Picked 19 Nov: F2, Willow and the Light, in the game now. "
           "Found F0 to F3 (F3 The Britons was the stand-in), made M0. Each card plays the first %d s and the loop join. Tap a name for the author and the licence." % FIRST)
    head = PAGE.split("<script>")[0].replace("TITLE", "Menu music").replace("SUB", sub).replace("THEN", then).replace("</head>", BM.STYLE + STYLE + "</head>").replace("BODY", body)
    out = HERE / "menu-music.html"
    out.write_text(head + BM.SCRIPT + "\n</main></body></html>\n")
    print(f"wrote {out} {out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
