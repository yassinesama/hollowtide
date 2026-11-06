#!/usr/bin/env python3
"""Build the sound choice pages under docs/sound/: axe, pick, arrow, enemy death, dawn and dusk.

Usage: build_choices.py <folder with the unpacked packs>
Same idea as build_footsteps.py: every take is cut, made mono and levelled so the cards differ in sound,
not volume, then goes inside the page as mp3 text. The second button plays the sound the way the game does.
Packs are the ones listed in docs/sound/CREDITS.md.
"""
import pathlib
import sys

import numpy as np

from build_footsteps import loudest_tenth, to_mp3
from measure_steps import RATE, envelope, load

HERE = pathlib.Path(__file__).resolve().parent
AUDIO = HERE.parents[1] / "unity/Assets/Hollowtide/Art/Audio"
TARGET_DB = -20.0
CEILING_DB = -1.0
CC0 = ("CC0: free, no credit needed", "CC0")


def trim(x, seconds, fade):
    env = envelope(x)
    first = int(np.argmax(env > env.max() * 0.03))
    x = x[max(0, first * 441 - 44):][: int(seconds * RATE)].copy()
    n = min(int(fade * RATE), len(x))
    x[-n:] *= np.linspace(1, 0, n)
    x[:44] *= np.linspace(0, 1, 44)
    return x


def slices(path, count, seconds, fade, gap=0.25):
    """Find the loudest separate hits in a long recording and cut each one out."""
    x = load(path)
    env = envelope(x)
    rise = np.maximum(np.diff(env, prepend=0), 0)
    picked = []
    for i in np.argsort(rise)[::-1]:
        if all(abs(i - p) * 0.01 >= gap for p in picked):
            picked.append(int(i))
        if len(picked) == count:
            break
    return [trim(x[max(0, p * 441 - 441):], seconds, fade) for p in sorted(picked)]


def level(x):
    want = 10 ** (TARGET_DB / 20) / (loudest_tenth(x) + 1e-9)
    most = 10 ** (CEILING_DB / 20) / (np.abs(x).max() + 1e-9)
    gain = min(want, most)
    return x * gain, 20 * np.log10(gain)


def takes(card, page):
    """The cut takes of one card. A card can name whole files, or one long file to slice."""
    seconds = card.get("seconds", page["seconds"])
    fade = card.get("fade", page["fade"])
    if "made" in card:
        return card["made"]
    if "slice" in card:
        return slices(card["slice"], card["count"], seconds, fade)
    return [trim(load(f), seconds, fade) for f in card["files"]]


def drawing(x, colour, span):
    width, height = 240, 44
    env = envelope(x, 220)
    top = max(env.max(), 1e-9)
    points = [(i * 220 / RATE / span * width, e / top * (height / 2 - 2)) for i, e in enumerate(env)]
    up = " ".join(f"{px:.1f},{height / 2 - py:.1f}" for px, py in points)
    down = " ".join(f"{px:.1f},{height / 2 + py:.1f}" for px, py in reversed(points))
    return (f'<svg class="wave" viewBox="0 0 {width} {height}" preserveAspectRatio="none" aria-hidden="true">'
            f'<polygon points="{up} {down}" fill="{colour}"/></svg>')


COLOURS = ["#8b939d", "#2fa35a", "#c98a3c", "#4b8fc9", "#b56bd6"]


def card_html(i, card, page, group):
    made = takes(card, page)
    levelled = [(t, 0.0) if card.get("raw") else level(t) for t in made]
    mp3 = [to_mp3(t) for t, _ in levelled]
    key = f"{group}{i}"
    gain = float(np.mean([g for _, g in levelled]))
    seconds = float(np.mean([len(t) for t in made])) / RATE
    loud = float(np.mean([20 * np.log10(loudest_tenth(t)) for t, _ in levelled]))
    word = "added" if gain >= 0 else "taken off"
    licence, short = card["licence"]
    note = f" {card['note']}" if "note" in card else ""
    detail = (f"Source: {card['source']}. Licence: {licence}. Length: {seconds:.2f} s on average. "
              f"Loudness: {loud:.1f} dB after levelling, {abs(gain):.1f} dB {word} so every card plays at about the same volume.{note}")
    if card.get("raw"):
        detail = f"{card['source']}{note}"
    colour = COLOURS[i]
    second = (f'<button data-card="{key}" data-do="walk">&#9654; {page["run"]["label"]}</button>' if page.get("run") else "")
    takes_word = "1 take" if len(made) == 1 else f"{len(made)} different takes"
    html = f'''<section class="card" style="border-color:{colour}">
  <div class="top"><span class="num" style="background:{colour}">{group_label(group)}{i}</span><span class="tip nm" tabindex="0">{card["name"]}<span class="pop">{detail}</span></span></div>
  <p class="ln">{card["line"]}</p>
  <div class="btns"><button data-card="{key}" data-do="one">&#9654; {page.get("play", "Once")}</button>{second}</div>
  {drawing(made[0], colour, max(len(t) for t in made) / RATE)}
  <div class="chips"><span class="chip">{takes_word}</span><span class="chip">{short}</span></div>
</section>'''
    return html, key, mp3


def group_label(group):
    return "" if group == "c" else group


PAGE = """<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>TITLE</title>
<style>
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1000px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:30px 0 10px; } .sub { color:#aab2bc; margin:0 0 14px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:20; left:0; top:calc(100% + 6px); width:280px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.cards { display:grid; grid-template-columns:repeat(2,1fr); gap:12px; }
.card { background:#1c2128; border:2px solid; border-radius:12px; padding:11px 13px; min-width:0; }
.top { display:flex; align-items:center; gap:8px; } .num { display:inline-block; min-width:28px; height:28px; line-height:28px; padding:0 3px; box-sizing:border-box; text-align:center; border-radius:14px; color:#14171c; font-weight:800; }
.nm { font-size:20px; font-weight:700; }
.ln { margin:4px 0 8px; color:#cfd3d8; font-size:15px; }
.btns { display:flex; gap:8px; } button[data-do] { flex:1; border:0; border-radius:8px; padding:12px 6px; background:#2d343d; color:#e6e8eb; font:700 16px -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; cursor:pointer; }
button[data-do].on { background:#d9a441; color:#14171c; }
.wave { display:block; width:100%; height:44px; margin:9px 0 6px; }
.chips { display:flex; gap:6px; flex-wrap:wrap; } .chip { background:#2d343d; border-radius:12px; padding:3px 10px; font-size:13px; font-weight:600; }
.then { display:grid; grid-template-columns:repeat(2,1fr); gap:10px; }
.t { background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:10px 12px; font-size:15px; }
@media (max-width:760px) {
  .cards, .then { grid-template-columns:1fr; }
  .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
}
</style></head><body><main>
<h1>TITLE</h1>
<p class="sub">SUB</p>
BODY
THEN
<script>
const DATA = STEPS;
const RUN = RUNDATA;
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
function hit(buffer, when, jitter) {
  const s = audio.createBufferSource(), g = audio.createGain();
  s.buffer = buffer;
  s.playbackRate.value = 1 + (Math.random() * 2 - 1) * jitter;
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
  const start = audio.currentTime + 0.03;
  let seconds = 0;
  if (button.dataset.do === 'one') { const b = list[Math.floor(Math.random() * list.length)]; hit(b, start, 0); seconds = b.duration; }
  else {
    order(RUN.count, list.length).forEach((n, i) => {
      const at = i * RUN.gap + Math.random() * RUN.loose;
      hit(list[n], start + at, RUN.jitter);
      seconds = Math.max(seconds, at + list[n].duration);
    });
  }
  timer = setTimeout(stop, seconds * 1000 + 100);
}
document.querySelectorAll('button[data-do]').forEach(b => b.addEventListener('click', () => press(b)));
</script>
</main></body></html>
"""


def build(page, name):
    import json
    data = {}
    sections = []
    for group, title, cards in page["groups"]:
        html = []
        for i, card in enumerate(cards):
            piece, key, mp3 = card_html(i, card, page, group)
            html.append(piece)
            data[key] = mp3
        head = f"<h3>{title}</h3>" if title else ""
        sections.append(f'{head}{page.get("above", {}).get(group, "")}<div class="cards">\n' + "\n".join(html) + "\n</div>")
    then = ""
    if page.get("then"):
        items = "\n".join(f'<div class="t"><span class="tip" tabindex="0">{a}<span class="pop">{b}</span></span></div>' for a, b in page["then"])
        then = f'<h3>Comes with your pick</h3>\n<div class="then">\n{items}\n</div>'
    run = page.get("run") or {"count": 1, "gap": 0, "loose": 0, "jitter": 0}
    out = (PAGE.replace("TITLE", page["title"]).replace("SUB", page["sub"]).replace("BODY", "\n".join(sections)).replace("THEN", then)
           .replace("STEPS;", json.dumps(data, separators=(",", ":")) + ";")
           .replace("RUNDATA", json.dumps({k: run[k] for k in ("count", "gap", "loose", "jitter")})))
    path = HERE / name
    path.write_text(out)
    print(f"wrote {path} {len(out) // 1024} KB")


def pages(p):
    today_kenney = ("Kenney, RPG Audio", "the clip in the game today")
    wood = p / "woodhits/wood_impact"
    rub = p / "breaking"
    med = p / "medtex1"
    sfx = p / "sfx100"
    zom = p / "zombie/Voice Effects Zombie-Skeleton-Monster Human Male"
    mon = p / "monster/Monster-Sounds-Volume-2"
    gather = {"count": 4, "gap": 1.0, "loose": 0, "jitter": 0.08, "label": "Work 4 s"}
    same_key = ("One sound today for both", "Today the same clip plays for a tree and for a rock, the game has one sound name for gathering. Two sounds need a small change in the player code: use the item being gathered, wood or stone. The worker who owns it can do that.")
    never = ("Never the same hit twice", "With several takes the player may pick the same one twice in a row. Same small change as the footsteps.")
    rubberduck = "rubberduck, 75 CC0 breaking, falling and hit sfx, opengameart.org/content/75-cc0-breaking-falling-hit-sfx"
    axe = dict(title="Axe on a tree", sub="Pick one by number. Nothing here is in the game yet, and nobody has listened: the words on each card come from the pack names. Hover or tap a name for the source.", seconds=0.6, fade=0.08, run=gather, then=[same_key, never], groups=[("c", "", [
        dict(name="Today", line="One clip for tree and rock", files=[AUDIO / "hero_chop.ogg"], source=f"{today_kenney[0]}, {today_kenney[1]}", licence=CC0),
        dict(name="Wood thuds", line="Dry knocks on wood", files=[wood / f"impactwood{i:02d}.mp3.flac" for i in (1, 2, 3, 4, 5, 6)], source="Independent.nu, 35 wooden cracks, hits and destructions", licence=CC0),
        dict(name="Plank hits", line="Lighter, rounder knocks", files=sorted(rub.glob("bfh1_wood_hit_*.ogg"))[:6], source=rubberduck, licence=CC0),
        dict(name="Real chop", line="Cut from a tree chop recording", slice=p / "chop/chop-tree-fall.ogg", count=3, source="kheetor, Tree chop, fall, thud", licence=CC0, note="Cut by machine from one recording that is very loud, so it may sound harsh."),
        dict(name="Single wood hit", line="One heavy take", files=[p / "qubo/qubodupImpact/qubodupImpactWood.flac"], source="qubodup, Impact", licence=CC0),
    ])])
    pick = dict(title="Pick on rock", sub="Pick one by number. Nothing here is in the game yet, and nobody has listened: the words on each card come from the pack names. Hover or tap a name for the source.", seconds=0.6, fade=0.08, run=gather, then=[same_key, never], groups=[("c", "", [
        dict(name="Today", line="The axe clip, same as a tree", files=[AUDIO / "hero_chop.ogg"], source=f"{today_kenney[0]}, {today_kenney[1]}", licence=CC0),
        dict(name="Mining hits", line="Cut from a mining recording", slice=p / "mining/mining_1.ogg", count=5, source="jordan4ibanez, Mining sample", licence=CC0, note="Cut by machine from a 20 s recording."),
        dict(name="Rock hits", line="Stone on stone", files=sorted(rub.glob("bfh1_rock_hit_*.ogg"))[:6], source=rubberduck, licence=CC0),
        dict(name="Metal hammer", line="Bright metal strike", files=sorted((p / "tiny/sfx-cc0").glob("metal-hammer-hit-*.wav"))[:6], source="Vehicle, Fantasy sound effects tinysized", licence=CC0),
        dict(name="Single stone hit", line="One heavy take", files=[p / "qubo/qubodupImpact/qubodupImpactStone.flac"], source="qubodup, Impact", licence=CC0),
    ])])
    arrow = dict(title="Arrow tower shot", sub="Pick one by number. Nothing here is in the game yet, and nobody has listened: the words on each card come from the pack names. Hover or tap a name for the source.", seconds=0.7, fade=0.15,
                 run={"count": 8, "gap": 0.5, "loose": 0.1, "jitter": 0.08, "label": "2 towers 4 s"},
                 then=[("Quiet shots already fixed", "The table used to list two clips, and the player picked one at random each shot. One was about 25 dB quieter at its peak, so about half the shots were nearly silent. As a plain fix the game now plays only the louder clip, card 0. Any other pick still replaces it.")],
                 groups=[("c", "", [
        dict(name="Today", line="A short swish, every shot", files=[AUDIO / "shot_arrow_release.wav"], source="artisticdude, Swishes Sound Pack", licence=CC0),
        dict(name="Longbow", line="A real longbow release", files=[med / "English Longbow Shoot.wav"], source="Ben Jaszczak and Brian Nelson, Medieval sound effects: weapon textures", licence=CC0),
        dict(name="Crossbow", line="A heavier mechanical snap", files=[med / "Crossbow Shoot.wav"], source="Ben Jaszczak and Brian Nelson, Medieval sound effects: weapon textures", licence=CC0),
        dict(name="Short bow", line="Quick and small", files=[p / "battle/battle_sound_effects/Bow.wav"], source="Ogrebane, Battle sound effects (offered under several licences, we take CC0)", licence=CC0),
        dict(name="Before the fix", line="The two clips the game used to mix", files=[AUDIO / "shot_arrow_release.wav", AUDIO / "shot_arrow.ogg"], source="artisticdude, Swishes Sound Pack, and Kenney, RPG Audio", licence=CC0, note="This card is levelled per clip, so the quiet one is louder here than it was in the game."),
    ])])
    death = dict(title="Enemy death", sub="Pick one by number. Nothing here is in the game yet, and nobody has listened: the words on each card come from the pack names. Hover or tap a name for the source.", seconds=0.9, fade=0.15,
                 run={"count": 10, "gap": 0.0, "loose": 1.5, "jitter": 0.1, "label": "10 die"},
                 then=[("Tested with a whole batch", "A wave comes in groups of 10, so the second button plays 10 deaths within 1.5 s. A sound that is fine once can turn into noise here. The game plays at most 3 runner deaths at once, the page plays all 10, so the page is the worst case."), ("Other enemies keep their sounds", "This page is the skeleton runner, the enemy you hear most. Bat, ghost, golem and bosses stay as they are.")],
                 groups=[("c", "", [
        dict(name="Today", line="Very short bone rattle", files=[AUDIO / "die_runner.ogg"], source="congusbongus, Bones rattle", licence=CC0),
        dict(name="Bones falling", line="Longer rattle of bones", files=[p / "bones2/bones-2.wav"], source="AntumDeluge, Bones 2", licence=CC0),
        dict(name="Bone set", line="Six rattles from today's pack", files=sorted((p / "bonesrattle").glob("*.ogg"))[:6], source="congusbongus, Bones rattle", licence=CC0),
        dict(name="Zombie groan", line="A voice, not bones", files=[zom / f"zombieDeath{i}.wav" for i in (1, 2, 3, 4)], source="ArcadeParty, Zombie skeleton monster voice effects", licence=CC0),
        dict(name="Monster cry", line="A rough creature cry", files=[mon / f"Monster-{i}.wav" for i in (1, 2, 3, 4)], source="Ogrebane, Monster sound pack volume 2", licence=CC0),
    ])])
    horn = p / "horn"
    cues = dict(title="Dawn and dusk", sub="Pick one number for dusk (D) and one for dawn (M, for morning). Nothing here is in the game yet, and nobody has listened: the words on each card come from the pack names. Hover or tap a name for the source.", seconds=6.0, fade=0.6,
                then=[("Horn already cut", "The old horn ran 14 of the 20 seconds of dusk, the same call four times. As a plain fix the game now plays D1, the first call, about 3 s. Card D0 is the old one, to compare. Any other pick still replaces it."), ("Season change uses dawn too", "The same dawn clip, played lower, marks the change of season. Whatever you pick here changes that too, unless you want it kept apart.")],
                groups=[("D", "Dusk: they are coming", [
        dict(name="Old horn", line="Four calls, 14 s, gone since 5 Nov", files=[horn / "theircoming.ogg"], seconds=15, source="StumpyStrust, Their Coming", licence=CC0),
        dict(name="Today", line="The same horn, first call only", files=[AUDIO / "dusk_horn.ogg"], seconds=3.4, source="StumpyStrust, Their Coming", licence=CC0),
        dict(name="Second horn", line="Other take from the same pack", files=[horn / "theircoming3.ogg"], source="StumpyStrust, Their Coming", licence=CC0),
        dict(name="Gong", line="One deep strike", files=sorted(sfx.glob("gong*.ogg"))[:1], source="rubberduck, 100 CC0 SFX", licence=CC0),
        dict(name="Bell", line="A warning bell", files=sorted(sfx.glob("bell_*.ogg"))[:1], source="rubberduck, 100 CC0 SFX", licence=CC0),
    ]), ("M", "Dawn: the night is over", [
        dict(name="Today", line="Short rising jingle", files=[AUDIO / "dawn.ogg"], source="Kenney, 85 Short music jingles", licence=CC0),
        dict(name="Bell notes", line="A rising run of bells", files=[p / "bell/24.wav"], source="cynicmusic, Bell arpeggio 24", licence=CC0),
        dict(name="Small fanfare", line="A bright call", files=[p / "fanfare/fanfare_3.ogg"], source="fvcalderan, Classic fanfare lick", licence=CC0),
        dict(name="Morning air", line="Morning sounds, first 5 s", files=[p / "morning/amb_morning.ogg"], seconds=5, fade=1.5, source="Kresiek The Furry, Morning sounds perfect loop", licence=CC0),
        dict(name="Soft chime", line="A short reward chime", files=[p / "bell/gmae.wav"], source="HaelDB, Completion sound (offered under CC0 or OGA-BY 3.0, we take CC0)", licence=CC0),
    ])])
    return {"axe.html": axe, "pick.html": pick, "arrow.html": arrow, "enemy-death.html": death, "dawn-dusk.html": cues}


def main():
    for name, page in pages(pathlib.Path(sys.argv[1])).items():
        build(page, name)


if __name__ == "__main__":
    main()
