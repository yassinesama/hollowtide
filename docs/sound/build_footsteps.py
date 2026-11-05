#!/usr/bin/env python3
"""Build docs/sound/footsteps.html, the page where Yassine picks a footstep set by ear.

Usage: build_footsteps.py <folder with the unpacked packs>
Each step is cut to at most 0.30 s, made mono and levelled so the cards differ in sound, not in volume.
The steps go inside the page as mp3 text, and the page plays them the way the game does: a random
step, a little pitch change, one every 0.35 s.
"""
import base64
import json
import pathlib
import subprocess
import sys

import numpy as np

from measure_steps import RATE, envelope, load

HERE = pathlib.Path(__file__).resolve().parent
GAME_STEP = HERE.parents[1] / "unity/Assets/Hollowtide/Art/Audio/hero_step.ogg"
MAX_SECONDS = 0.30
FADE_OUT = 0.04
TARGET_DB = -20.0   # loudness of the loudest tenth of a second
CEILING_DB = -1.0   # never closer to the digital maximum than this
STEP_SECONDS = 0.35
HERO_SPEED = 3.0


def cards(packs):
    grass = packs / "cdogs/footsteps/grass"
    gravel = packs / "cdogs/footsteps/gravel"
    sand = packs / "fantozzi/Fantozzi-footsteps/flac"
    leather = packs / "leather/footsteps"
    return [
        dict(key="now", name="Today", line="One clip, every step", colour="#8b939d", files=[GAME_STEP],
             source="Kenney, RPG Audio, one footstep", url="https://opengameart.org/content/50-rpg-sound-effects",
             licence="CC0: free, no credit needed", short="CC0"),
        dict(key="grass", name="Grass", line="Soft steps on grass", colour="#2fa35a", files=[grass / f"{i}.ogg" for i in range(6)],
             source="congusbongus, Footsteps on different surfaces, from a recording by swuing", url="https://opengameart.org/content/footsteps-on-different-surfaces",
             licence="CC-BY 3.0: free, but both names must appear in the credits", short="CC-BY"),
        dict(key="earth", name="Soft earth", line="Fantozzi sand steps", colour="#c98a3c", files=[sand / f"Fantozzi-Sand{s}{i}.flac" for s in "LR" for i in (1, 2, 3)],
             source="Fantozzi, Footsteps (Grass/Sand and Stone). The author says the sand ones sound like grass too", url="https://opengameart.org/content/fantozzis-footsteps-grasssand-stone",
             licence="CC0: free, no credit needed", short="CC0"),
        dict(key="gravel", name="Gravel path", line="Crunchy dirt track", colour="#4b8fc9", files=[gravel / f"{i}.ogg" for i in (0, 3, 5, 6, 7, 9)],
             source="congusbongus, Footsteps on different surfaces, from a pack by Ali_6868", url="https://opengameart.org/content/footsteps-on-different-surfaces",
             licence="CC0 for these gravel steps: free, no credit needed", short="CC0"),
        dict(key="leather", name="Leather boots", line="Quiet boot, made not to tire", colour="#b56bd6", files=[leather / f"step_lth{n}.ogg" for n in ("1", "2", "33", "4")],
             source="HaelDB, Footsteps Leather, Cloth, Armor. Made for the role playing game Flare, where you hear them all the time", url="https://opengameart.org/content/footsteps-leather-cloth-armor",
             licence="CC0: free, no credit needed", short="CC0"),
    ]


def loudest_tenth(x):
    env = envelope(x, 441)
    if len(env) < 10:
        return float(np.sqrt(np.mean(x ** 2)))
    return float(np.sqrt(np.convolve(env ** 2, np.ones(10) / 10, "valid").max()))


def prepare(path):
    """Cut the silence before the step, cut the end, and fade the edges."""
    x = load(path)
    env = envelope(x)
    first = int(np.argmax(env > env.max() * 0.01))
    x = x[max(0, first * 441 - 44):]
    x = x[: int(MAX_SECONDS * RATE)].copy()
    fade = min(int(FADE_OUT * RATE), len(x))
    x[-fade:] *= np.linspace(1, 0, fade)
    x[:44] *= np.linspace(0, 1, 44)
    return x


def level(x):
    """Bring a step to the target, unless that would push its peak past the ceiling. Returns step and gain in dB."""
    want = 10 ** (TARGET_DB / 20) / (loudest_tenth(x) + 1e-9)
    most = 10 ** (CEILING_DB / 20) / (np.abs(x).max() + 1e-9)
    gain = min(want, most)
    return x * gain, 20 * np.log10(gain)


def to_mp3(x):
    out = subprocess.run(
        ["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-b:a", "96k", "-f", "mp3", "-"],
        input=x.astype(np.float32).tobytes(), capture_output=True, check=True,
    ).stdout
    return base64.b64encode(out).decode()


def drawing(x, colour):
    """The shape of one step, with a mark where the next step starts."""
    width, height, span = 240, 44, STEP_SECONDS + 0.02
    env = envelope(x, 110)
    top = max(env.max(), 1e-9)
    points = [(i * 110 / RATE / span * width, e / top * (height / 2 - 2)) for i, e in enumerate(env)]
    up = " ".join(f"{px:.1f},{height / 2 - py:.1f}" for px, py in points)
    down = " ".join(f"{px:.1f},{height / 2 + py:.1f}" for px, py in reversed(points))
    mark = STEP_SECONDS / span * width
    return (f'<svg class="wave" viewBox="0 0 {width} {height}" preserveAspectRatio="none" aria-hidden="true"><polygon points="{up} {down}" fill="{colour}"/>'
            f'<line x1="{mark:.1f}" x2="{mark:.1f}" y1="0" y2="{height}" stroke="#e6e8eb" stroke-dasharray="3 3"/></svg>')


def card_html(i, c):
    steps = [prepare(f) for f in c["files"]]
    levelled = [level(s) for s in steps]
    c["mp3"] = [to_mp3(s) for s, _ in levelled]
    gain = float(np.mean([g for _, g in levelled]))
    seconds = float(np.mean([len(s) for s in steps])) / RATE
    reached = float(np.mean([20 * np.log10(loudest_tenth(s)) for s, _ in levelled]))
    word = "added" if gain >= 0 else "taken off"
    detail = (f"Source: {c['source']}. Licence: {c['licence']}. Length: {seconds:.2f} s on average, cut to at most {MAX_SECONDS:.2f} s. "
              f"Loudness: {reached:.1f} dB after levelling, {abs(gain):.1f} dB {word} so every card plays at about the same volume.")
    pick = ""
    if c["key"] == "grass":
        pick = ('<span class="tip pick" tabindex="0">my guess<span class="pop">A guess from the numbers only: I cannot hear. '
                "These steps are the most even in length and loudness, and grass is what the map shows. Your ear decides.</span></span>")
    variants = "1 clip" if len(steps) == 1 else f"{len(steps)} different steps"
    colour = c["colour"]
    return f'''<section class="card" style="border-color:{colour}">
  <div class="top"><span class="num" style="background:{colour}">{i}</span><span class="tip nm" tabindex="0">{c["name"]}<span class="pop">{detail}</span></span>{pick}</div>
  <p class="ln">{c["line"]}</p>
  <div class="btns"><button data-card="{c["key"]}" data-do="one">&#9654; One step</button><button data-card="{c["key"]}" data-do="walk">&#9654; Walk 4 s</button></div>
  {drawing(steps[0], colour)}
  <div class="chips"><span class="chip">{variants}</span><span class="chip">{c["short"]}</span></div>
</section>'''


PAGE = """<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Hero footsteps</title>
<style>
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1000px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:30px 0 10px; } .sub { color:#aab2bc; margin:0 0 14px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:20; left:0; top:calc(100% + 6px); width:280px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.bar { display:flex; flex-wrap:wrap; gap:8px; align-items:center; background:#1c2128; border-radius:10px; padding:9px 12px; margin-bottom:14px; }
.lab { color:#aab2bc; font-size:14px; }
.speed { border:0; border-radius:12px; padding:5px 15px; background:#2d343d; color:#aab2bc; font:700 15px -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; cursor:pointer; }
.speed.on { background:#2fa35a; color:#fff; }
.cards { display:grid; grid-template-columns:repeat(2,1fr); gap:12px; }
.card { background:#1c2128; border:2px solid; border-radius:12px; padding:11px 13px; min-width:0; }
.top { display:flex; align-items:center; gap:8px; } .num { display:inline-block; width:28px; height:28px; line-height:28px; text-align:center; border-radius:50%; color:#14171c; font-weight:800; }
.nm { font-size:20px; font-weight:700; } .pick { margin-left:auto; background:#2fa35a; color:#fff; border-radius:12px; padding:2px 10px; font-size:13px; font-weight:700; }
.pick .pop { left:auto; right:0; }
.ln { margin:4px 0 8px; color:#cfd3d8; font-size:15px; }
.btns { display:flex; gap:8px; } button[data-do] { flex:1; border:0; border-radius:8px; padding:12px 6px; background:#2d343d; color:#e6e8eb; font:700 16px -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; cursor:pointer; }
button[data-do].on { background:#d9a441; color:#14171c; }
.wave { display:block; width:100%; height:44px; margin:9px 0 6px; }
.chips { display:flex; gap:6px; flex-wrap:wrap; } .chip { background:#2d343d; border-radius:12px; padding:3px 10px; font-size:13px; font-weight:600; }
.then { display:grid; grid-template-columns:repeat(3,1fr); gap:10px; }
.t { background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:10px 12px; font-size:15px; }
@media (max-width:760px) {
  .cards, .then { grid-template-columns:1fr; }
  .pop, .pick .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
}
</style></head><body><main>
<h1>Hero footsteps</h1>
<p class="sub">Pick one by number. Nothing here is in the game yet. Hover or tap a name for the source.</p>
<div class="bar"><span class="tip lab" tabindex="0">Game speed<span class="pop">PACE_TIP</span></span>
<button class="speed on" data-speed="1">1x</button><button class="speed" data-speed="2">2x</button><button class="speed" data-speed="3">3x</button>
<span class="tip lab" tabindex="0">Shape of one step<span class="pop">The coloured shape is one step, loud where it is tall. The dashed line is where the next step starts at 1x. A step that ends before the line stays clean.</span></span></div>
<div class="cards">
CARDS
</div>
<h3>Comes with your pick</h3>
<div class="then">
<div class="t"><span class="tip" tabindex="0">Steps follow the feet<span class="pop">Today a clock plays a step every 0.35 s, even at game speed 3 when the hero covers three times the ground. Proposal: one step every 1.05 metres walked, so the sound always fits. This is a change in the player code, so it goes to the worker who owns it.</span></span></div>
<div class="t"><span class="tip" tabindex="0">Never the same step twice<span class="pop">Today the player picks at random, so with 5 clips the same one comes back 1 time in 5. Proposal: skip the one that just played. The page already does this.</span></span></div>
<div class="t"><span class="tip" tabindex="0">Silent on pause<span class="pop">From reading the code, the step clock keeps running while the game is paused, so a hero paused in mid walk may keep stepping. Not tried in the game yet.</span></span></div>
</div>
<script>
const DATA = STEPS;
const COLOURS = {};
let audio = null, speed = 1, playing = [], timer = null, activeButton = null;
const buffers = {};
function bytes(text) { const s = atob(text), b = new Uint8Array(s.length); for (let i = 0; i < s.length; i += 1) b[i] = s.charCodeAt(i); return b.buffer; }
async function steps(key) {
  if (!buffers[key]) buffers[key] = await Promise.all(DATA[key].map(t => audio.decodeAudioData(bytes(t))));
  return buffers[key];
}
function stop() {
  playing.forEach(s => { try { s.stop(); } catch (e) {} });
  playing = [];
  clearTimeout(timer);
  if (activeButton) activeButton.classList.remove('on');
  activeButton = null;
}
function hit(buffer, when) {
  const s = audio.createBufferSource(), g = audio.createGain();
  s.buffer = buffer;
  s.playbackRate.value = 1 + (Math.random() * 0.16 - 0.08);
  g.gain.value = 0.8;
  s.connect(g); g.connect(audio.destination);
  s.start(when);
  playing.push(s);
}
function order(count, length) {
  const list = []; let last = -1;
  for (let i = 0; i < count; i += 1) {
    let n = Math.floor(Math.random() * length);
    if (length > 1 && n === last) n = (n + 1) % length;
    list.push(n); last = n;
  }
  return list;
}
async function press(button) {
  const same = button === activeButton;
  stop();
  if (same) return;
  audio = audio || new (window.AudioContext || window.webkitAudioContext)();
  await audio.resume();
  const key = button.dataset.card, list = await steps(key);
  activeButton = button;
  button.classList.add('on');
  let seconds = 0.3;
  if (button.dataset.do === 'one') hit(list[Math.floor(Math.random() * list.length)], audio.currentTime + 0.02);
  else {
    const gap = key === 'now' ? STEP : STEP / speed;
    const picks = order(Math.round(4 / gap), list.length);
    picks.forEach((n, i) => hit(list[n], audio.currentTime + 0.05 + i * gap));
    seconds = picks.length * gap + 0.1;
  }
  timer = setTimeout(stop, seconds * 1000);
}
document.querySelectorAll('button[data-do]').forEach(b => b.addEventListener('click', () => press(b)));
document.querySelectorAll('.speed').forEach(b => b.addEventListener('click', () => {
  speed = Number(b.dataset.speed);
  document.querySelectorAll('.speed').forEach(o => o.classList.toggle('on', o === b));
}));
</script>
</main></body></html>
"""


def main():
    packs = pathlib.Path(sys.argv[1])
    data = cards(packs)
    body = "\n".join(card_html(i, c) for i, c in enumerate(data))
    metres = HERO_SPEED * STEP_SECONDS
    tip = (f"Pace used: hero speed {HERO_SPEED:.0f} metres per second, one step every {STEP_SECONDS} s, so one step per {metres:.2f} metres. "
           "2x and 3x play the proposal, steps that follow the feet. Card 0 stays at 0.35 s, because that is what the game does today at every speed.")
    page = (PAGE.replace("PACE_TIP", tip).replace("CARDS", body).replace("const COLOURS = {};\n", "")
            .replace("STEPS;", json.dumps({c["key"]: c["mp3"] for c in data}, separators=(",", ":")) + ";")
            .replace("? STEP :", f"? {STEP_SECONDS} :").replace("STEP / speed", f"{STEP_SECONDS} / speed"))
    (HERE / "footsteps.html").write_text(page)
    print(f"wrote {HERE / 'footsteps.html'} {len(page) // 1024} KB")


if __name__ == "__main__":
    main()
