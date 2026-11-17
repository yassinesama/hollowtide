# Light, sky, ground and a camera at the game's pitch for the ballista pictures. Run in Blender after build_ballista.py.
import math
import bpy
from mathutils import Vector

sc = bpy.context.scene
w = sc.world or bpy.data.worlds.new("sky")
sc.world = w
w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.55, 0.62, 0.72, 1)
bg.inputs[1].default_value = 0.9
if "sun" not in bpy.data.objects:
    l = bpy.data.lights.new("sun", "SUN")
    l.energy = 3.2
    l.angle = math.radians(8)
    s = bpy.data.objects.new("sun", l)
    sc.collection.objects.link(s)
    s.rotation_euler = (math.radians(48), math.radians(12), math.radians(35))
if "ground" not in bpy.data.objects:
    me = bpy.data.meshes.new("ground")
    me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", me)
    sc.collection.objects.link(g)
    m = bpy.data.materials.new("ground")
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (0.42, 0.55, 0.28, 1)
    p.inputs["Roughness"].default_value = 1.0
    me.materials.append(m)
cam = bpy.data.objects.get("shot_cam")
if cam is None:
    cam = bpy.data.objects.new("shot_cam", bpy.data.cameras.new("shot_cam"))
    sc.collection.objects.link(cam)
sc.camera = cam
sc.render.resolution_x, sc.render.resolution_y = 900, 900


def aim_camera(target, far, pitch_deg=50.0, yaw_deg=15.0, lens=50):
    """The game camera: pitch degrees down, from the south (Blender +y), turned yaw degrees about the target."""
    p, y = math.radians(pitch_deg), math.radians(yaw_deg)
    d = Vector((math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), math.sin(p)))
    cam.data.lens = lens
    cam.location = Vector(target) + d * far
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def shoot(path):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)
