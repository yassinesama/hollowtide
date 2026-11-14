#!/usr/bin/env python3
"""Write a MADE UP perf file in the game's format, to build and try the dashboard before real runs exist (14 Nov 2026).

Usage: make_sample.py <output .perf.jsonl> [--minutes 40] [--seed 1] [--heavy]
Format: world's Bridge/PerfLog.cs (commit 315ed91): one "header", a "sample" every 5 s (memory, gc and cpu every 30 s only),
"event" lines for saves, plus sim_parts and "relink" events as they will come once shift-sim's API is synced.
Nothing in it is measured: frame time is made to follow belt items, memory creeps up, saves cause hitches.
--heavy makes a second, worse run, to try the side by side compare. The header says "sample": true and the dashboard warns.
"""
import json
import random
import sys


def arg(name, default):
    return type(default)(sys.argv[sys.argv.index(name) + 1]) if name in sys.argv else default


def main():
    out = sys.argv[1]
    minutes, seed, heavy = arg("--minutes", 40), arg("--seed", 1), "--heavy" in sys.argv
    rnd = random.Random(seed)
    day_len = 300.0   # made up: one game day is 5 minutes, dusk from 3:20, night from 3:40
    lines = [{"kind": "header", "sample": True, "note": "MADE UP sample, not measured", "run": "sample", "who": "tool", "build": "quick",
              "machine": "made up", "cores": 8, "memory_mb": 16384, "mode": "valley", "started": "2026-11-14T18:00:00"}]
    gc, t0 = 0, 12.0
    for k in range(int(minutes * 60 / 5)):
        t = t0 + (k + 1) * 5.0 + rnd.random() * 0.9   # a sample can land up to 1 s late (world)
        g = t - t0
        day = int(g // day_len) + 1
        into = g % day_len
        phase = 2 if into > 220 else 1 if into > 200 else 0
        items = int(60 + 2400 * (g / (minutes * 60)) ** 1.3 * (1.6 if heavy else 1.0))
        enemies = int((25 + 12 * day) * (1 if phase == 2 else 0.1) * (1 + rnd.random() * 0.3))
        buildings = 20 + 4 * day + k // 10
        drawn = items + enemies * 3 + buildings * 6 + 900
        sim_parts = {"roads": 0.05, "belts": 0.0009 * items * (9.0 if heavy else 1.0), "towers": 0.002 * buildings * (1 if phase == 2 else 0.2),
                     "units": 0.25, "enemies": 0.018 * enemies, "crowd": 0.004 * enemies, "projectiles": 0.006 * enemies * (1 if phase == 2 else 0.2),
                     "relink": 0.3 + rnd.random() * 0.05}
        sim = sum(sim_parts.values())
        parts = {"terrain_fog": 2.1 + rnd.random() * 0.2, "buildings_walls": 0.012 * buildings * 6, "belts": 0.0022 * items, "enemies": 0.03 * enemies,
                 "units_hero": 0.4, "shots_effects": 0.01 * enemies * (1 if phase == 2 else 0.1), "ui_bridge": 1.1 + rnd.random() * 0.3, "other_world": 0.6}
        frames = int(5 * 1000 / (sum(parts.values()) + sim * 20 / 60 + 4.5))
        avg = 5000 / frames
        worst = avg * (1.6 + rnd.random() * 0.8)
        save = k % 60 == 59
        if save:
            worst += 140 + rnd.random() * 60
        s = {"kind": "sample", "who": "tool", "t": round(t, 2), "tick": int(g * 20), "day": day, "phase": phase, "season": (day - 1) // 3 % 4, "speed": 1,
             "frames": frames, "frame_ms_avg": round(avg, 2), "frame_ms_p95": round(avg * 1.35, 2), "frame_ms_worst": round(worst, 2),
             "sim_step_ms_avg": round(sim, 3), "sim_step_ms_worst": round(sim * 2.2, 3), "steps": 100, "fill_ms_avg": 0.4, "fill_ms_worst": 1.1,
             "behind_ticks": max(0, int((sim + 0.4) * 100 / 50 - 95)), "dropped_ticks": 0, "belt_items": items, "enemies": enemies, "projectiles": enemies * 2 if phase == 2 else 0,
             "buildings": buildings, "units": 6 + day, "instances_drawn": drawn,
             "draw_calls": int(900 + drawn * 0.7), "batches": int(700 + drawn * 0.5), "setpass_calls": int(80 + buildings * 1.5),
             "parts": {a: [round(b, 3), round(b * 2.5, 3)] for a, b in parts.items()},
             "sim_parts": {a: [round(b, 3), round(b * 2.2, 3), 100] for a, b in sim_parts.items()}}
        if k % 6 == 5:
            gc += rnd.randint(2, 6) + (2 if items > 1500 else 0)
            mono = 120 + g / 60 * (2.2 if heavy else 0.9) + rnd.random() * 4
            s.update({"mono_heap_mb": round(mono, 1), "mono_used_mb": round(mono * 0.7, 1), "unity_alloc_mb": round(310 + mono * 0.6, 1),
                      "unity_reserved_mb": round(420 + mono * 0.6, 1), "rss_mb": round(820 + mono * 1.4, 1), "gc0": gc,
                      "cpu_percent": round(60 + avg * 3 + rnd.random() * 10, 1), "threads": 41,
                      "gfx_mb": round(380 + g / 60 * (6 if heavy else 2), 1), "texture_mb": round(520 + g / 60 * (4 if heavy else 0.5), 1), "mesh_mb": round(140 + buildings * 0.8, 1),
                      "material_mb": round(12 + day * 0.4, 1), "audio_mb": 64.0, "system_mb": round(900 + mono, 1),
                      "textures": 410 + (k // 6 if heavy else 0), "meshes": 300 + buildings * 2, "materials": 190 + day * 3, "gameobjects": 4000 + drawn, "objects": 21000 + drawn * 3})
        if k == 3 or (k > 3 and (k - 3) % 36 == 0):
            grow = g / 60
            lines.append({"kind": "breakdown", "t": round(t, 2),
                          "textures": {"fog_sheet": [1, 64.0], "terrain_albedo": [1, 42.7], "shadow_atlas": [1, 32.0], "ui_atlas": [2, 16.0],
                                       "item_icons": [1, 8.0], "rt_minimap": [int(1 + (grow if heavy else 0)), round(4.0 * (1 + (grow if heavy else 0)), 1)]},
                          "meshes": {"terrain_chunk": [64, 48.0], "belt_curve": [1, 0.2 + grow * 0.01], "wall_plank": [int(10 + grow), round(3 + grow * 0.3, 1)],
                                     "combined_trees": [16, 22.0], "tower_arrow": [buildings // 4, round(buildings * 0.05, 1)]},
                          "materials": {"Universal Render Pipeline/Lit": [120 + day * 2, 6.0], "Hollowtide/Belt": [3, 0.4], "UI/Default": [40, 1.0]},
                          "render_textures": ["fog_sheet 2048x2048 aa1 R8 x 4.0 MB", "shadow_atlas 2048x2048 aa1 Depth x 32.0 MB", "camera_target 1920x1080 aa4 ARGB32 x 31.6 MB"],
                          "renderers": 4000 + drawn // 2,
                          "renderers_by_place": {"World/Belts": items // 2, "World/Buildings": buildings * 6, "World/Trees": 1800, "World/Enemies": enemies * 3, "UI/Canvas": 220}})
        lines.append(s)
        if save:
            lines.append({"kind": "event", "event": "save", "ms": round(150 + rnd.random() * 70, 1), "tick": int(g * 20), "t": round(t - 1.2, 2), "kb": 900 + items // 3})
        if rnd.random() < 0.18:
            lines.append({"kind": "event", "event": "relink", "count": 1, "ms": round(2 + items * 0.004 * rnd.random(), 1), "worst_ms": 9.0, "tick": int(g * 20), "t": round(t - rnd.random() * 5, 2)})
    with open(out, "w") as f:
        for ln in lines:
            f.write(json.dumps(ln) + "\n")
    print("wrote", out, len(lines), "lines (MADE UP sample)")


if __name__ == "__main__":
    main()
