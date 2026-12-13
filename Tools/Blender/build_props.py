"""Props and vehicles that the game used to build from Unity boxes, spheres and cylinders.
Same style as build_assets.py (palette swatches, rounded parts, ink outline). One FBX per model.

Run:  python3.11 build_props.py OUT_DIR
Blender front is -Y (Unity +Z after export with yRot 0); Unity x = -Blender x.
"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector, Matrix
import build_assets as B
from build_assets import Part, C

OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/props"
os.makedirs(OUT, exist_ok=True)
PI = math.pi


# ----------------------------------------------------------------------------- living room bits
def tv(mat, coll):
    p = Part()
    p.box((0.8, 0.45, 0.66), (0, 0, 0.41), C["wood"])                                   # cabinet
    p.box((0.84, 0.48, 0.035), (0, 0, 0.758), C["wood_dark"])                           # top
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.cyl(0.022, 0.09, (sx * 0.34, sy * 0.18, 0.045), C["wood_dark"], seg=10, r_top=0.018)
        p.box((0.36, 0.014, 0.5), (sx * 0.19, -0.228, 0.42), C["wood_dark"])            # doors
        p.box((0.3, 0.016, 0.42), (sx * 0.19, -0.232, 0.42), C["wood"])                 # raised panel
        p.sphere(0.016, (sx * 0.035, -0.245, 0.45), C["butter"])                        # knobs
    # the CRT: boxy face, tapering tube behind
    p.box((0.72, 0.26, 0.5), (0, -0.02, 1.03), C["black"])
    p.cyl(0.2, 0.22, (0, 0.2, 1.02), C["black"], seg=16, r_top=0.11, rot=(-PI / 2, 0, 0))
    p.box((0.52, 0.02, 0.4), (0.05, -0.155, 1.04), C["steel_dark"])                     # bezel
    p.box((0.47, 0.024, 0.35), (0.05, -0.158, 1.04), C["sky"])                          # screen
    p.box((0.18, 0.026, 0.06), (0.11, -0.16, 1.15), C["white"])                         # screen glare
    for z, ci in ((1.12, C["butter"]), (1.0, C["steel"])):
        p.cyl(0.032, 0.03, (-0.27, -0.16, z), ci, seg=14, rot=(PI / 2, 0, 0))           # knobs
    for i in range(4):
        p.box((0.09, 0.012, 0.008), (-0.27, -0.152, 0.86 + i * 0.02), C["steel_dark"], rnd=0)   # speaker slots
    p.sphere(0.05, (0, 0.06, 1.28), C["steel_dark"], scale=(1, 1, 0.6), half=True)     # rabbit ears
    for sx in (-1, 1):
        a = 0.45 * sx
        p.cyl(0.007, 0.4, (math.sin(a) * 0.2, 0.06, 1.3 + math.cos(a) * 0.2), C["steel"], seg=6, rot=(0, a, 0))
        p.sphere(0.012, (math.sin(a) * 0.4, 0.06, 1.3 + math.cos(a) * 0.4), C["steel"])
    return p.to_object("Prop_TV", mat, coll=coll)


def potted_plant(mat, coll):
    p = Part()
    p.cyl(0.15, 0.3, (0, 0, 0.15), C["rust"], seg=20, r_top=0.18)
    p.cyl(0.195, 0.055, (0, 0, 0.32), C["rust"], seg=20)                                # rim
    p.cyl(0.172, 0.012, (0, 0, 0.35), C["cocoa"], seg=20)                               # soil
    import random
    rnd = random.Random(4)
    cols = [C["leaf_light"], C["leaf_dark"], C["green"], C["leaf_dark"]]
    for i in range(14):
        a = i * 2.4 + rnd.uniform(-0.2, 0.2)
        lean = rnd.uniform(0.15, 0.95)
        L = rnd.uniform(0.13, 0.22)
        d = Vector((math.cos(a) * math.sin(lean), math.sin(a) * math.sin(lean), math.cos(lean)))
        c = Vector((0, 0, 0.36)) + d * L * 0.9
        p.sphere(1.0, tuple(c), cols[i % 4], scale=(0.05, 0.011, L), seg=8, rings=5, rot=(0, lean, a))
    return p.to_object("Prop_PottedPlant", mat, coll=coll)


def dining_entrance(mat, coll):
    """The sign post with in / out arrows and the doormat (origin = the entrance root)."""
    p = Part()
    p.box((0.9, 1.2, 0.02), (0, 0, 0.01), C["awning_red"], rnd=0.01)                    # doormat
    p.box((0.82, 1.12, 0.006), (0, 0, 0.022), C["coral"], rnd=0)
    for k in range(-4, 5):
        p.box((0.8, 0.012, 0.004), (0, k * 0.12, 0.026), C["awning_red"], rnd=0)         # woven ribs
    p.box((0.7, 0.12, 0.006), (0, 0, 0.03), C["butter"], rnd=0)                          # stripe
    # post and board (its face is toward the street: Blender +Y)
    p.box((0.07, 0.07, 2.2), (0.62, 0.45, 1.1), C["wood_dark"])
    p.box((0.2, 0.2, 0.05), (0.62, 0.45, 0.025), C["wood_dark"])                         # foot
    p.box((0.78, 0.06, 0.42), (0.62, 0.45, 2.05), C["wood"])                             # frame
    p.box((0.7, 0.064, 0.34), (0.62, 0.45, 2.05), C["paint_green"])                      # board
    for (x, z, ci, dirx) in ((0.78, 2.1, C["white"], -1), (0.46, 1.98, C["butter"], 1)):
        p.box((0.22, 0.02, 0.045), (x, 0.485, z), ci, rnd=0.008)                          # shaft
        tip = x + dirx * 0.12
        for s in (-1, 1):
            p.box((0.09, 0.02, 0.035), (tip - dirx * 0.025, 0.487, z + s * 0.025), ci, rot=(0, s * dirx * PI / 4, 0), rnd=0.008)
    return p.to_object("Prop_DiningEntrance", mat, coll=coll)


def rice_sack(mat, coll):
    p = Part()
    p.box((0.42, 0.32, 0.5), (0, 0, 0.25), C["rice"], rnd=0.09)
    p.box((0.426, 0.326, 0.09), (0, 0, 0.27), C["sign_red"], rnd=0.03)                   # printed band
    p.box((0.2, 0.01, 0.12), (0, -0.163, 0.4), C["blue"], rnd=0.02)                      # logo
    p.cyl(0.13, 0.08, (0, 0, 0.53), C["rice"], seg=14, r_top=0.05)                      # gathered top
    p.cyl(0.052, 0.025, (0, 0, 0.56), C["sign_red"], seg=10)                            # tie
    p.sphere(0.06, (0, 0, 0.6), C["rice"], scale=(1, 0.7, 0.5))                          # ears
    return p.to_object("Prop_RiceSack", mat, coll=coll)


def bottle(p, x, y, ci_body, ci_cap, ci_label, s=1.0, z0=0.0):
    p.cyl(0.032 * s, 0.13 * s, (x, y, z0 + 0.065 * s), ci_body, seg=14)
    p.cyl(0.032 * s, 0.05 * s, (x, y, z0 + 0.155 * s), ci_body, seg=14, r_top=0.014 * s, rnd=0)
    p.cyl(0.014 * s, 0.045 * s, (x, y, z0 + 0.2 * s), ci_body, seg=10)
    p.cyl(0.016 * s, 0.018 * s, (x, y, z0 + 0.228 * s), ci_cap, seg=10)
    p.cyl(0.0335 * s, 0.05 * s, (x, y, z0 + 0.07 * s), ci_label, seg=14, caps=False)


def bottle_row(mat, coll):
    p = Part()
    for i, (cap, lab) in enumerate(((C["chili"], C["cream_white"]), (C["butter"], C["sign_red"]),
                                     (C["chili"], C["cream_white"]), (C["green"], C["butter"]))):
        bottle(p, -0.11 + i * 0.073, 0.0, C["soy"], cap, lab, s=1.1)
    return p.to_object("Prop_Bottles", mat, coll=coll)


def carton(mat, coll):
    p = Part()
    p.box((0.55, 0.5, 0.44), (0, 0, 0.22), C["cardboard"], rnd=0.012)
    p.box((0.552, 0.004, 0.44), (0, 0, 0.22), C["rust"], rnd=0)                          # flap seam (across)
    p.box((0.004, 0.502, 0.006), (0, 0, 0.441), C["rust"], rnd=0)
    p.box((0.12, 0.51, 0.008), (0, 0, 0.443), C["khaki"], rnd=0)                         # tape over the top
    p.box((0.12, 0.008, 0.1), (0, -0.252, 0.39), C["khaki"], rnd=0)                      # tape down the sides
    p.box((0.12, 0.008, 0.1), (0, 0.252, 0.39), C["khaki"], rnd=0)
    for x in (-0.12, 0.12):                                                              # "this side up" arrows
        p.box((0.02, 0.006, 0.08), (x, -0.252, 0.18), C["cocoa"], rnd=0)
        for s in (-1, 1):
            p.box((0.05, 0.006, 0.016), (x + s * 0.016, -0.252, 0.215), C["cocoa"], rot=(0, s * PI / 4, 0), rnd=0)
    p.box((0.16, 0.006, 0.09), (0, -0.252, 0.12), C["white"], rnd=0)                     # shipping label
    return p.to_object("Prop_Carton", mat, coll=coll)


def vendor_umbrella(mat, coll):
    """The big striped umbrella on the back of the collector's bike (origin = the bike root)."""
    p = Part()
    y0 = 0.62
    p.cyl(0.016, 1.62, (0, y0, 1.31), C["steel"], seg=8)
    p.cyl(0.03, 0.06, (0, y0, 0.52), C["steel_dark"], seg=8)                             # clamp
    cols = [C["awning_red"], C["butter"], C["blue"], C["green"]]
    R, top, rim = 0.66, 2.16, 1.92
    seg = 4
    for i in range(8):
        a0, a1 = i * PI / 4, (i + 1) * PI / 4
        co = [(0, y0, top)]
        for k in range(seg + 1):
            a = a0 + (a1 - a0) * k / seg
            sag = 0.03 * math.sin(math.pi * k / seg)
            co.append((math.sin(a) * R, y0 + math.cos(a) * R, rim + sag))
        faces = [(0, k + 1, k + 2) for k in range(seg)]
        vs = [p.bm.verts.new(c) for c in co]
        fs = [p.bm.faces.new([vs[j] for j in f]) for f in faces]
        under = [p.bm.verts.new(Vector(c) + Vector((0, 0, -0.012))) for c in co]
        fs += [p.bm.faces.new([under[j] for j in reversed(f)]) for f in faces]
        for f in fs: f[p.col] = cols[i % 4]
    p.sphere(0.03, (0, y0, top + 0.02), C["steel"])                                     # finial
    for i in range(8):                                                                   # rib tips
        a = i * PI / 4
        p.sphere(0.014, (math.sin(a) * R, y0 + math.cos(a) * R, rim - 0.005), C["steel"])
    return p.to_object("Prop_VendorUmbrella", mat, coll=coll)


# ----------------------------------------------------------------------------- drinks
def soda_crate(mat, coll):
    p = Part()
    v = p.box((0.4, 0.3, 0.14), (0, 0, 0.07), C["red"], rnd=0.012)
    p.hollow(v, 0.014, 0.12)
    p.box((0.4, 0.01, 0.026), (0, 0.151, 0.143), C["white"], rnd=0)                      # rim stripe
    p.box((0.4, 0.01, 0.026), (0, -0.151, 0.143), C["white"], rnd=0)
    for sx in (-1, 1):
        p.box((0.006, 0.09, 0.03), (sx * 0.201, 0, 0.11), C["black"], rnd=0.006)         # hand holes
    for x in (-0.06, 0.06):
        p.box((0.008, 0.28, 0.1), (x, 0, 0.07), C["red"], rnd=0)                          # dividers
    p.box((0.38, 0.008, 0.1), (0, 0, 0.07), C["red"], rnd=0)
    return p.to_object("Prop_SodaCrate", mat, coll=coll)


def soda_bottle(mat, coll):
    p = Part()
    bottle(p, 0, 0, C["soy"], C["chili"], C["white"], s=0.95)
    return p.to_object("Prop_SodaBottle", mat, coll=coll)


def jug(mat, coll):
    p = Part()
    p.cyl(0.112, 0.3, (0, 0, 0.16), C["glass"], seg=20)
    p.cyl(0.118, 0.025, (0, 0, 0.015), C["white"], seg=20)                              # base ring
    p.cyl(0.116, 0.02, (0, 0, 0.3), C["white"], seg=20, caps=False)                      # top band
    for k in range(7):                                                                   # handle (+Y side = Unity -Z ... back)
        a = -PI / 2 + PI * k / 6
        p.box((0.026, 0.02, 0.03), (0, 0.12 + math.cos(a) * 0.05, 0.18 + math.sin(a) * 0.08), C["white"], rot=(-a, 0, 0), rnd=0.008)
    p.box((0.05, 0.05, 0.03), (0, -0.115, 0.305), C["white"], rot=(-0.4, 0, 0), rnd=0.01)    # spout
    p.cyl(0.085, 0.03, (0, 0, 0.33), C["white"], seg=18)                                 # lid
    p.sphere(0.02, (0, 0, 0.355), C["white"])
    return p.to_object("Prop_Jug", mat, coll=coll)


def jug_drink(mat, coll):
    p = Part()
    p.cyl(0.1175, 0.29, (0, 0, 0.15), C["rust"], seg=20)
    import random
    rnd = random.Random(2)
    for i in range(9):
        a = rnd.uniform(0, 2 * PI); r = rnd.uniform(0.02, 0.085)
        if i % 3 == 0:
            p.box((0.026, 0.026, 0.022), (math.cos(a) * r, math.sin(a) * r, 0.296), C["leaf_dark"], rot=(0, 0, a), rnd=0.005)   # gulaman cubes
        else:
            p.sphere(0.014, (math.cos(a) * r, math.sin(a) * r, 0.297), C["cream_white"])                                          # sago
    return p.to_object("Prop_JugDrink", mat, coll=coll)


# ----------------------------------------------------------------------------- cashier
def cashier_table(mat, coll):
    p = Part()
    top = 0.84
    p.box((1.1, 0.7, 0.045), (0, 0, top - 0.0225), C["wood"])
    p.box((1.02, 0.62, 0.1), (0, 0, top - 0.095), C["wood_dark"])                        # apron
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((0.06, 0.06, top - 0.04), (sx * 0.5, sy * 0.3, (top - 0.04) / 2), C["wood_dark"])
    p.box((1.0, 0.58, 0.025), (0, 0, 0.22), C["wood"])                                   # low shelf
    return p.to_object("Prop_CashierTable", mat, coll=coll)


def cash_register(mat, coll):
    """Origin = the middle of its foot. The customer's display faces Blender +Y (Unity -Z)."""
    p = Part()
    p.box((0.26, 0.3, 0.09), (0, 0, 0.045), C["steel_dark"])                             # cash drawer base
    p.box((0.2, 0.006, 0.03), (0, -0.152, 0.045), C["steel"], rnd=0)                     # drawer lip
    p.box((0.24, 0.2, 0.1), (0, -0.02, 0.14), C["steel_dark"], rot=(0.35, 0, 0))         # sloped keypad body
    for r in range(4):
        for c in range(4):
            ci = C["butter"] if c == 3 else C["white"]
            p.box((0.03, 0.03, 0.012), (-0.06 + c * 0.04, -0.09 + r * 0.04, 0.17 + r * 0.014), ci, rot=(0.35, 0, 0), rnd=0.004)
    p.box((0.08, 0.06, 0.12), (0, 0.11, 0.17), C["steel_dark"])                          # display neck
    p.box((0.2, 0.03, 0.11), (0, 0.11, 0.28), C["black"])                               # display
    p.box((0.17, 0.034, 0.08), (0, 0.112, 0.28), C["mint"])
    p.cyl(0.025, 0.08, (0.08, 0.09, 0.12), C["white"], seg=12, rot=(0, PI / 2, 0))      # receipt roll
    p.box((0.05, 0.004, 0.06), (0.08, 0.06, 0.16), C["white"], rnd=0)
    return p.to_object("Prop_CashRegister", mat, coll=coll)


# ----------------------------------------------------------------------------- what customers carry
def meal_tray(mat, coll):
    p = Part()
    v = p.box((0.36, 0.26, 0.025), (0, 0, 0), C["wood_dark"], rnd=0.008)
    p.hollow(v, 0.012, 0.015)
    p.cyl(0.09, 0.012, (0.06, 0, 0.018), C["white"], seg=24)                             # plate
    p.cyl(0.07, 0.004, (0.06, 0, 0.026), C["cream_white"], seg=24, caps=False)
    p.sphere(0.042, (0.09, 0, 0.026), C["rice"], scale=(1, 1, 0.75), half=True)          # rice
    for i in range(4):                                                                   # adobo pieces in a little sauce
        a = i * 1.7
        p.box((0.028, 0.026, 0.022), (0.025 + math.cos(a) * 0.018, 0.02 + math.sin(a) * 0.016, 0.034), C["adobo"], rot=(0.2, 0.1, a), rnd=0.008)
    p.cyl(0.035, 0.003, (0.03, 0.02, 0.025), C["soy"], seg=14)
    p.cyl(0.03, 0.09, (-0.11, -0.04, 0.06), C["glass"], seg=16, r_top=0.033)            # glass of water
    p.cyl(0.03, 0.004, (-0.11, -0.04, 0.09), C["sky"], seg=16)
    p.box((0.012, 0.13, 0.004), (-0.08, 0.07, 0.016), C["steel"], rnd=0)                 # spoon & fork
    p.box((0.012, 0.13, 0.004), (-0.055, 0.07, 0.016), C["steel"], rnd=0)
    return p.to_object("Prop_MealTray", mat, coll=coll)


def takeout_bag(mat, coll):
    p = Part()
    p.box((0.2, 0.11, 0.2), (0, 0, 0), C["cream_white"], rnd=0.05)
    p.box((0.16, 0.08, 0.06), (0, 0, 0.115), C["cream_white"], rnd=0.03)                 # gathered top
    for sx in (-1, 1):
        for k in range(5):                                                               # handle loops
            a = PI * k / 4
            p.box((0.02, 0.012, 0.02), (sx * 0.035 + math.cos(a) * 0.03 * sx, 0, 0.15 + math.sin(a) * 0.04), C["cream_white"], rnd=0.005)
    p.sphere(0.022, (0, 0, 0.15), C["sign_red"])                                         # the knot
    p.box((0.12, 0.004, 0.06), (0, -0.056, -0.01), C["sign_red"], rnd=0)                 # printed "Salamat" band
    return p.to_object("Prop_TakeoutBag", mat, coll=coll)


# ----------------------------------------------------------------------------- doors and lamps
def door_leaf(mat, coll, name, w, h, t):
    """A panelled wooden leaf hinged at the origin, running toward Unity +X (Blender -X); panels on both faces."""
    p = Part()
    p.box((w, t, h - 0.04), (-w / 2, 0, 0.01 + (h - 0.04) / 2), C["wood"], rnd=0.008)
    for face in (-1, 1):
        y = face * (t / 2 + 0.004)
        cols = 2 if w > 1.1 else 1
        for r in range(2):
            for c in range(cols):
                pw = (w - 0.2) / cols - (0.06 if cols > 1 else 0)
                cx = -0.1 - pw / 2 - c * (pw + 0.08) if cols > 1 else -w / 2
                cz = 0.5 + r * 0.85
                p.box((pw + 0.04, 0.008, 0.66), (cx, y, cz), C["wood_dark"], rnd=0.004)  # groove frame
                p.box((pw, 0.012, 0.6), (cx, y + face * 0.003, cz), C["wood"], rnd=0.01)  # raised panel
        p.sphere(0.03, (-(w - 0.1), face * (t / 2 + 0.03), 0.98), C["butter"])          # knob
        p.cyl(0.03, 0.02, (-(w - 0.1), face * (t / 2 + 0.01), 0.98), C["butter"], seg=12, rot=(PI / 2, 0, 0))   # rose
        p.box((0.025, 0.006, 0.12), (-(w - 0.1), face * (t / 2 + 0.004), 0.9), C["butter"], rnd=0)              # keyhole plate
        for i in range(3):
            p.box((0.03, 0.006, 0.11), (-0.015, face * (t / 2 + 0.003), 0.25 + i * 0.7), C["steel_dark"], rnd=0)
    return p.to_object(name, mat, coll=coll)


def pendant_lamp(mat, coll):
    """Restaurant lamp over a table: cord and shade (origin = where the bulb hangs; the bulb is separate, it glows)."""
    p = Part()
    p.cyl(0.008, 0.38, (0, 0, 0.32), C["black"], seg=6)
    p.cyl(0.03, 0.04, (0, 0, 0.14), C["black"], seg=10)                                 # socket cap
    p.cyl(0.17, 0.13, (0, 0, 0.065), C["leaf"], seg=24, r_top=0.045, caps=False)        # shade (open below)
    p.cyl(0.172, 0.012, (0, 0, 0.0), C["butter"], seg=24, caps=False)                   # brass rim
    return p.to_object("Prop_PendantLamp", mat, coll=coll)


# ----------------------------------------------------------------------------- vehicles (front = Blender -Y)
def wheel(p, x, y, r=0.27, w=0.18):
    p.cyl(r, w, (x, y, r), C["black"], seg=20, rot=(0, PI / 2, 0))
    p.cyl(r * 0.5, w + 0.01, (x, y, r), C["steel"], seg=16, rot=(0, PI / 2, 0))
    p.cyl(r * 0.18, w + 0.03, (x, y, r), C["steel_dark"], seg=10, rot=(0, PI / 2, 0))


def jeepney(mat, coll, k, body):
    p = Part()
    # the long passenger body
    p.box((1.22, 2.9, 0.52), (0, 0.3, 0.56), body)
    p.box((1.18, 2.8, 0.36), (0, 0.3, 0.99), C["black"])                                 # the open window band
    for side in (-1, 1):
        for i in range(7):
            p.box((0.05, 0.06, 0.36), (side * 0.6, -1.08 + i * 0.46, 0.99), body, rnd=0.012)   # window posts
        p.box((0.03, 2.86, 0.06), (side * 0.615, 0.3, 0.62), C["tarp_yellow"], rnd=0)     # stripes
        p.box((0.03, 2.86, 0.03), (side * 0.616, 0.3, 0.68), C["sky"], rnd=0)
        p.box((0.025, 1.9, 0.12), (side * 0.668, 0.3, 1.1), C["cream_white"], rnd=0.01)    # route board
        p.box((0.026, 1.6, 0.05), (side * 0.67, 0.3, 1.1), C["sign_red"], rnd=0)
        p.cyl(0.3, 0.2, (side * 0.58, -1.3, 0.3), body, seg=20, rot=(0, PI / 2, 0))        # wheel arches
        p.cyl(0.3, 0.2, (side * 0.58, 1.2, 0.3), body, seg=20, rot=(0, PI / 2, 0))
        p.box((0.03, 0.18, 0.2), (side * 0.6, 1.55, 0.18), C["sign_red"], rnd=0)          # mud flaps
        p.box((0.02, 0.06, 0.12), (side * 0.66, -1.14, 1.0), C["steel"], rnd=0)            # mirror
        p.box((0.06, 0.02, 0.1), (side * 0.71, -1.14, 1.06), C["black"], rnd=0.01)
        wheel(p, side * 0.6, -1.3)
        wheel(p, side * 0.6, 1.2)
    p.box((1.34, 3.36, 0.07), (0, 0.22, 1.2), C["cream_white"])                           # roof
    for side in (-1, 1):
        p.cyl(0.015, 2.6, (side * 0.55, 0.3, 1.27), C["steel"], seg=6, rot=(PI / 2, 0, 0))  # roof rails
    # hood, windshield, grille, lights
    p.box((1.1, 0.95, 0.42), (0, -1.55, 0.56), body)
    p.box((1.1, 0.9, 0.1), (0, -1.55, 0.79), body, rnd=0.05)
    p.box((1.06, 0.05, 0.42), (0, -1.12, 0.99), C["sky"], rot=(0.25, 0, 0))
    p.box((1.12, 0.07, 0.05), (0, -1.15, 1.2), body, rnd=0.015)
    p.box((0.94, 0.06, 0.34), (0, -2.03, 0.52), C["steel"])                              # chrome grille
    for i in range(9):
        p.box((0.02, 0.07, 0.3), (-0.4 + i * 0.1, -2.05, 0.52), C["steel_dark"], rnd=0)
    p.box((1.3, 0.12, 0.1), (0, -2.1, 0.28), C["steel"])                                 # bumpers
    p.box((1.26, 0.1, 0.09), (0, 1.8, 0.3), C["steel"])
    for sx in (-1, 1):
        p.cyl(0.085, 0.05, (sx * 0.42, -2.06, 0.68), C["steel"], seg=16, rot=(PI / 2, 0, 0))
        p.cyl(0.065, 0.06, (sx * 0.42, -2.07, 0.68), C["cream_white"], seg=16, rot=(PI / 2, 0, 0))
        p.cyl(0.04, 0.05, (sx * 0.62, 1.8, 0.62), C["sign_red"], seg=12, rot=(PI / 2, 0, 0))   # tail lights
    p.box((0.04, 0.16, 0.12), (0, -1.95, 0.88), C["steel"], rnd=0.015)                   # hood ornament
    p.box((0.62, 0.02, 0.62), (0, 1.76, 0.86), C["black"])                               # back door opening
    p.box((0.6, 0.18, 0.04), (0, 1.88, 0.24), C["steel"], rnd=0.01)                      # back step
    return p.to_object(f"Veh_Jeepney_{k}", mat, coll=coll)


def sidecar(mat, coll, k, body):
    """Tricycle sidecar on Unity's -X side of the motorbike (Blender +X)."""
    p = Part()
    x = 0.55
    p.box((0.95, 1.35, 0.58), (x, -0.05, 0.6), body)
    p.box((0.9, 1.15, 0.3), (x, -0.08, 1.0), C["black"])                                 # window openings
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((0.05, 0.05, 0.54), (x + sx * 0.45, -0.05 + sy * 0.64, 1.12), body, rnd=0.012)   # roof posts
    p.box((1.05, 1.5, 0.07), (x, -0.05, 1.4), body)                                     # roof
    p.box((1.08, 1.53, 0.03), (x, -0.05, 1.36), C["cream_white"], rnd=0)
    p.box((0.86, 0.04, 0.3), (x, -0.73, 1.0), C["sky"], rot=(0.15, 0, 0))                # windshield
    p.box((0.96, 1.36, 0.05), (x, -0.05, 0.58), C["tarp_yellow"], rnd=0)                  # stripe
    p.box((0.7, 0.1, 0.08), (x, -0.77, 0.36), C["steel"])                                # bumper
    p.box((0.5, 0.45, 0.1), (x, 0.1, 0.72), C["sign_red"])                               # seat cushion
    p.cyl(0.3, 0.2, (x + 0.4, 0.05, 0.28), body, seg=20, rot=(0, PI / 2, 0))             # fender
    wheel(p, x + 0.42, 0.05, r=0.25, w=0.15)
    p.box((0.3, 0.06, 0.06), (0.15, 0.3, 0.5), C["steel_dark"])                          # frame bar to the bike
    p.box((0.3, 0.06, 0.06), (0.15, -0.4, 0.5), C["steel_dark"])
    return p.to_object(f"Veh_Sidecar_{k}", mat, coll=coll)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Props"); scene.collection.children.link(coll)
    img = B.make_palette_image(os.path.join(OUT, "palette_check.png"))
    mat = B.make_material(img)
    B.GLASS_MAT = B.make_glass_material()
    bodies = [C["sign_red"], C["blue"], C["mustard"], C["steel"]]
    builders = [tv, potted_plant, dining_entrance, rice_sack, bottle_row, carton, vendor_umbrella, soda_crate, soda_bottle,
                jug, jug_drink, cashier_table, cash_register, meal_tray, takeout_bag, pendant_lamp,
                lambda m, c: door_leaf(m, c, "Prop_DoorLeaf_Kitchen", 0.93, 1.95, 0.035),
                lambda m, c: door_leaf(m, c, "Prop_DoorLeaf_Front", 1.23, 2.0, 0.045)]
    builders += [(lambda k: (lambda m, c: jeepney(m, c, k, bodies[k])))(k) for k in range(4)]
    builders += [(lambda k: (lambda m, c: sidecar(m, c, k, bodies[k])))(k) for k in range(4)]
    roots = []
    for b in builders:
        ob = b(mat, coll)
        B.export_fbx(ob, os.path.join(OUT, ob.name + ".fbx"))
        roots.append(ob)
        print(ob.name, B.tri_count(ob))
    x = 0.0
    for r in roots:
        lo, hi = B.world_bbox(r)
        r.location.x = x - lo.x
        x += (hi.x - lo.x) + 0.5
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "props.blend"))


main()
