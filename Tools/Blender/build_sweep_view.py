"""
Kain Na! pictures for the "Sweep" screen (GameManager.Wash.cs): the tiled floor out front, the litter on it, the
pandakot (dustpan) and the walis tingting.

    python3 Tools/Blender/build_sweep_view.py [out_dir]
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_wash_view as W   # noqa: E402  (the meshes, camera and lights shared with the sink)
import bpy                    # noqa: E402

from build_wash_view import P, ball, blob, box, lathe, material, mesh_object, tube   # noqa: E402


def build_floor():
    random.seed(21)
    tiles = [material("Tile%d" % i, c, 0.55) for i, c in enumerate(
        ((0.46, 0.17, 0.08), (0.52, 0.21, 0.10), (0.40, 0.14, 0.07),        # terracotta
         (0.70, 0.52, 0.31), (0.75, 0.58, 0.37), (0.64, 0.47, 0.28)))]      # cream
    box("Grout", (9.4, 4.8, 0.1), (0, 0, -0.1), material("Grout", (0.20, 0.14, 0.09), 0.9), 0)
    step = 0.66
    for i in range(-7, 8):
        for j in range(-4, 5):
            kind = (i + j) % 2 * 3 + random.randrange(3)
            box("Tile", (step - 0.022, step - 0.022, 0.1), (i * step, j * step, -0.05 + random.uniform(-0.003, 0.003)),
                tiles[kind], 0.012)
    grit = [material("Grit%d" % i, c, 0.9) for i, c in enumerate(((0.16, 0.10, 0.06), (0.55, 0.43, 0.30)))]
    for _ in range(420):   # the wear of a sidewalk
        ball((random.uniform(-4.4, 4.4), random.uniform(-2.0, 2.0), 0.001), random.uniform(0.004, 0.012),
             random.choice(grit), (1, 1, 0.3), 1)


def build_dust():
    random.seed(31)
    mats = [material("Dust%d" % i, c, 0.95) for i, c in
            enumerate(((0.17, 0.11, 0.06), (0.26, 0.18, 0.10), (0.11, 0.08, 0.05), (0.36, 0.28, 0.18)))]
    for i in range(420):
        a, d = random.random() * 6.3, 0.78 * random.random() ** 0.75
        r = random.uniform(0.018, 0.05) * (1.25 - d)
        ball((math.cos(a) * d * 1.1, math.sin(a) * d * 0.85, r * 0.6 + 0.13 * max(0, 1 - d * 2)), r, random.choice(mats),
             (1, 1, 0.7), 1)
    for _ in range(7):
        ball((random.uniform(-0.55, 0.55), random.uniform(-0.45, 0.45), 0.09), random.uniform(0.06, 0.1),
             random.choice(mats), (1.2, 0.9, 0.65), 1, (random.random(), random.random(), random.random() * 6))


def build_leaf():
    """A dry mango leaf, curled at the edges."""
    random.seed(32)
    skin = [material("Leaf", (0.36, 0.20, 0.025), 0.6), material("LeafDark", (0.24, 0.12, 0.015), 0.6),
            material("LeafGreen", (0.20, 0.22, 0.025), 0.6)]
    vein = material("Vein", (0.50, 0.34, 0.08), 0.6)
    nx, ny = 36, 14

    def point(i, j):
        u, v = i / nx, j / ny * 2 - 1
        half = 0.36 * math.sin(math.pi * u ** 0.85) ** 0.8 + 0.004
        return (-0.85 + 1.7 * u, v * half + 0.07 * math.sin(u * 3), 0.05 + 0.17 * v * v * math.sin(math.pi * u)
                + 0.02 * math.sin(u * 23) * abs(v))

    verts = [point(i, j) for j in range(ny + 1) for i in range(nx + 1)]
    faces = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i)
             for j in range(ny) for i in range(nx)]
    ob = mesh_object("Leaf", verts, faces, skin[0])
    for m in skin[1:]:
        ob.data.materials.append(m)
    for p in ob.data.polygons:
        x = p.center.x
        p.material_index = 2 if x < -0.3 and p.center.y > 0 else 1 if math.sin(x * 9 + p.center.y * 13) > 0.6 else 0
    mid = [point(i, ny // 2) for i in range(0, nx + 1, 3)]
    tube("Midrib", [(x, y, z + 0.012) for x, y, z in mid] , 0.016, vein)
    tube("Stalk", [(-1.0, -0.08, 0.03), (mid[0][0], mid[0][1], mid[0][2] + 0.012)], 0.022, vein)
    for i in range(6, nx - 4, 5):
        for j in (2, ny - 2):
            a, b = point(i, ny // 2), point(i + 5, j)
            tube("Side", [(a[0], a[1], a[2] + 0.012), (b[0], b[1], b[2] + 0.012)], 0.007, vein)


def build_wrapper():
    """A twisted candy wrapper, crinkled."""
    random.seed(33)
    red = material("Wrap", (0.75, 0.035, 0.02), 0.18, 0.35)
    gold = material("WrapGold", (0.95, 0.62, 0.05), 0.18, 0.6)
    nx, ny = 34, 20

    def point(i, j):
        u, a = i / nx * 2 - 1, j / ny * 2 * math.pi
        waist = abs(u) > 0.55
        if abs(u) <= 0.55:
            r = 0.30 * math.cos(u / 0.55 * 1.15) + 0.05
        else:
            r = 0.045 + 0.30 * max(0, abs(u) - 0.66)
        r *= 1 + random.uniform(-0.12, 0.12)
        flat = 0.6 if waist else 0.8
        return (u * 0.9, r * math.cos(a) * (1.5 if waist else 1), 0.2 + r * math.sin(a) * flat)

    verts = [point(i, j) for i in range(nx + 1) for j in range(ny)]
    faces = [(i * ny + j, (i + 1) * ny + j, (i + 1) * ny + (j + 1) % ny, i * ny + (j + 1) % ny)
             for i in range(nx) for j in range(ny)]
    ob = mesh_object("Wrapper", verts, faces, red, smooth=False)
    ob.data.materials.append(gold)
    for p in ob.data.polygons:
        p.material_index = 1 if 0.14 < abs(p.center.x) < 0.3 or abs(p.center.x) > 0.74 else 0
    ob.rotation_euler = (0, 0, 0.35)


def build_cap():
    """A crimped softdrink cap."""
    metal = material("CapRed", (0.65, 0.02, 0.015), 0.22, 0.7)
    rim = material("CapRim", (0.72, 0.74, 0.76), 0.2, 1.0)
    seg = 126
    loops = []
    for r, z, crimp in ((0.0, 0.34, 0), (0.45, 0.35, 0), (0.62, 0.32, 0), (0.70, 0.22, 0.2), (0.74, 0.06, 1),
                        (0.78, 0.0, 1)):
        loops.append([((r + 0.055 * crimp * math.cos(21 * a)) * math.cos(a),
                       (r + 0.055 * crimp * math.cos(21 * a)) * math.sin(a), z)
                      for a in (2 * math.pi * i / seg for i in range(seg))])
    W.ring_mesh("Cap", loops, metal)
    lathe("Ring", [(0.40, 0.351), (0.47, 0.362), (0.50, 0.351)], rim, 96)
    lathe("Dot", [(0, 0.37), (0.16, 0.358), (0.19, 0.345)], rim, 64)


def build_pan():
    """The blue plastic dustpan, its mouth to the left and its handle up on the right."""
    plastic = material("Pan", (0.015, 0.20, 0.62), 0.25)
    dark = material("PanInside", (0.01, 0.12, 0.42), 0.35)
    box("Floor", (1.35, 1.05, 0.05), (-0.02, 0, 0.025), dark, 0.015)
    box("Lip", (0.22, 1.1, 0.02), (-0.76, 0, 0.018), plastic, 0.008, (0, math.radians(-7), 0))
    box("Back", (0.08, 1.12, 0.34), (0.66, 0, 0.17), plastic, 0.025)
    for side in (-1, 1):
        verts = [(x, side * 0.53 + dy, z) for dy in (-0.035, 0.035)
                 for x, z in ((-0.66, 0.0), (0.69, 0.0), (0.69, 0.34), (-0.66, 0.07))]
        faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
        ob = mesh_object("Side", verts, faces, plastic, smooth=False)
        mod = ob.modifiers.new("Bevel", "BEVEL")
        mod.width, mod.segments = 0.02, 2
    tube("Handle", [(0.66, 0, 0.28), (0.74, 0.12, 0.62), (0.82, 0.3, 0.95)], 0.07, plastic)
    ball((0.82, 0.3, 0.97), 0.095, plastic)


def build_walis():
    """A walis tingting: palm-leaf ribs tied to a handle, standing with the tips at the bottom."""
    random.seed(34)
    sticks = [material("Stick%d" % i, c, 0.7) for i, c in
              enumerate(((0.42, 0.24, 0.06), (0.56, 0.36, 0.11), (0.30, 0.17, 0.045)))]
    for i in range(150):
        u = random.uniform(-1, 1)
        depth = random.uniform(-0.09, 0.09)
        low = -1.0 + 0.07 * u * u + random.uniform(-0.035, 0.035)
        tube("Stick", [(u * 0.07, depth * 0.5, 0.12), (u * 0.24, depth, -0.35), (u * 0.62, depth, low)],
             random.uniform(0.006, 0.010), random.choice(sticks))
    wood = material("Handle", (0.22, 0.10, 0.03), 0.5)
    tube("Grip", [(0, 0, 0.1), (0, 0, 1.0)], 0.055, wood)
    ball((0, 0, 1.0), 0.056, wood)
    tie = material("Tie", (0.70, 0.03, 0.02), 0.35)
    for z, r in ((0.16, 0.105), (0.08, 0.115), (0.0, 0.125)):
        tube("Tie", [(r * math.cos(a), r * math.sin(a), z) for a in (math.radians(12 * i) for i in range(31))], 0.024,
             tie)


def main():
    os.makedirs(W.OUT, exist_ok=True)
    W.fresh()
    build_floor()
    W.studio(W.STAGE_W / 100.0, (0, 0, 0), W.STAGE_W * 2, W.STAGE_H * 2)
    W.shoot("sweep_floor")

    for kind, build in enumerate((build_dust, build_leaf, build_wrapper, build_cap)):
        W.fresh()
        build()
        W.studio(2.1, (0, 0, 0.05), 192, 192)
        W.shoot("sweep_litter%d" % kind)

    W.fresh()
    build_pan()
    W.studio(2.0, (0, 0, 0.12), 256, 256)
    W.shoot("sweep_pan")

    W.fresh()
    build_walis()
    W.studio(2.1, (0, 0, 0), 384, 512, 0.0001)
    W.shoot("sweep_walis")


main()
