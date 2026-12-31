"""
Kain Na! pictures for the "Wipe the table" screen (GameManager.Wash.cs): the table with its checkered vinyl and the
bottles on it, what customers leave behind, and the basahan (rag).

The table is laid out in the game's own stage pixels (840 x 330), like the sink in build_wash_view.py.

    python3 Tools/Blender/build_wipe_view.py [out_dir]
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_wash_view as W   # noqa: E402  (the meshes, camera and lights shared with the sink)
import bpy                    # noqa: E402

from build_wash_view import P, ball, blob, box, lathe, material, mesh_object, tube   # noqa: E402


def cloth(name, nx, ny, point, colour, mats):
    """A grid of quads; point(u, v) places a corner and colour(u, v) picks the material of a face."""
    verts = [point(i / nx, j / ny) for j in range(ny + 1) for i in range(nx + 1)]
    faces = [(j * (nx + 1) + i, (j + 1) * (nx + 1) + i, (j + 1) * (nx + 1) + i + 1, j * (nx + 1) + i + 1)
             for j in range(ny) for i in range(nx)]
    ob = mesh_object(name, verts, faces, mats[0])
    for m in mats[1:]:
        ob.data.materials.append(m)
    k = 0
    for j in range(ny):
        for i in range(nx):
            ob.data.polygons[k].material_index = colour((i + 0.5) / nx, (j + 0.5) / ny)
            k += 1
    return ob


def build_table():
    random.seed(3)
    wood = [material("Wood%d" % i, c, 0.45) for i, c in enumerate(((0.30, 0.15, 0.06), (0.35, 0.18, 0.075)))]
    for k in range(-1, 7):   # the planks under the cloth
        x, y, _ = P(420, 30 + k * 60)
        box("Plank", (9.2, 0.66, 0.12), (x, y, -0.09), wood[k % 2], 0.03)

    vinyl = [material(n, c, 0.34) for n, c in (("White", (0.80, 0.76, 0.70)), ("Pink", (0.72, 0.24, 0.20)),
                                                ("Red", (0.47, 0.025, 0.02)))]
    x0, x1, y0, y1, cell = 24, 816, 16, 314, 36.0

    def point(u, v):
        px, py = x0 + u * (x1 - x0), y0 + v * (y1 - y0)
        z = 0.006 * math.sin(px * 0.031 + py * 0.017) + 0.004 * math.sin(px * 0.011 - py * 0.043)
        x, y, _ = P(px, py)
        return (x, y, z)

    def colour(u, v):
        return int(u * (x1 - x0) / cell) % 2 + int(v * (y1 - y0) / cell) % 2

    cloth("Vinyl", int((x1 - x0) / 9), int((y1 - y0) / 9), point, colour, vinyl)
    hem = material("Hem", (0.36, 0.02, 0.015), 0.3)
    tube("Hem", [(*P(px, py)[:2], 0.012) for px, py in ((x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0))], 0.02, hem)

    # the condiments, out of the way of the mess
    glass_toyo = material("Toyo", (0.05, 0.012, 0.002), 0.06)
    glass_suka = material("Suka", (0.80, 0.72, 0.50), 0.05, 0.0, 0.75)
    cap = material("Cap", (0.65, 0.03, 0.02), 0.35)
    label = material("Label", (0.90, 0.78, 0.30), 0.6)
    for px, py, liquid in ((66, 96, glass_toyo), (118, 72, glass_suka)):
        x, y, _ = P(px, py)
        lathe("Bottle", [(0, 0), (0.2, 0), (0.23, 0.04), (0.23, 0.5), (0.2, 0.6), (0.09, 0.7), (0.08, 0.82), (0, 0.82)],
              liquid, 48, (x, y, 0.01))
        lathe("Label", [(0.233, 0.16), (0.234, 0.38)], label, 48, (x, y, 0.01))
        lathe("Cap", [(0, 0.82), (0.095, 0.82), (0.095, 0.93), (0, 0.93)], cap, 32, (x, y, 0.01))

    steel = material("Steel", (0.70, 0.72, 0.75), 0.18, 1.0)
    paper = material("Napkin", (0.92, 0.91, 0.88), 0.8)
    x, y, _ = P(766, 82)
    box("Base", (0.75, 0.4, 0.06), (x, y, 0.04), steel, 0.02)
    for dy in (-0.15, 0.15):
        box("Side", (0.75, 0.04, 0.42), (x, y + dy, 0.24), steel, 0.015)
    for k in range(7):
        box("Napkin", (0.62, 0.022, 0.5), (x, y - 0.11 + k * 0.036, 0.32), paper, 0.004,
            (0, random.uniform(-0.05, 0.05), 0))


def build_stain(kind):
    """Adobo sauce, spilled rice, the ring from a softdrink, a fish bone and crumbs."""
    random.seed(40 + kind)
    if kind == 0:
        sauce = material("Sauce", (0.13, 0.04, 0.006), 0.06, 0.0, 0.9)
        blob(-0.08, 0.02, 0.48, sauce, 0.055, 0.45)
        blob(0.3, -0.18, 0.24, sauce, 0.035, 0.4, 28)
        for _ in range(9):
            a, d = random.random() * 6.3, random.uniform(0.55, 0.9)
            blob(math.cos(a) * d, math.sin(a) * d, random.uniform(0.03, 0.09), sauce, 0.03, 0.2, 18)
    elif kind == 1:
        rice = material("Rice", (0.93, 0.90, 0.78), 0.35)
        # a smear of sauce under the grains, so they show up on the white squares too
        blob(0, 0, 0.6, material("Smear", (0.55, 0.20, 0.02), 0.08, 0.0, 0.6), 0.02, 0.5)
        for i in range(44):
            a, d = random.random() * 6.3, 0.85 * random.random() ** (0.8 if i < 34 else 0.25)
            ball((math.cos(a) * d, math.sin(a) * d, 0.05 + (0.06 if i < 8 else 0)), 1, rice, (0.11, 0.045, 0.04), 2,
                 (0, random.uniform(-0.2, 0.2), random.random() * 6.3))
    elif kind == 2:
        cola = material("Cola", (0.16, 0.055, 0.008), 0.04, 0.0, 0.72)
        ring = [(0.56 * math.cos(a), 0.56 * math.sin(a), 0.0) for a in (math.radians(-40 + 7 * i) for i in range(50))]
        tube("Ring", ring, 0.045, cola)
        blob(0.42, -0.42, 0.2, cola, 0.035, 0.35, 28)
        for _ in range(8):
            blob(random.uniform(-0.7, 0.75), random.uniform(-0.75, 0.7), random.uniform(0.025, 0.07), cola, 0.03, 0.1, 16)
    else:
        bone = material("Bone", (0.70, 0.58, 0.36), 0.45)
        blob(-0.05, 0, 0.62, material("Grease", (0.45, 0.22, 0.02), 0.05, 0.0, 0.45), 0.012, 0.45)
        tube("Spine", [(-0.55, -0.12, 0.05), (-0.1, 0.0, 0.06), (0.5, 0.06, 0.05)], 0.032, bone)
        for i in range(8):
            x, y = -0.42 + i * 0.12, -0.085 + i * 0.022
            for side in (-1, 1):
                reach = 0.27 * math.sin(math.pi * (i + 1.5) / 11)
                tube("Rib", [(x, y, 0.05), (x + 0.05, y + side * reach * 0.6, 0.06),
                             (x + 0.13, y + side * reach, 0.02)], 0.012, bone)
        ball((0.6, 0.075, 0.07), 0.14, bone, (1.1, 0.85, 0.5))
        ball((0.64, 0.1, 0.13), 0.03, material("Eye", (0.02, 0.015, 0.01), 0.2))
        for tip in ((-0.76, 0.02), (-0.72, -0.3)):
            tube("Tail", [(-0.55, -0.12, 0.05), (*tip, 0.03)], 0.028, bone)
        crumb = material("Crumb", (0.42, 0.19, 0.035), 0.6)
        for _ in range(12):
            ball((random.uniform(-0.75, 0.75), random.choice((-1, 1)) * random.uniform(0.3, 0.7), 0.04),
                 random.uniform(0.03, 0.07), crumb, (1, 0.8, 0.6), 1, (random.random(), 0, random.random() * 6.3))


def build_rag():
    """A damp striped basahan, folded once and bunched a little."""
    random.seed(9)
    mats = [material(n, c, 0.95) for n, c in (("Cotton", (0.62, 0.70, 0.74)), ("Stripe", (0.06, 0.16, 0.40)),
                                               ("Thin", (0.22, 0.38, 0.60)))]

    def colour(u, v):
        k = v * 10
        return 1 if 2 <= k < 3 or 7 <= k < 8 else 2 if 3.4 <= k < 3.8 or 6.2 <= k < 6.6 else 0

    for layer, (w, h, lift, turn) in enumerate(((1.5, 1.0, 0.0, 0.34), (1.32, 0.82, 0.12, 0.22))):
        def point(u, v, w=w, h=h, lift=lift, turn=turn, layer=layer):
            x = (u - 0.5) * w * (1 + 0.05 * math.sin(v * 9 + layer))
            y = (v - 0.5) * h * (1 + 0.07 * math.sin(u * 11 + layer * 2))
            edge = min(u, 1 - u, v, 1 - v)
            z = lift + min(1.0, edge * 8) * (0.055 * math.sin(x * 7 + y * 3 + layer) + 0.035 * math.sin(y * 13 - x * 5))
            z += random.uniform(-0.004, 0.004)
            return (x * math.cos(turn) - y * math.sin(turn), x * math.sin(turn) + y * math.cos(turn), z)

        ob = cloth("Rag%d" % layer, 60, 40, point, colour, mats)
        mod = ob.modifiers.new("Thick", "SOLIDIFY")
        mod.thickness, mod.offset = 0.055, 0.0


def main():
    os.makedirs(W.OUT, exist_ok=True)
    W.fresh()
    build_table()
    W.studio(W.STAGE_W / 100.0, (0, 0, 0), W.STAGE_W * 2, W.STAGE_H * 2)
    W.shoot("wipe_table")

    for kind in range(4):
        W.fresh()
        build_stain(kind)
        W.studio(1.9, (0, 0, 0), 192, 192)
        W.shoot("wipe_stain%d" % kind)

    W.fresh()
    build_rag()
    W.studio(1.9, (0, 0, 0.05), 256, 256)
    W.shoot("wipe_rag")


main()
