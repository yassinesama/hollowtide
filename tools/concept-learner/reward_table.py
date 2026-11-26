"""The reward's terms as one picture for his card: one bar per term, its most points a night (or once), green earns, red costs,
marked new or changed against an older version of reward.json. Reads reward.json only.

Usage: python3 reward_table.py [--old <git ref>] [--out <png>]
  --old: the commit whose reward.json is the "before" (default: the version before the last change of the file)
"""
import argparse
import json
import os
import subprocess

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))


def load_old(ref):
    raw = subprocess.run(["git", "-C", HERE, "show", f"{ref}:tools/concept-learner/reward.json"], capture_output=True, text=True, check=True).stdout
    return {t["key"]: t for t in json.loads(raw)["terms"]}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--old", default=None)
    ap.add_argument("--out", default=os.path.join(HERE, "out", "reward-table.png"))
    a = ap.parse_args()
    doc = json.load(open(os.path.join(HERE, "reward.json")))
    if a.old is None:
        log = subprocess.run(["git", "-C", HERE, "log", "--format=%H", "-2", "--", "reward.json"], capture_output=True, text=True, check=True).stdout.split()
        a.old = log[1] if len(log) > 1 else log[0]
    old = load_old(a.old)
    rows = []
    for t in doc["terms"]:
        most = t.get("most")
        was = old.get(t["key"])
        tag = "NEW" if was is None else ("CHANGED" if (was.get("most"), was.get("numbers"), was.get("when")) != (most, t.get("numbers"), t.get("when")) else "")
        before = "" if was is None or was.get("most") == most else f"was {was.get('most')}"
        rows.append((t["name"], most, t["sign"], tag, before, t["points"].format(**t.get("numbers", {}), most=most)))
    gone = [(t["name"], t.get("most"), t["why"]) for t in doc.get("retired", [])]
    rows.sort(key=lambda r: (r[2] != "earns", -(r[1] or 0)))

    n = len(rows) + len(gone) + 3
    fig, ax = plt.subplots(figsize=(15, 0.36 * n + 1.2), facecolor="#16181d")
    ax.set_facecolor("#16181d")
    y = 0
    top = max(r[1] or 0 for r in rows)
    for name, most, sign, tag, before, how in rows:
        col = "#3fae5a" if sign == "earns" else "#d0453a"
        v = most if most is not None else top * 0.15
        ax.barh(y, v if sign == "earns" else -v, color=col, alpha=0.9 if most is not None else 0.35, height=0.7)
        label = f"{'+' if sign == 'earns' else '-'}{most if most is not None else 'no cap'}"
        ax.text(-top - 20, y, name, ha="right", va="center", color="white", fontsize=10, fontweight="bold" if tag else "normal")
        ax.text((v if sign == "earns" else -v) + (8 if sign == "earns" else -8), y, label, ha="left" if sign == "earns" else "right", va="center", color="white", fontsize=9)
        if tag:
            ax.text(top + 60, y, before if before else tag, ha="left", va="center", color="#f2b632" if tag == "NEW" else "#7fb3ff", fontsize=9, fontweight="bold")
        ax.text(top + 270, y, how[:95], ha="left", va="center", color="#b9bec8", fontsize=8)
        y -= 1
    y -= 1
    ax.text(-top - 20, y, "RETIRED (kept in the file with the reason)", ha="right", va="center", color="#9aa0aa", fontsize=10, fontweight="bold")
    y -= 1
    for name, most, why in gone:
        ax.text(-top - 20, y, name, ha="right", va="center", color="#9aa0aa", fontsize=10)
        ax.text(-top + 0, y, why[:150], ha="left", va="center", color="#7d838d", fontsize=8)
        y -= 1
    ax.axvline(0, color="#555", lw=1)
    ax.set_xlim(-top - 520, top + 980)
    ax.set_ylim(y, 1.5)
    ax.axis("off")
    ax.set_title(f"Bot reward, version {doc['version'].split(':')[0]}: most points a night (green earns, red costs)", color="white", fontsize=13, loc="left")
    os.makedirs(os.path.dirname(a.out), exist_ok=True)
    fig.savefig(a.out, dpi=110, bbox_inches="tight", facecolor=fig.get_facecolor())
    print(a.out)


if __name__ == "__main__":
    main()
