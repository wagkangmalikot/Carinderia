"""
Kain Na! pictures for the "Set out the trays and ladles" task (GameManager.OpenTasks.cs): the wooden counter, the
woven mat that marks each place, the stainless bandehado, the sandok, and the spoon and fork for the tables.

    python3 Tools/Blender/build_setup_view.py [out_dir]
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_wash_view as W   # noqa: E402  (the meshes, camera and lights shared with the sink)
import bpy                    # noqa: E402

from build_wash_view import ball, box, lathe, material, mesh_object, ring_mesh, tube   # noqa: E402

TOP = math.pi / 2   # looking straight down


def rect_loop(w, h, r, z, n=10):
    pts = []
    for sx, sy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((sx * (w / 2 - r) + r * math.cos(a), sy * (h / 2 - r) + r * math.sin(a), z))
    return pts


def build_counter():
    random.seed(51)
    base = ((0.19, 0.085, 0.03), (0.23, 0.105, 0.038), (0.16, 0.07, 0.025))
    wood = [material("Wood%d" % i, c, 0.38) for i, c in enumerate(base)]
    grain = [material("Grain%d" % i, tuple(v * 0.6 for v in c), 0.45) for i, c in enumerate(base)]
    for k in range(-4, 5):
        y = k * 0.9
        kind = random.randrange(3)
        box("Plank", (8.0, 0.88, 0.2), (0, y, -0.1), wood[kind], 0.025)
        for _ in range(9):   # the grain
            gy, gx, phase = y + random.uniform(-0.38, 0.38), random.uniform(-4, 2), random.random() * 6
            long = random.uniform(1.2, 3.5)
            tube("Grain", [(gx + long * i / 14, gy + 0.018 * math.sin(phase + i * 0.7), -0.001) for i in range(15)],
                 random.uniform(0.003, 0.007), grain[kind])


def build_mat():
    """A woven bamboo mat (banig) with a cloth hem."""
    random.seed(52)
    straw = [material("Straw%d" % i, c, 0.7) for i, c in
             enumerate(((0.62, 0.43, 0.19), (0.70, 0.52, 0.26), (0.53, 0.35, 0.14)))]
    nx, ny = 12, 15
    w, h = 3.2, 4.0
    sx, sy = (w - 0.2) / nx, (h - 0.2) / ny
    for i in range(nx):
        for j in range(ny):
            x, y = -w / 2 + 0.1 + (i + 0.5) * sx, -h / 2 + 0.1 + (j + 0.5) * sy
            flat = (i + j) % 2 == 0
            for k in range(3):
                off = (k - 1) * (sy if flat else sx) / 3.1
                size = (sx * 0.98, sy / 3.4, 0.05) if flat else (sx / 3.4, sy * 0.98, 0.05)
                box("Weave", size, (x, y + off, 0.02) if flat else (x + off, y, 0.02),
                    straw[random.randrange(3)], 0.015)
    box("Under", (w - 0.1, h - 0.1, 0.02), (0, 0, -0.01), straw[2], 0)
    hem = material("Hem", (0.30, 0.10, 0.03), 0.8)
    loop = rect_loop(w - 0.12, h - 0.12, 0.18, 0.05)
    tube("Hem", loop + loop[:1], 0.075, hem)


def build_tray():
    steel = material("Steel", (0.66, 0.68, 0.71), 0.24, 1.0)
    inner = material("Inside", (0.55, 0.58, 0.62), 0.32, 1.0)
    w, h = 2.4, 1.7
    ring_mesh("Outside", [rect_loop(w - 0.42, h - 0.42, 0.2, 0.0), rect_loop(w - 0.14, h - 0.14, 0.26, 0.36),
                          rect_loop(w, h, 0.3, 0.40), rect_loop(w - 0.04, h - 0.04, 0.29, 0.44),
                          rect_loop(w - 0.22, h - 0.22, 0.24, 0.42)], steel)
    ring_mesh("Well", [rect_loop(w - 0.22, h - 0.22, 0.24, 0.42), rect_loop(w - 0.44, h - 0.44, 0.2, 0.12),
                       rect_loop(w - 0.62, h - 0.62, 0.16, 0.08)], inner, fill_last=True)


def build_ladle():
    steel = material("Steel", (0.70, 0.72, 0.75), 0.2, 1.0)
    wood = material("Handle", (0.28, 0.11, 0.03), 0.4)
    profile = [(0, 0.0), (0.18, 0.02), (0.34, 0.09), (0.45, 0.22), (0.49, 0.36), (0.51, 0.375), (0.49, 0.39),
               (0.45, 0.37), (0.41, 0.24), (0.31, 0.12), (0.16, 0.06), (0, 0.045)]
    lathe("Bowl", profile, steel, 96, (-0.55, -0.55, 0.0))
    tube("Neck", [(-0.23, -0.23, 0.3), (-0.09, -0.09, 0.45), (0.3, 0.3, 0.45)], 0.055, steel)
    tube("Grip", [(0.3, 0.3, 0.45), (0.9, 0.9, 0.45)], 0.09, wood)
    ball((0.9, 0.9, 0.45), 0.091, wood)
    tube("Collar", [(0.27, 0.27, 0.45), (0.34, 0.34, 0.45)], 0.098, steel)


def build_cutlery():
    steel = material("Steel", (0.72, 0.74, 0.77), 0.18, 1.0)
    for x, fork in ((-0.32, True), (0.32, False)):
        tube("Stem", [(x, -0.95, 0.05), (x, -0.35, 0.09), (x, 0.2, 0.07)], 0.052, steel)
        ball((x, -0.92, 0.05), 0.09, steel, (1, 1.7, 0.55))
        if fork:
            ball((x, 0.34, 0.07), 0.15, steel, (1, 1.15, 0.3))
            for k in range(4):
                tx = x + (k - 1.5) * 0.085
                tube("Tine", [(tx, 0.36, 0.07), (tx, 0.62, 0.06), (tx, 0.9, 0.11)], 0.027, steel)
        else:
            ball((x, 0.55, 0.07), 0.24, steel, (1, 1.55, 0.28))
            ball((x, 0.56, 0.12), 0.17, material("Shine", (0.45, 0.47, 0.50), 0.3, 1.0), (1, 1.6, 0.14))


def main():
    os.makedirs(W.OUT, exist_ok=True)
    W.fresh()
    build_counter()
    W.studio(7.0, (0, 0, 0), 768, 960, TOP)
    W.shoot("setup_counter")

    for name, build, ortho, size, elev in (("mat", build_mat, 4.08, (320, 400), TOP),
                                           ("tray", build_tray, 2.55, (384, 288), math.radians(56)),
                                           ("ladle", build_ladle, 2.45, (320, 320), math.radians(56)),
                                           ("cutlery", build_cutlery, 2.1, (256, 256), math.radians(70))):
        W.fresh()
        build()
        target = (0.1, 0.12, 0.2) if name == "ladle" else (0, 0, 0.2 if name == "tray" else 0)
        W.studio(ortho, target, *size, elev)
        W.shoot("setup_" + name)


main()
