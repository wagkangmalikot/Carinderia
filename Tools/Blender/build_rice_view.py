"""
Kain Na! pictures for the "Cook rice" screen (GameManager.Wash.cs): the rice cooker's inner pot full of rice
grains (real meshes), the cloudy washing water, the clear water up to the line, your hand and a tabo.
The pot layers share one camera, so the game can lay them on top of each other.

    python3 Tools/Blender/build_rice_view.py [out_dir]
"""
import math
import os
import random
import sys

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaUI")
SIZE = 512
ELEV = math.radians(52)


def material(name, color, rough=0.5, metal=0.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Alpha"].default_value = alpha
    return m


def mesh_object(name, verts, faces, mat, smooth=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def lathe(name, profile, mat, seg=96):
    """(radius, z) points spun about Z; radius 0 closes the shape."""
    verts, rings, faces = [], [], []
    for r, z in profile:
        start = len(verts)
        n = 1 if r <= 1e-6 else seg
        verts += [(r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), z) for i in range(n)]
        rings.append(list(range(start, start + n)))
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            if len(a) == 1:
                faces.append((a[0], b[j], b[i]))
            elif len(b) == 1:
                faces.append((a[i], a[j], b[0]))
            else:
                faces.append((a[i], a[j], b[j], b[i]))
    return mesh_object(name, verts, faces, mat)


def rounded(ob, width):
    mod = ob.modifiers.new("Bevel", "BEVEL")
    mod.width, mod.segments = width, 3
    mod.limit_method = "ANGLE"


def rice_height(r):
    return 0.40 + 0.07 * max(0.0, 1 - (r / 0.93) ** 2)


def build_pot():
    alu = material("Aluminium", (0.62, 0.64, 0.66), 0.34, 1.0)
    dark = material("Line", (0.12, 0.13, 0.15), 0.6, 0.5)
    lathe("Pot", [(0, -0.02), (0.82, -0.02), (0.93, 0.03), (0.99, 0.14), (1.0, 0.82), (1.02, 0.84), (1.09, 0.845),
                  (1.11, 0.87), (1.09, 0.895), (1.0, 0.895), (0.965, 0.875), (0.95, 0.84), (0.945, 0.12),
                  (0.90, 0.07), (0, 0.06)], alu)
    # the water lines on the inside wall, on the far side where the camera sees them
    for k, z in enumerate((0.54, 0.62, 0.70)):
        half = 0.20 if k == 1 else 0.11
        pts = [(0.942 * math.cos(a), 0.942 * math.sin(a)) for a in
               (math.pi / 2 - half + 2 * half * i / 12 for i in range(13))]
        verts = [(x, y, z + dz) for x, y in pts for dz in (-0.009, 0.009)]
        mesh_object("Mark", verts, [(i * 2, i * 2 + 1, i * 2 + 3, i * 2 + 2) for i in range(12)], dark)


def build_rice():
    random.seed(7)
    white = [material("Grain%d" % i, c, 0.45) for i, c in
             enumerate(((0.90, 0.88, 0.80), (0.83, 0.80, 0.70), (0.95, 0.94, 0.89)))]
    bed = [(0, rice_height(0) - 0.035)]
    bed += [(r, rice_height(r) - 0.035) for r in (0.2, 0.4, 0.6, 0.8, 0.945)]
    lathe("Bed", list(reversed(bed)), white[1])
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
    proto = bpy.context.object
    meshes = []
    for m in white:
        me = proto.data.copy()
        me.materials.clear()
        me.materials.append(m)
        for p in me.polygons:
            p.use_smooth = True
        meshes.append(me)
    bpy.data.objects.remove(proto)
    for i in range(5200):
        r = 0.915 * math.sqrt(random.random())
        a = random.random() * 2 * math.pi
        ob = bpy.data.objects.new("Grain", meshes[random.choices((0, 1, 2), (6, 2, 2))[0]])
        ob.location = (r * math.cos(a), r * math.sin(a), rice_height(r) - 0.03 + 0.045 * random.random())
        ob.rotation_euler = (random.uniform(-0.45, 0.45), random.uniform(-0.45, 0.45), random.random() * 6.3)
        ob.scale = (0.046, 0.017, 0.015)
        bpy.context.scene.collection.objects.link(ob)


def water(name, z, mat):
    verts, faces, rings = [(0, 0, z)], [], []
    seg = 96
    for k in range(1, 17):
        r = 0.944 * k / 16
        start = len(verts)
        for i in range(seg):
            a = 2 * math.pi * i / seg
            wave = 0.006 * math.sin(11 * r + 3 * a) * (1 - r / 0.944)
            verts.append((r * math.cos(a), r * math.sin(a), z + wave))
        rings.append(list(range(start, start + seg)))
    for i in range(seg):
        faces.append((0, rings[0][i], rings[0][(i + 1) % seg]))
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            faces.append((a[i], b[i], b[j], a[j]))
    return mesh_object(name, verts, faces, mat)


def capsule_chain(points):
    """Balls along a path (point, radius): the voxel remesh melts them into one smooth limb."""
    obs = []
    for (p0, r0), (p1, r1) in zip(points, points[1:]):
        p0, p1 = Vector(p0), Vector(p1)
        steps = max(2, int((p1 - p0).length / (0.25 * min(r0, r1))))
        for s in range(steps + 1):
            t = s / steps
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r0 + (r1 - r0) * t, location=p0.lerp(p1, t))
            obs.append(bpy.context.object)
    return obs


def build_hand():
    """A right hand reaching in from the lower right, fingers curled down into the rice."""
    parts = []
    wrist = (0.34, -0.34, 0.16)
    parts += capsule_chain([((0.78, -0.82, 0.30), 0.19), (wrist, 0.135)])            # forearm
    fingers = [((-0.20, -0.08), (-0.50, 0.04), (-0.66, 0.10), 0.072),                # index .. little
               ((-0.12, 0.05), (-0.40, 0.29), (-0.53, 0.40), 0.075),
               ((0.02, 0.13), (-0.18, 0.43), (-0.28, 0.57), 0.071),
               ((0.17, 0.15), (0.05, 0.43), (0.00, 0.56), 0.061)]
    for knuckle, mid, tip, r in fingers:
        r *= 1.18
        parts += capsule_chain([((0.12, -0.14, 0.18), 0.17), ((*knuckle, 0.21), r * 1.15)])   # palm
        parts += capsule_chain([(wrist, 0.13), ((*knuckle, 0.21), r * 1.2), ((*mid, 0.15), r), ((*tip, 0.0), r * 0.82)])
    parts += capsule_chain([(wrist, 0.13), ((-0.02, -0.40, 0.14), 0.13), ((-0.27, -0.42, 0.08), 0.105),
                            ((-0.43, -0.35, 0.0), 0.085)])                              # thumb
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    hand = parts[0]
    hand.data.remesh_voxel_size = 0.014
    bpy.ops.object.voxel_remesh()
    mod = hand.modifiers.new("Smooth", "SMOOTH")
    mod.factor, mod.iterations = 0.8, 30
    hand.data.materials.clear()
    hand.data.materials.append(material("Skin", (0.55, 0.28, 0.17), 0.55))
    for p in hand.data.polygons:
        p.use_smooth = True


def build_tabo():
    """The plastic water dipper, tipped to pour to the left."""
    plastic = material("Tabo", (0.05, 0.28, 0.75), 0.25)
    cup = lathe("Cup", [(0, 0), (0.34, 0), (0.37, 0.03), (0.45, 0.52), (0.48, 0.55), (0.46, 0.58), (0.41, 0.55),
                        (0.34, 0.07), (0, 0.06)], plastic, seg=48)
    wet = material("InTabo", (0.35, 0.65, 0.85), 0.05, 0.0, 0.8)
    inside = water("InWater", 0.33, wet)
    inside.scale = (0.40, 0.40, 1)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0.74, 0, 0.47))
    handle = bpy.context.object
    handle.scale = (0.62, 0.13, 0.07)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    handle.data.materials.append(plastic)
    rounded(handle, 0.03)
    tip = bpy.data.objects.new("Tip", None)
    bpy.context.scene.collection.objects.link(tip)
    for o in (cup, inside, handle):
        o.parent = tip
    tip.rotation_euler = (0, math.radians(-38), 0)


def studio(ortho, target):
    scene = bpy.context.scene
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    cam.location = Vector(target) + Vector((0, -math.cos(ELEV), math.sin(ELEV))) * 8
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.85, 0.82, 0.78, 1)
    bg.inputs["Strength"].default_value = 0.65
    for loc, power, size in (((-3, -2, 4), 160, 2.0), ((3, 1, 3), 70, 1.5)):
        light = bpy.data.lights.new("L", "AREA")
        light.energy, light.size = power, size
        ob = bpy.data.objects.new("L", light)
        scene.collection.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (Vector((0, 0, 0.4)) - ob.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = -0.25
    return cam


def shoot(name, size=SIZE):
    scene = bpy.context.scene
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.filepath = os.path.join(OUT, "cook_" + name + ".png")
    bpy.ops.render.render(write_still=True)
    print("rendered", name)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    fresh()
    build_pot()
    build_rice()
    cam = studio(2.4, (0, 0, 0.45))
    shoot("rice_pot")
    milky = water("Cloudy", 0.56, material("Milky", (0.80, 0.77, 0.66), 0.12, 0.0, 0.88))
    shoot("rice_cloudy")
    milky.hide_render = True
    water("Clear", 0.62, material("Clear", (0.28, 0.55, 0.72), 0.03, 0.0, 0.30))
    shoot("rice_water")
    bpy.context.view_layer.update()
    at = world_to_camera_view(bpy.context.scene, cam, Vector((0, 0, 0.58)))
    print("water centre in the picture (from the top left): %.3f %.3f" % (at.x, 1 - at.y))

    fresh()
    build_hand()
    studio(1.75, (0.05, -0.1, 0.12))
    shoot("rice_hand", 256)

    fresh()
    build_tabo()
    studio(1.9, (0.2, 0, 0.35))
    shoot("rice_tabo", 256)


main()
