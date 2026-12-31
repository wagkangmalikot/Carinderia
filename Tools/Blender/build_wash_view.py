"""
Kain Na! pictures for the "Wash the dishes" screen (GameManager.Wash.cs): the sink with its faucet and dish rack,
a ceramic plate, the food left on it, the sponge, a bubble, the running water and a clean plate in the rack.

The background is laid out in the game's own stage pixels (840 x 330), so the game's positions line up with it.

    python3 Tools/Blender/build_wash_view.py [out_dir]
"""
import math
import os
import random
import sys

import bpy
import bmesh   # only importable after bpy
from mathutils import Vector

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaUI")
STAGE_W, STAGE_H = 840, 330
ELEV = math.radians(62)


def P(px, py, z=0.0):
    """World point that shows at stage pixel (px, py) when it sits at height z."""
    return ((px - STAGE_W / 2) / 100.0,
            ((STAGE_H / 2 - py) / 100.0 - z * math.cos(ELEV)) / math.sin(ELEV), z)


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


def lathe(name, profile, mat, seg=96, at=(0, 0, 0)):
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
                faces.append((a[0], b[i], b[j]))
            elif len(b) == 1:
                faces.append((a[i], b[0], a[j]))
            else:
                faces.append((a[i], b[i], b[j], a[j]))
    ob = mesh_object(name, verts, faces, mat)
    ob.location = at
    return ob


def tube(name, points, radius, mat):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth, cu.bevel_resolution = radius, 6
    cu.use_fill_caps = True
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for i, p in enumerate(points):
        sp.points[i].co = (*p, 1)
    cu.materials.append(mat)
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def box(name, size, at, mat, bevel=0.03, rot=(0, 0, 0)):
    x, y, z = (s / 2 for s in size)
    v = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z), (-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    ob = mesh_object(name, v, f, mat, smooth=False)
    ob.location, ob.rotation_euler = at, rot
    if bevel > 0:
        mod = ob.modifiers.new("Bevel", "BEVEL")
        mod.width, mod.segments = bevel, 3
        for p in ob.data.polygons:
            p.use_smooth = True
    return ob


def ball(at, radius, mat, scale=(1, 1, 1), sub=3, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=radius, location=at)
    ob = bpy.context.object
    ob.scale, ob.rotation_euler = scale, rot
    ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob


def rounded_loop(cx, cy, w, h, r, n=10):
    """Stage-pixel rectangle with round corners, as (px, py) points."""
    pts = []
    for sx, sy, a0 in ((1, -1, -90), (1, 1, 0), (-1, 1, 90), (-1, -1, 180)):
        ox, oy = cx + sx * (w / 2 - r), cy + sy * (h / 2 - r)
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((ox + r * math.cos(a), oy + r * math.sin(a)))
    return pts


def ring_mesh(name, loops, mat, fill_last=False, smooth=True):
    """Joins loops of the same length (lists of world points) into a surface."""
    n = len(loops[0])
    verts = [p for loop in loops for p in loop]
    faces = []
    for k in range(len(loops) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
    if fill_last:
        faces.append(tuple(range((len(loops) - 1) * n, len(loops) * n)))
    return mesh_object(name, verts, faces, mat, smooth)


def bubble_material():
    return material("Foam", (0.93, 0.96, 0.98), 0.12, 0.0, 0.92)


def build_background():
    random.seed(11)
    steel = material("Steel", (0.50, 0.53, 0.56), 0.28, 1.0)
    inner = material("Basin", (0.33, 0.37, 0.40), 0.36, 1.0)
    chrome = material("Chrome", (0.75, 0.77, 0.80), 0.10, 1.0)
    tiles = [material("Tile%d" % i, c, 0.2) for i, c in
             enumerate(((0.50, 0.72, 0.72), (0.57, 0.77, 0.76), (0.45, 0.67, 0.68)))]
    grout = material("Grout", (0.62, 0.64, 0.60), 0.8)
    wood = [material("Wood%d" % i, c, 0.55) for i, c in
            enumerate(((0.33, 0.17, 0.07), (0.38, 0.20, 0.085), (0.29, 0.145, 0.06)))]

    cx, cy, w, h = 230, 176, 396, 272

    # the tiled counter around the sink: the tiles and grout are cut to the sink's own outline
    outline = [P(px, py) for px, py in rounded_loop(cx, cy, w - 12, h - 12, 52)]
    n = len(outline)
    verts = [(x, y, z) for z in (-2.0, 1.0) for x, y, _ in outline]
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    faces += [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
    cutter = mesh_object("Cutter", verts, faces, grout, smooth=False)
    bm = bmesh.new()
    bm.from_mesh(cutter.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)   # the rounded corners can repeat a point
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(cutter.data)
    bm.free()
    cutter.hide_render = True

    def cut(ob):
        mod = ob.modifiers.new("Hole", "BOOLEAN")
        mod.operation, mod.object = "DIFFERENCE", cutter

    cut(box("Grout", (9.0, 4.6, 0.1), (0, 0, -0.06), grout, 0))
    tile = 0.56
    for i in range(-8, 9):
        for j in range(-5, 6):
            x, y = i * tile, j * tile
            cut(box("Tile", (tile - 0.025, tile - 0.025, 0.1), (x, y, -0.05), tiles[random.randrange(3)], 0.018))

    # the sink: a raised steel rim, walls going down, a floor
    loop = lambda dw, z, r: [P(px, py, z) if z >= 0 else (P(px, py)[0], P(px, py)[1], z)
                             for px, py in rounded_loop(cx, cy, w + dw, h + dw, r)]
    ring_mesh("Rim", [loop(16, -0.02, 62), loop(8, 0.07, 58), loop(-14, 0.08, 50), loop(-26, 0.04, 44)], steel)
    ring_mesh("Walls", [loop(-26, 0.04, 44), loop(-44, -0.55, 40), loop(-70, -0.68, 34)], inner, fill_last=True)

    # soapy water at the bottom, and foam gathered in the corners
    ring_mesh("Water", [loop(-46, -0.45, 40), loop(-200, -0.45, 20)],
              material("Water", (0.32, 0.62, 0.72), 0.04, 0.0, 0.55), fill_last=True)
    foam = bubble_material()
    for px, py, spread, count in ((82, 280, 34, 70), (378, 272, 36, 80), (372, 100, 22, 30), (86, 110, 18, 22),
                                  (230, 296, 46, 40)):
        for _ in range(count):
            a, d = random.random() * 6.3, spread * math.sqrt(random.random())
            x, y, _z = P(px + math.cos(a) * d, py + math.sin(a) * d * 0.55)
            r = random.uniform(0.035, 0.11) * (1 - d / spread * 0.5)
            ball((x, y, -0.45 + r * 0.6), r, foam, sub=2)

    # the faucet behind the sink, its spout over the middle
    base = P(230, 50)
    lathe("Base", [(0.17, 0), (0.17, 0.05), (0.10, 0.09), (0.085, 0.34), (0, 0.34)], chrome, 48, (base[0], base[1], 0.05))
    by = base[1]
    path = [(0, by, 0.3)]
    for i in range(0, 13):
        a = math.radians(180 - 15 * i)
        path.append((0 + base[0], by - 0.30 + 0.30 * -math.cos(a), 0.62 + 0.20 * math.sin(a)))
    path[0] = (base[0], by, 0.3)
    path.append((base[0], by - 0.60, 0.50))
    tube("Spout", path, 0.065, chrome)
    for side, c in ((-1, (0.05, 0.25, 0.75)), (1, (0.75, 0.07, 0.05))):
        hx, hy, _z = P(230 + side * 62, 46)
        lathe("Stem", [(0.09, 0), (0.09, 0.04), (0.05, 0.08), (0.045, 0.2), (0, 0.2)], chrome, 32, (hx, hy, 0.02))
        tube("Lever", [(hx, hy, 0.22), (hx + side * 0.2, hy - 0.04, 0.26)], 0.032, chrome)
        ball((hx, hy, 0.24), 0.05, material("Dot", c, 0.3))

    # the wooden drying board and the wire dish rack on it
    bx, by, _z = P(645, 182)
    for k in range(5):
        box("Plank", (3.62, 0.44, 0.09), (bx, by + (k - 2) * 0.455, 0.05), wood[k % 3], 0.03)
    wire = material("Wire", (0.80, 0.82, 0.85), 0.16, 1.0)
    for py, z in ((118, 0.40), (238, 0.40), (132, 0.14), (226, 0.14)):
        tube("Rail", [P(488, py, z), P(806, py, z)], 0.026, wire)
    for px in (488, 806):
        for z, a, b in ((0.40, 118, 238), (0.14, 132, 226)):
            tube("End", [P(px, a, z), P(px, b, z)], 0.026, wire)
        for py in (118, 238):
            x, y, _z = P(px, py, 0.40)
            tube("Leg", [(x, y, 0.09), (x, y, 0.40)], 0.026, wire)
    for i in range(12):   # the slots the plates stand in
        px = 496 + i * 29
        a, b = P(px, 140, 0.14), P(px, 218, 0.14)
        tube("Slot", [a, (a[0], a[1], 0.36)], 0.016, wire)
        tube("Slot", [a, b], 0.016, wire)
        tube("Slot", [b, (b[0], b[1], 0.30)], 0.016, wire)


PLATE = [(0, 0.0), (0.66, 0.0), (0.72, 0.02), (0.98, 0.16), (1.02, 0.19), (1.0, 0.215), (0.95, 0.215),
         (0.72, 0.11), (0.66, 0.085), (0.35, 0.08), (0, 0.08)]


def plate_meshes(at=(0, 0, 0)):
    china = material("China", (0.86, 0.85, 0.82), 0.12)
    blue = material("Band", (0.03, 0.16, 0.50), 0.2)
    lathe("Plate", PLATE, china, 128, at)
    lathe("Band", [(0.90, 0.195), (0.945, 0.2185), (0.955, 0.219)], blue, 128, at)
    lathe("Thin", [(0.775, 0.137), (0.79, 0.144)], blue, 128, at)


def blob(cx, cy, r, mat, height, lumps=0.35, seg=48):
    """A flat puddle with an uneven edge."""
    phase = [random.random() * 6.3 for _ in range(3)]
    edge = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        k = 1 + lumps * (0.5 * math.sin(3 * a + phase[0]) + 0.3 * math.sin(5 * a + phase[1])
                         + 0.2 * math.sin(8 * a + phase[2]))
        edge.append((math.cos(a) * r * k, math.sin(a) * r * k))
    loops = [[(cx + x * s, cy + y * s, z) for x, y in edge]
             for s, z in ((1.0, 0.0), (0.93, height * 0.6), (0.7, height), (0.2, height * 0.85))]
    ring_mesh("Blob", loops, mat, fill_last=True)


def build_dirt(kind):
    """The leftovers: adobo sauce, spilled rice, tomato sauce, bits of vegetables."""
    random.seed(20 + kind)
    if kind == 0:      # soy-and-vinegar sauce smeared, with peppercorns and a bay leaf
        sauce = material("Adobo", (0.11, 0.035, 0.006), 0.1, 0.0, 0.93)
        blob(0, 0, 0.55, sauce, 0.07)
        for _ in range(7):
            a, d = random.random() * 6.3, random.uniform(0.55, 0.85)
            blob(math.cos(a) * d, math.sin(a) * d, random.uniform(0.05, 0.12), sauce, 0.04, 0.2, 20)
        for x, y in ((-0.2, 0.1), (0.25, -0.18), (0.05, 0.28)):
            ball((x, y, 0.1), 0.07, material("Pepper", (0.03, 0.02, 0.012), 0.6))
        ball((0.12, 0.02, 0.09), 0.3, material("Bay", (0.10, 0.13, 0.02), 0.4), (1.0, 0.45, 0.08), rot=(0, 0, 0.7))
    elif kind == 1:    # rice grains in a film of sauce
        blob(0, 0, 0.5, material("Film", (0.30, 0.13, 0.02), 0.15, 0.0, 0.55), 0.025)
        rice = material("Rice", (0.90, 0.87, 0.74), 0.4)
        for _ in range(26):
            a, d = random.random() * 6.3, 0.7 * random.random() ** 0.7
            ball((math.cos(a) * d, math.sin(a) * d, 0.06), 1, rice, (0.13, 0.052, 0.045), 2,
                 (0, 0, random.random() * 6.3))
    elif kind == 2:    # red menudo sauce, smeared to one side
        red = material("Menudo", (0.40, 0.035, 0.005), 0.12, 0.0, 0.92)
        blob(-0.12, 0, 0.46, red, 0.08)
        for i in range(6):
            blob(0.2 + i * 0.12, -0.02 - i * 0.035, 0.24 - i * 0.032, red, 0.035, 0.25, 24)
        box("Carrot", (0.2, 0.2, 0.14), (-0.22, 0.08, 0.13), material("Carrot", (0.75, 0.22, 0.01), 0.5), 0.035,
            (0, 0, 0.5))
        ball((0.05, -0.2, 0.11), 0.09, material("Pea", (0.14, 0.30, 0.02), 0.35))
    else:              # greens and fried bits
        blob(0, 0, 0.48, material("Oil", (0.55, 0.30, 0.02), 0.08, 0.0, 0.6), 0.03)
        green = material("Green", (0.07, 0.19, 0.015), 0.45)
        crumb = material("Crumb", (0.42, 0.17, 0.025), 0.6)
        for _ in range(6):
            a, d = random.random() * 6.3, 0.55 * random.random()
            ball((math.cos(a) * d, math.sin(a) * d, 0.07), 1, green,
                 (random.uniform(0.16, 0.26), random.uniform(0.07, 0.12), 0.03), 2, (0.2, 0, random.random() * 6.3))
        for _ in range(14):
            a, d = random.random() * 6.3, 0.75 * random.random()
            ball((math.cos(a) * d, math.sin(a) * d, 0.06), random.uniform(0.035, 0.085), crumb,
                 (1, 0.8, 0.7), 1, (random.random(), random.random(), random.random() * 6.3))


def build_sponge():
    random.seed(5)
    yellow = material("Sponge", (0.90, 0.60, 0.02), 0.85)
    green = material("Scourer", (0.02, 0.22, 0.06), 0.95)
    box("Foam", (1.5, 0.95, 0.42), (0, 0, 0), yellow, 0.13)
    box("Pad", (1.5, 0.95, 0.17), (0, 0, 0.285), green, 0.06)
    hole = material("Hole", (0.55, 0.30, 0.005), 0.9)
    for _ in range(70):   # pores on the sides you see
        ball((random.uniform(-0.66, 0.66), -0.475, random.uniform(-0.14, 0.15)), random.uniform(0.012, 0.038), hole,
             (1, 0.25, 1), 1)
    fibre = material("Fibre", (0.06, 0.34, 0.10), 0.9)
    for _ in range(260):
        ball((random.uniform(-0.68, 0.68), random.uniform(-0.41, 0.41), 0.37), random.uniform(0.01, 0.028), fibre, sub=1)
    for ob in bpy.context.scene.collection.objects:
        x, y = ob.location.x, ob.location.y
        a = math.radians(22)
        ob.location.x, ob.location.y = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a)
        ob.rotation_euler.z += a


def build_bubble():
    """A soap bubble: clear in the middle, bright round the edge, with a highlight."""
    m = material("Soap", (0.80, 0.90, 1.0), 0.05, 0.0, 1.0)
    nodes, links = m.node_tree.nodes, m.node_tree.links
    bsdf = nodes["Principled BSDF"]
    weight = nodes.new("ShaderNodeLayerWeight")
    weight.inputs["Blend"].default_value = 0.35
    ramp = nodes.new("ShaderNodeMapRange")
    ramp.inputs["To Min"].default_value = 0.12
    ramp.inputs["To Max"].default_value = 0.95
    links.new(weight.outputs["Facing"], ramp.inputs["Value"])
    links.new(ramp.outputs["Result"], bsdf.inputs["Alpha"])
    bsdf.inputs["Emission Color"].default_value = (0.55, 0.70, 0.85, 1)
    bsdf.inputs["Emission Strength"].default_value = 0.35
    ball((0, 0, 0), 1.0, m, sub=4)
    ball((-0.38, -0.72, 0.50), 0.16, material("Glint", (1, 1, 1), 0.3), (1, 0.4, 0.7))


def build_stream():
    water = material("Stream", (0.55, 0.78, 0.92), 0.04, 0.0, 0.62)
    lathe("Stream", [(0, 1.0), (0.10, 1.0)] + [(0.10 + 0.05 * (i / 20) ** 2 + 0.014 * math.sin(i * 2.1), 1.0 - i * 0.1)
                                           for i in range(1, 21)] + [(0, -1.0)], water, 40)
    for dx, z, r in ((-0.12, -0.2, 0.04), (0.14, -0.55, 0.05), (-0.2, -0.82, 0.055), (0.24, -0.9, 0.035)):
        ball((dx, 0, z), r, water, (1, 1, 1.5), 2)


def studio(ortho, target, width, height, elev=ELEV):
    scene = bpy.context.scene
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    cam.location = Vector(target) + Vector((0, -math.cos(elev), math.sin(elev))) * 8
    cam.rotation_euler = (math.pi / 2 - elev, 0, 0)
    scene.camera = cam
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.82, 0.84, 0.86, 1)
    bg.inputs["Strength"].default_value = 0.7
    for loc, power, size in (((-3, -2, 4), 150, 2.0), ((3, 1, 3), 70, 1.2)):
        light = bpy.data.lights.new("L", "AREA")
        light.energy, light.size = power, size
        ob = bpy.data.objects.new("L", light)
        scene.collection.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (-ob.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 64
    scene.cycles.use_denoising = True
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = -0.25


def shoot(name):
    bpy.context.scene.render.filepath = os.path.join(OUT, "cook_" + name + ".png")
    bpy.ops.render.render(write_still=True)
    print("rendered", name)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    fresh()
    build_background()
    studio(STAGE_W / 100.0, (0, 0, 0), STAGE_W * 2, STAGE_H * 2)
    shoot("wash_sink")

    fresh()
    plate_meshes()
    studio(2.12, (0, 0, 0.1), 512, 512)
    shoot("wash_plate")

    for kind in range(4):
        fresh()
        build_dirt(kind)
        studio(2.0, (0, 0, 0), 192, 192)
        shoot("wash_dirt%d" % kind)

    fresh()
    build_sponge()
    studio(2.0, (0, 0, 0.1), 256, 256, math.radians(48))
    shoot("wash_sponge")

    fresh()
    build_bubble()
    studio(2.1, (0, 0, 0), 96, 96, 0.0001)
    shoot("wash_bubble")

    fresh()
    build_stream()
    studio(2.1, (0, 0, 0), 192, 192, 0.0001)
    shoot("wash_stream")

    # a clean plate standing on its edge in the rack, turned a little so you see its face
    fresh()
    plate_meshes()
    holder = bpy.data.objects.new("Holder", None)
    bpy.context.scene.collection.objects.link(holder)
    for ob in list(bpy.context.scene.collection.objects):
        if ob is not holder:
            ob.parent = holder
    holder.rotation_euler = (0, math.radians(90), math.radians(-24))
    studio(2.2, (0, 0, 0), 256, 256)
    shoot("wash_stand")


if __name__ == "__main__":
    main()
