"""One bar per night: how many monsters come, coloured by kind, for one map as it is now and as it was at a git commit, side
by side (21 Nov, night6-jump: his review picture for a change of the nights). Bosses are written on top of their night.
Usage: python3 -I content/night_bars.py <map stem> <git ref for before> <out.png>
Example: python3 -I content/night_bars.py abbey HEAD docs/playtest/2026-11-21-nights/abbey-nights.png"""
import json
import os
import subprocess
import sys

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt   # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
ENEMIES = json.load(open(os.path.join(HERE, "enemies.json")))
# dark, readable colours, one per kind; a kind not listed gets grey
COLOURS = {"runner": "#8d6e63", "bat": "#5e35b1", "bone_archer": "#c62828", "exploder": "#ef6c00", "bone_clogger": "#6d4c41",
           "shield_husk": "#1565c0", "husk": "#2e7d32", "ram_carrier": "#ad1457", "carrion_kite": "#00838f",
           "skeleton_catapult": "#4e342e", "bone_drakeling": "#d84315", "golem": "#455a64"}


def nights(m):
    """[(night, {kind: count}, [bosses])] for a map's waves, every rift added."""
    w = m.get("waves") or json.load(open(os.path.join(HERE, "waves.json")))
    rifts = max(1, len(m.get("rifts", [])))
    out = []
    for n in w.get("nights", []):
        rows = ([(r["enemy"], r.get("count", 0) * rifts) for r in n.get("perRift", [])] + [(r["enemy"], r.get("count", 0)) for r in n.get("total", [])]
                + [(r["enemy"], r.get("count", 0)) for rs in n.get("byRift", {}).values() for r in rs])
        kinds, bosses = {}, [b["enemy"] for b in n.get("bosses", [])] + ([n["boss"]] if n.get("boss") else [])
        for e, c in rows:
            if ENEMIES.get(e, {}).get("boss"):
                bosses += [e] * c
            elif c > 0:
                kinds[e] = kinds.get(e, 0) + c
        out.append((n["night"], kinds, bosses))
    return out


def panel(ax, data, title, top):
    order = [k for k in COLOURS if any(k in d for _, d, _ in data)] + sorted({k for _, d, _ in data for k in d} - set(COLOURS))
    xs = [n for n, _, _ in data]
    base = [0] * len(data)
    for k in order:
        h = [d.get(k, 0) for _, d, _ in data]
        ax.bar(xs, h, bottom=base, color=COLOURS.get(k, "#757575"), label=k.replace("_", " "), width=0.75)
        base = [b + v for b, v in zip(base, h)]
    for x, total, (_, _, bosses), prev in zip(xs, base, data, [None] + base[:-1]):
        step = f"\nx{total / prev:.1f}" if prev else ""
        ax.text(x, total + top * 0.01, f"{total}{step}", ha="center", va="bottom", color="white", fontsize=8,
                fontweight="bold" if prev and total > 1.5 * prev else "normal")
        if bosses:
            ax.text(x, total + top * 0.09, "\n".join(sorted(set(b.replace("_", " ") for b in bosses))), ha="center", va="bottom", color="#ffb74d", fontsize=6)
    ax.set_title(title, color="white", fontsize=12)
    ax.set_xticks(xs)
    ax.set_xlabel("night", color="white")
    ax.set_ylim(0, top * 1.25)
    ax.tick_params(colors="white")
    ax.set_facecolor("#1e1e1e")
    for s in ax.spines.values():
        s.set_color("#555")


def main(stem, ref, out):
    now = json.load(open(os.path.join(HERE, "maps", f"{stem}.json")))
    old = json.loads(subprocess.run(["git", "-C", ROOT, "show", f"{ref}:content/maps/{stem}.json"], capture_output=True, text=True, check=True).stdout)
    a, b = nights(old), nights(now)
    top = max(sum(d.values()) for _, d, _ in a + b)
    fig, axes = plt.subplots(1, 2, figsize=(16, 6.5), facecolor="#121212")
    panel(axes[0], a, f"{stem}: before (white number = monsters, xN = times the night before)", top)
    panel(axes[1], b, f"{stem}: after", top)
    handles, labels = {}, {}
    for ax in axes:
        for h, l in zip(*ax.get_legend_handles_labels()):
            handles.setdefault(l, h)
    fig.legend(list(handles.values()), list(handles.keys()), loc="lower center", ncol=8, facecolor="#1e1e1e", labelcolor="white", frameon=False)
    fig.tight_layout(rect=(0, 0.08, 1, 1))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    fig.savefig(out, dpi=110, facecolor=fig.get_facecolor())
    print(f"wrote {out}")


if __name__ == "__main__":
    main(*sys.argv[1:4])
