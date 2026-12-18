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
from build_assets import C, Part, _euler_axes  # noqa: E402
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
# The player's own avatar ("Itsura mo"): a boy and a girl body. Hair, hats, eyes, mouths and glasses are separate
# meshes the game swaps (StaffLook.cs). Same swatches as the cook, so StaffLook repaints them like the cook's.
OWNERS = {
    "OwnerM": dict(skin="skin_light", hair="hair_orange", iris="iris_teal", girl=False),
    "OwnerF": dict(skin="skin_light", hair="hair_orange", iris="iris_teal", girl=True),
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
    if role in ("Waiter", "Cleaner", "Stocker"):   # no headwear: their own hair shows (the waiter's "cap" colour is the bow tie)
        return
    hat(p, "toque", hz)


HATS = ["none", "toque", "bandana", "headband", "hardhat"]
OUTFITS = ["barong", "filipiniana", "chef"]                     # over the shirt; unlocked in the game
ACCESSORIES = ["mask", "flower", "towel", "hairnet", "mole", "freckles", "beard"]


def hat(p, style, hz):
    """One headwear style ("peach" = the cap colour): toque, bandana or headband."""
    p.on("Head")
    h = B._HeadSpace(p, hz)
    HR, HZ = B.PROTO_HR, B.PROTO_HZ
    cap = C["peach"]
    if style == "none":
        return
    if style == "hardhat":    # construction hard hat (renovation), recolourable like the other hats
        y0, z0 = 0.02, HZ + 0.075
        h.sphere(HR * 1.22, (0, y0, z0), cap, scale=(1.0, 1.04, 0.92), seg=36, rings=20, half=True)
        h.cyl(HR * 1.23, 0.03, (0, y0, z0 + 0.01), cap, seg=36)
        h.sphere(HR * 1.13, (0, y0, z0 + 0.005), cap, scale=(0.14, 1.02, 1.0), seg=24, rings=14, half=True)   # ridge
        h.sphere(HR * 0.9, (0, y0 - HR * 1.03, z0 + 0.012), cap, scale=(1.0, 0.6, 0.07), seg=28, rings=10)    # peak
        return
    if style == "toque":      # chef's toque: pleated band and a big puffy top
        h.cyl(HR * 0.9, 0.11, (0, 0.03, HZ + 0.21), cap, r_top=HR * 0.95, seg=32, rot=(-0.22, 0, 0))
        for k in range(12):   # pleats
            a = k * 2 * math.pi / 12
            h.box((0.03, 0.014, 0.1), (math.sin(a) * HR * 0.93, 0.03 + math.cos(a) * HR * 0.93 - 0.02 * math.cos(a),
                                       HZ + 0.21 + 0.024 * math.cos(a)), cap, rot=(-0.22, 0, -a), rnd=0.006)
        h.sphere(HR * 1.08, (0, 0.06, HZ + 0.33), cap, scale=(1.0, 0.95, 0.6), seg=32, rings=18)
        for x, y, z, r in ((-0.11, 0.04, 0.37, 0.1), (0.11, 0.04, 0.37, 0.1), (0, -0.05, 0.38, 0.1), (0, 0.15, 0.38, 0.1),
                           (0, 0.05, 0.43, 0.11)):
            h.sphere(r, (x, y, HZ + z), cap, seg=18, rings=12)
    elif style == "bandana":  # snug bandana over the curls, folded edge, knot and tails at the back
        rot = (-0.55, 0, 0)
        h.sphere(HR * 1.3, (0, 0.04, HZ + 0.03), cap, scale=(1.03, 1.0, 0.98), seg=36, rings=20, half=True, rot=rot)
        h.cyl(HR * 1.3 * 1.03, 0.035, (0, 0.04, HZ + 0.03), cap, seg=36, rot=rot, caps=False)                # fold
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
            pos = Vector((0, 0.04, HZ + 0.03)) + Vector((d.x * 1.03, d.y, d.z * 0.98)) * HR * 1.3
            h.sphere(0.014, tuple(pos), C["cream_white"], scale=(1, 1, 0.4), seg=10, rings=6,
                     rot=Vector((0, 0, 1)).rotation_difference(d).to_euler())
    else:                     # headband: sporty headband under spiky hair, with a little side tab
        h.cyl(HR * 1.03, 0.055, (0, 0.0, HZ + 0.085), cap, seg=36, rot=(-0.12, 0, 0), caps=False)
        h.cyl(HR * 1.05, 0.03, (0, 0.0, HZ + 0.085), cap, seg=36, rot=(-0.12, 0, 0), caps=False)
        h.box((0.04, 0.05, 0.06), (HR * 1.04, 0.01, HZ + 0.08), C["cream_white"], rnd=0.012)


def smooth_lock(h, root, direction, normal, length, width, thick, ci, curl=0.0):
    """The avatar's hair locks: one long smooth teardrop and a tapered tip that follow the same line (the shared
    _lock twists two blobs apart, which read as rope / coils up close in the look screen)."""
    d = direction.normalized()
    n = (normal - d * normal.dot(d)).normalized()
    s = d.cross(n).normalized()
    rot = _euler_axes(s, n, d)
    # one long smooth piece (an egg shape: fuller at the root, narrowing to the tip)
    h.sphere(1.0, tuple(root + d * (length * 0.42)), ci, scale=(width * 1.2, thick, length * 0.52), seg=32, rings=20, rot=rot)
    h.sphere(1.0, tuple(root + d * (length * 0.2)), ci, scale=(width * 1.25, thick * 1.05, length * 0.28), seg=28, rings=16, rot=rot)


def owner_hair(p, hair, hz, style, hat=False):
    """The avatar's own hair: a smooth cap, a clean anime fringe of long pointed locks and big soft shapes for
    each style (bob panels, long back, tails, bun). Spiky / hero / curly / buzz reuse the shared styles."""
    if style in ("spiky", "shonen", "curly", "buzz"):
        B.chibi_hair(p, hair, hz, style, "keep" if hat else False)
        return
    p.on("Head")
    h = B._HeadSpace(p, hz)
    HR, HZ = B.PROTO_HR, B.PROTO_HZ
    hi = C["hair_hi"]
    c = Vector((0, 0.025, HZ + 0.035))
    R = HR * 1.1
    h.sphere(R, tuple(c), hair, scale=(1.03, 1.0, 0.98), seg=48, rings=28, half=True, rot=(-0.42, 0, 0))     # cap
    h.sphere(HR * 1.0, (0, 0.075, HZ - 0.05), hair, scale=(1.04, 0.86, 1.0), seg=40, rings=24)              # back of head

    def shell(theta, phi, lift=0.0):
        d = Vector((math.sin(phi) * math.sin(theta) * 1.03, -math.sin(phi) * math.cos(theta), math.cos(phi) * 0.98))
        return c + d * (R + lift), d.normalized()

    def lock(t0, p0, t1, p1, w, th=0.03, k=1.3, lift=0.0):
        root, nrm = shell(t0, p0, -0.03)
        tip, _ = shell(t1, p1, -0.022 + lift)   # hugs the forehead
        dv = tip - root
        smooth_lock(h, root, dv, nrm, dv.length * k, w, th, hair)

    # ---- fringe
    if style in ("bob", "hime"):          # blunt: straight locks side by side, all ending at one line
        for k in range(7):
            t = -0.84 + k * 0.28
            lock(t * 0.95, 0.8, t, 1.42, 0.062, k=1.12)
    elif style == "long":                 # parted in the middle, curtains to each side
        for sx in (-1, 1):
            for k, (t, w) in enumerate(((0.16, 0.08), (0.46, 0.085), (0.78, 0.08), (1.08, 0.07))):
                lock(sx * (0.06 + t * 0.55), 0.8, sx * (t + 0.14), 1.42 - 0.04 * k, w * 0.8)
    else:                                 # side-swept: long pointed locks all leaning one way
        for k, (t0, t1, w) in enumerate(((0.9, 0.62, 0.065), (0.6, 0.28, 0.07), (0.3, -0.06, 0.072), (0.0, -0.4, 0.07),
                                         (-0.32, -0.74, 0.066), (-0.66, -1.02, 0.06))):
            lock(t0, 0.8, t1, 1.46 - 0.03 * k, w)
    for sx in (-1, 1):                    # locks framing the cheeks
        root, nrm = shell(sx * 1.25, 0.95, -0.018)
        ln = 0.24 if style in ("bob", "hime", "long") else 0.15
        smooth_lock(h, root, Vector((sx * 0.08, -0.18, -1)), nrm, ln, 0.065, 0.035, hair)

    # ---- the style's big shape
    if style == "bob":                    # chin-length sides and back, puffing out a little
        for sx in (-1, 1):
            h.sphere(HR * 0.62, (sx * HR * 0.78, 0.03, HZ - 0.07), hair, scale=(0.5, 1.15, 1.05), seg=32, rings=20)
        h.sphere(HR * 1.02, (0, 0.1, HZ - 0.08), hair, scale=(1.08, 0.78, 0.95), seg=40, rings=24)
    elif style in ("long", "hime"):       # long hair down the back and over the shoulders
        for sx in (-1, 1):
            h.sphere(HR * 0.55, (sx * HR * 0.82, 0.05, HZ - 0.14), hair, scale=(0.42, 1.05, 1.55), seg=32, rings=20)
            if style == "hime":            # the hime cut: straight side panels cut at the jaw
                h.box((0.055, 0.12, 0.2), (sx * HR * 0.92, -0.06, HZ - 0.1), hair, rnd=0.025)
        h.sphere(HR * 1.05, (0, 0.13, HZ - 0.2), hair, scale=(1.02, 0.6, 1.6), seg=40, rings=24)
        h.sphere(HR * 0.9, (0, 0.15, HZ - 0.42), hair, scale=(0.95, 0.5, 0.9), seg=36, rings=20)
    elif style == "ponytail":             # a high ponytail with a scrunchie
        h.sphere(0.05, (0, 0.25, HZ + 0.1), C["red"], scale=(1.3, 1.0, 1.3), seg=20, rings=12)
        h.sphere(0.085, (0, 0.31, HZ + 0.05), hair, scale=(0.95, 1.0, 1.3), seg=32, rings=20, rot=(-0.45, 0, 0))
        h.sphere(1.0, (0, 0.35, HZ - 0.1), hair, scale=(0.072, 0.07, 0.19), seg=32, rings=20, rot=(-0.15, 0, 0))
    elif style in ("pigtails", "twintails"):   # two tails: low by the ears (pigtails) or high and long (twintails)
        high = style == "twintails"
        for sx in (-1, 1):
            x0, z0 = sx * HR * (0.92 if high else 0.95), HZ + (0.09 if high else -0.04)
            h.sphere(0.04, (x0, 0.08, z0), C["red"], scale=(1.0, 1.3, 1.3), seg=18, rings=10)
            ln = 0.42 if high else 0.26   # one long smooth tail, wide at the tie and pointed at the end
            d = Vector((sx * (0.32 if high else 0.18), 0.12, -1.0)).normalized()
            top = Vector((x0 + sx * 0.03, 0.1, z0 - 0.02))
            sdir = d.cross(Vector((0, -1, 0))).normalized()
            rot = _euler_axes(sdir, sdir.cross(d), d)
            h.sphere(1.0, tuple(top + d * ln * 0.38), hair, scale=(0.075, 0.07, ln * 0.45), seg=32, rings=20, rot=rot)
            h.sphere(1.0, tuple(top + d * ln * 0.16), hair, scale=(0.08, 0.075, ln * 0.24), seg=28, rings=16, rot=rot)
    elif style == "bun":
        if hat:   # a low bun at the back under a hat
            h.sphere(0.095, (0, 0.27, HZ - 0.06), hair, scale=(1.0, 0.85, 0.95), seg=32, rings=20)
            h.sphere(0.05, (0, 0.2, HZ - 0.03), C["red"], scale=(1.5, 0.55, 1.5), seg=18, rings=10)
        else:
            h.sphere(0.105, (0, 0.11, HZ + 0.27), hair, scale=(1.0, 1.0, 0.92), seg=32, rings=20)
            h.cyl(0.07, 0.03, (0, 0.1, HZ + 0.19), C["red"], seg=24)
    # ---- shine: a soft lighter arc across the crown ("hair_hi", repainted lighter in the game)
    if not hat:
        for k in range(7):
            t = -0.75 + 1.5 * k / 6
            pos, nrm = shell(t, 0.48 + 0.04 * math.cos(t * 2.0), 0.004)
            tang = Vector((math.cos(t), math.sin(t), 0))
            h.sphere(0.03 * (1.0 - 0.4 * abs(t) / 0.75), tuple(pos), hi, scale=(2.0, 0.35, 0.8), seg=14, rings=8,
                     rot=_euler_axes(tang, nrm, tang.cross(nrm)))


class _SmoothHair:
    """with _SmoothHair(): chibi_hair builds the avatar's hair with smooth_lock instead of the shared lock."""
    def __enter__(self):
        self.old = B._lock
        B._lock = smooth_lock
    def __exit__(self, *a):
        B._lock = self.old


def build_owner(mat, coll, name):
    import build_people_looks as L
    r = OWNERS[name]
    p = Part()
    with _BigHead():
        B.person(p, C[r["skin"]], C["lavender"], C["navy"], C[r["hair"]], skirt=C["navy"] if r["girl"] else None,
                 hair_style=None, hat=False, iris=r["iris"], eyes=None, mouth_style=None, face=STAFF_FACE)
        tz, hz = B.TORSO_C, B.HEAD_Z
        if r["girl"]:   # little gold stud earrings
            hs = B._HeadSpace(p.on("Head") or p, hz)
            for sx in (-1, 1):
                hs.sphere(0.014, (sx * B.PROTO_HR * 0.98, 0.0, B.PROTO_HZ - 0.06), C["butter"], seg=10, rings=6)
    body = p.to_object("Staff_" + name, mat, coll=coll)   # the apron is its own piece ("Apron_on"): it can be taken off
    parts = face_meshes(mat, coll, r)

    def piece(nm, fn):
        q = Part()
        q.outline = True
        with _BigHead():
            fn(q)
        return q.to_object(nm, mat, coll=coll)

    for st in B.MOUTHS:
        parts.append(piece("Mouth_" + st, lambda q, st=st: B.mouth(B._HeadSpace(q.on("Head") or q, STAFF_HEAD_Z), st, STAFF_FACE)))
    with _SmoothHair():
        for st in B.HAIR_STYLES:
            parts.append(piece("Hair_" + st, lambda q, st=st: owner_hair(q, C[r["hair"]], STAFF_HEAD_Z, st)))
            # the same style under a hat (no top-knot / spikes poking through); the game picks it while a hat is on
            parts.append(piece("HatHair_" + st, lambda q, st=st: owner_hair(q, C[r["hair"]], STAFF_HEAD_Z, st, True)))
    for st in HATS[1:]:
        parts.append(piece("Hat_" + st, lambda q, st=st: hat(q, st, STAFF_HEAD_Z)))
    parts.append(piece("Acc_glasses", lambda q: L.glasses(q, STAFF_HEAD_Z)))
    parts.append(piece("Apron_on", lambda q: apron(q, B.TORSO_C)))
    for st in OUTFITS:
        parts.append(piece("Outfit_" + st, lambda q, st=st: owner_outfit(q, st)))
    for st in ACCESSORIES:
        parts.append(piece("Acc_" + st, lambda q, st=st: accessory(q, st, C[r["hair"]], STAFF_HEAD_Z)))
    return body, parts


def owner_outfit(p, style):
    """Special outfits over the shirt (no apron needed): a barong (sheer cream with embroidery), a Filipiniana
    (butterfly sleeves, in the shirt colour "lavender" so it can be recoloured) and a white chef's jacket."""
    tz, th = B.TORSO_C, B.TORSO_H
    sh = tz + th / 2 - 0.05
    p.on("Spine")
    if style == "barong":
        cream, emb = C["wall_cream"], C["butter"]
        p.cyl(0.213, th * 1.12, (0, 0, tz - 0.04), cream, seg=28, r_top=0.194)                  # untucked, past the belt
        p.sphere(0.2, (0, 0, tz + th / 2 - 0.03), cream, scale=(1.07, 0.87, 0.43), seg=28, rings=14)
        p.cyl(0.08, 0.04, (0, 0, tz + th / 2 + 0.01), cream, seg=20, caps=False)                # collar
        for k in range(5):                                                                     # embroidery down the front
            z = tz + 0.13 - k * 0.055
            for sx in (-1, 1):
                a = sx * (0.28 + 0.05 * (k % 2))
                p.sphere(0.016, (math.sin(a) * 0.21, -math.cos(a) * 0.21, z), emb, scale=(1, 0.4, 1.3), seg=8, rings=6)
            p.sphere(0.011, (0, -0.214, z - 0.02), cream, seg=8, rings=6)                       # buttons
        for k in range(9):                                                                     # embroidered hem band
            a = -1.2 + k * 0.3
            p.sphere(0.014, (math.sin(a) * 0.214, -math.cos(a) * 0.214, tz - 0.25), emb, scale=(1.2, 0.4, 0.8), seg=8, rings=6)
        for sx, side in ((1, "L"), (-1, "R")):                                                 # long sleeves
            x = sx * 0.215
            p.on("Arm." + side)
            p.sphere(0.078, (x, 0, sh), cream, seg=16, rings=10)
            p.cyl(0.07, 0.26, (x + sx * 0.02, -0.002, sh - 0.12), cream, seg=18, r_top=0.077, rot=(0, sx * 0.12, 0))
            p.cyl(0.05, 0.03, (x + sx * 0.035, -0.006, sh - 0.24), C["butter"], seg=16, rot=(0, sx * 0.12, 0))   # cuff
        p.on("Spine")
    elif style == "filipiniana":
        c = C["lavender"]
        p.cyl(0.21, th * 0.95, (0, 0, tz - 0.01), c, seg=28, r_top=0.19)                       # bodice
        p.sphere(0.2, (0, 0, tz + th / 2 - 0.03), c, scale=(1.07, 0.87, 0.43), seg=28, rings=14)
        for sx, side in ((1, "L"), (-1, "R")):                                                 # butterfly (terno) sleeves
            p.on("Arm." + side)
            p.sphere(0.1, (sx * 0.23, 0, sh + 0.04), c, scale=(0.9, 1.0, 1.15), seg=18, rings=12, half=True)
            p.sphere(0.095, (sx * 0.235, 0, sh + 0.035), C["cream_white"], scale=(0.92, 1.02, 0.2), seg=18, rings=8)
        p.on("Spine")
        p.sphere(0.05, (0, -0.19, tz + 0.03), C["cream_white"], scale=(1.2, 0.4, 0.5), seg=12, rings=8)   # sash knot
        p.cyl(0.214, 0.04, (0, 0, tz - 0.1), C["cream_white"], seg=28, caps=False)            # sash
        p.on("Hips")
        p.cyl(0.27, 0.34, (0, 0, 0.44), c, seg=28, r_top=0.21)                                 # long skirt
        p.cyl(0.275, 0.03, (0, 0, 0.28), C["cream_white"], seg=28, caps=False)
    else:   # chef's jacket: white, double-breasted, two rows of buttons, mandarin collar
        w = C["cream_white"]
        p.cyl(0.214, th * 1.0, (0, 0, tz - 0.02), w, seg=28, r_top=0.194)
        p.sphere(0.2, (0, 0, tz + th / 2 - 0.03), w, scale=(1.08, 0.88, 0.44), seg=28, rings=14)
        p.cyl(0.085, 0.05, (0, 0, tz + th / 2 + 0.015), w, seg=20, caps=False)
        p.box((0.16, 0.02, th * 0.9), (0.04, -0.205, tz - 0.02), w, rnd=0.008)                # overlap flap
        for k in range(3):
            for sx in (-1, 1):
                p.sphere(0.014, (0.04 + sx * 0.055, -0.22, tz + 0.1 - k * 0.08), C["cocoa"], seg=8, rings=6)
        for sx, side in ((1, "L"), (-1, "R")):
            x = sx * 0.215
            p.on("Arm." + side)
            p.sphere(0.08, (x, 0, sh), w, seg=16, rings=10)
            p.cyl(0.074, 0.22, (x + sx * 0.016, 0, sh - 0.1), w, seg=18, r_top=0.08, rot=(0, sx * 0.12, 0))
        p.on("Spine")


def face_y(x, z):
    """Front of the head (prototype space) at side offset x and height z from the head centre."""
    HR = B.PROTO_HR
    k = 1.0 - (x / (0.96 * HR)) ** 2 - (z / (1.02 * HR)) ** 2
    return -0.98 * HR * math.sqrt(max(0.0, k))


def accessory(p, style, hair, hz):
    """Little extras in prototype head space (or on the body): face mask, a gumamela behind the ear, a good-morning
    towel round the neck, a hairnet, a mole, freckles and a short beard (hair colour)."""
    p.on("Head")
    h = B._HeadSpace(p, hz)
    HR, HZ = B.PROTO_HR, B.PROTO_HZ
    fy = -HR * 0.9
    if style == "mask":
        h.sphere(HR * 0.66, (0, fy + 0.07, HZ - 0.11), C["sky"], scale=(1.15, 0.55, 0.62), seg=24, rings=12)
        for sx in (-1, 1):   # ear loops
            h.cyl(0.006, 0.17, (sx * HR * 0.86, -0.02, HZ - 0.07), C["cream_white"], seg=6, rot=(1.4, 0, sx * 0.3))
        for k in range(3):   # pleats
            h.box((0.2, 0.004, 0.006), (0, fy - 0.035, HZ - 0.09 - k * 0.03), C["cream_white"], rnd=0.002)
    elif style == "flower":  # gumamela over the left ear
        cx, cy, cz = HR * 0.86, 0.0, HZ + 0.07
        for k in range(5):
            a = k * 2 * math.pi / 5
            h.sphere(0.035, (cx + 0.02, cy + math.cos(a) * 0.035, cz + math.sin(a) * 0.035), C["sign_red"],
                     scale=(0.35, 1.0, 1.0), seg=10, rings=8, rot=(a, 0, 0))
        h.sphere(0.016, (cx + 0.035, cy, cz), C["butter"], seg=8, rings=6)
    elif style == "hairnet":
        h.sphere(HR * 1.18, (0, 0.03, HZ + 0.045), C["steel"], scale=(1.05, 1.03, 0.98), seg=36, rings=20, half=True, rot=(-0.35, 0, 0))
        h.cyl(HR * 1.18 * 1.05, 0.02, (0, 0.03, HZ + 0.045), C["cream_white"], seg=36, rot=(-0.35, 0, 0), caps=False)   # elastic
    elif style == "mole":
        h.sphere(0.014, (-0.075, face_y(-0.075, -0.13) - 0.006, HZ - 0.13), C["cocoa"], scale=(1, 0.6, 1), seg=8, rings=6)
    elif style == "freckles":
        for sx in (-1, 1):
            for i, (dx, dz) in enumerate(((0.0, 0.0), (0.025, 0.014), (0.048, -0.004), (0.022, -0.022), (0.05, 0.022))):
                x, z = sx * (0.115 + dx * 0.8), -0.1 + dz * 0.8      # over the rosy cheeks
                h.sphere(0.0065, (x, min(face_y(x, z), -0.186) - 0.004, HZ + z), C["rust"], scale=(1, 0.5, 1), seg=8, rings=4)
    elif style == "beard":   # short boxed beard along the jaw and chin (hair colour)
        for k in range(9):
            a = -1.15 + k * 0.2875
            r = HR * 0.93
            h.sphere(0.042, (math.sin(a) * r, -math.cos(a) * r * 0.95, HZ - 0.15 + 0.035 * abs(math.sin(a))), hair,
                     scale=(1.0, 0.6, 1.0), seg=12, rings=8)
        h.sphere(0.03, (0, fy - 0.005, HZ - 0.08), hair, scale=(1.6, 0.4, 0.45), seg=12, rings=8)   # moustache
    elif style == "towel":   # white towel with a red stripe round the neck, ends hanging in front
        p.on("Spine")
        tz, th = B.TORSO_C, B.TORSO_H
        p.cyl(0.125, 0.07, (0, 0.0, tz + th / 2 + 0.005), C["cream_white"], seg=24, rot=(-0.25, 0, 0))     # round the neck
        for sx in (-1, 1):   # wide soft ends over the chest, with a red stripe ("Good Morning" towel)
            p.box((0.11, 0.035, 0.17), (sx * 0.085, -0.195, tz + 0.1), C["cream_white"], rot=(0.12, 0, sx * 0.18), rnd=0.025)
            p.box((0.112, 0.037, 0.022), (sx * 0.095, -0.2, tz + 0.04), C["sign_red"], rot=(0.12, 0, sx * 0.18), rnd=0.006)


def build(mat, coll, role):
    if role in OWNERS:
        return build_owner(mat, coll, role)
    r = ROLES[role]
    p = Part()
    with _BigHead():
        B.person(p, C[r["skin"]], C["lavender"], C["navy"], C[r["hair"]], hair_style=r["hair_style"], hat=False,
                 iris=r["iris"], eyes=None, mouth_style=r["mouth"], face=STAFF_FACE)
        tz, hz = B.TORSO_C, B.HEAD_Z
        headwear(p, role, hz)
    if role == "Waiter":
        waiter_outfit(p, tz)
        body = p.to_object("Staff_" + role, mat, coll=coll)
        return body, face_meshes(mat, coll, r)
    apron(p, tz)
    if role == "Cleaner":
        p.on("Arm.L").cyl(0.018, 0.92, (0.33, -0.05, 0.52), C["wood"], seg=6)
        p.box((0.24, 0.07, 0.11), (0.33, -0.05, 0.07), C["butter"], rnd=0.02)
    elif role == "Stocker":
        p.on("Arm.R").box((0.13, 0.02, 0.17), (-0.25, -0.12, tz - 0.12), C["steel"], rnd=0.01)
    # (the cook used to hold a wooden sandok; it read as a stick, so the hands are free now)
    body = p.to_object("Staff_" + role, mat, coll=coll)
    return body, face_meshes(mat, coll, r)


def _shell(p, ci, z0, z1, r0, r1, half0, half1, thick=0.012, na=14, nz=6, bulge=0.0):
    """A thin curved panel hugging the body front (facing -Y): from height z0 (radius r0, half-width angle half0)
    to z1 (r1, half1). Made as a real slab (outer + inner surface + edges) so it reads as cloth, not a flat card.
    bulge: a little sag outwards in the middle of the height (a soft fabric belly)."""
    bm = p.bm
    def ring(off):
        rows = []
        for j in range(nz + 1):
            t = j / nz
            z = z0 + (z1 - z0) * t
            r = r0 + (r1 - r0) * t + bulge * math.sin(t * math.pi) - off
            half = half0 + (half1 - half0) * t
            row = []
            for i in range(na + 1):
                a = -half + 2 * half * i / na
                row.append(bm.verts.new((r * math.sin(a), -r * math.cos(a), z)))
            rows.append(row)
        return rows
    out, inn = ring(0.0), ring(thick)
    faces = []
    for j in range(nz):
        for i in range(na):
            faces.append(bm.faces.new((out[j][i], out[j][i + 1], out[j + 1][i + 1], out[j + 1][i])))
            faces.append(bm.faces.new((inn[j][i], inn[j + 1][i], inn[j + 1][i + 1], inn[j][i + 1])))
    for j in range(nz):        # side edges
        for i in (0, na):
            q = (out[j][i], out[j + 1][i], inn[j + 1][i], inn[j][i])
            faces.append(bm.faces.new(q if i == 0 else q[::-1]))
    for j in (0, nz):          # top / bottom edges
        for i in range(na):
            q = (out[j][i], inn[j][i], inn[j][i + 1], out[j][i + 1])
            faces.append(bm.faces.new(q if j == 0 else q[::-1]))
    verts = [v for row in out + inn for v in row]
    return p._finish(verts, ci, (0, 0, 0), (0, 0, 0), (1, 1, 1))


def apron(p, tz):
    """A cloth apron that wraps the body: a bib over the chest, a skirt that flares over the hips, a strap
    round the neck, waist ties with a bow at the back, a curved pocket with a heart patch. Apron colour = "mint"."""
    ap, tie = C["mint"], C["mint"]
    p.on("Spine")
    torso_r = lambda z: 0.2 + (0.182 - 0.2) * ((z - (tz - 0.194)) / 0.368)   # the shirt cylinder's radius
    z_waist = tz - 0.165
    # bib: chest panel, a little narrower at the top
    _shell(p, ap, z_waist, tz + 0.13, torso_r(z_waist) + 0.014, torso_r(tz + 0.13) + 0.012, 0.62, 0.5, nz=5)   # clears the shirt buttons
    # skirt: from the waist over the hips and thighs, flaring out, with a soft sag
    _shell(p, ap, tz - 0.36, z_waist + 0.01, 0.245, torso_r(z_waist) + 0.008, 1.2, 1.05, nz=6, bulge=0.006)
    # hem: a slightly thicker rolled edge at the bottom of the skirt
    _shell(p, ap, tz - 0.372, tz - 0.348, 0.252, 0.249, 1.22, 1.21, thick=0.02, nz=1)
    # waist ties: a band all round, and a bow with two tails at the back
    p.cyl(torso_r(z_waist) + 0.024, 0.034, (0, 0, z_waist), tie, seg=28, caps=False)   # covers the belt buckle
    for sx in (-1, 1):
        p.sphere(0.045, (sx * 0.05, 0.215, z_waist), tie, scale=(1.15, 0.45, 0.7), seg=14, rings=8, rot=(0, sx * 0.35, 0))
        p.box((0.03, 0.012, 0.13), (sx * 0.035, 0.212, z_waist - 0.08), tie, rot=(0, sx * 0.25, 0), rnd=0.005)
    p.sphere(0.022, (0, 0.222, z_waist), tie, scale=(1, 0.6, 1), seg=10, rings=6)                    # knot
    # neck strap: from the bib's top corners up over the collar
    top = tz + 0.13
    bx = math.sin(0.5) * (torso_r(top) + 0.012)
    by = -math.cos(0.5) * (torso_r(top) + 0.012)
    for sx in (-1, 1):
        p.box((0.03, 0.012, 0.09), (sx * bx * 0.85, by + 0.03, top + 0.04), tie, rot=(0.35, 0, -sx * 0.35), rnd=0.005)
    p.cyl(0.085, 0.022, (0, 0.0, tz + 0.2), tie, seg=20, caps=False, rot=(-0.25, 0, 0))              # loop round the neck
    # pocket: a curved patch on the skirt with a stitched top edge, and the little heart
    _shell(p, ap, tz - 0.27, tz - 0.19, 0.252, 0.249, 0.36, 0.36, thick=0.008, na=6, nz=2)
    _shell(p, C["cream_white"], tz - 0.196, tz - 0.188, 0.258, 0.257, 0.36, 0.36, thick=0.004, na=6, nz=1)   # stitch line
    hz = tz - 0.23
    for sx in (-1, 1):
        p.sphere(0.017, (sx * 0.011, -0.257, hz + 0.012), C["sign_red"], scale=(1, 0.5, 1), seg=10, rings=8)
    p.sphere(0.016, (0, -0.257, hz - 0.004), C["sign_red"], scale=(1, 0.5, 1.15), seg=10, rings=8, rot=(0, math.pi / 4, 0))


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
    built = [build(mat, coll, role) for role in list(ROLES) + list(OWNERS) if not ONLY or role in ONLY]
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
