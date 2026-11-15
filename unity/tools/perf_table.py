#!/usr/bin/env python3
"""One line per sample (with its tag first when it was a measuring window: "night msaa off") of a <run>.perf.jsonl: time, phase, draw calls, set pass calls, frame ms, the frame timings
(main thread work, render thread, graphics chip, true cost) and the vsync and frame rate target.

Usage: python3 -I unity/tools/perf_table.py <run>.perf.jsonl
"""
import json
import sys


def pair(s, k):
    v = s.get(k)
    return f"{v[0]:6.1f}/{v[1]:5.1f}" if isinstance(v, list) and len(v) >= 2 else "     -     "


def main(path):
    t0 = None
    print("tag                            t phase  calls setpass  frame   p95 | main avg/worst render       gpu         cost     | vsync fps  ours  sim")
    with open(path) as f:
        for line in f:
            try:
                s = json.loads(line)
            except ValueError:
                continue
            if s.get("kind") != "sample":
                continue
            t0 = s["t"] if t0 is None else t0
            ours = sum(v[0] for v in s.get("parts", {}).values() if isinstance(v, list))
            print(f"{s.get('tag', ''):28} {s['t'] - t0:4.0f} {s.get('phase', '-'):>5} {s.get('draw_calls', '-'):>6} {s.get('setpass_calls', '-'):>7} {s.get('frame_ms_avg', 0):6.1f} {s.get('frame_ms_p95', 0):5.1f} | "
                  f"{pair(s, 'cpu_main_ms')} {pair(s, 'cpu_render_ms')} {pair(s, 'gpu_ms')} {pair(s, 'frame_cost_ms')} | "
                  f"{s.get('vsync', '-'):>5} {s.get('target_fps', '-'):>3} {ours:5.1f} {s.get('sim_step_ms_avg', 0):4.1f}")


if __name__ == "__main__":
    main(sys.argv[1])
