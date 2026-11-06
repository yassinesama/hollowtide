#!/usr/bin/env python3
"""Build docs/sound/music.html: the page where Yassine picks new day and night music.

Usage: build_music.py <folder with the downloaded tracks>
Each card plays the first PREVIEW seconds in stereo, all at the same loudness, stored inside the page. The card shows
the length of the whole track. Tracks are not kept in the repo, their pages are linked on the cards.
"""
import base64
import html
import pathlib
import subprocess
import sys

from build_choices import AUDIO, COLOURS, PAGE, drawing
from measure_steps import RATE, load

HERE = pathlib.Path(__file__).resolve().parent
PREVIEW = 60
BITRATE = "80k"
OGA = "https://opengameart.org/content/"
BY3 = "CC-BY 3.0"
BY4 = "CC-BY 4.0"
CC0 = "CC0"
LICENCE = {CC0: "CC0: free, no credit needed.", BY3: "CC-BY 3.0: free, but the game and the itch page must name the author and link the source.", BY4: "CC-BY 4.0: free, but the game and the itch page must name the author and link the source."}
# file, name, feel in five words, author, licence, page, note
DAY = [
    (AUDIO / "music_day_loop.wav", "Today", "The loop in game today", "RandomMind", CC0, "medieval-the-old-tower-inn", "A 50 s lute loop, to compare."),
    ("northern_isles.ogg", "Northern Isles", "Woodwind and strings, slightly Celtic", "Yubatake", BY4, "northern-isles", "The credit must name the username Yubatake and OpenGameArt."),
    ("grasslands.mp3", "GrassLands", "Mild medieval open world music", "DST", CC0, "grasslands-theme", ""),
    ("meadow_thoughts.ogg", "Meadow Thoughts", "Solo harp, nothing else playing", "Écrivain", CC0, "meadow-thoughts", ""),
    ("bards_tale.mp3", "The Bard's Tale", "Medieval fantasy tune, same composer", "RandomMind", CC0, "medieval-the-bards-tale", "Same composer as today's music, so it may feel close to it. A ready loop version exists."),
    ("orchestral_adventure.mp3", "Orchestral Adventure", "Short orchestral loop, epic feeling", "CodeManu", BY3, "orchestral-adventure", "Only 51 s, so it repeats often, like today's loop."),
]
NIGHT = [
    ("cavern_of_wonders.ogg", "The Cavern of Wonders", "Dark, wondrous, in awe, guarded", "Hitctrl", BY3, "rpg-the-cavern-of-wonders", "Made to loop. Credit: HitCtrl."),
    ("caves_of_sorrow.ogg", "Caves of Sorrow", "Title only: caves and sorrow", "Alexandr Zhelanov", BY3, "caves-of-sorrow", "The page has no description. Credit: Alexandr Zhelanov, https://soundcloud.com/alexandr-zhelanov"),
    ("forgotten_place.ogg", "Forgotten Place", "Sad, melancholic, a forgotten place", "Alexandr Zhelanov", BY3, "forgotten-place", "Credit: Alexandr Zhelanov, https://soundcloud.com/alexandr-zhelanov"),
    ("rising_moon.mp3", "Rising Moon", "Fantasy track for windy night", "RandomMind", CC0, "fantasy-rising-moon", ""),
    ("fantasy_night.mp3", "Fantasy Night", "Sweet relaxing town at night", "Amacnaughton", BY4, "fantasy-music-night-town", "Sold as calm, so it may not feel tense. Credit: Angus Macnaughton 2014."),
    ("harp_loop.ogg", "Soft Mysterious Harp", "Soft, mysterious harp, short loop", "VWolfdog", BY3, "soft-mysterious-harp-loop", "Only 55 s, so it repeats often."),
]
STYLE = """<style>
.btns button { flex:1; border:0; border-radius:8px; padding:12px 6px; background:#2d343d; color:#e6e8eb; font:700 16px -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; cursor:pointer; }
.btns button.on { background:#d9a441; color:#14171c; }
.bar { height:6px; background:#2d343d; border-radius:3px; margin:0 0 8px; overflow:hidden; } .bar i { display:block; height:100%; width:0; background:#d9a441; }
.ln { min-height:22px; } a.src { color:#e6e8eb; font-size:13px; font-weight:600; }
</style>"""
SCRIPT = """<script>
const player = new Audio();
let active = null;
function clear() { if (active) { active.classList.remove('on'); active.textContent = active.dataset.label; active.closest('.card').querySelector('.bar i').style.width = '0'; } active = null; }
player.addEventListener('ended', clear);
player.addEventListener('timeupdate', () => { if (active && player.duration) active.closest('.card').querySelector('.bar i').style.width = (player.currentTime / player.duration * 100) + '%'; });
document.querySelectorAll('.btns button').forEach(b => b.addEventListener('click', () => {
  const same = b === active;
  player.pause();
  clear();
  if (same) return;
  player.src = document.getElementById(b.dataset.track).textContent.trim();
  player.play();
  active = b; b.classList.add('on'); b.textContent = '\\u25A0 Stop';
}));
</script>"""


def preview(path):
    """First minute, stereo, same loudness for all, short fade at the end."""
    made = subprocess.run(
        ["ffmpeg", "-v", "error", "-t", str(PREVIEW), "-i", str(path), "-af", f"loudnorm=I=-18:TP=-1.5,afade=t=out:st={PREVIEW - 2}:d=2",
         "-ar", "44100", "-ac", "2", "-c:a", "libmp3lame", "-b:a", BITRATE, "-f", "mp3", "-"],
        capture_output=True, check=True).stdout
    return "data:audio/mpeg;base64," + base64.b64encode(made).decode()


def minutes(seconds):
    return f"{int(seconds) // 60}:{int(seconds) % 60:02d}"


def card(group, i, track, folder):
    file, name, feel, author, licence, page, note = track
    path = folder / file
    x = load(path)
    colour = COLOURS[i % len(COLOURS)]
    key = f"{group}{i}"
    full = len(x) / RATE
    detail = html.escape(f"By {author}. {LICENCE[licence]} {note}".strip())
    label = "&#9654; Play first minute" if full > PREVIEW else "&#9654; Play"
    return f'''<section class="card" style="border-color:{colour}">
  <div class="top"><span class="num" style="background:{colour}">{key}</span><span class="tip nm" tabindex="0">{html.escape(name)}<span class="pop">{detail}</span></span></div>
  <p class="ln">{html.escape(feel)}</p>
  <div class="btns"><button data-track="t{key}" data-label="{label.replace('&#9654;', chr(9654))}">{label}</button></div>
  {drawing(x[: PREVIEW * RATE], colour, min(full, PREVIEW))}
  <div class="bar"><i></i></div>
  <div class="chips"><span class="chip">{minutes(full)}</span><span class="chip">{licence}</span><a class="src" href="{OGA}{page}" target="_blank" rel="noopener">Source page</a></div>
  <script type="text/plain" id="t{key}">{preview(path)}</script>
</section>'''


def main():
    folder = pathlib.Path(sys.argv[1])
    sections = []
    for group, title, tracks in (("D", "Day: hopeful adventure", DAY), ("N", "Night: tense but melodic", NIGHT)):
        cards = "\n".join(card(group, i, t, folder) for i, t in enumerate(tracks))
        sections.append(f'<h3>{title}</h3>\n<div class="cards">\n{cards}\n</div>')
    notes = [
        ("Nobody has listened yet", "The five words on each card come from the author's own page, not from an ear. Trust your ear over them."),
        ("Each card is a first minute", "To keep the page light, each card plays the first minute at one shared loudness. The grey number is the whole track, and the source page plays all of it."),
        ("Night has no music today", "Day music fades out at dusk and the night has only crickets. An N pick adds music at night, and the crickets can stay under it. If you want the night to stay as it is, pick no N."),
        ("Credits", "A CC-BY pick adds one credit line to the game and the itch page. CC0 needs none."),
    ]
    then = '<h3>Comes with your pick</h3>\n<div class="then">\n' + "\n".join(f'<div class="t"><span class="tip" tabindex="0">{a}<span class="pop">{b}</span></span></div>' for a, b in notes) + "\n</div>"
    sub = "Pick one D for the day and one N for the night. Nothing here is in the game yet. Hover or tap a name for the author and the licence."
    head = PAGE.split("<script>")[0].replace("TITLE", "Game music").replace("SUB", sub).replace("THEN", then).replace("</head>", STYLE + "</head>").replace("BODY", "\n".join(sections))   # the audio goes in last: its text can hold a word like THEN by chance
    out = HERE / "music.html"
    out.write_text(head + SCRIPT + "\n</main></body></html>\n")
    print(f"wrote {out} {out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
