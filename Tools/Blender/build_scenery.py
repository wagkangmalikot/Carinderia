"""
Kain Na! neighbourhood models: detailed chibi houses, shops, trees and street props for the barangay around the
stall (replacing the plain boxes built in Surroundings.cs).

Same style as build_assets.py (rounded parts, smooth shading, one palette texture) but with its own, bigger
palette (palette_scenery.png) so the houses can have more colours. Models are named Scn_* and ModelLibrary gives
them that palette. No baked ink hulls (the game adds outlines at runtime where it can afford them).

    python3 Tools/Blender/build_scenery.py [-- Scn_House1_A ...]      (RENDER=1 for previews)

Front of each model faces -Y in Blender (towards the camera in Unity). Origin = ground, centre.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import Part  # noqa: E402
from mathutils import Vector  # noqa: E402

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
MODELS = os.path.join(ROOT, "Assets", "Carinderia", "Resources", "CarinderiaModels")

# ---------------------------------------------------------------- palette: the game palette + scenery colours
EXTRA = [
    ("wall_yellow", (0.98, 0.80, 0.44)), ("wall_teal", (0.50, 0.80, 0.73)), ("wall_salmon", (0.96, 0.62, 0.54)),
    ("wall_blue", (0.62, 0.70, 0.93)), ("wall_lime", (0.70, 0.85, 0.50)), ("wall_cream", (0.99, 0.93, 0.80)),
    ("roof_red", (0.78, 0.32, 0.27)), ("roof_blue", (0.36, 0.52, 0.70)), ("roof_green", (0.42, 0.60, 0.46)),
    ("trim_white", (0.97, 0.96, 0.92)), ("window_dark", (0.27, 0.33, 0.40)), ("window_sky", (0.62, 0.80, 0.90)),
    ("curtain_pink", (0.98, 0.70, 0.74)), ("curtain_blue", (0.62, 0.80, 0.96)), ("grill_green", (0.30, 0.58, 0.42)),
    ("block_gray", (0.74, 0.73, 0.70)), ("terracotta", (0.80, 0.45, 0.30)), ("bark", (0.50, 0.35, 0.24)),
    ("leaf_mid", (0.40, 0.66, 0.34)), ("leaf_lime", (0.62, 0.82, 0.38)), ("mango_fruit", (0.98, 0.80, 0.24)),
    ("coconut", (0.48, 0.38, 0.22)), ("drum_blue", (0.24, 0.48, 0.82)), ("bread", (0.86, 0.58, 0.30)),
    ("sign_yellow", (0.99, 0.86, 0.30)), ("orange_fruit", (0.98, 0.58, 0.18)), ("flower_red", (0.94, 0.30, 0.36)),
    ("flower_purple", (0.70, 0.44, 0.86)), ("wood_plank", (0.72, 0.52, 0.34)), ("lamp_glow", (1.00, 0.95, 0.70)),
]
B.PALETTE = list(B.PALETTE) + EXTRA
B.C.clear()
B.C.update({name: i for i, (name, _) in enumerate(B.PALETTE)})
B.PAL_COLS, B.PAL_ROWS = 8, (len(B.PALETTE) + 7) // 8
B.OUTLINE_PROPS = False
B.ROUND_SEG = 1          # scenery: light rounding (there's a lot of it on screen)
_round_segments = B.round_segments
B.round_segments = lambda seg, r, lo=8, hi=16: 8 if r < 0.13 else max(8, min(14, _round_segments(seg, r, 8, 14)))
C = B.C

WALLS = {"A": "wall_yellow", "B": "wall_teal", "C": "wall_salmon", "D": "wall_blue"}
ROOFS = {"A": "roof_red", "B": "roof_blue", "C": "roof_green", "D": "roof_red"}
CURTAINS = {"A": "curtain_pink", "B": "curtain_blue", "C": "curtain_blue", "D": "curtain_pink"}

MAT = None
COLL = None


def finish(p, name):
    return p.to_object(name, MAT, coll=COLL)


# ---------------------------------------------------------------- building parts
def gi_roof(p, w, d, h, pitch, col, overhang=0.3, ribs=True):
    """Corrugated iron gable roof, ridge along X, slopes to the front and back. Returns the ridge height."""
    half = d / 2 + overhang
    slope_len = half / math.cos(pitch)
    rise = half * math.tan(pitch)
    for s in (-1, 1):
        cy = s * half / 2
        cz = h + rise / 2
        rot = (-s * pitch, 0, 0)          # each slab tips down away from the ridge
        p.box((w + 2 * overhang, slope_len, 0.06), (0, cy, cz + 0.03), C[col], rot=rot, rnd=0.01)
        if ribs:
            n = int((w + 2 * overhang) / 0.22)
            for k in range(n + 1):
                x = -(w / 2 + overhang) + k * (w + 2 * overhang) / n
                p.box((0.035, slope_len, 0.035), (x, cy, cz + 0.07), C[col], rot=rot, rnd=0.0)
    p.box((w + 2 * overhang + 0.04, 0.22, 0.07), (0, 0, h + rise + 0.05), C["galvanized"], rnd=0.015)   # ridge cap
    return h + rise


def gable_fill(p, w, d, h, pitch, col):
    """Triangles under the roof at both ends (so the sides aren't open)."""
    rise = (d / 2) * math.tan(pitch)
    steps = 6
    for k in range(steps):
        z0 = h + rise * k / steps
        width = d * (1 - (k + 0.5) / steps)
        p.box((w - 0.02, width, rise / steps + 0.01), (0, 0, z0 + rise / steps / 2), C[col], rnd=0.0)


def window(p, x, z, y, w, h, curtain, grill=True, awning=True, sill=True):
    """Window on the front wall (y = wall face): frame, glass, curtains, grills, small GI awning."""
    p.box((w + 0.14, 0.06, h + 0.14), (x, y - 0.02, z), C["trim_white"], rnd=0.015)
    p.box((w, 0.05, h), (x, y - 0.04, z), C["window_dark"], rnd=0.0)
    p.box((w * 0.02 + 0.03, 0.06, h), (x, y - 0.06, z), C["trim_white"], rnd=0.0)               # middle mullion
    for s in (-1, 1):                                                                         # curtains, tied open
        p.box((w * 0.18, 0.03, h * 0.92), (x + s * w * 0.38, y - 0.07, z), C[curtain], rnd=0.008)
    p.box((w * 0.98, 0.03, h * 0.12), (x, y - 0.075, z + h * 0.42), C[curtain], rnd=0.006)     # valance
    if grill:
        for k in range(5):
            gx = x - w / 2 + (k + 0.5) * w / 5
            p.box((0.022, 0.022, h + 0.04), (gx, y - 0.12, z), C["grill_green"], rnd=0.0)
        for gz in (z - h * 0.25, z + h * 0.25):
            p.box((w + 0.04, 0.022, 0.022), (x, y - 0.12, gz), C["grill_green"], rnd=0.0)
        # little scroll at the top centre
        p.cyl(0.05, 0.02, (x, y - 0.12, z + h / 2 - 0.05), C["grill_green"], seg=10, rot=(math.pi / 2, 0, 0), rnd=0.0)
    if sill:
        p.box((w + 0.26, 0.16, 0.06), (x, y - 0.08, z - h / 2 - 0.08), C["trim_white"], rnd=0.015)
        p.box((w * 0.7, 0.14, 0.12), (x, y - 0.16, z - h / 2 - 0.0), C["terracotta"], rnd=0.02)   # flower box
        for k in range(4):
            p.sphere(0.06, (x - w * 0.27 + k * w * 0.18, y - 0.17, z - h / 2 + 0.1),
                     C["leaf_mid"] if k % 2 else C["flower_red"], seg=8, rings=6)
    if awning:
        p.box((w + 0.4, 0.5, 0.04), (x, y - 0.24, z + h / 2 + 0.2), C["galvanized"], rot=(-0.38, 0, 0), rnd=0.008)
        for s in (-1, 1):
            p.box((0.025, 0.42, 0.025), (x + s * (w / 2 + 0.12), y - 0.2, z + h / 2 + 0.08), C["steel_dark"],
                  rot=(0.6, 0, 0), rnd=0.0)


def door(p, x, y, w=0.82, h=1.85):
    p.box((w + 0.16, 0.07, h + 0.1), (x, y - 0.02, h / 2 + 0.22), C["trim_white"], rnd=0.015)
    p.box((w, 0.06, h), (x, y - 0.05, h / 2 + 0.2), C["wood"], rnd=0.01)
    for k in range(2):                                                                        # panels
        p.box((w * 0.7, 0.03, h * 0.36), (x, y - 0.085, 0.2 + h * (0.28 + k * 0.44)), C["wood_dark"], rnd=0.006)
    p.sphere(0.035, (x + w * 0.36, y - 0.11, 0.2 + h * 0.48), C["mustard"], seg=8, rings=6)   # knob
    p.box((w + 0.5, 0.36, 0.1), (x, y - 0.2, 0.15), C["concrete"], rnd=0.02)                 # step
    p.box((w + 0.8, 0.6, 0.1), (x, y - 0.32, 0.05), C["concrete"], rnd=0.02)


def plant_pot(p, x, y, s=1.0, flowers="flower_red"):
    p.cyl(0.13 * s, 0.24 * s, (x, y, 0.12 * s), C["terracotta"], seg=14, r_top=0.17 * s)
    p.cyl(0.18 * s, 0.04 * s, (x, y, 0.24 * s), C["terracotta"], seg=14)
    for k in range(5):
        a = k * 1.25
        p.sphere(0.11 * s, (x + math.cos(a) * 0.07 * s, y + math.sin(a) * 0.07 * s, 0.34 * s + (k % 2) * 0.06 * s),
                 C["leaf_mid"] if k % 2 else C["leaf_dark"], seg=10, rings=7)
    for k in range(3):
        a = k * 2.1 + 0.4
        p.sphere(0.045 * s, (x + math.cos(a) * 0.1 * s, y + math.sin(a) * 0.1 * s, 0.45 * s), C[flowers], seg=8, rings=6)


def aircon(p, x, y, z):
    p.box((0.62, 0.42, 0.4), (x, y, z), C["trim_white"], rnd=0.03)
    for k in range(5):
        p.box((0.5, 0.02, 0.025), (x, y - 0.21, z - 0.13 + k * 0.065), C["block_gray"], rnd=0.0)
    for s in (-1, 1):
        p.box((0.04, 0.4, 0.04), (x + s * 0.26, y + 0.02, z - 0.24), C["steel_dark"], rnd=0.0)


def downspout(p, x, y, top):
    p.cyl(0.035, top - 0.1, (x, y, top / 2), C["block_gray"], seg=8)
    p.cyl(0.035, 0.25, (x, y - 0.1, 0.12), C["block_gray"], seg=8, rot=(1.2, 0, 0))


def body(p, w, d, h, wall):
    p.box((w + 0.14, d + 0.14, 0.2), (0, 0, 0.1), C["concrete"], rnd=0.03)                  # slab
    p.box((w, d, h), (0, 0, 0.2 + h / 2), C[wall], rnd=0.03)                                 # walls
    p.box((w + 0.03, d + 0.03, 0.45), (0, 0, 0.2 + 0.225), C["block_gray"], rnd=0.02)       # painted base band
    for sx in (-1, 1):                                                                        # corner pilasters
        p.box((0.14, 0.14, h), (sx * (w / 2), -d / 2, 0.2 + h / 2), C["trim_white"], rnd=0.02)
    p.box((w + 0.06, 0.1, 0.12), (0, -d / 2 - 0.02, 0.2 + h - 0.06), C["trim_white"], rnd=0.02)   # top trim


# ---------------------------------------------------------------- houses
def house1(var):
    """Bungalow: GI roof, door with steps, two grilled windows with curtains and awnings, aircon, plants."""
    p = Part()
    w, d, h = 3.2, 3.0, 2.5
    wall, roof, cur = WALLS[var], ROOFS[var], CURTAINS[var]
    body(p, w, d, h, wall)
    top = 0.2 + h
    gable_fill(p, w, d, top, math.radians(22), wall)
    gi_roof(p, w, d, top, math.radians(22), roof)
    fy = -d / 2
    door(p, -0.85, fy)
    window(p, 0.75, 1.45, fy, 1.0, 0.8, cur)
    p.sphere(0.07, (-0.85 + 0.62, fy - 0.08, 2.15), C["lamp_glow"], seg=10, rings=8)         # porch light
    p.box((0.1, 0.08, 0.12), (-0.85 + 0.62, fy - 0.03, 2.27), C["steel_dark"], rnd=0.01)
    p.box((0.32, 0.03, 0.16), (-0.2, fy - 0.03, 2.05), C["trim_white"], rnd=0.01)            # house number plaque
    plant_pot(p, -1.45, fy - 0.35, 0.9)
    plant_pot(p, -0.25, fy - 0.45, 0.8, "flower_purple")
    aircon(p, w / 2 + 0.22, 0.4, 1.6)
    downspout(p, w / 2 - 0.05, fy - 0.08, top)
    p.box((0.22, 0.1, 0.3), (1.5, fy - 0.05, 0.85), C["block_gray"], rnd=0.02)                # electric meter
    p.cyl(0.06, 0.02, (1.5, fy - 0.11, 0.88), C["trim_white"], seg=10, rot=(math.pi / 2, 0, 0))
    return finish(p, "Scn_House1_" + var)


def house2(var):
    """Two storeys: concrete ground floor, wood-plank upper floor with a balcony, sliding windows."""
    p = Part()
    w, d, h1, h2 = 3.2, 3.0, 2.3, 1.9
    wall, roof, cur = WALLS[var], ROOFS[var], CURTAINS[var]
    body(p, w, d, h1, wall)
    z2 = 0.2 + h1
    p.box((w + 0.3, d + 0.3, 0.14), (0, 0, z2 + 0.07), C["concrete"], rnd=0.02)              # floor slab ledge
    p.box((w, d, h2), (0, 0, z2 + 0.14 + h2 / 2), C["wood_plank"], rnd=0.03)                  # upper storey
    for k in range(int(h2 / 0.18)):                                                           # plank lines
        p.box((w + 0.02, d + 0.02, 0.02), (0, 0, z2 + 0.2 + k * 0.18), C["wood"], rnd=0.0)
    top = z2 + 0.14 + h2
    gable_fill(p, w, d, top, math.radians(24), "wood_plank")
    gi_roof(p, w, d, top, math.radians(24), roof)
    fy = -d / 2
    door(p, 0.85, fy)
    window(p, -0.7, 1.35, fy, 1.1, 0.8, cur)
    # balcony on the upper floor
    p.box((w * 0.62, 0.6, 0.08), (-0.35, fy - 0.3, z2 + 0.18), C["concrete"], rnd=0.02)
    for k in range(9):
        p.box((0.035, 0.035, 0.5), (-0.35 - w * 0.29 + k * w * 0.58 / 8, fy - 0.58, z2 + 0.45), C["trim_white"], rnd=0.0)
    p.box((w * 0.62, 0.06, 0.06), (-0.35, fy - 0.58, z2 + 0.71), C["trim_white"], rnd=0.01)
    window(p, -0.35, z2 + 1.05, fy, 1.4, 0.85, cur, grill=False, awning=False, sill=False)   # sliding window
    window(p, 1.05, z2 + 1.05, fy, 0.6, 0.7, cur, grill=False, awning=True, sill=False)
    plant_pot(p, 0.0, fy - 0.42, 0.85)
    plant_pot(p, -0.8, fy - 0.42, 0.6, "flower_purple")   # on the balcony? (ground pot by the window)
    downspout(p, -w / 2 + 0.05, fy - 0.08, top)
    aircon(p, -w / 2 - 0.22, 0.5, z2 + 1.0)
    return finish(p, "Scn_House2_" + var)


def sari_sari():
    """Corner store: big grilled window with snacks hanging, a counter, sign, striped awning, crates, bench."""
    p = Part()
    w, d, h = 3.0, 2.6, 2.5
    body(p, w, d, h, "wall_lime")
    top = 0.2 + h
    gable_fill(p, w, d, top, math.radians(20), "wall_lime")
    gi_roof(p, w, d, top, math.radians(20), "roof_blue")
    fy = -d / 2
    # window opening with goods inside
    p.box((2.3, 0.06, 1.15), (0, fy - 0.03, 1.55), C["trim_white"], rnd=0.015)
    p.box((2.15, 0.06, 1.0), (0, fy - 0.05, 1.55), C["wood_dark"], rnd=0.0)
    for row in range(2):                                                                      # shelves of goods
        z = 1.25 + row * 0.42
        p.box((2.0, 0.05, 0.03), (0, fy - 0.06, z - 0.12), C["wood"], rnd=0.0)
        for k in range(9):
            cols = ("flower_red", "drum_blue", "sign_yellow", "leaf_lime", "orange_fruit")
            p.box((0.14, 0.06, 0.2 - (k % 3) * 0.03), (-0.88 + k * 0.22, fy - 0.08, z), C[cols[(k + row) % 5]], rnd=0.01)
    for k in range(10):                                                                       # hanging snack strips
        x = -1.0 + k * 0.22
        for j in range(3):
            cols = ("flower_red", "sign_yellow", "drum_blue", "orange_fruit")
            p.box((0.13, 0.03, 0.12), (x, fy - 0.16, 1.98 - j * 0.15), C[cols[(k + j) % 4]], rnd=0.008)
    for k in range(9):                                                                        # grill
        p.box((0.025, 0.025, 1.05), (-1.0 + k * 0.25, fy - 0.24, 1.55), C["grill_green"], rnd=0.0)
    p.box((2.3, 0.025, 0.025), (0, fy - 0.24, 1.55), C["grill_green"], rnd=0.0)
    p.box((2.5, 0.5, 0.08), (0, fy - 0.28, 0.98), C["wood"], rnd=0.02)                        # counter ledge
    p.box((2.4, 0.06, 0.75), (0, fy - 0.08, 0.6), C["wall_cream"], rnd=0.01)
    # striped awning
    for k in range(8):
        p.box((w / 8, 1.0, 0.04), (-w / 2 + (k + 0.5) * w / 8, fy - 0.5, 2.35), C["flower_red" if k % 2 else "trim_white"],
              rot=(-0.3, 0, 0), rnd=0.006)
    for k in range(8):                                                                        # scalloped edge
        p.sphere(0.1, (-w / 2 + (k + 0.5) * w / 8, fy - 0.98, 2.2), C["flower_red" if k % 2 else "trim_white"],
                 scale=(1.8, 0.4, 0.9), seg=10, rings=6, half=False)
    # sign board above the awning
    p.box((2.0, 0.08, 0.42), (0, fy - 0.06, 2.55), C["sign_yellow"], rnd=0.03)
    txt = B.text_object("SARI-SARI", 0.26, (0, fy - 0.11, 2.55), (math.pi / 2, 0, 0), C["flower_red"], MAT, None, COLL)
    # crates and a bench outside
    for j, col in enumerate(("flower_red", "drum_blue")):
        p.box((0.5, 0.4, 0.3), (1.45, fy - 0.6, 0.15 + j * 0.31), C[col], rnd=0.03)
        for k in range(4):
            p.cyl(0.035, 0.12, (1.3 + (k % 2) * 0.28, fy - 0.52 - (k // 2) * 0.16, 0.36 + j * 0.31),
                  C["window_dark"], seg=8)
    p.box((1.2, 0.34, 0.06), (-0.9, fy - 0.7, 0.44), C["wood_plank"], rnd=0.02)
    for s in (-1, 1):
        p.box((0.06, 0.3, 0.42), (-0.9 + s * 0.5, fy - 0.7, 0.21), C["wood"], rnd=0.01)
    downspout(p, w / 2 - 0.05, fy - 0.08, top)
    ob = finish(p, "Scn_SariSari")
    txt.parent = ob
    return ob


def panaderya():
    """Bakery: glass display of breads, a big PANADERYA sign, yellow awning, bread baskets."""
    p = Part()
    w, d, h = 3.6, 3.0, 2.6
    body(p, w, d, h, "wall_cream")
    top = 0.2 + h
    gable_fill(p, w, d, top, math.radians(20), "wall_cream")
    gi_roof(p, w, d, top, math.radians(20), "roof_red")
    fy = -d / 2
    p.box((2.7, 0.06, 1.25), (-0.3, fy - 0.03, 1.4), C["trim_white"], rnd=0.015)
    p.box((2.55, 0.05, 1.1), (-0.3, fy - 0.05, 1.4), C["window_sky"], rnd=0.0)
    for row in range(2):                                                                      # trays of pandesal
        z = 1.05 + row * 0.45
        p.box((2.4, 0.2, 0.03), (-0.3, fy - 0.1, z), C["steel"], rnd=0.0)
        for k in range(11):
            p.sphere(0.075, (-1.4 + k * 0.22, fy - 0.12, z + 0.06), C["bread"], scale=(1.2, 1, 0.75), seg=10, rings=6)
    door(p, 1.35, fy, w=0.7)
    for k in range(9):                                                                        # awning
        p.box((w / 9, 0.9, 0.04), (-w / 2 + (k + 0.5) * w / 9, fy - 0.45, 2.35),
              C["sign_yellow" if k % 2 else "trim_white"], rot=(-0.3, 0, 0), rnd=0.006)
    p.box((2.6, 0.08, 0.44), (-0.3, fy - 0.06, 2.6), C["roof_red"], rnd=0.03)
    txt = B.text_object("PANADERYA", 0.25, (-0.3, fy - 0.11, 2.6), (math.pi / 2, 0, 0), C["sign_yellow"], MAT, None, COLL)
    for k in range(2):                                                                        # bread baskets outside
        x = -1.2 + k * 0.7
        p.cyl(0.24, 0.16, (x, fy - 0.55, 0.62), C["wood_plank"], seg=14, r_top=0.28)
        for j in range(5):
            p.sphere(0.07, (x - 0.12 + (j % 3) * 0.12, fy - 0.55 + (j // 3) * 0.1 - 0.05, 0.74), C["bread"], seg=8, rings=6)
        p.box((0.5, 0.5, 0.54), (x, fy - 0.55, 0.27), C["wood"], rnd=0.03)
    ob = finish(p, "Scn_Panaderya")
    txt.parent = ob
    return ob


# ---------------------------------------------------------------- trees and plants
def mango_tree():
    p = Part()
    rng = random.Random(3)
    p.cyl(0.24, 1.5, (0, 0, 0.75), C["bark"], seg=14, r_top=0.18)
    for a, l in ((0.4, 1.0), (2.5, 0.9), (4.4, 1.1)):                                          # main branches
        dx, dy = math.cos(a), math.sin(a)
        p.cyl(0.1, l, (dx * l * 0.3, dy * l * 0.3, 1.55 + l * 0.3), C["bark"], seg=10, r_top=0.06,
              rot=(-dy * 0.7, dx * 0.7, 0))
    for k in range(4):                                                                        # root flare
        a = k * 1.57 + 0.3
        p.sphere(0.12, (math.cos(a) * 0.2, math.sin(a) * 0.2, 0.06), C["bark"], scale=(1.6, 0.8, 0.6), seg=8, rings=6,
                 rot=(0, 0, a))
    blobs = []
    for k in range(13):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(0.2, 1.05)
        z = rng.uniform(2.0, 3.2) - r * 0.25
        s = rng.uniform(0.55, 0.85)
        blobs.append((math.cos(a) * r, math.sin(a) * r, z, s))
    for i, (x, y, z, s) in enumerate(blobs):
        col = ("leaf_mid", "leaf_dark", "leaf", "leaf_mid")[i % 4]
        p.sphere(s, (x, y, z), C[col], scale=(1.0, 1.0, 0.82), seg=14, rings=10)
    for k in range(8):                                                                        # mangoes hanging below
        x, y, z, s = blobs[k]
        p.sphere(0.09, (x * 1.05, y * 1.05 - 0.15, z - s * 0.7), C["mango_fruit" if k % 3 else "leaf_lime"],
                 scale=(0.8, 0.8, 1.15), seg=8, rings=6)
    return finish(p, "Scn_MangoTree")


def palm_tree():
    p = Part()
    pts = []
    for k in range(11):                                                                       # gently curving trunk
        t = k / 10
        pts.append(Vector((0.55 * t * t, 0, t * 4.8)))
    for k in range(10):
        a, b = pts[k], pts[k + 1]
        mid, d = (a + b) / 2, b - a
        tilt = math.atan2(d.x, d.z)
        r = 0.2 - k * 0.008
        p.cyl(r, d.length + 0.02, tuple(mid), C["bark" if k % 2 else "wood"], seg=12, r_top=r * 0.95, rot=(0, tilt, 0))
        p.cyl(r * 1.12, 0.05, tuple(a), C["bark"], seg=12, rot=(0, tilt, 0), rnd=0.0)         # ring
    crown = pts[-1]
    for k in range(4):                                                                        # coconuts
        a = k * 1.6
        p.sphere(0.15, (crown.x + math.cos(a) * 0.2, math.sin(a) * 0.2, crown.z - 0.18), C["coconut"], seg=10, rings=8)
    for f in range(9):                                                                        # fronds
        ang = f * math.tau / 9
        prev = Vector(crown)
        for s in range(6):
            t = (s + 1) / 6
            dist = 2.1 * t
            droop = 0.9 * t * t - 0.35 * t
            pt = Vector((crown.x + math.cos(ang) * dist, math.sin(ang) * dist, crown.z + 0.25 - droop))
            mid, d = (prev + pt) / 2, pt - prev
            yaw = math.atan2(d.y, d.x)
            pitch = -math.atan2(d.z, math.hypot(d.x, d.y))
            col = C["leaf_mid" if f % 2 else "leaf"]
            p.box((d.length + 0.03, 0.05, 0.03), tuple(mid), col, rot=(0, pitch, yaw), rnd=0.0)   # spine
            leaf = 0.38 * (1 - abs(t - 0.45))
            for side in (-1, 1):                                                              # leaflets
                lx = mid.x + math.cos(yaw + side * 1.2) * leaf * 0.5
                ly = mid.y + math.sin(yaw + side * 1.2) * leaf * 0.5
                p.box((leaf, 0.09, 0.015), (lx, ly, mid.z - 0.05), col, rot=(side * 0.35, pitch, yaw + side * 1.2), rnd=0.0)
            prev = pt
    return finish(p, "Scn_Palm")


def banana_plant():
    p = Part()
    p.cyl(0.13, 1.5, (0, 0, 0.75), C["leaf_lime"], seg=12, r_top=0.1)
    for k in range(3):
        p.cyl(0.15 - k * 0.01, 0.4, (0, 0, 0.25 + k * 0.45), C["leaf_mid"], seg=12, r_top=0.12, rnd=0.0)
    for k in range(7):                                                                        # big paddle leaves
        a = k * math.tau / 7 + 0.2
        tilt = 0.35 + (k % 3) * 0.18
        L = 1.1
        cx, cy = math.cos(a) * (0.12 + L * 0.45 * math.cos(tilt)), math.sin(a) * (0.12 + L * 0.45 * math.cos(tilt))
        cz = 1.55 + L * 0.45 * math.sin(tilt)
        col = C["leaf" if k % 2 else "leaf_mid"]
        p.box((L, 0.38, 0.025), (cx, cy, cz), col, rot=(0, -tilt, a), rnd=0.0)
        tx, ty = math.cos(a) * (0.12 + L * 0.95 * math.cos(tilt) + 0.2), math.sin(a) * (0.12 + L * 0.95 * math.cos(tilt) + 0.2)
        p.box((0.45, 0.32, 0.025), (tx, ty, cz + L * 0.4 * math.sin(tilt) - 0.12), col, rot=(0, 0.45, a), rnd=0.0)
        p.box((L + 0.3, 0.035, 0.035), (cx, cy, cz + 0.02), C["leaf_lime"], rot=(0, -tilt, a), rnd=0.0)   # midrib
    for k in range(8):                                                                        # a bunch of bananas
        p.sphere(0.06, (0.18 + (k % 4) * 0.025, -0.05 + (k // 4) * 0.08, 1.2 - (k % 4) * 0.07), C["leaf_lime"],
                 scale=(0.6, 0.6, 1.5), seg=8, rings=6)
    p.sphere(0.08, (0.24, 0.0, 0.88), C["flower_purple"], scale=(0.8, 0.8, 1.4), seg=8, rings=6)   # heart
    return finish(p, "Scn_Banana")


# ---------------------------------------------------------------- street props
def electric_post():
    p = Part()
    p.cyl(0.17, 5.2, (0, 0, 2.6), C["concrete"], seg=12, r_top=0.12)
    p.cyl(0.24, 0.3, (0, 0, 0.15), C["concrete"], seg=12)
    p.box((1.5, 0.12, 0.12), (0, 0, 4.9), C["block_gray"], rnd=0.02)                         # crossarm
    for x in (-0.6, -0.2, 0.2, 0.6):                                                          # insulators
        p.cyl(0.04, 0.12, (x, 0, 5.02), C["trim_white"], seg=8)
    p.cyl(0.22, 0.55, (0.32, 0.18, 4.3), C["block_gray"], seg=14)                             # transformer
    for k in range(5):
        p.box((0.03, 0.1, 0.45), (0.32 + math.cos(k) * 0.24, 0.18 + math.sin(k) * 0.24, 4.3), C["steel_dark"], rnd=0.0)
    p.cyl(0.24, 0.05, (0.32, 0.18, 4.6), C["steel_dark"], seg=14)
    # street lamp on an arm toward the street (-Y)
    p.cyl(0.03, 0.9, (0, -0.4, 4.15), C["steel_dark"], seg=8, rot=(math.radians(-75), 0, 0))
    p.box((0.22, 0.34, 0.08), (0, -0.85, 4.25), C["steel_dark"], rnd=0.02)
    p.box((0.16, 0.26, 0.04), (0, -0.85, 4.2), C["lamp_glow"], rnd=0.01)
    p.box((0.3, 0.03, 0.4), (0, -0.18, 2.0), C["sign_yellow"], rnd=0.01)                      # little notice
    return finish(p, "Scn_Post")


def bench():
    p = Part()
    for k in range(3):
        p.box((1.4, 0.11, 0.05), (0, -0.12 + k * 0.13, 0.45), C["wood_plank"], rnd=0.015)     # seat slats
    for k in range(2):
        p.box((1.4, 0.05, 0.11), (0, 0.18, 0.66 + k * 0.15), C["wood_plank"], rot=(-0.2, 0, 0), rnd=0.015)   # backrest
    for sx in (-0.6, 0.6):
        p.box((0.07, 0.07, 0.45), (sx, -0.13, 0.22), C["wood"], rnd=0.01)
        p.box((0.07, 0.07, 0.85), (sx, 0.17, 0.42), C["wood"], rot=(-0.12, 0, 0), rnd=0.01)
        p.box((0.07, 0.36, 0.06), (sx, 0.0, 0.42), C["wood"], rnd=0.01)
    return finish(p, "Scn_Bench")


def big_pot():
    p = Part()
    plant_pot(p, 0, 0, 1.7)
    return finish(p, "Scn_Pot")


def fruit_stand():
    p = Part()
    p.box((1.8, 0.8, 0.08), (0, 0, 0.82), C["wood_plank"], rnd=0.02)
    for sx in (-0.8, 0.8):
        for sy in (-0.32, 0.32):
            p.box((0.07, 0.07, 0.8), (sx, sy, 0.4), C["wood"], rnd=0.01)
    fruit = ("mango_fruit", "orange_fruit", "leaf_lime", "flower_red")
    for c in range(4):                                                                        # crates of fruit
        x = -0.66 + c * 0.44
        p.box((0.4, 0.5, 0.16), (x, -0.05, 0.94), C["wood_plank"], rnd=0.015)
        for k in range(6):
            p.sphere(0.07 if c != 2 else 0.065, (x - 0.12 + (k % 3) * 0.12, -0.15 + (k // 3) * 0.18, 1.06),
                     C[fruit[c]], scale=(1, 1, 0.9 if c else 1.15), seg=10, rings=7)
    for k in range(5):                                                                        # bananas hanging
        p.sphere(0.05, (0.75, 0.3 - k * 0.05, 1.55 - k * 0.04), C["mango_fruit"], scale=(0.6, 0.6, 1.6), seg=8, rings=6)
    p.cyl(0.03, 2.2, (0.82, 0.3, 1.1), C["steel"], seg=8)                                     # umbrella
    for k in range(8):
        a = k * math.tau / 8
        p.box((1.0, 0.36, 0.03), (0.82 + math.cos(a) * 0.45, 0.3 + math.sin(a) * 0.45, 2.15),
              C["drum_blue" if k % 2 else "trim_white"], rot=(0, 0.3, a), rnd=0.005)
    p.box((0.4, 0.06, 0.24), (-0.5, -0.43, 0.6), C["sign_yellow"], rnd=0.02)                  # price sign
    return finish(p, "Scn_FruitStand")


def water_drum():
    p = Part()
    p.cyl(0.3, 0.9, (0, 0, 0.45), C["drum_blue"], seg=18)
    for z in (0.2, 0.45, 0.7):
        p.cyl(0.315, 0.05, (0, 0, z), C["drum_blue"], seg=18, rnd=0.0)
    p.cyl(0.3, 0.05, (0, 0, 0.92), C["roof_blue"], seg=18)
    p.cyl(0.11, 0.1, (0.05, 0, 0.99), C["flower_red"], seg=12, r_top=0.08)                    # tabo
    p.box((0.16, 0.04, 0.04), (0.2, 0, 1.0), C["flower_red"], rnd=0.01)
    return finish(p, "Scn_WaterDrum")


def hoop():
    p = Part()
    p.cyl(0.07, 3.1, (0, 0.45, 1.55), C["roof_blue"], seg=10)
    p.cyl(0.25, 0.1, (0, 0.45, 0.05), C["concrete"], seg=12)
    p.box((0.08, 0.5, 0.08), (0, 0.22, 3.05), C["roof_blue"], rnd=0.01)
    p.box((1.2, 0.06, 0.8), (0, 0, 3.05), C["trim_white"], rnd=0.03)
    p.box((0.42, 0.065, 0.32), (0, -0.002, 2.92), C["flower_red"], rnd=0.0)
    p.box((0.36, 0.07, 0.26), (0, -0.004, 2.92), C["trim_white"], rnd=0.0)
    for k in range(12):                                                                       # ring
        a = k * math.tau / 12
        p.box((0.13, 0.025, 0.025), (math.cos(a) * 0.22, -0.26 + math.sin(a) * 0.22, 2.8), C["orange_fruit"],
              rot=(0, 0, a + math.pi / 2), rnd=0.0)
    for k in range(10):                                                                       # net
        a = k * math.tau / 10
        x0, y0 = math.cos(a) * 0.22, -0.26 + math.sin(a) * 0.22
        x1, y1 = math.cos(a) * 0.13, -0.26 + math.sin(a) * 0.13
        mid = ((x0 + x1) / 2, (y0 + y1) / 2, 2.62)
        p.box((0.015, 0.015, 0.38), mid, C["trim_white"], rot=(math.atan2(y0 - y1, 0.36) * 0.0 + (y1 - y0) * 1.5, (x0 - x1) * 1.5, 0), rnd=0.0)
    return finish(p, "Scn_Hoop")


def church_tower():
    p = Part()
    p.box((1.6, 1.6, 4.2), (0, 0, 2.1), C["wall_cream"], rnd=0.05)
    p.box((1.75, 1.75, 0.18), (0, 0, 4.2), C["trim_white"], rnd=0.03)
    p.box((1.3, 1.3, 1.3), (0, 0, 4.95), C["wall_cream"], rnd=0.05)
    for sx, sy, rz in ((0, -0.66, 0), (0.66, 0, math.pi / 2), (0, 0.66, 0), (-0.66, 0, math.pi / 2)):
        p.box((0.5, 0.06, 0.8), (sx, sy, 4.95), C["window_dark"], rot=(0, 0, rz), rnd=0.0)   # belfry arches
        p.cyl(0.25, 0.06, (sx, sy, 5.35), C["window_dark"], seg=12, rot=(math.pi / 2, 0, rz), rnd=0.0)
    p.cyl(0.18, 0.28, (0, 0, 4.85), C["mustard"], seg=12, r_top=0.08)                         # bell
    p.cyl(0.98, 1.1, (0, 0, 6.15), C["roof_red"], seg=4, r_top=0.02)                          # pyramid roof
    p.box((0.06, 0.06, 0.6), (0, 0, 7.0), C["mustard"], rnd=0.0)                              # cross
    p.box((0.32, 0.06, 0.06), (0, 0, 7.1), C["mustard"], rnd=0.0)
    p.box((0.7, 0.06, 1.3), (0, -0.81, 0.85), C["wood_dark"], rnd=0.02)                       # door
    p.cyl(0.35, 0.06, (0, -0.81, 1.5), C["wood_dark"], seg=14, rot=(math.pi / 2, 0, 0))
    p.cyl(0.25, 0.04, (0, -0.82, 3.2), C["window_sky"], seg=16, rot=(math.pi / 2, 0, 0))     # rose window
    return finish(p, "Scn_Church")


BUILDERS = {
    "Scn_House1_A": lambda: house1("A"), "Scn_House1_B": lambda: house1("B"),
    "Scn_House1_C": lambda: house1("C"), "Scn_House1_D": lambda: house1("D"),
    "Scn_House2_A": lambda: house2("A"), "Scn_House2_B": lambda: house2("B"), "Scn_House2_C": lambda: house2("C"),
    "Scn_SariSari": sari_sari, "Scn_Panaderya": panaderya,
    "Scn_MangoTree": mango_tree, "Scn_Palm": palm_tree, "Scn_Banana": banana_plant,
    "Scn_Post": electric_post, "Scn_Bench": bench, "Scn_Pot": big_pot, "Scn_FruitStand": fruit_stand,
    "Scn_WaterDrum": water_drum, "Scn_Hoop": hoop, "Scn_Church": church_tower,
}


def main():
    global MAT, COLL
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    COLL = bpy.data.collections.new("Scenery")
    scene.collection.children.link(COLL)
    os.makedirs(MODELS, exist_ok=True)
    img = B.make_palette_image(os.path.join(MODELS, "palette_scenery.png"))
    MAT = B.make_material(img)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    roots = []
    for name, build in BUILDERS.items():
        if only and name not in only:
            continue
        ob = build()
        roots.append(ob)
        out = os.environ.get("SCN_OUT", MODELS)
        B.export_fbx(ob, os.path.join(out, name + ".fbx"))
        print("exported", name, B.tri_count(ob), "tris")

    if os.environ.get("RENDER"):
        cam = B.setup_render_scene(scene)
        prev = os.environ.get("SCN_PREVIEW", "/tmp/scenery_prev")
        os.makedirs(prev, exist_ok=True)
        items = []
        for r in roots:
            path = os.path.join(prev, r.name + ".png")
            B.render_preview(scene, cam, r, roots, path)
            items.append((r.name.replace("Scn_", ""), path))
        B.contact_sheet(items, os.path.join(prev, "sheet.png"), cols=5)


if __name__ == "__main__":
    main()
