"""
Kain Na! decorations (the Decorate screen): detailed chibi models replacing the plain shapes in DecorLibrary.cs.

Each model has a child mesh named "Tint_<id>" painted palette-white; Unity tints it with the colour the player picks
(DecorDef.colors), so one model covers every colour option. Uses the scenery palette (names start with Dec_).

    python3 Tools/Blender/build_decor.py [-- Dec_plant ...]      (RENDER=1 for a preview sheet, tint shown in a
                                                                  default colour)

Front faces -Y in Blender. Origin = floor, centre. Sizes match the DecorDef footprints (0.5 m cells).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import build_scenery as S  # noqa: E402  (sets up the scenery palette)
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import Part  # noqa: E402

C = S.C
MODELS = S.MODELS
PREVIEW = bool(os.environ.get("RENDER"))
MAT = None
COLL = None


def pair():
    """(main part, tint part)"""
    return Part(), Part()


def tint_col(preview):
    return C[preview] if PREVIEW else C["white"]


def finish(p, t, name):
    ob = p.to_object(name, MAT, coll=COLL)
    if t is not None and len(t.bm.verts):
        t.to_object("Tint_" + name.replace("Dec_", ""), MAT, parent=ob, coll=COLL)
    else:
        t.bm.free()
    return ob


def leaf(p, base, ang, tilt, length, width, col):
    """A plump leaf: flattened ellipsoid leaning out from base at yaw ang, tilt from vertical."""
    dx, dy = math.sin(tilt) * math.cos(ang), math.sin(tilt) * math.sin(ang)
    cx, cy, cz = base[0] + dx * length * 0.5, base[1] + dy * length * 0.5, base[2] + math.cos(tilt) * length * 0.5
    p.sphere(0.5, (cx, cy, cz), col, scale=(width, width * 0.35, length), seg=10, rings=6,
             rot=(0, tilt, ang))
    # (rot: tip toward +x by tilt, then yaw)


def plant():
    p, t = pair()
    tc = tint_col("terracotta")
    t.cyl(0.15, 0.26, (0, 0, 0.13), tc, seg=18, r_top=0.18)                   # pot
    t.cyl(0.195, 0.06, (0, 0, 0.28), tc, seg=18)                               # rim
    p.cyl(0.1, 0.03, (0, 0, 0.012), C["bark"], seg=14)                         # saucer shadow
    p.cyl(0.17, 0.02, (0, 0, 0.3), C["wood_dark"], seg=16)                     # soil
    for i in range(9):
        a = i * math.tau / 9
        leaf(p, (0, 0, 0.3), a, 0.35 + (i % 3) * 0.22, 0.42 - (i % 3) * 0.06, 0.16,
             C["leaf" if i % 2 else "leaf_mid"])
    for i in range(4):
        a = i * math.tau / 4 + 0.4
        leaf(p, (0, 0, 0.3), a, 0.12, 0.5, 0.13, C["leaf_lime"])
    return finish(p, t, "Dec_plant")


def palm():
    p, t = pair()
    tc = tint_col("terracotta")
    t.cyl(0.17, 0.32, (0, 0, 0.16), tc, seg=18, r_top=0.2)
    t.cyl(0.215, 0.06, (0, 0, 0.34), tc, seg=18)
    for k in range(3):
        t.cyl(0.18 + k * 0.007, 0.02, (0, 0, 0.08 + k * 0.08), tc, seg=18, rnd=0.0)   # bands
    p.cyl(0.19, 0.02, (0, 0, 0.36), C["wood_dark"], seg=16)
    stems = ((0.0, 0.0, 1.15), (0.06, 0.04, 0.95), (-0.05, -0.03, 1.05))
    for si, (sx, sy, h) in enumerate(stems):
        p.cyl(0.03, h, (sx, sy, 0.36 + h / 2), C["leaf_mid" if si % 2 else "bark"], seg=8, r_top=0.022)
        top = (sx, sy, 0.36 + h)
        for f in range(6):
            ang = f * math.tau / 6 + si * 0.5
            for s in range(4):                                                 # drooping frond made of leaflets
                d = 0.1 + s * 0.11
                z = top[2] + 0.06 - (s * s) * 0.03
                x, y = top[0] + math.cos(ang) * d, top[1] + math.sin(ang) * d
                p.box((0.15, 0.11 - s * 0.015, 0.012), (x, y, z), C["leaf" if (f + s) % 2 else "leaf_mid"],
                      rot=(0, 0.25 + s * 0.25, ang), rnd=0.0)
    return finish(p, t, "Dec_palm")


def flowers():
    p, t = pair()
    tc = tint_col("flower_red")
    p.box((0.92, 0.32, 0.26), (0, 0, 0.15), C["wood_plank"], rnd=0.02)        # planter
    for k in range(3):
        p.box((0.94, 0.33, 0.012), (0, 0, 0.06 + k * 0.08), C["wood"], rnd=0.0)   # plank seams
    for sx in (-0.45, 0.45):
        p.box((0.05, 0.35, 0.3), (sx, 0, 0.15), C["wood"], rnd=0.01)
    for sx in (-0.38, 0.38):
        p.box((0.06, 0.06, 0.04), (sx, 0, 0.02), C["wood_dark"], rnd=0.0)    # feet
    p.box((0.86, 0.27, 0.02), (0, 0, 0.29), C["wood_dark"], rnd=0.0)          # soil
    for i in range(8):
        x = -0.36 + i * 0.103
        y = 0.05 if i % 2 else -0.05
        h = 0.14 + (i % 3) * 0.04
        p.cyl(0.008, h, (x, y, 0.3 + h / 2), C["leaf_mid"], seg=6)
        for s in (-1, 1):
            p.box((0.07, 0.012, 0.035), (x + s * 0.035, y, 0.33 + h * 0.4), C["leaf"], rot=(0, s * 0.5, 0), rnd=0.008)
        cz = 0.3 + h + 0.015
        col = tc if i % 3 != 2 else C["trim_white"]
        tgt = t if i % 3 != 2 else p
        tgt.cyl(0.05, 0.022, (x, y - 0.01, cz), col, seg=5, rot=(math.pi / 2, 0, 0.3 * i), rnd=0.008)  # bloom
        p.cyl(0.018, 0.03, (x, y - 0.02, cz), C["mustard"], seg=8, rot=(math.pi / 2, 0, 0))
    return finish(p, t, "Dec_flowers")


def menu():
    p, t = pair()
    tc = tint_col("grill_green")
    lean = 0.22
    for s in (-1, 1):                                                          # A-frame: front board and back legs
        y = s * 0.13
        rot = (s * lean, 0, 0)
        if s < 0:
            p.box((0.56, 0.05, 0.9), (0, y, 0.46), C["wood"], rot=rot, rnd=0.015)
            t.box((0.46, 0.02, 0.62), (0, y - 0.03, 0.52), tc, rot=rot, rnd=0.0)
        else:
            for x in (-0.24, 0.24):
                p.box((0.05, 0.05, 0.92), (x, y, 0.45), C["wood"], rot=rot, rnd=0.01)
    p.box((0.5, 0.03, 0.03), (0, 0.12, 0.3), C["wood_dark"], rnd=0.0)        # back brace
    p.box((0.6, 0.06, 0.08), (0, -0.11, 0.93), C["wood_dark"], rot=(-lean, 0, 0), rnd=0.02)  # top cap
    th = -lean

    def on_board(x, dz):   # point on the board's front face, dz up from its centre
        y0, z0 = -0.165, 0.52
        ly, lz = -0.022, dz
        return (x, y0 + ly * math.cos(th) - lz * math.sin(th), z0 + ly * math.sin(th) + lz * math.cos(th))
    r = (th, 0, 0)
    p.box((0.3, 0.012, 0.035), on_board(0, 0.22), C["trim_white"], rot=r, rnd=0.0)          # title
    p.cyl(0.07, 0.012, on_board(-0.11, 0.08), C["trim_white"], seg=12, r_top=0.045, rot=r)  # bowl doodle
    p.sphere(0.03, on_board(-0.11, 0.1), C["sign_yellow"], scale=(1.4, 0.3, 0.8), seg=8, rings=4, rot=r)
    for k in range(3):
        dz = 0.1 - k * 0.09
        p.box((0.14, 0.012, 0.022), on_board(0.07, dz), C["trim_white"], rot=r, rnd=0.0)
        p.box((0.05, 0.012, 0.022), on_board(0.19, dz), C["sign_yellow"], rot=r, rnd=0.0)
    for k in range(2):
        p.box((0.34, 0.012, 0.018), on_board(0.0, -0.17 - k * 0.07), C["trim_white"], rot=r, rnd=0.0)
    return finish(p, t, "Dec_menu")


def parol():
    p, t = pair()
    tc = tint_col("flower_red")
    p.cyl(0.16, 0.05, (0, 0, 0.025), C["steel_dark"], seg=16)
    p.cyl(0.025, 1.45, (0, 0, 0.75), C["wood"], seg=8)
    cz = 1.6
    for i in range(5):                                                         # five chunky points (cones in XZ)
        a = math.radians(90 + i * 72)
        ux, uz = math.cos(a), math.sin(a)
        t.cyl(0.1, 0.3, (ux * 0.17, -0.0, cz + uz * 0.17), tc, seg=4, r_top=0.01,
              rot=(0, math.pi / 2 - a, 0))
        # gold trim tip
        p.sphere(0.022, (ux * 0.33, -0.0, cz + uz * 0.33), C["mustard"], seg=8, rings=5)
    t.cyl(0.12, 0.1, (0, 0, cz), tc, seg=10, rot=(math.pi / 2, 0, 0))         # hub
    p.cyl(0.13, 0.03, (0, -0.06, cz), C["mustard"], seg=14, rot=(math.pi / 2, 0, 0))   # ring
    p.sphere(0.08, (0, -0.075, cz), C["lamp_glow"], scale=(1, 0.4, 1), seg=12, rings=6)  # glowing centre
    for k, x in enumerate((-0.07, 0.0, 0.07)):                                 # tassel tails
        tgt, col = (t, tc) if k != 1 else (p, C["mustard"])
        tgt.box((0.03, 0.01, 0.32), (x, 0.0, cz - 0.42), col, rot=(0, (k - 1) * 0.25, 0), rnd=0.0)
        p.sphere(0.02, (x - (k - 1) * 0.04, 0.0, cz - 0.6), C["mustard"], seg=6, rings=4)
    return finish(p, t, "Dec_parol")


def bench():
    p, t = pair()
    tc = tint_col("wood_plank")
    for k in range(3):
        t.box((0.98, 0.1, 0.04), (0, -0.11 + k * 0.11, 0.43), tc, rnd=0.012)   # seat slats
    for k in range(2):
        t.box((0.98, 0.04, 0.09), (0, 0.17, 0.62 + k * 0.13), tc, rot=(-0.15, 0, 0), rnd=0.012)
    for sx in (-0.42, 0.42):
        p.box((0.06, 0.06, 0.42), (sx, -0.12, 0.21), C["wood_dark"], rnd=0.01)
        p.box((0.06, 0.06, 0.82), (sx, 0.15, 0.41), C["wood_dark"], rot=(-0.1, 0, 0), rnd=0.01)
        p.box((0.06, 0.34, 0.05), (sx, 0.01, 0.39), C["wood_dark"], rnd=0.01)
        p.box((0.06, 0.32, 0.04), (sx, 0.0, 0.1), C["wood_dark"], rnd=0.0)    # low stretcher
        p.box((0.07, 0.3, 0.04), (sx, 0.0, 0.6), C["wood_dark"], rnd=0.01)    # armrest
    p.box((0.85, 0.03, 0.04), (0, 0.0, 0.1), C["wood_dark"], rnd=0.0)
    p.box((0.12, 0.08, 0.05), (0.25, -0.05, 0.475), C["flower_red"], rnd=0.015)   # little cushion
    return finish(p, t, "Dec_bench")


def lamp():
    p, t = pair()
    tc = tint_col("lamp_glow")
    p.cyl(0.15, 0.04, (0, 0, 0.02), C["steel_dark"], seg=16, r_top=0.13)
    p.cyl(0.02, 1.25, (0, 0, 0.66), C["steel_dark"], seg=8)
    p.cyl(0.03, 0.06, (0, 0, 0.7), C["mustard"], seg=8)                        # switch knob ring
    p.sphere(0.07, (0, 0, 1.3), C["lamp_glow"], seg=12, rings=8)               # bulb
    t.cyl(0.21, 0.24, (0, 0, 1.34), tc, seg=16, r_top=0.12, caps=False)       # shade
    p.cyl(0.215, 0.018, (0, 0, 1.225), C["mustard"], seg=16, rnd=0.0)          # trim
    p.cyl(0.125, 0.018, (0, 0, 1.455), C["mustard"], seg=16, rnd=0.0)
    p.cyl(0.005, 0.12, (0.08, -0.08, 1.16), C["steel_dark"], seg=4)            # pull chain
    p.sphere(0.012, (0.08, -0.08, 1.09), C["mustard"], seg=6, rings=4)
    return finish(p, t, "Dec_lamp")


def water():
    p, t = pair()
    tc = tint_col("trim_white")
    t.box((0.36, 0.34, 0.86), (0, 0, 0.45), tc, rnd=0.04)                       # body
    p.box((0.38, 0.36, 0.04), (0, 0, 0.02), C["steel_dark"], rnd=0.01)          # base
    p.box((0.24, 0.02, 0.2), (0, -0.172, 0.62), C["block_gray"], rnd=0.02)      # recess
    p.box((0.22, 0.12, 0.02), (0, -0.14, 0.52), C["steel_dark"], rnd=0.005)     # drip tray
    for x, col in ((-0.06, "drum_blue"), (0.06, "flower_red")):
        p.box((0.05, 0.05, 0.05), (x, -0.18, 0.68), C[col], rnd=0.012)           # taps
        p.cyl(0.012, 0.04, (x, -0.19, 0.645), C["steel_dark"], seg=6)
    p.box((0.08, 0.01, 0.02), (0, -0.175, 0.8), C["leaf_lime"], rnd=0.0)        # power light
    p.cyl(0.11, 0.06, (0, 0, 0.91), C["block_gray"], seg=14)                    # neck seat
    p.cyl(0.15, 0.36, (0, 0, 1.12), C["window_sky"], seg=18, r_top=0.15)        # gallon
    for z in (1.0, 1.1, 1.2):
        p.cyl(0.157, 0.02, (0, 0, z), C["curtain_blue"], seg=18, rnd=0.0)
    p.sphere(0.15, (0, 0, 1.3), C["window_sky"], scale=(1, 1, 0.45), seg=16, rings=8)
    p.cyl(0.05, 0.05, (0, 0, 0.94), C["drum_blue"], seg=10)                     # cap (upside down)
    return finish(p, t, "Dec_water")


def bamboo():
    p, t = pair()
    tc = tint_col("sign_yellow")
    for i in range(9):
        x = -0.42 + i * 0.105
        h = 1.25 + (0.06 if i % 3 == 1 else 0) - (0.04 if i % 4 == 0 else 0)
        t.cyl(0.045, h, (x, 0, h / 2), tc, seg=10)
        for k in range(4):                                                     # nodes
            p.cyl(0.05, 0.022, (x, 0, 0.18 + k * 0.32), C["bread"], seg=10, rnd=0.0)
        p.cyl(0.03, 0.01, (x, 0, h + 0.002), C["bark"], seg=8, rnd=0.0)        # open top
    for z in (0.3, 0.95):                                                       # rope lashings
        p.box((0.98, 0.11, 0.025), (0, 0, z), C["wood"], rnd=0.008)
        for i in range(9):
            p.box((0.02, 0.115, 0.06), (-0.42 + i * 0.105, 0, z), C["bark"], rnd=0.0)
    for sx in (-0.47, 0.47):                                                    # feet
        p.box((0.06, 0.3, 0.05), (sx, 0, 0.025), C["wood_dark"], rnd=0.01)
    return finish(p, t, "Dec_bamboo")


def flag():
    p, t = pair()
    tc = tint_col("flower_red")
    p.cyl(0.13, 0.08, (0, 0, 0.04), C["steel_dark"], seg=16, r_top=0.11)
    p.cyl(0.018, 2.0, (0, 0, 1.04), C["galvanized"], seg=8)
    p.sphere(0.04, (0, 0, 2.06), C["mustard"], seg=10, rings=6)
    p.cyl(0.012, 0.5, (0.25, 0, 1.92), C["galvanized"], seg=6, rot=(0, math.pi / 2, 0))   # top bar
    # hanging banner, gently waved: strips with alternating depth
    n = 6
    for k in range(n):
        x = 0.04 + (k + 0.5) * 0.46 / n
        y = math.sin(k * 1.1) * 0.025
        t.box((0.46 / n + 0.005, 0.015, 0.62), (x, y, 1.6), tc, rot=(0, 0, math.cos(k * 1.1) * 0.25), rnd=0.0)
    p.box((0.47, 0.025, 0.05), (0.27, 0, 1.41), C["trim_white"], rnd=0.0)          # stripe
    p.sphere(0.06, (0.27, -0.02, 1.68), C["sign_yellow"], scale=(1, 0.3, 1), seg=10, rings=6)   # sun emblem
    for k in range(7):                                                          # fringe
        p.box((0.018, 0.015, 0.07), (0.06 + k * 0.07, 0, 1.25), C["mustard"], rnd=0.0)
    return finish(p, t, "Dec_flag")


def bilao():
    p, t = pair()
    tc = tint_col("bread")
    for sx in (-0.2, 0.2):
        p.box((0.045, 0.045, 1.15), (sx, 0.08, 0.575), C["wood"], rot=(0.12, 0, 0), rnd=0.01)
        p.box((0.045, 0.3, 0.04), (sx, 0.0, 0.02), C["wood_dark"], rnd=0.008)
    for i in range(3):
        z = 0.32 + i * 0.32
        p.box((0.44, 0.04, 0.03), (0, 0.06 - (z - 0.55) * 0.12, z - 0.17), C["wood_dark"], rnd=0.005)  # peg rail
        r = 0.19 - i * 0.015
        rot = (math.radians(-72), 0, 0)
        y = -0.01 - (z - 0.55) * 0.12
        t.cyl(r, 0.02, (0, y, z), tc, seg=20, rot=rot, rnd=0.0)                  # woven disc
        t.cyl(r + 0.01, 0.035, (0, y + 0.003, z), tc, seg=20, rot=rot, caps=False)   # rim
        for k in range(3):                                                       # weave rings
            p.cyl(r * (0.35 + k * 0.22), 0.004, (0, y - 0.012, z), C["wood"], seg=16, rot=rot, caps=False)
        for k in range(4):                                                       # spokes
            p.box((r * 1.9, 0.004, 0.006), (0, y - 0.013, z), C["wood"], rot=(rot[0], k * math.pi / 4, 0), rnd=0.0)
    p.sphere(0.04, (0.05, -0.08, 0.64), C["orange_fruit"], seg=8, rings=5)      # a calamansi pile on the middle tray
    return finish(p, t, "Dec_bilao")


def videoke():
    p, t = pair()
    tc = tint_col("flower_red")
    t.box((0.5, 0.4, 0.86), (0, 0, 0.46), tc, rnd=0.04)                         # cabinet
    p.box((0.52, 0.42, 0.05), (0, 0, 0.025), C["steel_dark"], rnd=0.01)
    p.box((0.42, 0.03, 0.3), (0, -0.2, 0.7), C["steel_dark"], rnd=0.02)          # screen bezel
    p.box((0.36, 0.02, 0.24), (0, -0.212, 0.7), C["window_sky"], rnd=0.0)        # screen
    for k, (w, col) in enumerate(((0.24, "trim_white"), (0.18, "sign_yellow"), (0.22, "trim_white"))):
        p.box((w, 0.01, 0.025), (0, -0.222, 0.76 - k * 0.05), C[col], rnd=0.0)   # lyrics
    for x in (-0.13, 0.13):                                                      # speakers
        p.cyl(0.09, 0.03, (x, -0.2, 0.3), C["steel_dark"], seg=16, rot=(math.pi / 2, 0, 0))
        p.cyl(0.04, 0.035, (x, -0.21, 0.3), C["block_gray"], seg=10, rot=(math.pi / 2, 0, 0))
    p.box((0.06, 0.02, 0.1), (0, -0.205, 0.5), C["mustard"], rnd=0.005)          # coin slot
    p.box((0.4, 0.04, 0.03), (0, -0.2, 0.92), C["sign_yellow"], rnd=0.01)       # marquee strip
    for k in range(5):
        p.sphere(0.018, (-0.16 + k * 0.08, -0.22, 0.92), C["lamp_glow" if k % 2 else "flower_purple"], seg=6, rings=4)
    p.box((0.2, 0.14, 0.03), (0.08, 0.02, 0.905), C["curtain_blue"], rot=(0, 0, 0.15), rnd=0.01)   # songbook
    p.cyl(0.02, 0.16, (-0.14, 0.05, 0.98), C["steel_dark"], seg=8, rot=(0.3, 0, 0))   # mic
    p.sphere(0.035, (-0.14, 0.03, 1.07), C["galvanized"], seg=10, rings=6)
    return finish(p, t, "Dec_videoke")


BUILDERS = {
    "Dec_plant": plant, "Dec_palm": palm, "Dec_flowers": flowers, "Dec_menu": menu, "Dec_parol": parol,
    "Dec_bench": bench, "Dec_lamp": lamp, "Dec_water": water, "Dec_bamboo": bamboo, "Dec_flag": flag,
    "Dec_bilao": bilao, "Dec_videoke": videoke,
}


def main():
    global MAT, COLL
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    COLL = bpy.data.collections.new("Decor")
    scene.collection.children.link(COLL)
    img = B.make_palette_image(os.path.join("/tmp", "palette_scenery_dec.png"))
    MAT = B.make_material(img)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    roots = []
    out = os.environ.get("DEC_OUT", MODELS)
    for name, build in BUILDERS.items():
        if only and name not in only:
            continue
        ob = build()
        roots.append(ob)
        if not PREVIEW:
            B.export_fbx(ob, os.path.join(out, name + ".fbx"))
        print("built", name, B.tri_count(ob), "tris")
    if PREVIEW:
        cam = B.setup_render_scene(scene)
        prev = os.environ.get("DEC_PREVIEW", "/tmp/decor_prev")
        os.makedirs(prev, exist_ok=True)
        items = []
        for r in roots:
            path = os.path.join(prev, r.name + ".png")
            B.render_preview(scene, cam, r, roots, path)
            items.append((r.name.replace("Dec_", ""), path))
        B.contact_sheet(items, os.path.join(prev, "sheet.png"), cols=4)


if __name__ == "__main__":
    main()
