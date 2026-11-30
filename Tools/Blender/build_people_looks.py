"""
Kain Na! customers with swappable looks, so no two customers look the same.

Each customer FBX (Customer_<Type>.fbx) gets, besides the body:
  - "Eyes_<style>"  one mesh per eye style       (happy, dot, bead, sparkle, round, sleepy, lashes)
  - "Mouth_<style>" one mesh per mouth           (smile, grin, cat, o)
  - "Hair_<style>"  one mesh per hair style that suits the type (see TYPES)
  - "Acc_glasses"   round glasses
all skinned to the Head bone. The game shows one of each (CustomerLook.cs) and repaints the type's own skin,
hair, iris, shirt and pants swatches in a copy of the palette, plus a slightly different height.

Writes Assets/Carinderia/Resources/CarinderiaModels/Customer_<Type>.fbx

    python3 Tools/Blender/build_people_looks.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import C, Part  # noqa: E402

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaModels")
EYE_STYLES = ["happy", "dot", "bead", "sparkle", "round", "sleepy", "lashes", "anime", "tsurime", "tareme", "star", "wink"]
MOUTHS = B.MOUTHS

# type: builder, its own skin / hair / iris swatches, whether a hat covers the hair, hair styles that suit it.
TYPES = {
    "Customer_Worker":  dict(fn=B.build_customer_worker, skin="skin_tan", hair="hair_black", iris="iris_brown", hat="low",
                             hair_styles=["short", "curly", "buzz"], outfits=[]),
    "Customer_Student": dict(fn=B.build_customer_student, skin="skin_light", hair="hair_orange", iris="iris_blue",
                             hair_styles=["short", "spiky", "curly", "pigtails", "bob", "buzz"], outfits=['stripes', 'dots', 'jacket', 'sweater']),
    "Customer_Tita":    dict(fn=B.build_customer_tita, skin="skin_mid", hair="hair_choco", iris="iris_brown",
                             hair_styles=["bun", "bob", "curly", "long", "short"], outfits=['dots', 'stripes', 'jacket', 'vest']),
    "Customer_Office":  dict(fn=B.build_customer_office, skin="skin_light", hair="hair_choco", iris="iris_teal",
                             hair_styles=["short", "buzz", "spiky", "curly", "bob", "long"], outfits=['jacket', 'vest', 'sweater', 'stripes']),
    "Customer_Vlogger": dict(fn=B.build_customer_vlogger, skin="skin_light", hair="hair_pink", iris="iris_teal",
                             hair_styles=["bob", "long", "pigtails", "bun", "short", "curly"], outfits=['dots', 'stripes', 'jacket', 'sweater', 'dress']),
    # anime-style types
    "Customer_Schoolgirl": dict(fn=B.build_customer_schoolgirl, skin="skin_light", hair="hair_black", iris="iris_blue",
                                hair_styles=["twintails", "hime", "long", "ponytail", "bob"], outfits=['vest', 'sweater', 'jacket']),
    "Customer_Gamer":   dict(fn=B.build_customer_gamer, skin="skin_mid", hair="hair_cream", iris="iris_teal",
                             hair_styles=["shonen", "short", "bob", "ponytail", "spiky", "hime"], outfits=['stripes', 'dots']),
    "Customer_Athlete": dict(fn=B.build_customer_athlete, skin="skin_tan", hair="hair_black", iris="iris_brown",
                             hair_styles=["short", "buzz", "spiky", "shonen", "curly", "ponytail"], outfits=['stripes', 'jacket']),
    "Customer_Nurse":   dict(fn=B.build_customer_nurse, skin="skin_mid", hair="hair_choco", iris="iris_brown",
                             hair_styles=["bun", "ponytail", "bob", "hime", "short"], outfits=['jacket', 'sweater']),
    "Customer_Lolo":    dict(fn=B.build_customer_lolo, skin="skin_tan", hair="gray_shirt", iris="iris_brown",
                             hair_styles=["buzz", "short", "curly"], outfits=['vest', 'jacket', 'sweater', 'stripes']),
}
ONLY = [n for n in os.environ.get("ONLY", "").split(",") if n]


# ---- Outfit pieces: drawn over the shirt in a second colour ("outfit_2nd"), one shown per customer ----
OUTFITS = ["stripes", "dots", "jacket", "vest", "sweater", "dress"]


def outfit(p, style):
    tz = B.TORSO_C
    th = B.TORSO_H
    sh = tz + th / 2 - 0.05
    o = C["outfit_2nd"]
    p.on("Spine")
    if style == "stripes":       # three bands around the shirt
        for k in range(3):
            z = tz + 0.12 - k * 0.1
            r = 0.2 - (z - (tz - th / 2)) / th * 0.018 + 0.006
            p.cyl(r, 0.035, (0, 0, z), o, seg=28, caps=False)
            p.cyl(r - 0.002, 0.035, (0, 0, z), o, seg=28, caps=False)
    elif style == "dots":        # polka dots front and back
        for k in range(14):
            a = (k % 7) * 0.9 - 2.7 + (0.45 if k >= 7 else 0)
            z = tz + (0.1 if k < 7 else -0.04) - 0.03 * (k % 2)
            p.sphere(0.022, (math.sin(a) * 0.198, -math.cos(a) * 0.198, z), o, scale=(1, 1, 1), seg=10, rings=6)
    elif style in ("jacket", "sweater", "vest"):
        r = 0.214
        if style == "jacket":    # open jacket / blazer: two front panels, back, lapels and sleeves
            for sx in (-1, 1):
                p.box((0.14, 0.03, th * 0.95), (sx * 0.12, -0.19, tz - 0.01), o, rot=(0, 0, sx * 0.25), rnd=0.012)
                p.box((0.05, 0.02, 0.14), (sx * 0.07, -0.205, tz + 0.1), o, rot=(0.1, sx * -0.4, 0), rnd=0.008)  # lapel
            p.cyl(r, th * 0.95, (0, 0.035, tz - 0.01), o, seg=28, r_top=r - 0.018)
            p.sphere(0.2, (0, 0.03, tz + th / 2 - 0.03), o, scale=(1.08, 0.8, 0.42), seg=28, rings=12)
        elif style == "sweater":   # knit sweater: covers the shirt, ribbed collar and hem
            p.cyl(r, th * 0.95, (0, 0, tz - 0.01), o, seg=28, r_top=r - 0.018)
            p.sphere(0.2, (0, 0, tz + th / 2 - 0.03), o, scale=(1.08, 0.88, 0.44), seg=28, rings=14)
            p.cyl(0.09, 0.04, (0, 0, tz + th / 2 + 0.01), o, seg=20, caps=False)
            p.cyl(r + 0.006, 0.05, (0, 0, tz - th / 2 + 0.05), o, seg=28, caps=False)
            for k in range(3):     # a simple knit pattern band
                p.cyl(r + 0.003, 0.012, (0, 0, tz + 0.06 - k * 0.03), C["cream_white"], seg=28, caps=False)
        else:                    # vest: front panels with buttons, open at the neck
            for sx in (-1, 1):
                p.box((0.15, 0.03, th * 0.8), (sx * 0.1, -0.19, tz - 0.03), o, rot=(0, 0, sx * 0.22), rnd=0.014)
            p.cyl(r - 0.002, th * 0.8, (0, 0.04, tz - 0.03), o, seg=28, r_top=r - 0.02)
            for k in range(3):
                p.sphere(0.012, (0.02, -0.215, tz + 0.05 - k * 0.07), C["cream_white"], seg=8, rings=6)
        if style != "vest":      # sleeves over the shirt sleeves (skinned to the arms)
            for sx, side in ((1, "L"), (-1, "R")):
                x = sx * 0.215
                p.on("Arm." + side)
                p.sphere(0.08, (x, 0, sh), o, seg=16, rings=10)
                p.cyl(0.074, 0.17 if style == "jacket" else 0.2, (x + sx * 0.016, 0, sh - 0.09), o, seg=18, r_top=0.08,
                      rot=(0, sx * 0.12, 0))
                if style == "sweater":
                    p.cyl(0.052, 0.04, (x + sx * 0.03, -0.004, sh - 0.2), o, seg=16, rot=(0, sx * 0.12, 0))   # cuff
            p.on("Spine")
    elif style == "dress":       # a dress over the outfit: bodice and a flared skirt
        p.cyl(0.212, th * 0.9, (0, 0, tz - 0.01), o, seg=28, r_top=0.194)
        p.sphere(0.2, (0, 0, tz + th / 2 - 0.03), o, scale=(1.07, 0.87, 0.43), seg=28, rings=14)
        p.on("Hips")
        p.cyl(0.26, 0.3, (0, 0, 0.47), o, seg=28, r_top=0.21)
        p.cyl(0.265, 0.03, (0, 0, 0.33), C["cream_white"], seg=28, caps=False)       # hem trim
        p.on("Spine")
        p.sphere(0.03, (0, -0.2, tz + 0.12), C["cream_white"], scale=(1.4, 0.5, 0.8), seg=10, rings=6)   # little bow


def glasses(p, hz):
    p.on("Head")
    h = B._HeadSpace(p, hz)
    HR, HZ = B.PROTO_HR, B.PROTO_HZ
    fy, ez = -HR * 0.97, HZ - 0.02
    frame = C["cocoa"]
    for sx in (-1, 1):
        h.cyl(0.058, 0.012, (sx * 0.084, fy - 0.012, ez), frame, seg=24, rot=(math.pi / 2, 0, 0), caps=False)
        h.cyl(0.062, 0.008, (sx * 0.084, fy - 0.012, ez), frame, seg=24, rot=(math.pi / 2, 0, 0), caps=False)
        h.box((0.012, 0.18, 0.012), (sx * 0.142, fy + 0.08, ez + 0.01), frame, rot=(0, 0, sx * 0.12), rnd=0.004)   # arm
    h.box((0.04, 0.012, 0.01), (0, fy - 0.018, ez + 0.012), frame, rnd=0.004)                                      # bridge


def piece(name, mat, coll, fn):
    q = Part()
    q.outline = True
    fn(q)
    return q.to_object(name, mat, coll=coll)


def build(mat, coll, name):
    t = TYPES[name]
    body = t["fn"](mat, coll, looks=True)
    hz = B.HEAD_Z
    parts = []
    for st in EYE_STYLES:
        parts.append(piece("Eyes_" + st, mat, coll,
                           lambda q, st=st: B.eye_pair(B._HeadSpace(q.on("Head") or q, hz), st, t["iris"], C[t["skin"]])))
    for st in MOUTHS:
        parts.append(piece("Mouth_" + st, mat, coll, lambda q, st=st: B.mouth(B._HeadSpace(q.on("Head") or q, hz), st)))
    for st in t["hair_styles"]:
        parts.append(piece("Hair_" + st, mat, coll, lambda q, st=st: B.chibi_hair(q, C[t["hair"]], hz, st, t.get("hat", False))))
    parts.append(piece("Acc_glasses", mat, coll, lambda q: glasses(q, hz)))
    for st in t.get("outfits", []):
        parts.append(piece("Outfit_" + st, mat, coll, lambda q, st=st: outfit(q, st)))
    return body, parts


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Customers")
    scene.collection.children.link(coll)
    img = B.make_palette_image("/tmp/customer_palette.png")
    mat = B.make_material(img)
    built = [build(mat, coll, n) for n in TYPES if not ONLY or n in ONLY]
    B.build_actions(coll)
    scene.render.fps = B.FPS
    for body, parts in built:
        arm = B.rig_character(body, coll)
        for e in parts:
            e.parent = arm
            mod = e.modifiers.new("Armature", "ARMATURE")
            mod.object = arm
        B.export_fbx(arm, os.path.join(OUT, arm.name + ".fbx"))
        print("exported", arm.name, B.tri_count(arm))


if __name__ == "__main__":
    main()
