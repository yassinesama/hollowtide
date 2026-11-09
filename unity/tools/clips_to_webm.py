"""Turn the moment clips of picture runs into short muted webm files for the sound choice pages.

Usage: python3 unity/tools/clips_to_webm.py <pictures root> <out dir>

A test run with -clips writes <folder>/clips/<name>/frame_000.png and on, a frame every 0.1 s, plus moment.txt: the
frame the moment lands on (Feel/FeelClips.cs). This finds every such folder under the root and writes <out dir>/<name>.webm:
VP9, no audio track, 480 px wide, 10 frames a second, under 300 KB (it lowers the quality until it fits). It prints one
line per clip: its name, frames, length, the second the moment lands on, and the file size.
"""
import os
import subprocess
import sys

FPS, WIDTH, MOST_KB = 10, 480, 300


def encode(frames_dir, out, crf):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", os.path.join(frames_dir, "frame_%03d.png"),
                    "-vf", f"scale={WIDTH}:-2", "-pix_fmt", "yuv420p", "-c:v", "libvpx-vp9", "-b:v", "0", "-crf", str(crf), "-an", "-row-mt", "1", out], check=True)
    return os.path.getsize(out) / 1024


def main():
    root, out_dir = sys.argv[1], sys.argv[2]
    os.makedirs(out_dir, exist_ok=True)
    found = 0
    for here, dirs, files in sorted(os.walk(root)):
        if os.path.basename(os.path.dirname(here)) != "clips" or "frame_000.png" not in files:
            continue
        name = os.path.basename(here)
        frames = len([f for f in files if f.startswith("frame_") and f.endswith(".png")])
        moment = -1
        if "moment.txt" in files:
            moment = int(open(os.path.join(here, "moment.txt")).read().strip() or -1)
        out = os.path.join(out_dir, name + ".webm")
        crf = 36
        kb = encode(here, out, crf)
        while kb > MOST_KB and crf < 60:
            crf += 6
            kb = encode(here, out, crf)
        found += 1
        at = f"{moment / FPS:.1f} s" if moment >= 0 else "unknown"
        print(f"{name}: {frames} frames, {frames / FPS:.1f} s long, moment at {at}, {kb:.0f} KB (crf {crf})")
    print(f"{found} clips in {out_dir}")


if __name__ == "__main__":
    main()
