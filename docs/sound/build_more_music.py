#!/usr/bin/env python3
"""More day music like Thatched Villagers (13 Nov 2026, Yassine: "find some other song of the same sort. The type is perfect, just more").

Usage:
  build_more_music.py <folder with the downloaded mp3s>            builds docs/sound/more-music.html
  build_more_music.py <folder with the downloaded mp3s> --land     also writes the DAY tracks into the game's audio folder

Every track is by Kevin MacLeod (incompetech.com), CC-BY 4.0, like the one playing now. The day tracks are wired in content/sounds.json
(music.day plays them in turn); the spares and the night cards are on the page only. Landing makes each track as loud in the game as
Thatched Villagers is: that file is imported with Unity's normalize on, which lifts its peak (-4.1 dB) to full scale, so it plays at about
-16.7 + 4.1 = -12.6 LUFS. The new files are made at that loudness with a limiter at -1 dB and imported with normalize off.
"""
import html
import json
import pathlib
import re
import subprocess
import sys
import uuid

import build_music as BM
from build_choices import PAGE

HERE = pathlib.Path(__file__).resolve().parent
AUDIO = HERE.parents[1] / "unity/Assets/Hollowtide/Art/Audio"
NOW = AUDIO / "music_day.ogg"
TARGET_LUFS = -12.6
BM.FIRST_KEY = 9     # rounds one and two used 0 to 8, so a key always means one track

# file, name, what plays, track code on incompetech, the composer's words, note, game file (None: not wired)
DAY = [
    ("Village_Consort.mp3", "Village Consort", "Recorders, gemshorn, guitar, drums, 95 beats a minute", "USUAN1700007", "Bright, bouncy, relaxed: a pixel medieval village", "The closest twin: same pace and the same pipes over guitar. It was on the round two page.", "music_day_village_consort.ogg"),
    ("Pippin_the_Hunchback.mp3", "Pippin the Hunchback", "Flute, lute, guitar, drums, 150 beats a minute", "USUAN1400005", "Understated medieval piece, loops", "Same album as Thatched Villagers. It was on the round two page.", "music_day_pippin.ogg"),
    ("Minstrel_Guild.mp3", "Minstrel Guild", "Shawm, recorder, fiddle, pipes, percussion", "USUAN1200098", "Music from the 1400s, a lively piece for a town or tavern", "Same album. Livelier, with a reedy shawm on top.", "music_day_minstrel_guild.ogg"),
    ("Master_of_the_Feast.mp3", "Master of the Feast", "Crumhorns, lute, guitar, zither, flute, percussion, 122 beats a minute", "USUAN1400019", "Old time party music, bright and uplifting", "Same village band sound, a bit more of a party.", "music_day_master_of_the_feast.ogg"),
    ("The_Britons.mp3", "The Britons", "Lute, recorder, flute, guitar, drums, 180 beats a minute", "USUAN2600004", "Tavern music like from the olden days", "The newest one (2026), and the longest, 5 minutes.", "music_day_the_britons.ogg"),
]
SPARE = [
    ("Fiddles_McGinty.mp3", "Fiddles McGinty", "Uilleann pipes, recorder, guitar, bass, percussion, 174 beats a minute", "USUAN1400051", "A jig or a reel, bright", "Same album, but Irish rather than medieval. Not wired; say if you want it.", None),
    ("Galway.mp3", "Galway", "Fiddle, flute, bass, guitar, drums, 110 beats a minute", "USUAN1700016", "Irish pub music, bright and relaxed", "Same album, a pub band with a bass. Not wired.", None),
    ("Lord_of_the_Land.mp3", "Lord of the Land", "Lute, flute, percussion, 112 beats a minute", "USUAN1400022", "Medieval, but mysterious", "The right instruments, a darker mood. Not wired.", None),
]
NIGHT = [
    ("Midnight_Tale.mp3", "Midnight Tale", "Guitar and lute, 73 beats a minute", "USUAN1900004", "Calm by the tavern fire", "Same album, the quiet side of it. Not wired: nights have no music, your 8 Nov pick.", None),
    ("Suonatore_di_Liuto.mp3", "Suonatore di Liuto", "Solo lute, 70 beats a minute", "USUAN1400023", "Simple background lute, mysterious and relaxed", "The softest one here. Not wired.", None),
    ("Enchanted_Journey.mp3", "Enchanted Journey", "Solo harp, 62 beats a minute", "USUAN1100799", "Calm, mystical", "Was the night pick of round two's script. Not wired.", None),
]


def loudness(path):
    err = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", "ebur128=peak=true", "-f", "null", "-"], capture_output=True, text=True).stderr
    tail = err[err.rindex("Summary:"):]
    return float(re.search(r"I:\s+(-?[\d.]+) LUFS", tail).group(1)), float(re.search(r"Peak:\s+(-?[\d.]+) dBFS", tail).group(1))


META = """fileFormatVersion: 2
guid: GUID
AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 1
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 1
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def land(src, name):
    i, _ = loudness(src)
    out = AUDIO / name
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(src), "-af", f"volume={TARGET_LUFS - i:.2f}dB,alimiter=limit=0.891:level=false",
                    "-map_metadata", "-1", "-ar", "44100", "-ac", "2", "-c:a", "vorbis", "-strict", "-2", "-q:a", "5", str(out)], check=True)   # ffmpeg's own Vorbis encoder, as the other sound scripts
    meta = out.with_name(out.name + ".meta")
    if not meta.exists():   # keep the guid of a file landed before, so Unity keeps its references
        meta.write_text(META.replace("GUID", uuid.uuid4().hex))
    li, lp = loudness(out)
    print(f"landed {out.name}: source {i:.1f} LUFS, now {li:.1f} LUFS, peak {lp:.1f} dB", flush=True)


def main():
    folder = pathlib.Path(sys.argv[1])
    if "--land" in sys.argv:
        for t in DAY:
            land(folder / t[0], t[6])
    li, lp = loudness(NOW)
    playing = ("music_day.ogg", "Thatched Villagers (playing now)", "Recorder, guitar, dulcimer, percussion, 95 beats a minute", "USUAN1100720", "Jovial, solid pace", f"Your pick of 8 Nov, for comparison. In the game at about {li - lp:.1f} LUFS ({li:.1f} in the file, lifted {-lp:.1f} dB by the import).")
    sections = []
    groups = [("D", "Day, in the rotation (6 tracks with the one playing now)", [(NOW.name, *playing[1:])] + [t[:6] for t in DAY], [AUDIO] + [folder] * len(DAY)),
              ("S", "Day spares, not wired", [t[:6] for t in SPARE], [folder] * len(SPARE)),
              ("N", "Night candidates, not wired", [t[:6] for t in NIGHT], [folder] * len(NIGHT))]
    n = 0
    for group, title, tracks, folders in groups:
        cards = []
        for t, f in zip(tracks, folders):
            cards.append(BM.card(group, n, t, f))
            n += 1
        sections.append(f'<h3>{html.escape(title)}</h3>\n<div class="cards">\n' + "\n".join(cards) + "\n</div>")
    notes = [
        ("How they play", "Each day starts the next track, and when one ends the next begins, never the same twice running (world's rotation in SoundPlayer.cs). Dusk still fades the music out; nights stay without music."),
        ("Same loudness", f"Each new track is made as loud in the game as Thatched Villagers, about {TARGET_LUFS} LUFS, with a limiter so nothing clips."),
        ("Not heard by anyone", "I cannot hear sound. They were chosen from the composer's catalogue by album, instruments and mood. Your ear decides: drop any card and I take it out of the rotation."),
        ("Credit lines", "All are Kevin MacLeod, CC-BY 4.0: each wired title gets its credit line in the game and on the itch page (docs/sound/CREDITS.md)."),
    ]
    then = '<h3>Good to know</h3>\n<div class="then">\n' + "\n".join(f'<div class="t"><span class="tip" tabindex="0">{a}<span class="pop">{html.escape(b)}</span></span></div>' for a, b in notes) + "\n</div>"
    sub = "More of the same sort, for the day. The D cards are in the game's rotation from the next release; S and N are only here. Each card plays 30 s from where the tune starts. Tap a name for the author and the licence."
    head = PAGE.split("<script>")[0].replace("TITLE", "More day music").replace("SUB", sub).replace("THEN", then).replace("</head>", BM.STYLE + "</head>").replace("BODY", "\n".join(sections))
    out = HERE / "more-music.html"
    out.write_text(head + BM.SCRIPT + "\n</main></body></html>\n")
    print(f"wrote {out} {out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
