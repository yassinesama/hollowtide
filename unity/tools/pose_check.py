#!/usr/bin/env python3
"""Solve a posed creature's table (docs/art/enemies/poses/<kind>.json) without Unity, the way PosedLook.cs does, under every
turn convention, and compare with feel's numbers: notes.strike_point, and <kind>.points.json when feel has written one
({"<pose>": {"<label>": {"part": "<part>", "local": [x,y,z], "at": [x,y,z]}}}). Prints which conventions match.
Usage: pose_check.py <kind> [--tol 0.05]"""
import itertools, json, math, re, sys
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]

def rot(axis, deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    m = np.eye(4)
    if axis == 'rx': m[1:3, 1:3] = [[c, -s], [s, c]]
    elif axis == 'ry': m[0, 0], m[0, 2], m[2, 0], m[2, 2] = c, s, -s, c
    else: m[0:2, 0:2] = [[c, -s], [s, c]]
    return m

def tr(v):
    m = np.eye(4); m[:3, 3] = v; return m

def solve(table, pose, signs, local_axes):
    """Each part: moves applied in order about its joint (parents first). signs: per axis multiplier. local_axes: turn about the
    part's current axes (intrinsic) instead of the model's (extrinsic)."""
    joints = {k: np.array(v, float) for k, v in table['joints'].items()}
    parents = table.get('parents') or {}
    delta = {}
    order = sorted(joints, key=lambda k: depth(k, parents))
    for name in order:
        pd = delta.get(parents.get(name), np.eye(4)) if parents.get(name) else np.eye(4)
        own = np.eye(4)
        joint = (pd @ np.append(joints[name], 1))[:3]
        for op, val in pose.get(name, []):
            if op not in ('move', 'rx', 'ry', 'rz'): continue   # e.g. ["hide", 1]: shown or hidden, not a motion
            if op == 'move':
                step = tr(np.array(val, float) * np.array([signs[3], 1, 1])); joint = (step @ np.append(joint, 1))[:3]
            else:
                r = rot(op, signs['xyz'.index(op[1])] * val)
                if local_axes:
                    basis = (own @ pd)[:3, :3]; R = np.eye(4); R[:3, :3] = basis @ r[:3, :3] @ basis.T; r = R
                step = tr(joint) @ r @ tr(-joint)
            own = step @ own
        delta[name] = own @ pd
    return delta

def depth(k, parents):
    d = 0
    while parents.get(k): k = parents[k]; d += 1
    return d

def glb_parents(kind):
    import struct
    for base in (ROOT / 'unity/Assets/Hollowtide/Art/Feel/enemies', ROOT / 'unity/Assets/Hollowtide/Art/Feel'):
        p = base / f'{kind}.glb'
        if p.exists(): break
    f = p.read_bytes(); n = struct.unpack('<I', f[12:16])[0]; g = json.loads(f[20:20 + n])
    out = {}
    for nd in g['nodes']:
        for c in nd.get('children', []): out[g['nodes'][c].get('name')] = nd.get('name')
    return out

def targets(kind, table):
    out = []
    note = (table.get('notes') or {}).get('strike_point', '')
    a = re.search(r'(\w+) part local \(([-\d.]+), ([-\d.]+), ([-\d.]+)\)', note)
    b = re.search(r'at (\S+) (?:about |it is at \([^)]*\): )([-\d.]+) m up and ([-\d.]+) m ahead', note)
    if a and b:
        pose = b.group(1) if b.group(1) in table['poses'] else next((k for k in table['poses'] if k.endswith('_' + b.group(1))), b.group(1))
        out.append((pose, 'strike', f'{kind}_{a.group(1)}', np.array([float(a.group(i)) for i in (2, 3, 4)]), (None, float(b.group(2)), float(b.group(3))), 0.5))
    pts = ROOT / f'docs/art/enemies/poses/{kind}.points.json'
    if pts.exists():
        for pose, labels in json.loads(pts.read_text()).items():
            for label, d in labels.items():
                out.append((pose, label, d['part'], np.array(d.get('local', [0, 0, 0]), float), tuple(d['at']), None))
    return out

def main():
    kind = sys.argv[1]; tol = float(sys.argv[sys.argv.index('--tol') + 1]) if '--tol' in sys.argv else 0.05
    table = json.loads((ROOT / f'docs/art/enemies/poses/{kind}.json').read_text())
    table['parents'] = {k: v for k, v in glb_parents(kind).items() if k in table['joints'] and v in table['joints']}
    tg = targets(kind, table)
    if not tg: print(f'{kind}: no numbers from feel to check against'); return 2
    best = None
    for sx, sy, sz, mx, local in itertools.product((1, -1), (1, -1), (1, -1), (1, -1), (False, True)):
        signs = (sx, sy, sz, mx); worst = 0; lines = []
        for pose, label, part, loc, want, t in tg:
            d = solve(table, table['poses'][pose], signs, local)
            # A part's point: its rest place is the joint table's numbers for the part origin, plus the local offset.
            p = (d[part] @ np.append(np.array(table['joints'][part]) + loc, 1))[:3]
            if want[0] is None: err = max(abs(p[1] - want[1]), abs(p[2] - want[2])); lim = t
            else: err = float(np.linalg.norm(p - np.array(want))); lim = tol
            worst = max(worst, err / lim)
            lines.append(f'{pose} {label}: {p[0]:.2f}, {p[1]:.2f}, {p[2]:.2f} (want {want}) off {err:.2f} m')
        tag = f'turns x{sx:+d} y{sy:+d} z{sz:+d}, moves x{mx:+d}, {"part axes" if local else "model axes"}'
        if best is None or worst < best[0]: best = (worst, tag, lines)
        if worst <= 1: print('MATCH', tag); [print('   ', l) for l in lines]
    print('closest:', best[1], f'(worst {best[0]:.2f} of the allowed)'); [print('   ', l) for l in best[2]]
    return 0 if best[0] <= 1 else 1

if __name__ == '__main__':
    sys.exit(main())
