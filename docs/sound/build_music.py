#!/usr/bin/env python3
"""Build docs/sound/music.html: round two of the page where Yassine picks day and night music.

Usage: build_music.py <folder with the downloaded tracks>
Each card plays 30 s starting where melody_scan.py finds the tune, in stereo, all at the same loudness, stored inside
the page. Nobody heard these: melody_scan.py reads the notes, and the card says what it read. Tracks are not kept in
the repo, their pages are linked on the cards. Round one is in git history.
"""
import base64
import html
import pathlib
import subprocess
import sys

from build_choices import COLOURS, PAGE, drawing
from measure_steps import RATE, load
from melody_scan import scan

HERE = pathlib.Path(__file__).resolve().parent
PREVIEW = 30
BITRATE = "80k"
FIRST_KEY = 6       # round one used 0 to 5, so a number always means one track
PAGE_OF = "https://incompetech.com/music/royalty-free/index.html?isrc="
LICENCE = "CC-BY 4.0: free, but the game and the itch page must name the author and link the source."
# file, name, what plays, track code on incompetech, words from the composer's own page, note
DAY = [
    ("Village_Consort.mp3", "Village Consort", "Recorders over guitar and drums, 95 beats a minute", "USUAN1700007", "Bright and bouncy, a pixel medieval village", "Best score of the 23 tracks the script read: a line that runs up and down the scale and comes back."),
    ("Thatched_Villagers.mp3", "Thatched Villagers", "Recorder, guitar, dulcimer, drums, 95 beats a minute", "USUAN1100720", "Jovial, solid pace, flutes and pipes", "The steadiest walking pulse of the three. The composer says it loops."),
    ("Pippin_the_Hunchback.mp3", "Pippin the Hunchback", "Flute, lute, guitar, drums, 150 beats a minute", "USUAN1400005", "Understated medieval piece", "The tune comes back less often than on the other two. The composer says it loops."),
]
NIGHT = [
    ("Enchanted_Journey.mp3", "Enchanted Journey", "Solo harp, 62 beats a minute", "USUAN1100799", "Calm, mystical, uplifting", "Harp only, no chimes. The best night score from the script."),
    ("Morning.mp3", "Morning", "Harp, classical guitar, flutes, 60 beats a minute", "USUAN2300003", "Bright, calming, relaxed", "The only night card with a flute. The name says morning, but it is the calmest flute and harp piece found."),
    ("Frost_Waltz.mp3", "Frost Waltz", "Celesta and glockenspiel over soft strings, 99 beats a minute", "USUAN1100516", "Calm but mysterious", "The only one with chimes, but its tune is the weakest: a short figure that repeats."),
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


def preview(path, start):
    """30 s from the tune, stereo, same loudness for all, short fades so it starts and ends clean."""
    made = subprocess.run(
        ["ffmpeg", "-v", "error", "-ss", str(start), "-t", str(PREVIEW), "-i", str(path), "-af", f"loudnorm=I=-18:TP=-1.5,afade=t=in:d=0.03,afade=t=out:st={PREVIEW - 2}:d=2",
         "-map_metadata", "-1", "-ar", "44100", "-ac", "2", "-c:a", "libmp3lame", "-b:a", BITRATE, "-f", "mp3", "-"],   # no source tags: they carry the whole track's length
        capture_output=True, check=True).stdout
    return "data:audio/mpeg;base64," + base64.b64encode(made).decode()


def minutes(seconds):
    return f"{int(seconds) // 60}:{int(seconds) % 60:02d}"


def card(group, i, track, folder):
    file, name, plays, code, feel, note = track
    path = folder / file
    read = scan(path)
    x = load(path)
    start = read["start"]
    colour = COLOURS[i % len(COLOURS)]
    key = f"{group}{i + FIRST_KEY}"
    detail = html.escape(f"By Kevin MacLeod, incompetech.com. {LICENCE} {feel}. {note} Script reading of this cut: one clear note stands out {read['lead'] * 100:.0f}% of the time, and {read['steps'] * 100:.0f}% of its moves are small steps.")
    print(f"{key} {name} from {start:.0f} s, lead {read['lead']:.2f}, steps {read['steps']:.2f}", flush=True)
    return f'''<section class="card" style="border-color:{colour}">
  <div class="top"><span class="num" style="background:{colour}">{key}</span><span class="tip nm" tabindex="0">{html.escape(name)}<span class="pop">{detail}</span></span></div>
  <p class="ln">{html.escape(plays)}</p>
  <div class="btns"><button data-track="t{key}" data-label="{chr(9654)} Play 30 s">&#9654; Play 30 s</button></div>
  {drawing(x[int(start * RATE): int((start + PREVIEW) * RATE)], colour, PREVIEW)}
  <div class="bar"><i></i></div>
  <div class="chips"><span class="chip">{minutes(len(x) / RATE)} whole track</span><span class="chip">from {minutes(start)}</span><span class="chip">CC-BY 4.0</span><a class="src" href="{PAGE_OF}{code}" target="_blank" rel="noopener">Source page</a></div>
  <script type="text/plain" id="t{key}">{preview(path, start)}</script>
</section>'''


def main():
    folder = pathlib.Path(sys.argv[1])
    sections = []
    for group, title, tracks in (("D", "Day: a walking tune", DAY), ("N", "Night: calm and melodic", NIGHT)):
        cards = "\n".join(card(group, i, t, folder) for i, t in enumerate(tracks))
        sections.append(f'<h3>{title}</h3>\n<div class="cards">\n{cards}\n</div>')
    notes = [
        ("Not heard by anyone", "I cannot hear sound. A script read the notes of 23 tracks and kept the ones with one clear tune that moves in small steps. It cannot tell if a tune is good, or if you would hum it. Your ear decides."),
        ("One composer", "All six are by Kevin MacLeod, from incompetech.com. Other libraries were closed, or were not free, or could not be downloaded here."),
        ("Credit line", "All six need one credit line in the game and on the itch page, with the track name, Kevin MacLeod, incompetech.com and the licence link."),
        ("Night has no music today", "Day music fades out at dusk and the night has only crickets. An N pick adds music at night, and the crickets can stay under it. If you want the night to stay as it is, pick no N."),
    ]
    then = '<h3>Comes with your pick</h3>\n<div class="then">\n' + "\n".join(f'<div class="t"><span class="tip" tabindex="0">{a}<span class="pop">{b}</span></span></div>' for a, b in notes) + "\n</div>"
    sub = "Round two. Pick one D for the day and one N for the night, or none. Each card plays 30 s from where the tune starts, not from the intro. Nobody has heard these yet, and nothing here is in the game. Hover or tap a name for the author and the licence."
    head = PAGE.split("<script>")[0].replace("TITLE", "Game music, round two").replace("SUB", sub).replace("THEN", then).replace("</head>", STYLE + "</head>").replace("BODY", "\n".join(sections))   # the audio goes in last: its text can hold a word like THEN by chance
    out = HERE / "music.html"
    out.write_text(head + SCRIPT + "\n</main></body></html>\n")
    print(f"wrote {out} {out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
