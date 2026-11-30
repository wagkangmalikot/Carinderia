"""
Kain Na! staff models with customisable looks.

Same staff as build_assets.build_staff, but:
  - the uniform uses swatches no other part of a staff model uses (shirt = "lavender", cap = "peach",
    apron = "mint"), so the game can recolour them per person by repainting those swatches in a copy of the
    palette texture (see StaffLook.cs). Skin, hair and iris use the role's own swatches the same way.
  - the eyes are separate meshes skinned to the Head bone, one per style ("Eyes_happy", "Eyes_dot", ...);
    the game shows the one the player picked.

Writes Assets/Carinderia/Resources/CarinderiaModels/Staff_<Role>.fbx

    python3 Tools/Blender/build_staff_faces.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import C, Part  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Carinderia", "Resources", "CarinderiaModels")
EYE_STYLES = ["happy", "dot", "bead", "sparkle", "round", "sleepy", "lashes", "anime", "tsurime", "tareme", "star", "wink"]
ROLES = {
    "Cleaner": dict(skin="skin_mid", hair="hair_cream", hair_style="curly", iris="iris_blue", mouth="cat"),
    "Stocker": dict(skin="skin_tan", hair="hair_black", hair_style="spiky", iris="iris_brown", mouth="grin"),
    "Cook":    dict(skin="skin_light", hair="hair_orange", hair_style="short", iris="iris_teal", mouth="smile"),
    # The restaurant's waiter. Shares the cleaner's skin / hair / iris swatches (each staff member gets their own
    # palette copy, so they never clash); the shirt / bow tie / vest use the shirt / cap / apron swatches.
    "Waiter":  dict(skin="skin_mid", hair="hair_cream", hair_style="short", iris="iris_blue", mouth="smile"),
}
# Optional: build only some roles:  python3 Tools/Blender/build_staff_faces.py -- Waiter
ONLY = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


# Cuter staff: a bigger head, bigger and lower eyes, rosier cheeks, and small headwear that shows their hair.
STAFF_HEAD_R, STAFF_HEAD_Z = 0.335, 1.19
STAFF_FACE = dict(eye_scale=1.22, eye_drop=0.022, blush=1.4)


class _BigHead:
    """Temporarily gives build_assets the staff's bigger head."""

    def __enter__(self):
        self.old = B.HEAD_R, B.HEAD_Z
        B.HEAD_R, B.HEAD_Z = STAFF_HEAD_R, STAFF_HEAD_Z

    def __exit__(self, *a):
        B.HEAD_R, B.HEAD_Z = self.old


def headwear(p, role, hz):
    """Recolourable ("peach") headwear that sits on top of the hair instead of swallowing the head."""
    p.on("Head")
    h = B._HeadSpace(p, hz)
    HR, HZ = B.PROTO_HR, B.PROTO_HZ
    cap = C["peach"]
    if role == "Waiter":      # no hat: neat hair; the "cap" colour is the bow tie
        return
    if role == "Cook":        # chef's toque: pleated band and a big puffy top
        h.cyl(HR * 0.9, 0.11, (0, 0.03, HZ + 0.21), cap, r_top=HR * 0.95, seg=32, rot=(-0.22, 0, 0))
        for k in range(12):   # pleats
            a = k * 2 * math.pi / 12
            h.box((0.03, 0.014, 0.1), (math.sin(a) * HR * 0.93, 0.03 + math.cos(a) * HR * 0.93 - 0.02 * math.cos(a),
                                       HZ + 0.21 + 0.024 * math.cos(a)), cap, rot=(-0.22, 0, -a), rnd=0.006)
        h.sphere(HR * 1.08, (0, 0.06, HZ + 0.33), cap, scale=(1.0, 0.95, 0.6), seg=32, rings=18)
        for x, y, z, r in ((-0.11, 0.04, 0.37, 0.1), (0.11, 0.04, 0.37, 0.1), (0, -0.05, 0.38, 0.1), (0, 0.15, 0.38, 0.1),
                           (0, 0.05, 0.43, 0.11)):
            h.sphere(r, (x, y, HZ + z), cap, seg=18, rings=12)
    elif role == "Cleaner":   # snug bandana over the curls, folded edge, knot and tails at the back
        rot = (-0.55, 0, 0)
        h.sphere(HR * 1.2, (0, 0.04, HZ + 0.03), cap, scale=(1.03, 1.0, 0.98), seg=36, rings=20, half=True, rot=rot)
        h.cyl(HR * 1.2 * 1.03, 0.035, (0, 0.04, HZ + 0.03), cap, seg=36, rot=rot, caps=False)                # fold
        h.sphere(0.04, (0, 0.27, HZ - 0.07), cap, seg=14, rings=10)                                         # knot
        for sx in (-1, 1):
            h.sphere(0.05, (sx * 0.055, 0.28, HZ - 0.05), cap, scale=(1.2, 0.5, 0.8), seg=14, rings=10, rot=(0, sx * 0.5, 0))
            h.sphere(0.04, (sx * 0.04, 0.27, HZ - 0.15), cap, scale=(0.6, 0.35, 1.5), seg=12, rings=8,
                     rot=(0.3, sx * -0.25, 0))                                                               # tails
        for k in range(6):    # little polka dots
            a = -1.0 + k * 0.4
            ph = 0.55 + 0.25 * (k % 2)
            d = Vector((math.sin(ph) * math.sin(a), -math.sin(ph) * math.cos(a), math.cos(ph)))
            d.rotate(Euler(rot))
            pos = Vector((0, 0.04, HZ + 0.03)) + Vector((d.x * 1.03, d.y, d.z * 0.98)) * HR * 1.2
            h.sphere(0.014, tuple(pos), C["cream_white"], scale=(1, 1, 0.4), seg=10, rings=6,
                     rot=Vector((0, 0, 1)).rotation_difference(d).to_euler())
    else:                     # Stocker: sporty headband under spiky hair, with a little side tab
        h.cyl(HR * 1.03, 0.055, (0, 0.0, HZ + 0.085), cap, seg=36, rot=(-0.12, 0, 0), caps=False)
        h.cyl(HR * 1.05, 0.03, (0, 0.0, HZ + 0.085), cap, seg=36, rot=(-0.12, 0, 0), caps=False)
        h.box((0.04, 0.05, 0.06), (HR * 1.04, 0.01, HZ + 0.08), C["cream_white"], rnd=0.012)


def build(mat, coll, role):
    r = ROLES[role]
    p = Part()
    with _BigHead():
        B.person(p, C[r["skin"]], C["lavender"], C["navy"], C[r["hair"]], hair_style=r["hair_style"], hat=role == "Cleaner",
                 iris=r["iris"], eyes=None, mouth_style=r["mouth"], face=STAFF_FACE)
        tz, hz = B.TORSO_C, B.HEAD_Z
        headwear(p, role, hz)
    if role == "Waiter":
        waiter_outfit(p, tz)
        body = p.to_object("Staff_" + role, mat, coll=coll)
        return body, face_meshes(mat, coll, r)
    p.on("Spine").box((0.30, 0.03, 0.40), (0, -0.205, tz - 0.06), C["mint"], rnd=0.05)        # apron (rounded)
    p.box((0.14, 0.02, 0.08), (0, -0.218, tz - 0.17), C["mint"], rnd=0.02)                     # apron pocket
    for sx in (-1, 1):                                                                           # little heart patch
        p.sphere(0.018, (sx * 0.011, -0.232, tz - 0.155), C["sign_red"], scale=(1, 0.5, 1), seg=10, rings=8)
    p.sphere(0.017, (0, -0.232, tz - 0.172), C["sign_red"], scale=(1, 0.5, 1.15), seg=10, rings=8, rot=(0, math.pi / 4, 0))
    p.box((0.34, 0.02, 0.035), (0, -0.19, tz + 0.12), C["steel_dark"], rnd=0.01)                # apron tie
    if role == "Cleaner":
        p.on("Arm.L").cyl(0.018, 0.92, (0.33, -0.05, 0.52), C["wood"], seg=6)
        p.box((0.24, 0.07, 0.11), (0.33, -0.05, 0.07), C["butter"], rnd=0.02)
    elif role == "Stocker":
        p.on("Arm.R").box((0.13, 0.02, 0.17), (-0.25, -0.12, tz - 0.12), C["steel"], rnd=0.01)
    else:
        p.on("Arm.L").box((0.035, 0.035, 0.30), (0.28, -0.1, tz - 0.12), C["wood"], rot=(0.4, 0, 0), rnd=0.01)
    body = p.to_object("Staff_" + role, mat, coll=coll)
    return body, face_meshes(mat, coll, r)


def face_meshes(mat, coll, r):
    eyes = []
    for st in EYE_STYLES:
        q = Part()
        q.outline = True
        q.on("Head")
        with _BigHead():
            h = B._HeadSpace(q, STAFF_HEAD_Z)
            B.eye_pair(h, st, r["iris"], C[r["skin"]], STAFF_FACE)
        eyes.append(q.to_object("Eyes_" + st, mat, coll=coll))
    return eyes


def waiter_outfit(p, tz):
    """Waiter: a vest over the shirt ("mint" = the apron colour), a bow tie ("peach" = the cap colour), a white
    towel over the left arm and a round steel serving tray with a glass of juice on the right hand."""
    vest = C["mint"]
    p.on("Spine")
    for sx in (-1, 1):   # two front panels with a V opening at the top
        p.box((0.15, 0.03, 0.38), (sx * 0.08, -0.2, tz - 0.05), vest, rot=(0, sx * 0.06, 0), rnd=0.03)
        p.box((0.05, 0.035, 0.16), (sx * 0.035, -0.213, tz + 0.06), C["lavender"], rot=(0, -sx * 0.5, 0), rnd=0.01)  # shirt in the V
    p.box((0.30, 0.03, 0.40), (0, 0.2, tz - 0.05), vest, rnd=0.05)                               # back panel
    for k in range(3):                                                                           # buttons
        p.sphere(0.014, (0.0, -0.222, tz - 0.02 - k * 0.075), C["cream_white"], scale=(1, 0.5, 1), seg=10, rings=6)
    p.box((0.07, 0.02, 0.012), (-0.085, -0.218, tz + 0.04), C["cream_white"], rnd=0.004)       # pocket edge
    # bow tie at the collar
    for sx in (-1, 1):
        p.sphere(0.04, (sx * 0.042, -0.205, tz + 0.17), C["peach"], scale=(1.1, 0.5, 0.75), seg=12, rings=8,
                 rot=(0, sx * 0.25, 0))
    p.sphere(0.02, (0, -0.215, tz + 0.17), C["peach"], scale=(1, 0.6, 1), seg=10, rings=6)       # knot
    # towel over the left forearm
    p.on("Arm.L").box((0.07, 0.11, 0.2), (0.28, -0.04, tz - 0.14), C["cream_white"], rnd=0.02)
    # round serving tray on the right hand, with a glass of juice and a folded napkin
    p.on("Arm.R").cyl(0.16, 0.018, (-0.31, -0.13, tz - 0.12), C["steel"], seg=28)
    p.cyl(0.165, 0.012, (-0.31, -0.13, tz - 0.112), C["steel_dark"], seg=28, caps=False)          # rim
    p.cyl(0.035, 0.11, (-0.35, -0.11, tz - 0.055), C["glass"], seg=14)
    p.cyl(0.032, 0.08, (-0.35, -0.11, tz - 0.065), C["lpg_orange"], seg=14)                      # juice
    p.box((0.07, 0.07, 0.02), (-0.26, -0.17, tz - 0.1), C["white"], rot=(0, 0, 0.6), rnd=0.008)  # napkin


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Staff")
    scene.collection.children.link(coll)
    img = B.make_palette_image("/tmp/staff_palette.png")
    mat = B.make_material(img)
    built = [build(mat, coll, role) for role in ROLES if not ONLY or role in ONLY]
    B.build_actions(coll)
    scene.render.fps = B.FPS
    for body, eyes in built:
        arm = B.rig_character(body, coll)
        for e in eyes:
            e.parent = arm
            mod = e.modifiers.new("Armature", "ARMATURE")
            mod.object = arm
        B.export_fbx(arm, os.path.join(OUT, arm.name + ".fbx"))
        print("exported", arm.name, B.tri_count(arm))


if __name__ == "__main__":
    main()
