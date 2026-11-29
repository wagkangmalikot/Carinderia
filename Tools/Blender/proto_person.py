"""
Prototype "semi-chibi" person for review (not used in the game yet).

Bigger-than-real head but with a neck, a taller body, tapered limbs, stylised-real eyes (white, iris,
pupil, shine, lids), a small nose, and hair built from many tapered locks flowing from the crown.

    python3 Tools/Blender/proto_person.py      -> /tmp/proto/proto_person.png (front, 3/4, side, back)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import bpy  # noqa: E402
import build_assets as B  # noqa: E402
from build_assets import C, Part  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

OUT = "/tmp/proto"

# Proportions (metres). ~1.55 m tall, head about 1/4 of the height (real adults are ~1/7.5).
HR = 0.235                    # head radius (about a third of the height with hair)
HZ = 1.35                     # head centre
NECK_Z = 1.11
SH_Z = 1.04                   # shoulder height
WAIST_Z = 0.76
HIP_Z = 0.70


def euler_from_axes(x, y, z):
    """Euler for a part whose local X,Y,Z should point along the given world vectors."""
    m = Matrix((x.normalized(), y.normalized(), z.normalized())).transposed()
    return m.to_euler("XYZ")


def lock(p, root, direction, normal, length, width, thick, ci, curl=0.0):
    """One tapered hair lock: an elongated blob whose local Z runs along `direction`, thickness along `normal`.
    Made of two overlapping blobs (root fat, tip thin) so it tapers."""
    d = direction.normalized()
    n = (normal - d * normal.dot(d)).normalized()
    s = d.cross(n).normalized()
    rot = euler_from_axes(s, n, d)
    mid = root + d * (length * 0.32)
    p.sphere(1.0, tuple(mid), ci, scale=(width, thick, length * 0.42), seg=12, rings=10, rot=rot)
    tip_dir = (d + n * curl).normalized()
    rot2 = euler_from_axes(tip_dir.cross(n).normalized(), n, tip_dir)
    tip = root + d * (length * 0.62) + n * (curl * length * 0.15)
    p.sphere(1.0, tuple(tip), ci, scale=(width * 0.62, thick * 0.8, length * 0.36), seg=10, rings=8, rot=rot2)


def scalp_point(theta, phi, r=HR * 1.04, c=None):
    """Point on the head at azimuth theta (0 = facing -Y/front, + toward the character's left) and polar phi from the top."""
    c = c or Vector((0, 0.0, HZ))
    return c + Vector((math.sin(phi) * math.sin(theta) * r * 0.98,
                       -math.sin(phi) * math.cos(theta) * r,
                       math.cos(phi) * r * 1.06))


def build_hair(p, ci, shade):
    """Smooth sculpted hair: one soft mass with a natural hairline plus a few big side-swept swoops."""
    c = Vector((0, 0.025, HZ + 0.035))
    R = HR * 1.1
    tilt = -0.42
    p.sphere(R, tuple(c), ci, scale=(1.03, 1.0, 0.98), seg=40, rings=24, half=True, rot=(tilt, 0, 0))   # main mass
    p.sphere(HR * 0.99, (0, 0.075, HZ - 0.05), ci, scale=(1.03, 0.85, 1.0), seg=32, rings=20)           # back / nape

    def shell(theta, phi, lift=0.0):
        d = Vector((math.sin(phi) * math.sin(theta), -math.sin(phi) * math.cos(theta), math.cos(phi)))
        d = Vector((d.x * 1.03, d.y, d.z * 0.98))
        return c + d * (R + lift), d.normalized()

    # Big bang swoops from a side part (character's left) sweeping across the forehead
    # The bangs hang over the forehead (past the edge of the main mass) so there is no "beanie" rim.
    for k, (t0, t1, w, l) in enumerate(((0.62, 0.05, 0.13, 1.2), (0.3, -0.38, 0.13, 1.2), (-0.05, -0.75, 0.12, 1.15),
                                        (-0.45, -1.05, 0.1, 1.05))):
        root, nrm = shell(t0, 0.55, -0.005)
        tip, _ = shell(t1, 1.22, 0.012)
        direction = tip - root
        lock(p, root, direction, nrm, direction.length * l, w, 0.045, ci, curl=0.35)
    # Soft volume at the side part and the temples
    part, nrm = shell(0.75, 0.3, -0.02)
    lock(p, part, Vector((0.6, 0.2, -0.3)), nrm, 0.16, 0.09, 0.04, ci, curl=0.3)
    for sx in (-1, 1):
        root, nrm = shell(sx * 1.25, 0.95, -0.015)
        lock(p, root, Vector((sx * 0.1, -0.2, -1)), nrm, 0.17, 0.06, 0.03, ci, curl=0.2)
    # Small tuft at the crown
    tuft, nrm = shell(0.3, 0.1, -0.01)
    lock(p, tuft, Vector((0.2, 0.6, 0.7)), nrm, 0.09, 0.035, 0.022, ci, curl=0.7)


def build_face(p, skin, iris):
    hc = Vector((0, 0, HZ))
    p.sphere(HR, tuple(hc), skin, scale=(0.96, 0.98, 1.02), seg=32, rings=22)          # head
    fy = -HR * 0.9
    for sx in (-1, 1):
        ex, ez = sx * 0.082, HZ - 0.02
        p.sphere(0.05, (ex, fy + 0.006, ez), C["white"], scale=(1.0, 0.42, 1.1), seg=18, rings=14)                 # eye white
        p.sphere(0.042, (ex + sx * -0.004, fy - 0.004, ez - 0.004), C["lash"], scale=(0.92, 0.42, 1.12), seg=18, rings=14)   # dark iris rim
        p.sphere(0.034, (ex + sx * -0.004, fy - 0.01, ez - 0.014), C[iris], scale=(0.92, 0.4, 0.95), seg=16, rings=12)  # lighter lower iris
        p.sphere(0.016, (ex + sx * -0.004, fy - 0.016, ez + 0.002), C["lash"], scale=(0.9, 0.5, 1.1), seg=10, rings=8)  # pupil
        p.sphere(0.012, (ex - sx * 0.014, fy - 0.022, ez + 0.02), C["white"], seg=10, rings=8)                          # big shine
        p.sphere(0.005, (ex + sx * 0.012, fy - 0.022, ez - 0.022), C["white"], seg=8, rings=6)                          # small shine
        p.box((0.104, 0.022, 0.016), (ex, fy - 0.012, ez + 0.048), C["lash"], rot=(0.25, sx * 0.12, 0), rnd=0.007)       # thick upper lash
        p.box((0.026, 0.016, 0.012), (ex + sx * 0.05, fy - 0.006, ez + 0.04), C["lash"], rot=(0.2, sx * 0.6, 0), rnd=0.005)  # lash flick
        p.box((0.05, 0.014, 0.011), (ex + sx * 0.004, fy - 0.006, ez + 0.096), C["hair_choco"], rot=(0, sx * 0.12, 0), rnd=0.005)  # brow
        p.sphere(0.034, (sx * 0.135, -HR * 0.72, HZ - 0.075), C["blush"], scale=(1, 0.25, 0.6), seg=10, rings=8)   # soft blush
        p.sphere(0.034, (sx * HR * 0.95, 0.01, HZ - 0.01), skin, scale=(0.4, 0.72, 1.0), seg=12, rings=8)        # ears
        p.sphere(0.016, (sx * HR * 0.97, 0.006, HZ - 0.01), C["blush"], scale=(0.35, 0.6, 0.85), seg=8, rings=6)  # ear inner
    p.sphere(0.024, (0, -HR * 0.955, HZ - 0.105), C["cocoa"], scale=(1.0, 0.25, 0.42), seg=14, rings=8, half=True,
             rot=(math.pi, 0, 0))                                                                                 # small smile
    p.cyl(0.062, 0.12, (0, 0.0, NECK_Z + 0.02), skin, seg=18)                                                     # neck


def build_body(p, skin, shirt, pants, shoe):
    # Torso: tapered, rounded, with shoulders
    p.cyl(0.165, SH_Z - WAIST_Z, (0, 0, (SH_Z + WAIST_Z) / 2), shirt, seg=24, r_top=0.185)
    p.sphere(0.19, (0, 0, SH_Z - 0.02), shirt, scale=(1.0, 0.8, 0.45), seg=22, rings=12)                        # shoulder line
    p.cyl(0.17, 0.14, (0, 0, HIP_Z + 0.02), pants, seg=24, r_top=0.168)                                          # hips
    p.cyl(0.172, 0.035, (0, 0, WAIST_Z - 0.01), C["cocoa"], seg=24, caps=False)                                   # belt
    p.cyl(0.068, 0.025, (0, -0.0, SH_Z + 0.03), shirt, seg=18, caps=False)                                        # collar
    for sx in (-1, 1):
        x = sx * 0.215
        # Arm: rounded shoulder, puffy short sleeve, one smooth tapered arm with elbow/wrist joints, soft mitten hand
        p.sphere(0.075, (x, 0, SH_Z - 0.035), shirt, seg=18, rings=12)                                             # shoulder
        p.cyl(0.07, 0.12, (x + sx * 0.008, 0, SH_Z - 0.1), shirt, seg=18, r_top=0.074, rot=(0, sx * 0.1, 0))      # sleeve
        p.sphere(0.07, (x + sx * 0.014, 0, SH_Z - 0.16), shirt, scale=(1, 1, 0.45), seg=18, rings=10)              # sleeve hem
        p.cyl(0.044, 0.18, (x + sx * 0.022, 0, SH_Z - 0.24), skin, seg=16, r_top=0.05, rot=(0, sx * 0.1, 0))       # upper arm
        p.sphere(0.045, (x + sx * 0.03, -0.005, SH_Z - 0.33), skin, seg=14, rings=10)                              # elbow
        p.cyl(0.04, 0.15, (x + sx * 0.036, -0.012, SH_Z - 0.405), skin, seg=16, r_top=0.045, rot=(0.1, sx * 0.06, 0))
        p.sphere(0.055, (x + sx * 0.042, -0.02, SH_Z - 0.5), skin, scale=(0.78, 0.95, 1.1), seg=16, rings=12)     # hand
        p.sphere(0.021, (x + sx * 0.012, -0.058, SH_Z - 0.48), skin, scale=(0.9, 0.9, 1.4), seg=10, rings=8, rot=(0.4, 0, sx * 0.5))
        # Leg: one smooth tapered jean leg with a soft knee, rolled cuff, chunky one-piece sneaker
        lx = sx * 0.085
        p.cyl(0.072, 0.62, (lx, 0, HIP_Z - 0.33), pants, seg=20, r_top=0.09)
        p.sphere(0.078, (lx, 0, HIP_Z - 0.33), pants, scale=(1, 1, 1.3), seg=16, rings=10)                         # knee
        p.cyl(0.078, 0.035, (lx, 0, 0.13), pants, seg=20)                                                          # cuff
        p.sphere(0.072, (lx, -0.04, 0.06), shoe, scale=(0.82, 1.45, 0.75), seg=20, rings=12)                       # sneaker
        p.cyl(0.06, 0.03, (lx, -0.04, 0.016), C["cream_white"], seg=20, scale=(1.0, 1.75, 1.0)) if False else \
            p.sphere(0.075, (lx, -0.04, 0.03), C["cream_white"], scale=(0.84, 1.5, 0.38), seg=20, rings=10)       # sole


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("Proto")
    scene.collection.children.link(coll)
    os.makedirs(OUT, exist_ok=True)
    img = B.make_palette_image(os.path.join(OUT, "palette.png"))
    mat = B.make_material(img)

    p = Part()
    build_body(p, C["skin_light"], C["mustard"], C["denim"], C["sky"])
    build_face(p, C["skin_light"], "iris_brown")
    build_hair(p, C["hair_choco"], C["soy"])
    ob = p.to_object("ProtoPerson", mat, coll=coll)
    # Thin dark cartoon outline (inverted hull), like the reference game
    ink = bpy.data.materials.new("Ink")
    ink.use_nodes = True
    nt = ink.node_tree
    out = nt.nodes["Material Output"]
    for n in list(nt.nodes):
        if n != out:
            nt.nodes.remove(n)
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (0.05, 0.03, 0.025, 1)
    clear = nt.nodes.new("ShaderNodeBsdfTransparent")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    mix = nt.nodes.new("ShaderNodeMixShader")
    # Transparent where the hull faces the camera, and for every non-camera ray (so it casts no shadow)
    lp = nt.nodes.new("ShaderNodeLightPath")
    notcam = nt.nodes.new("ShaderNodeMath"); notcam.operation = "SUBTRACT"; notcam.inputs[0].default_value = 1.0
    nt.links.new(lp.outputs["Is Camera Ray"], notcam.inputs[1])
    fac = nt.nodes.new("ShaderNodeMath"); fac.operation = "MAXIMUM"
    nt.links.new(geo.outputs["Backfacing"], fac.inputs[0])
    nt.links.new(notcam.outputs[0], fac.inputs[1])
    nt.links.new(fac.outputs[0], mix.inputs[0])
    nt.links.new(emit.outputs[0], mix.inputs[1])
    nt.links.new(clear.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    ink.use_backface_culling = True
    ob.data.materials.append(ink)
    sol = ob.modifiers.new("Outline", "SOLIDIFY")
    sol.thickness = -0.006
    sol.offset = 1.0
    sol.use_flip_normals = True
    sol.use_rim = False
    sol.material_offset = 1

    cam = B.setup_render_scene(scene)
    scene.render.resolution_x, scene.render.resolution_y = 520, 680
    scene.cycles.samples = 48
    views = {"front": Vector((0, -1, 0.12)), "three_quarter": Vector((0.75, -1, 0.2)),
             "side": Vector((1, -0.05, 0.1)), "back": Vector((-0.4, 1, 0.15))}
    paths = []
    for name, d in views.items():
        target = Vector((0, 0, 0.82))
        cam.location = target + d.normalized() * 3.3
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 50
        path = os.path.join(OUT, name + ".png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
    # close-up of the head
    target = Vector((0, 0, HZ))
    cam.location = target + Vector((0.45, -1, 0.1)).normalized() * 1.2
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(OUT, "head.png")
    bpy.ops.render.render(write_still=True)
    print("done", paths)


if __name__ == "__main__":
    main()
