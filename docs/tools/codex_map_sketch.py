#!/usr/bin/env python3
"""Ask Codex (ChatGPT login, free image tool) to draw one map sketch.

Usage: codex_map_sketch.py <out_dir> <name> <brief_file> <variant text>

Writes <out_dir>/<name>.png and <out_dir>/<name>.txt (Codex's notes on the
layout and the decoration ideas it added). The shared brief holds the hard
layout rules, the variant text holds the theme of this one sketch.
"""
import pathlib
import subprocess
import sys


def main() -> int:
    out_dir = pathlib.Path(sys.argv[1]).resolve()
    name = sys.argv[2]
    brief = pathlib.Path(sys.argv[3]).read_text()
    variant = sys.argv[4]
    out_dir.mkdir(parents=True, exist_ok=True)
    png = out_dir / f"{name}.png"
    notes = out_dir / f"{name}.txt"
    image_prompt = brief.replace("{VARIANT}", variant)
    task = (
        "Call your image generation tool exactly once with the prompt below, verbatim. "
        f"Then copy the generated PNG to {png} . "
        "Then, as your final message, write plain text with three short parts: "
        "LAYOUT (where each numbered thing sits and why it plays well in a 20 minute game), "
        "THEME (the place in two sentences), "
        "ELEMENTS (eight decoration or mood elements a small 3D game could add to make this map "
        "immersive and beautiful, one line each). No other work, do not edit any other file.\n\n"
        "PROMPT:\n" + image_prompt
    )
    cmd = [
        "codex", "exec", "--skip-git-repo-check", "--ephemeral", "--color", "never",
        "-s", "workspace-write", "-C", str(out_dir), "-o", str(notes),
        "-c", 'model_reasoning_effort="low"', task,
    ]
    done = subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)
    if done.returncode != 0 or not png.exists():
        print(f"{name}: failed (exit {done.returncode})")
        print(done.stderr[-1500:])
        return 1
    print(f"{name}: wrote {png}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
