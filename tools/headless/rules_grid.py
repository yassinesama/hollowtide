#!/usr/bin/env python3
"""Rules bot dial grid (22 Nov): writes one plan per combination of two dials from a base rules plan.
usage: rules_grid.py <base.json> <out dir> <dial>=<v1,v2,..> <dial>=<v1,v2,..>
Then play each with make bots-play PLAN=<file> SEEDS=16 NIGHTS=8."""
import itertools, json, os, sys

base, out = sys.argv[1], sys.argv[2]
axes = [(a.split("=")[0], [float(v) for v in a.split("=")[1].split(",")]) for a in sys.argv[3:]]
plan = json.load(open(base))
os.makedirs(out, exist_ok=True)
for combo in itertools.product(*[vals for _, vals in axes]):
    p = json.loads(json.dumps(plan))
    name = "-".join(f"{k}{v:g}" for (k, _), v in zip(axes, combo))
    for (k, _), v in zip(axes, combo):
        p["rules"][k] = v
    p["name"] = name
    path = os.path.join(out, name + ".json")
    json.dump(p, open(path, "w"), indent=2)
    print(path)
