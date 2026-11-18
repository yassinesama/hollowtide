"""The bevel and lantern pass (feel, 18 Nov, Yassine's reference: softened edges, lanterns that glow at night).
Run in Blender after build_wood_set.py; it changes the loaded helpers for the rest of the run:

- every Shape.box built with chamfer 0 gets a soft bevelled edge sized to the box (up to 2 cm), so nothing reads as a
  sharp grey block; thin strips (under 4 cm) stay sharp, they are painted lines
- assemble() puts the glowing faces (flame, flame_light, holy_light) of every part in a second material named "glow"
  (world pushes it past 1 so the bloom catches it at night), the rest keeps the palette material
- lantern(s, at, arm): a small iron lantern with warm glass, hanging from a bracket on a wall, or standing on a post
"""
import bpy

GLOW_COLOURS = {"flame", "flame_light", "holy_light"}

if not getattr(Shape, "_soft", False):
    _box = Shape.box

    def _soft_box(self, centre, size, colour, chamfer=0.012, turn=0.0):
        small = min(size)
        if chamfer == 0.0 and small >= 0.04:
            chamfer = min(0.02, small * 0.18)
        return _box(self, centre, size, colour, chamfer=chamfer, turn=turn)

    Shape.box = _soft_box
    Shape._soft = True

    _assemble = assemble

    def glow_material():
        m = bpy.data.materials.get("glow")
        if m is None:
            m = bpy.data.materials["oak"].copy()
            m.name = "glow"
            bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
            tex = next(n for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
            m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.5
        return m

    def assemble(shapes, mat, pivots, children, empties=()):
        colours = {s.name: list(s.colour) for s in shapes if s.vuv is None}
        obs = _assemble(shapes, mat, pivots, children, empties)
        for ob in obs:
            cols = colours.get(ob.name)
            if ob.type != "MESH" or not cols or not any(c in GLOW_COLOURS for c in cols):
                continue
            ob.data.materials.append(glow_material())
            for poly in ob.data.polygons:
                if poly.index < len(cols) and cols[poly.index] in GLOW_COLOURS:
                    poly.material_index = 1
        return obs


def lantern(s, at, arm=None, size=1.0, post=True):
    """A lantern whose glass middle is at `at`. arm = (dx, dz): it hangs from a bracket that far back toward the wall;
    None: it stands on a short post under it (post=False: it sits on whatever is there, a post top)."""
    x, y, z = at
    k = size
    s.box((x, y, z), (0.11 * k, 0.15 * k, 0.11 * k), "flame_light", chamfer=0.0)                 # the warm glass
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            s.box((x + sx * 0.06 * k, y, z + sz * 0.06 * k), (0.022 * k, 0.17 * k, 0.022 * k), "iron_dark", chamfer=0.004)
    s.box((x, y - 0.09 * k, z), (0.15 * k, 0.03 * k, 0.15 * k), "iron_dark", chamfer=0.006)
    s.lathe((x, y + 0.085 * k, z), (x, y + 0.16 * k, z), [(0, 0.1 * k), (1, 0.02 * k)], "iron_dark", sides=4, smooth=False, angle=0.785)
    s.lathe((x, y + 0.16 * k, z), (x, y + 0.2 * k, z), [(0, 0.022 * k), (1, 0.022 * k)], "iron", sides=6, smooth=False)   # the ring
    if arm is not None:
        dx, dz = arm
        top = y + 0.26 * k
        s.beam((x, top, z), (x + dx, top, z + dz), 0.03 * k, "iron_dark")
        s.beam((x, top, z), (x, y + 0.2 * k, z), 0.012 * k, "iron_dark")
        s.beam((x + dx * 0.5, top, z + dz * 0.5), (x + dx, top - 0.14 * k, z + dz), 0.022 * k, "iron_dark")
        s.box((x + dx, top - 0.05 * k, z + dz), (0.06 * k, 0.16 * k, 0.06 * k), "iron_dark", chamfer=0.006)   # the wall plate
    elif post:
        s.box((x, (y - 0.1 * k) / 2, z), (0.07 * k, y - 0.1 * k, 0.07 * k), "frame", chamfer=0.01)
