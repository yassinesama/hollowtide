"""Where a creature's key points end up in every pose, so world can check its own pose player against the pictures with
plain numbers (feel, 19 Nov, asked by design for world: "the giant's club lands behind it").

Plain maths, no Blender scene: the same rule the pictures use (the creature kit's pose_copies and game_matrix), written out
here in the game's own axes so it can be read and copied:

  axes: x to the creature's right, y up, z forward (the way it walks and strikes). Metres. Origin: the model root, on the
  ground under the middle (the pictures may drop the whole model a few centimetres so the lowest foot touches the ground;
  these numbers do not).
  a part's place: its joint (joints[part], model axes at rest) minus its parent's joint gives where it sits in the parent.
  a pose entry [move, value, ...] for a part: R = R(first) @ R(second) @ ... (column vectors, so the last listed turn acts
  first on a point), every "move" [x, y, z] is summed into t. A point p in the part's own frame goes to its parent's frame
  as joint_offset + t + R @ p, and so on up to the root.
  rx a: (1,0,0 / 0,c,-s / 0,s,c); ry a: (c,0,s / 0,1,0 / -s,0,c); rz a: (c,-s,0 / s,c,0 / 0,0,1); c = cos a, s = sin a, a in
  degrees, right handed in these axes (rx positive turns +y toward +z).
"""
import json
import math


def _mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)] for i in range(3)]


def _app(m, v):
    return [sum(m[i][k] * v[k] for k in range(3)) for i in range(3)]


def _turn(kind, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return {"rx": [[1, 0, 0], [0, c, -s], [0, s, c]], "ry": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "rz": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[kind]


def _local(moves):
    r, t = [[1, 0, 0], [0, 1, 0], [0, 0, 1]], [0.0, 0.0, 0.0]
    for m in moves:
        kind = m[0]
        if kind in ("rx", "ry", "rz"):
            r = _mul(r, _turn(kind, float(m[1])))
        elif kind == "move":
            t = [t[i] + float(m[1][i]) for i in range(3)]
    return r, t


def place(piv, kids, pose, part):
    """The part's turn and origin in model axes for this pose."""
    parent = kids.get(part)
    r, t = _local(pose.get(part, []))
    off = [piv[part][i] - (piv[parent][i] if parent else 0.0) + t[i] for i in range(3)]
    if parent is None:
        return r, off
    pr, po = place(piv, kids, pose, parent)
    return _mul(pr, r), [po[i] + _app(pr, off)[i] for i in range(3)]


def point(piv, kids, pose, part, local):
    r, o = place(piv, kids, pose, part)
    return [round(o[i] + _app(r, list(local))[i], 3) for i in range(3)]


def write(path, piv, kids, poses, points):
    """Writes <kind>.points.json in the form world's checker (unity/tools/pose_check.py) reads:
    {pose: {label: {"part": part, "local": point in the part's own axes from its joint, "at": where it ends up}}}, "at" in
    the pose table's axes (the same as its joints), one entry per pose of the table. poses: {name: {part: [moves]}};
    points: {label: (part, local)}."""
    out = {}
    for pn, pose in poses.items():
        out[pn] = {n: {"part": p, "local": [round(float(c), 3) for c in loc], "at": point(piv, kids, pose, p, loc)} for n, (p, loc) in points.items()}
    json.dump(out, open(path, "w"), indent=1)
    print("wrote", path, len(out), "poses", len(points), "points")
