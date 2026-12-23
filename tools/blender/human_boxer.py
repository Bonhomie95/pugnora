"""Human boxers: MakeHuman (MPFB) bodies skinned to the game's 16 joints -> game/Assets/Resources/Humans/*.bytes

Usage: Blender -b --factory-startup -P tools/blender/human_boxer.py [-- preview_dir]
Needs the MPFB add-on with its CC0 asset pack. Coordinates in the file are Unity's (faces +Z, left is -X).
"""
import bpy, math, os, struct, sys
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

bpy.ops.preferences.addon_enable(module="bl_ext.user_default.mpfb")
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService

DATA = os.path.expanduser("~/Library/Application Support/Blender/5.2/extensions/.user/user_default/mpfb/data")
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "../../game/Assets/Resources/Humans")
sys.path.insert(0, HERE)
import numpy as np
import paint
import expressions

TARGETS = os.path.expanduser("~/Library/Application Support/Blender/5.2/extensions/user_default/mpfb/data/targets")
# what a training camp adds to MakeHuman's average body, and the face of someone in a fight
TRAINED = {"M": {"torso/torso-muscle-pectoral-incr": 0.85, "torso/torso-muscle-dorsi-incr": 0.6, "torso/torso-vshape-incr": 0.5,
                 "stomach/stomach-tone-incr": 1.0, "neck/neck-scale-horiz-incr": 0.3, "neck/neck-scale-depth-incr": 0.2,
                 **{f"arms/{s}-upperarm-muscle-incr": 0.65 for s in "lr"}, **{f"arms/{s}-upperarm-shoulder-muscle-incr": 0.8 for s in "lr"},
                 **{f"arms/{s}-lowerarm-muscle-incr": 0.5 for s in "lr"}, **{f"legs/{s}-upperleg-muscle-incr": 0.3 for s in "lr"},
                 **{f"legs/{s}-lowerleg-muscle-incr": 0.5 for s in "lr"}},
           "F": {"torso/torso-muscle-dorsi-incr": 0.3, "torso/torso-vshape-incr": 0.2, "stomach/stomach-tone-incr": 0.9,
                 **{f"arms/{s}-upperarm-muscle-incr": 0.4 for s in "lr"}, **{f"arms/{s}-upperarm-shoulder-muscle-incr": 0.4 for s in "lr"},
                 **{f"arms/{s}-lowerarm-muscle-incr": 0.3 for s in "lr"}, **{f"legs/{s}-upperleg-muscle-incr": 0.2 for s in "lr"},
                 **{f"legs/{s}-lowerleg-muscle-incr": 0.35 for s in "lr"}}}
FOCUS = {"eye-left-slit": 0.16, "eye-right-slit": 0.16, "eyebrows-left-down": 0.3, "eyebrows-right-down": 0.3}

JOINTS = [("Root", None), ("Hips", "Root"), ("Spine", "Hips"), ("Head", "Spine"),
          ("UpperArmL", "Spine"), ("ForearmL", "UpperArmL"), ("GloveL", "ForearmL"),
          ("UpperArmR", "Spine"), ("ForearmR", "UpperArmR"), ("GloveR", "ForearmR"),
          ("ThighL", "Hips"), ("ShinL", "ThighL"), ("FootL", "ShinL"),
          ("ThighR", "Hips"), ("ShinR", "ThighR"), ("FootR", "ShinR")]
INDEX = {n: i for i, (n, _) in enumerate(JOINTS)}


def bone_map(name):
    """MakeHuman's game_engine bone -> our joints."""
    side = "L" if name.endswith("_l") else "R" if name.endswith("_r") else ""
    base = name[:-2] if side else name
    if base == "pelvis": return [("Hips", 1.0)]
    if base == "spine_01": return [("Hips", 0.6), ("Spine", 0.4)]
    if base == "spine_02": return [("Hips", 0.2), ("Spine", 0.8)]
    if base in ("spine_03", "clavicle"): return [("Spine", 1.0)]
    if base == "neck_01": return [("Spine", 0.5), ("Head", 0.5)]
    if base == "head": return [("Head", 1.0)]
    if base == "upperarm": return [("UpperArm" + side, 1.0)]
    if base == "lowerarm": return [("Forearm" + side, 1.0)]
    if base == "hand" or base.split("_")[0] in ("thumb", "index", "middle", "ring", "pinky"): return [("Glove" + side, 1.0)]
    if base == "thigh": return [("Thigh" + side, 1.0)]
    if base == "calf": return [("Shin" + side, 1.0)]
    if base in ("foot", "ball"): return [("Foot" + side, 1.0)]
    return []


class Vert:
    __slots__ = ("p", "n", "w", "dom", "e")

    def __init__(self, p, n, w):
        self.p, self.n, self.w, self.e = p, n, w, 1.0          # e: how far inside its own edge (hair and beards)
        self.dom = max(w, key=w.get) if w else "Root"


class Verts(list):
    """The body's vertices, with a lookup from vertex to index."""

    def __init__(self, items):
        super().__init__(items)
        self.index_of = {v: i for i, v in enumerate(self)}


class Mesh:
    """A named piece with one material. faces: lists of (Vert, uv). joint set = rigid on that joint."""

    def __init__(self, name, material, joint=None):
        self.name, self.material, self.joint, self.faces = name, material, joint, []


# ---------------------------------------------------------------- the person
def point(rig, bone, child, direction):
    pb, c = rig.pose.bones[bone], rig.pose.bones[child]
    q = (c.head - pb.head).normalized().rotation_difference(direction.normalized())
    pb.matrix = Matrix.Translation(pb.head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-pb.head) @ pb.matrix
    bpy.context.view_layer.update()


# MakeHuman's free face and hair assets, by the name the game shows them under: (folder, asset, texture).
# The texture's name is also the piece's material, which tells the game how to draw it.
FINE = {"M": {"Brows": ("eyebrows", "eyebrow012", "brow_m"), "Lashes": ("eyelashes", "eyelashes01", "lash_m")},
        "F": {"Brows": ("eyebrows", "eyebrow001", "brow_f"), "Lashes": ("eyelashes", "eyelashes03", "lash_f")}}
SHORT = {"Hair_Short": ("hair", "short02", "hair_short")}
CARDS = {"M": SHORT, "F": {**SHORT, "Hair_Long": ("hair", "long01", "hair_long"), "Hair_Pony": ("hair", "ponytail01", "hair_pony")}}
KINDS = {"eyebrows": "Eyebrows", "eyelashes": "Eyelashes", "hair": "Hair"}


def two_sided(faces):
    """The game's shader shows one side only: add the back of every card."""
    back = {}
    for f in faces:
        for v, _ in f:
            if v not in back:
                back[v] = Vert(v.p, -v.n, v.w)
    return faces + [[(back[v], uv) for v, uv in reversed(f)] for f in faces]


def person(gender, race, height, muscle=0.9, weight=0.55, age=0.5, fighter=True):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    m = TargetService.get_default_macro_info_dict()
    m.update(gender=1.0 if gender == "M" else 0.0, age=age, muscle=muscle, weight=weight)
    m["race"] = {"asian": 0.0, "caucasian": 0.0, "african": 0.0, race: 1.0}
    body = HumanService.create_human(macro_detail_dict=m)
    if fighter:
        for name, share in {**TRAINED[gender], **{f"expression/units/{race}/{n}": w for n, w in FOCUS.items()}}.items():
            TargetService.load_target(body, f"{TARGETS}/{name}.target.gz", weight=share)
    rig = HumanService.add_builtin_rig(body, "game_engine")
    eyes = HumanService.add_mhclo_asset(f"{DATA}/eyes/low-poly/low-poly.mhclo", body, asset_type="Eyes", subdiv_levels=0, material_type="MAKESKIN")
    worn = {name: HumanService.add_mhclo_asset(f"{DATA}/{folder}/{asset}/{asset}.mhclo", body, asset_type=KINDS[folder], subdiv_levels=0, material_type="MAKESKIN")
            for name, (folder, asset, _) in {**FINE[gender], **CARDS[gender]}.items()}
    bpy.context.view_layer.update()

    # our rest pose: arms and legs hang straight down, feet stay flat
    for s, sx in (("l", 1), ("r", -1)):
        foot_dir = (rig.pose.bones[f"ball_{s}"].head - rig.pose.bones[f"foot_{s}"].head).copy()
        arm = Vector((sx * 0.13, 0.0, -1.0))          # just clear of the lats
        point(rig, f"upperarm_{s}", f"lowerarm_{s}", arm)
        point(rig, f"lowerarm_{s}", f"hand_{s}", arm)
        point(rig, f"thigh_{s}", f"calf_{s}", Vector((0, 0, -1)))
        point(rig, f"calf_{s}", f"foot_{s}", Vector((0, 0, -1)))
        point(rig, f"foot_{s}", f"ball_{s}", foot_dir)

    # landmarks sit on helper vertices that the body mask hides, so read them with the mask off
    masks = [m for m in body.modifiers if m.type == "MASK"]
    for m in masks:
        m.show_viewport = False
    dg = bpy.context.evaluated_depsgraph_get()
    full = body.evaluated_get(dg).to_mesh()
    locations = [body.matrix_world @ v.co for v in full.vertices]
    def teeth(name):
        group = body.vertex_groups[name].index
        return [body.matrix_world @ v.co for v in full.vertices if any(g.group == group for g in v.groups)]
    upper, lower = teeth("helper-upper-teeth"), teeth("helper-lower-teeth")
    mouth = Vector((0, min(v.y for v in upper), (min(v.z for v in upper) + max(v.z for v in lower)) / 2))   # where the lips meet
    for m in masks:
        m.show_viewport = True

    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg)
    me = ev.to_mesh()
    co = [body.matrix_world @ v.co for v in me.vertices]
    low, high = min(c.z for c in co), max(c.z for c in co)
    heads = {b.name: rig.matrix_world @ b.head for b in rig.pose.bones}
    centre_y = (heads["thigh_l"].y + heads["thigh_r"].y) / 2
    scale = height / (high - low)

    def place(v):
        return Vector((v.x * scale, (v.y - centre_y) * scale, (v.z - low) * scale))

    names = {g.index: g.name for g in body.vertex_groups}
    verts, normals = [], me.vertex_normals
    for i, v in enumerate(me.vertices):
        w = {}
        for g in v.groups:
            for joint, share in bone_map(names[g.group]):
                w[joint] = w.get(joint, 0.0) + g.weight * share
        w = dict(sorted(w.items(), key=lambda kv: -kv[1])[:4])
        total = sum(w.values()) or 1.0
        verts.append(Vert(place(co[i]), Vector(normals[i].vector).normalized(), {k: x / total for k, x in w.items()}))
    uv = me.uv_layers.active.uv
    faces = [[(verts[me.loops[li].vertex_index], tuple(uv[li].vector)) for li in p.loop_indices] for p in me.polygons]

    h = {k: place(v) for k, v in heads.items()}
    thigh = (h["thigh_l"] + h["thigh_r"]) / 2
    joints = {"Mouth": place(mouth), "Root": Vector(), "Hips": Vector((0, thigh.y, thigh.z + 0.03)), "Spine": Vector((0, h["spine_01"].y, h["spine_01"].z)), "Head": h["head"]}
    for s, side in (("l", "L"), ("r", "R")):
        joints.update({"UpperArm" + side: h[f"upperarm_{s}"], "Forearm" + side: h[f"lowerarm_{s}"], "Glove" + side: h[f"hand_{s}"],
                       "Thigh" + side: h[f"thigh_{s}"], "Shin" + side: h[f"calf_{s}"], "Foot" + side: h[f"foot_{s}"]})

    def fitted(obj):
        """A worn asset as (verts, faces) in the game's space, riding on the head."""
        mesh = obj.evaluated_get(dg).to_mesh()
        layer = mesh.uv_layers.active.uv
        own = [Vert(place(obj.matrix_world @ v.co), Vector(mesh.vertex_normals[i].vector).normalized(), {"Head": 1.0}) for i, v in enumerate(mesh.vertices)]
        return own, [[(own[mesh.loops[li].vertex_index], tuple(layer[li].vector)) for li in p.loop_indices] for p in mesh.polygons]

    eye_verts, eye_faces = fitted(eyes)
    extras = {}
    for name, obj in worn.items():
        piece = Mesh(name, {**FINE[gender], **CARDS[gender]}[name][2], "Head")
        piece.faces = two_sided(fitted(obj)[1])
        extras[name] = piece
    verts = Verts(verts)
    # MPFB offsets use decimetres. Derive their scale from the unmasked body.
    unit = height / (max(v.co.z for v in me.vertices) - min(v.co.z for v in me.vertices))
    if unit > 0.4:
        unit *= 0.1
    binding = expressions.bind(locations, verts, faces, place, race, TARGETS, unit)
    hands = expressions.fingers(body, rig, verts, me.vertices, place) if not fighter else None
    return verts, faces, joints, eye_verts, eye_faces, extras, (*binding, hands)


# ---------------------------------------------------------------- kit
def clamp01(x):
    return max(0.0, min(1.0, x))


def clip(name, material, faces, member, fields, move, lips=()):
    """The skin where every field is >= 0, its edge cut exactly there, then moved out: trunks, boots, hair, beards.
    Edges cut by a field listed in lips fold back to just under the skin, so there is no seeing into the garment."""
    mesh, moved, cuts = Mesh(name, material), {}, {}

    def cut(a, b, i):
        if id(a[0]) > id(b[0]):
            a, b = b, a
        key = (a, b, i)
        if key not in cuts:
            (va, ua), (vb, ub) = a, b
            fa, fb = fields[i](va), fields[i](vb)
            t = fa / (fa - fb)
            w = {k: va.w.get(k, 0) * (1 - t) + vb.w.get(k, 0) * t for k in set(va.w) | set(vb.w)}
            w = dict(sorted(w.items(), key=lambda kv: -kv[1])[:4])
            cuts[key] = (Vert(va.p.lerp(vb.p, t), va.n.lerp(vb.n, t).normalized(), w), tuple(ua[c] + (ub[c] - ua[c]) * t for c in (0, 1)))
        return cuts[key]

    for f in faces:
        if not all(member(v) for v, _ in f):
            continue
        poly = list(f)
        for i, field in enumerate(fields):
            out = []
            for k, b in enumerate(poly):
                a = poly[k - 1]
                if field(b[0]) >= 0:
                    if field(a[0]) < 0: out.append(cut(a, b, i))
                    out.append(b)
                elif field(a[0]) >= 0:
                    out.append(cut(a, b, i))
            poly = out
        if len(poly) < 3:
            continue
        for v, _ in poly:
            if v not in moved:
                moved[v] = Vert(move(v), v.n, v.w)
                moved[v].e = min(field(v) for field in fields)
        mesh.faces.append([(moved[v], uv) for v, uv in poly])
    under = {m: Vert(v.p - v.n * 0.002, v.n, v.w) for v, m in moved.items() if any(abs(fields[i](v)) < 1e-6 for i in lips)}
    if under:
        uses = {}
        for f in mesh.faces:
            for k, (b, _) in enumerate(f):
                edge = frozenset((f[k - 1][0], b))
                uses[edge] = uses.get(edge, 0) + 1
        for f in list(mesh.faces):
            for k, b in enumerate(f):
                a = f[k - 1]
                if a[0] in under and b[0] in under and uses[frozenset((a[0], b[0]))] == 1:     # an open edge
                    mesh.faces.append([b, a, (under[a[0]], a[1]), (under[b[0]], b[1])])
    return mesh


def relaxed(faces, inside, rounds):
    """The same skin with a region smoothed flat, so cloth over it hangs like cloth and not like paint."""
    near = {}
    for f in faces:
        for i, (v, _) in enumerate(f):
            if inside(v):
                near.setdefault(v, set()).update((f[i - 1][0], f[(i + 1) % len(f)][0]))
    pos = {v: v.p.copy() for v in near}
    for _ in range(rounds):
        pos = {v: pos[v].lerp(sum((pos.get(o, o.p) for o in n), Vector()) / len(n), 0.65) for v, n in near.items()}
    swap = {v: Vert(p, v.n, v.w) for v, p in pos.items()}
    out = [[(swap.get(v, v), uv) for v, uv in f] for f in faces]
    sums = {}
    for f in (f for f, g in zip(out, faces) if any(v in swap for v, _ in g)):
        p = [v.p for v, _ in f]
        n = sum(((p[i] - p[0]).cross(p[i + 1] - p[0]) for i in range(1, len(p) - 1)), Vector())
        for v, _ in f:
            sums[v] = sums.get(v, Vector()) + n
    for v in swap.values():
        v.n = sums[v].normalized()
    return out


def finer(faces):
    """Each face cut in four, for shells that stand well off the head and would show their facets."""
    mids = {}

    def between(corners):
        verts = [v for v, _ in corners]
        w = {}
        for v in verts:
            for k, x in v.w.items():
                w[k] = w.get(k, 0.0) + x / len(verts)
        w = dict(sorted(w.items(), key=lambda kv: -kv[1])[:4])
        return Vert(sum((v.p for v in verts), Vector()) / len(verts), sum((v.n for v in verts), Vector()).normalized(), w)

    out = []
    for f in faces:
        uv = lambda corners: tuple(sum(t[c] for _, t in corners) / len(corners) for c in (0, 1))
        centre = (between(f), uv(f))
        edges = []
        for i, a in enumerate(f):
            b = f[(i + 1) % len(f)]
            key = frozenset((a[0], b[0]))
            if key not in mids:
                mids[key] = between((a, b))
            edges.append((mids[key], uv((a, b))))
        out += [[a, edges[i], centre, edges[i - 1]] for i, a in enumerate(f)]
    return out


def band(name, material, faces, member, lo, hi, offset, lips=()):
    return clip(name, material, faces, member, (lambda v: v.p.z - lo, lambda v: hi - v.p.z), lambda v: v.p + v.n * offset(v), lips)


def recompute_normals(mesh):
    acc = {}
    for f in mesh.faces:
        p = [v.p for v, _ in f]
        n = Vector()
        for i in range(1, len(p) - 1):
            n += (p[i] - p[0]).cross(p[i + 1] - p[0])
        for v, _ in f:
            acc[v] = acc.get(v, Vector()) + n
    for v, n in acc.items():
        v.n = n.normalized()


def blob(parts, voxel, keep):
    """Union of ellipsoids, remeshed into one smooth shape. parts: (centre, radii). Returns bmesh-free (points, faces)."""
    import bmesh
    bm = bmesh.new()
    for centre, radii in parts:
        made = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)["verts"]
        bmesh.ops.scale(bm, vec=Vector(radii), verts=made)
        bmesh.ops.translate(bm, vec=Vector(centre), verts=made)
    me = bpy.data.meshes.new("blob")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("blob", me)
    bpy.context.collection.objects.link(o)
    r = o.modifiers.new("remesh", "REMESH")
    r.mode, r.voxel_size = "VOXEL", voxel
    s = o.modifiers.new("smooth", "SMOOTH")
    s.factor, s.iterations = 0.6, 9
    d = o.modifiers.new("decimate", "DECIMATE")
    d.ratio = keep
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    m = ev.to_mesh()
    pts = [v.co.copy() for v in m.vertices]
    polys = [list(p.vertices) for p in m.polygons]
    ev.to_mesh_clear()
    bpy.data.objects.remove(o)
    return pts, polys


def rigid(name, material, joint, pts, polys, at):
    """A hard piece placed at a joint; pts are relative to it."""
    mesh = Mesh(name, material, joint)
    verts = [Vert(at + p, Vector((0, 0, 1)), {joint: 1.0}) for p in pts]
    mesh.faces = [[(verts[i], (0.0, 0.0)) for i in poly] for poly in polys]
    recompute_normals(mesh)
    return mesh


def tube(rings, seg=20):
    """Open-ended tube. rings: (z, radius_x, radius_y)."""
    pts = [Vector((rx * math.cos(2 * math.pi * k / seg), ry * math.sin(2 * math.pi * k / seg), z)) for z, rx, ry in rings for k in range(seg)]
    polys = []
    for r in range(len(rings) - 1):
        for k in range(seg):
            a, b = r * seg + k, r * seg + (k + 1) % seg
            polys.append([a, a + seg, b + seg, b])        # outward for rings listed top to bottom
    return pts, polys


def gloves(joints, side, sx, size=1.0):
    wrist = joints["Glove" + side]
    thumb = [((-sx * (0.050 + 0.014 * t), -0.034 - 0.026 * t, -0.040 - 0.062 * t), (0.030 - 0.004 * t,) * 3) for t in (0.0, 0.33, 0.66, 1.0)]
    parts = [((0, -0.002, -0.088), (0.072, 0.086, 0.100)), ((0, -0.022, -0.122), (0.064, 0.066, 0.064)),
             ((0, 0.004, -0.040), (0.050, 0.056, 0.062))] + thumb
    parts = [(tuple(c * size for c in centre), tuple(r * size for r in radii)) for centre, radii in parts]
    pts, polys = blob(parts, 0.004, 0.26)
    for p in pts:
        # Compress the facing knuckle pad and pinch the rolled seam along its perimeter.
        depth = (-p.z + 0.3 * p.y) / size
        pinch = 1 - 0.029 * math.exp(-((depth - 0.128) / 0.0035)**2)
        p.x *= pinch
        p.y *= pinch
        if p.z < -0.15 * size:
            p.z = -0.15 * size + (p.z + 0.15 * size) * 0.72
    cuff = tube([(0.052, 0.022, 0.025), (0.062, 0.043, 0.045), (0.050, 0.050, 0.053), (0.010, 0.053, 0.057), (-0.035, 0.055, 0.060)])
    tape = tube([(0.034, 0.0535, 0.057), (0.012, 0.056, 0.060)])
    joint = "Glove" + side
    return [rigid("GloveMesh" + side, "Gloves", joint, pts, polys, wrist),
            rigid("Cuff" + side, "Gloves", joint, cuff[0], cuff[1], wrist),
            rigid("CuffTape" + side, "Shoes", joint, tape[0], tape[1], wrist)]


def loft(rows, seg=20):
    """Closed shell through cross-sections along the foot (y, centre x, half width, bottom, top)."""
    pts, polys = [], []
    for y, cx, hw, lo, hi in rows:
        for k in range(seg):
            a = 2 * math.pi * k / seg
            c, sn = math.cos(a), math.sin(a)
            x = cx + hw * math.copysign(abs(c) ** 0.8, c)          # squarer than an ellipse, like a boot
            pts.append(Vector((x, y, (lo + hi) / 2 + (hi - lo) / 2 * math.copysign(abs(sn) ** 0.7, sn))))
    for r in range(len(rows) - 1):
        for k in range(seg):
            a, b = r * seg + k, r * seg + (k + 1) % seg
            polys.append([a, b, b + seg, a + seg])
    polys.append([k for k in range(seg)][::-1])
    polys.append([(len(rows) - 1) * seg + k for k in range(seg)])
    return pts, polys


def shoes(joints, verts, side):
    """A boot foot fitted around the model's own foot, rigid on the foot joint."""
    j = joints["Foot" + side]
    pts = [v.p for v in verts if v.p.z < 0.06 and (v.p.x > 0) == (side == "L")]
    cx = (min(p.x for p in pts) + max(p.x for p in pts)) / 2
    w = (max(p.x for p in pts) - min(p.x for p in pts)) / 2 + 0.005
    toe, heel = min(p.y for p in pts) - 0.008, max(p.y for p in pts) + 0.008
    at = lambda t: heel + (toe - heel) * t                          # 0 = back of the heel, 1 = toe tip
    shape = ((0.0, 0.55, 0.062), (0.06, 0.82, 0.098), (0.22, 0.93, 0.112), (0.42, 0.92, 0.098), (0.62, 1.0, 0.073),
             (0.80, 1.0, 0.060), (0.93, 0.82, 0.048), (1.0, 0.45, 0.032))
    upper = [(at(t), cx, w * k, 0.008, top) for t, k, top in shape]
    sole = [(at(t), cx, w * k + 0.003, 0.0, 0.016) for t, k, _ in shape]

    def made(name, material, rows):
        points, polys = loft(rows)
        return rigid(name + side, material, "Foot" + side, [p - j for p in points], polys, j)

    return [made("Shoe", "Shoes", upper), made("Sole", "Dark", sole)]


def kit(gender, verts, faces, joints):
    j = joints
    hips_z, knee_z, spine_z = j["Hips"].z, j["ShinL"].z, j["Spine"].z
    shoulder_z = j["UpperArmL"].z
    legs = {"Hips", "Spine", "ThighL", "ThighR"}
    arms = {"UpperArmL", "UpperArmR", "ForearmL", "ForearmR"}
    feet = {"ShinL", "ShinR", "FootL", "FootR"}
    waist, hem, boot_top = hips_z + 0.075, knee_z + 0.17, 0.30
    in_legs = lambda v: v.dom in legs

    def loose(v):          # fighting trunks hang away from the thighs, most on the outside, near the hem
        h = clamp01((hips_z - v.p.z) / (hips_z - hem))
        outer = max(0.0, v.n.x if v.p.x > 0 else -v.n.x)
        angle = math.atan2(v.p.y - j["ThighL"].y, abs(v.p.x) - j["ThighL"].x)
        pleat = math.sin(angle * 11 + h * 2) + 0.4 * math.sin(angle * 17 - h * 3)
        return 0.004 + 0.016 * clamp01((waist - v.p.z) / 0.05) + h * (0.016 + 0.032 * outer) + pleat * 0.005 * h      # the elastic on top hugs the waist

    cloth = relaxed(faces, lambda v: v.dom in legs and hem - 0.04 < v.p.z < waist - 0.02, 12)
    cloth = finer([f for f in cloth if any(in_legs(v) and hem - 0.08 < v.p.z < waist + 0.08 for v, _ in f)])
    out = [band("Trunks", "Trunks", cloth, in_legs, hem, waist, loose),
           band("Waistband", "Shoes", cloth, in_legs, waist - 0.042, waist + 0.006, lambda v: loose(v) + 0.003, lips=(1,)),
           band("Hem", "Shoes", cloth, in_legs, hem - 0.002, hem + 0.028, lambda v: loose(v) + 0.003)]

    chest_lo, chest_hi = spine_z + 0.15, shoulder_z - 0.045
    torso = lambda v: v.dom not in arms and v.dom != "Head"
    if gender == "F":          # a sports top: the chest is smoothed, then wrapped
        chest = lambda v: torso(v) and chest_lo - 0.02 < v.p.z < chest_hi - 0.02      # smoothing stops short of the top edge
        front = [v for v in verts if chest(v)]
        tips = [min((v for v in front if v.p.x * sx > 0.02), key=lambda v: v.p.y).p.copy() for sx in (1, -1)]
        flat = relaxed(faces, lambda v: chest(v) and min((v.p - t).length for t in tips) < 0.045, 250)     # no detail through the fabric
        wrap = relaxed(flat, chest, 10)
        neckless = lambda v: v.dom != "Head"
        not_arm = lambda v: 0.45 - sum(v.w.get(a, 0.0) for a in arms)
        snug = lambda v, out_: 0.004 + (out_ - 0.004) * clamp01((chest_hi - v.p.z) / 0.04)      # and hugs the body there
        cup = lambda name, material, lo, hi, out_, lips=(): clip(name, material, wrap, neckless, (lambda v: v.p.z - lo, lambda v: hi - v.p.z, not_arm), lambda v: v.p + v.n * snug(v, out_), lips)
        out += [cup("Top", "Trunks", chest_lo, chest_hi, 0.014, lips=(1, 2)), cup("TopBand", "Shoes", chest_lo, chest_lo + 0.024, 0.0165),
                clip("Straps", "Trunks", faces, neckless, (lambda v: abs(v.p.x) - 0.050, lambda v: 0.094 - abs(v.p.x), lambda v: v.p.z - (chest_hi - 0.035), not_arm), lambda v: v.p + v.n * 0.009)]

    lower_leg = lambda v: v.dom in feet
    out += [band("Boot", "Shoes", faces, lower_leg, 0.045, boot_top, lambda v: 0.012),
            band("BootTop", "Trunks", faces, lower_leg, boot_top - 0.028, boot_top + 0.004, lambda v: 0.0145)]

    body, arm_mesh = Mesh("Body", "Skin"), Mesh("Arms", "Skin")
    sunk = {}

    def tuck(v):          # skin under cloth is pulled in so it can never show through, hardly at all by an open top edge
        deep = 0.0
        if v.dom in legs and hem + 0.012 < v.p.z < waist:
            deep = clamp01((waist - v.p.z) / 0.04)
        elif gender == "F" and torso(v) and chest_lo + 0.006 < v.p.z < chest_hi:
            deep = clamp01((chest_hi - v.p.z) / 0.04)
        if deep == 0.0:
            return v
        if v not in sunk:
            sunk[v] = Vert(v.p - v.n * 0.014 * deep, v.n, v.w)
        return sunk[v]
    for f in faces:
        vs = [v for v, _ in f]
        if all(v.dom.startswith("Glove") for v in vs): continue                                   # hands live inside the gloves
        # skin that can never be seen; it stays for a good way under the open top edges, so looking down the gap shows body
        if all(v.dom in legs and hem + 0.06 < v.p.z < waist - 0.10 for v in vs): continue
        if all(v.dom in feet and v.p.z < boot_top - 0.035 for v in vs): continue
        if gender == "F" and all(torso(v) and chest_lo + 0.008 < v.p.z < chest_hi - 0.05 for v in vs): continue
        (arm_mesh if all(v.dom in arms for v in vs) else body).faces.append([(tuck(v), uv) for v, uv in f])
    out += [body, arm_mesh]
    for side, sx in (("L", 1), ("R", -1)):
        out += gloves(joints, side, sx, 1.0 if gender == "M" else 0.92) + shoes(joints, verts, side)
    for m in out:
        if not m.joint and m.material != "Skin":
            recompute_normals(m)
    return out


def referee_kit(verts, faces, joints):
    """The third man: short-sleeved shirt, dark trousers and belt, black shoes, a bow tie, bare forearms and hands."""
    j = joints
    hips_z, ankle_z = j["Hips"].z, j["FootL"].z
    shoulder_z, elbow_z = j["UpperArmL"].z, j["ForearmL"].z
    waist, collar, sleeve, hem = hips_z + 0.09, shoulder_z + 0.098, elbow_z + 0.075, ankle_z - 0.004   # collar at the base of the neck
    legs = {"Hips", "Spine", "ThighL", "ThighR", "ShinL", "ShinR", "FootL", "FootR"}
    upper = {"UpperArmL", "UpperArmR"}
    torso = {"Hips", "Spine", "Head"} | upper
    low = lambda v: v.p.z - (sleeve if v.dom in upper else waist - 0.006)

    below = relaxed(faces, lambda v: v.dom in legs and hem < v.p.z < waist + 0.02, 14)
    slack = lambda v: 0.013 + 0.011 * clamp01((hips_z - v.p.z) / (hips_z - hem))
    chest = lambda v: v.dom == "Spine" and shoulder_z - 0.24 < v.p.z < shoulder_z - 0.06
    tips = [min((v for v in verts if chest(v) and v.p.x * sx > 0.05), key=lambda v: v.p.y).p.copy() for sx in (1, -1)]
    flat = relaxed(faces, lambda v: chest(v) and min((v.p - t).length for t in tips) < 0.085, 250)     # no detail through the fabric
    above = relaxed(flat, lambda v: v.dom in torso and low(v) > -0.02 and v.p.z < collar + 0.02, 14)
    out = [band("Trousers", "Trousers", below, lambda v: v.dom in legs, hem, waist, slack),
           band("Belt", "Dark", below, lambda v: v.dom in legs, waist - 0.038, waist + 0.006, lambda v: slack(v) + 0.006),
           clip("Shirt", "Shirt", above, lambda v: v.dom in torso, (low, lambda v: collar - v.p.z), lambda v: v.p + v.n * (0.014 if v.dom in upper else 0.018)),
           clip("Collar", "Shirt", above, lambda v: v.dom in torso, (lambda v: v.p.z - (collar - 0.028), lambda v: collar + 0.006 - v.p.z), lambda v: v.p + v.n * 0.018)]

    body, arm_mesh = Mesh("Body", "Skin"), Mesh("Arms", "Skin")
    bare = {"UpperArmL", "UpperArmR", "ForearmL", "ForearmR", "GloveL", "GloveR"}
    sunk = {}

    def covered(v):
        if v.dom in upper: return v.p.z > sleeve + 0.006
        if v.dom in bare: return False
        if v.dom in ("FootL", "FootR"): return v.p.z < 0.1
        return hem + 0.015 < v.p.z < collar - 0.015

    def tuck(v):
        if not covered(v):
            return v
        if v not in sunk:
            sunk[v] = Vert(v.p - v.n * 0.016, v.n, v.w)
        return sunk[v]

    for f in faces:
        vs = [v for v, _ in f]
        if all(covered(v) for v in vs): continue
        (arm_mesh if all(v.dom in bare for v in vs) else body).faces.append([(tuck(v), uv) for v, uv in f])
    out += [body, arm_mesh]

    for side in ("L", "R"):
        for piece in shoes(joints, verts, side):
            piece.material = "Dark"
            out.append(piece)

    z = collar - 0.020
    front = min(v.p.y for v in verts if abs(v.p.x) < 0.014 and abs(v.p.z - z) < 0.016)
    pts, polys = blob([((0.024, 0, 0), (0.024, 0.007, 0.014)), ((-0.024, 0, 0), (0.024, 0.007, 0.014)), ((0, -0.003, 0), (0.009, 0.009, 0.009))], 0.003, 0.3)
    out.append(rigid("BowTie", "Dark", "Spine", pts, polys, Vector((0, front - 0.017, z))))
    for m in out:
        if not m.joint and m.material != "Skin":
            recompute_normals(m)
    return out


# ---------------------------------------------------------------- hair, beards, brows
def smooth(a, b, x):
    u = clamp01((x - a) / (b - a))
    return u * u * (3 - 2 * u)


def keyed(keys, x):
    if x <= keys[0][0]: return keys[0][1]
    for (xa, ya), (xb, yb) in zip(keys, keys[1:]):
        if x <= xb: return ya + (yb - ya) * (x - xa) / (xb - xa)
    return keys[-1][1]


def sweep(path, radii, seg=10):
    pts, polys = [], []
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        u = t.orthogonal().normalized()
        v = t.cross(u)
        pts += [p + (u * math.cos(2 * math.pi * k / seg) + v * math.sin(2 * math.pi * k / seg)) * radii[i] for k in range(seg)]
    for i in range(len(path) - 1):
        for k in range(seg):
            a, b = i * seg + k, i * seg + (k + 1) % seg
            polys.append([a, b, b + seg, a + seg])
    polys.append([k for k in range(seg)][::-1])
    polys.append([(len(path) - 1) * seg + k for k in range(seg)])
    return pts, polys


def merge(*shapes):
    pts, polys = [], []
    for p, f in shapes:
        polys += [[i + len(pts) for i in poly] for poly in f]
        pts += p
    return pts, polys


HAIRLINE = ((0, 0.262), (30, 0.256), (52, 0.236), (68, 0.180), (82, 0.214), (108, 0.208), (135, 0.160), (180, 0.132))


def head_features(gender, verts, faces, joints, eye_verts):
    """Hair styles and beards cut from this head's own surface. Heights below use one reference head
    (eyes at 0.186, crown at 0.316) mapped onto the real one, so every body gets the same shapes."""
    eye_z = sum(v.p.z for v in eye_verts) / len(eye_verts)
    crown = max(v.p.z for v in verts)
    k = (crown - eye_z) / 0.130
    mouth_z = joints["Mouth"].z
    low = (eye_z - mouth_z) / (0.186 - 0.113)                      # the lower face has its own scale
    anchors = ((-0.10, mouth_z - 0.213 * low), (0.113, mouth_z), (0.186, eye_z), (0.316, crown), (0.45, crown + 0.134 * k))
    inverse = tuple((b, a) for a, b in anchors)
    Z = lambda z: keyed(anchors, z)
    zr = lambda v: keyed(inverse, v.p.z)
    skull = [v for v in verts if v.dom == "Head" and abs(v.p.z - eye_z) < 0.012]
    cy = (min(v.p.y for v in skull) + max(v.p.y for v in skull)) / 2
    centre = Vector((0, cy, eye_z))
    deg = lambda v: math.degrees(math.atan2(abs(v.p.x), -(v.p.y - cy)))      # 0 = straight ahead, 180 = back
    at = joints["Head"]
    on_head = lambda v: v.dom == "Head"
    head_faces = [f for f in faces if all(on_head(v) for v, _ in f)]
    nose = min((v for f in head_faces for v, _ in f if abs(v.p.x) < 0.01 and zr(v) > 0.12), key=lambda v: v.p.y)
    print("HEAD eyes", round(eye_z, 3), "mouth", round(mouth_z, 3), "crown", round(crown, 3), "nose tip at", round(zr(nose), 3), "(reference 0.150)")

    fine_faces = finer(head_faces)

    def soft(name, material, field, thick, inflate=0.6, faces_=None, sheer=None, lip=0.16, fade=0.016):
        """A layer whose thickness fades out towards its edge."""
        def move(v):
            n = (v.n * (1 - inflate) + (v.p - centre).normalized() * inflate).normalized()
            t = thick(deg(v), zr(v), v.p.x) * (lip + (1 - lip) * smooth(0.0, fade, field(v)))
            return v.p + n * (0.0008 + t)
        layer = clip(name, material, faces_ or head_faces, on_head, (field,), move)
        if sheer:          # how thick the hair grows: the game shows skin between the strands where this is small
            for v in {v for f in layer.faces for v, _ in f}:
                v.e = min(v.e, sheer(deg(v), zr(v)))
        recompute_normals(layer)
        return layer

    line = lambda v: zr(v) - keyed(HAIRLINE, deg(v))
    cap = lambda name, thick, field=line, **how: soft(name, "Hair", field, thick, **how)

    def attach(layer, shape):
        """Add a piece that leaves the skin (tail, bun, loose hair) to a layer; it moves with the head."""
        verts_ = [Vert(p, Vector((0, 0, 1)), {"Head": 1.0}) for p in shape[0]]
        part = Mesh("", layer.material)
        part.faces = [[(verts_[i], (0.0, 0.0)) for i in poly] for poly in shape[1]]
        recompute_normals(part)
        layer.faces += part.faces
        return layer

    # an afro is a tapered base all the way to the hairline with the round mass standing on the upper head
    afro = cap("Hair_Afro", lambda d, z, x: 0.0018, sheer=lambda d, z: 0.012)
    afro.faces += cap("Hair_Afro", lambda d, z, x: 0.001 + 0.044 * smooth(0.19, 0.29, z), lambda v: zr(v) - max(keyed(HAIRLINE, deg(v)), 0.19) - 0.002,
                      faces_=fine_faces, lip=0.0, fade=0.034).faces          # rounding down to the scalp: a raised lip reads as a hat brim
    out = [afro, cap("Hair_Buzz", lambda d, z, x: 0.0030, sheer=lambda d, z: 0.0095),
           cap("Hair_Short", lambda d, z, x: 0.0004),   # the scalp under the strand cards of the same name, kept well below them
           cap("Hair_Fade", lambda d, z, x: 0.0010 + 0.015 * smooth(0.221, 0.294, z), faces_=fine_faces, sheer=lambda d, z: 0.004 + 0.014 * smooth(0.190, 0.264, z))]
    if gender == "M":
        out.append(cap("Hair_Mohawk", lambda d, z, x: 0.0018 + 0.048 * max(0.0, 1.0 - (x / 0.030) ** 2) * smooth(0.232, 0.275, z) * (0.55 + 0.45 * smooth(0, 70, d)), faces_=fine_faces))

    bvh = BVHTree.FromPolygons([v.p for v in verts], [[verts.index_of[v] for v, _ in f] for f in head_faces])

    def surface(z, direction, x=0.0, lift=0.0):
        origin = Vector((x, cy + 0.004, z))
        hit = bvh.ray_cast(origin, direction.normalized())[0]
        return (hit if hit else origin + direction.normalized() * 0.09) + direction.normalized() * lift

    back = lambda z: surface(Z(z), Vector((0, 1, 0))).y
    if gender == "F":
        # loose hair and the ponytail are strand cards (CARDS); here only the scalp under them
        out += [cap("Hair_Long", lambda d, z, x: 0.0002), cap("Hair_Pony", lambda d, z, x: 0.0002)]
        knot = blob([((0, back(0.27) - 0.002, Z(0.288)), (0.046 * k, 0.044 * k, 0.040 * k))], 0.006, 0.25)
        out.append(attach(cap("Hair_Bun", lambda d, z, x: 0.0060), knot))

    rows = []
    for x0 in (-0.062, -0.041, -0.020, 0.0, 0.020, 0.041, 0.062):          # cornrows from the hairline to the nape
        path = []
        for i in range(19):
            phi = math.radians(34 + (202 - 34) * i / 18)
            d = Vector((0, -math.cos(phi), math.sin(phi)))
            p = surface(eye_z, d, x0 * k, -0.0025)
            if zr(Vert(p, d, {"Head": 1.0})) >= keyed(HAIRLINE, math.degrees(math.atan2(abs(p.x), -(p.y - cy)))) - 0.004:
                path.append(p)
        if len(path) > 2:
            rows.append(sweep(path, [0.003] + [0.0068] * (len(path) - 2) + [0.004], 8))
    for x0 in (-0.045, -0.015, 0.015, 0.045):
        tail = [Vector((x0 * k, back(0.17) - 0.006, Z(0.17))), Vector((x0 * 1.15 * k, back(0.15) + 0.018, Z(0.11))),
                Vector((x0 * 1.2 * k, back(0.15) + 0.014, Z(0.045))), Vector((x0 * 1.2 * k, back(0.15) + 0.008, Z(-0.01)))]
        rows.append(sweep(tail, (0.0115, 0.0115, 0.0105, 0.006), 8))
    out.append(attach(cap("Hair_Braids", lambda d, z, x: 0.0008), merge(*rows)))

    # MakeHuman's painted sideburns and nape run below our hairline (the ears, 80 to 112 degrees, are left alone)
    drawn = lambda v: line(v) + keyed(((0, 0), (45, 0), (60, 0.03), (76, 0.03), (81, 0), (112, 0), (124, 0.045), (180, 0.045)), deg(v))
    bare = (clip("", "", head_faces, on_head, (drawn,), lambda v: v.p).faces,          # for painting the scalp
            clip("", "", head_faces, on_head, (lambda v: -line(v) - 0.006, lambda v: line(v) + 0.03, lambda v: (35 - deg(v)) * 0.0015), lambda v: v.p).faces,
            # temples, around the ears, nape: only what is drawn darker than skin goes (ears stay; brows and face are left out)
            clip("", "", head_faces, on_head, (lambda v: zr(v) - keyed(((40, 0.215), (55, 0.17), (70, 0.12), (180, 0.10)), deg(v)), lambda v: (deg(v) - 40) * 0.0015), lambda v: v.p).faces)
    for layer in out:
        if layer.name in ("Hair_Fade", "Hair_Buzz", "Hair_Bun", "Hair_Afro", "Hair_Mohawk", "Hair_Braids"):
            fibres(layer, 1350, .0045 if layer.name != "Hair_Afro" else .008, False)
    if gender == "F":
        return out, bare

    front = lambda v: (92 - deg(v)) * 0.0015          # edge fields are metres, so a degree of angle counts as 1.5 mm
    jaw_top = lambda d: keyed(((0, 0.103), (14, 0.105), (24, 0.127), (45, 0.136), (70, 0.156), (92, 0.188)), d)
    jaw_low = lambda d: keyed(((0, 0.050), (60, 0.078), (80, 0.112), (92, 0.160)), d)
    under = (lambda v: jaw_top(deg(v)) - zr(v), lambda v: zr(v) - jaw_low(deg(v)), front)
    chin = (lambda v: keyed(((0, 0.101), (18, 0.104), (26, 0.085)), deg(v)) - zr(v), lambda v: zr(v) - 0.050, lambda v: (27 - deg(v)) * 0.0015)
    lip = lambda v: 0.126 - 11.0 * (abs(v.p.x) / k) ** 2
    stache = (lambda v: 2 * (zr(v) - lip(v) + 0.0065), lambda v: 2 * (lip(v) + 0.0065 - zr(v)), lambda v: 2 * (0.030 - abs(v.p.x) / k), lambda v: (60 - deg(v)) * 0.0015)

    def beard(name, material, fields, thick):
        def move(v):
            edge = min(fields[0](v), fields[1](v))
            return v.p + v.n * (0.0007 + thick(zr(v)) * (0.2 + 0.8 * smooth(0.0, 0.012, edge)))
        return clip(name, material, head_faces, on_head, fields, move)

    out += [beard("Beard_Stubble", "Stubble", under, lambda z: 0.0004),
            beard("Beard_Full", "Hair", under, lambda z: 0.002 + 0.005 * smooth(0.11, 0.075, z)),
            beard("Beard_Goatee", "Hair", chin, lambda z: 0.0035),
            beard("Beard_Mustache", "Hair", stache, lambda z: 0.0019)]
    for layer in out[-3:]:
        fibres(layer, 390 if layer.name.endswith("Mustache") else 830, .0046, True)
    return out, bare


def fibres(layer, count, length, beard):
    """Tapered, two-sided clumps over the close crop. Sample by triangle area,
    not vertex count, so a finely modelled lip doesn't attract a denser coat."""
    import random
    rand = random.Random(73)
    tris, area = [], []
    for face in layer.faces:
        for i in range(1, len(face)-1):
            a, b, c = face[0], face[i], face[i+1]
            tris.append((a, b, c))
            area.append((b[0].p - a[0].p).cross(c[0].p - a[0].p).length)
    for tri in rand.choices(tris, weights=area, k=count):
        u, v = rand.random(), rand.random()
        if u+v > 1:
            u, v = 1-u, 1-v
        weights = (u, v, 1-u-v)
        pos = sum((w * t.p for w, (t, _) in zip(weights, tri)), Vector())
        n = sum((w * t.n for w, (t, _) in zip(weights, tri)), Vector()).normalized()
        tex = tuple(sum(w * uv[i] for w, (_, uv) in zip(weights, tri)) for i in (0, 1))
        flow = Vector((rand.uniform(-.35,.35), .27, -1)) if beard else Vector((rand.uniform(-.6,.6), .65, .35))
        tip = (flow + n * rand.uniform(.4, 1.15)).normalized() * (length * rand.uniform(.52, 1.4))
        across = n.cross(tip).normalized() * rand.uniform(.00022, .00078)
        root = pos - n * .0004
        vertices = [Vert(p, n, {"Head": 1.0}) for p in (root - across, root + across, root + tip)]
        face = [(v, (tex[0], tex[1] + j*.001)) for j, v in enumerate(vertices)]
        layer.faces.extend([face, face[::-1]])


# ---------------------------------------------------------------- file
def unity(v):
    return (-v.x, v.z, -v.y)          # mirrored axes, so triangle winding flips too


def text(f, s):
    b = s.encode()
    f.write(struct.pack("<B", len(b)) + b)


SKINS = {"A": "african_{g}/young_darkskinned_{g}_diffuse.png", "C": "caucasian_{g}/middleage_lightskinned_{g}_diffuse.png",
         "S": "asian_{g}/young_lightskinned_{g}_diffuse3.png"}
RACES = {"A": "african", "C": "caucasian", "S": "asian"}


def texture(name, source, size):
    """Copy a CC0 asset texture into the game, scaled down for phones."""
    os.makedirs(OUT, exist_ok=True)
    img = bpy.data.images.load(source)
    img.scale(size, size)
    img.filepath_raw = os.path.join(OUT, name + ".png")
    img.file_format = "PNG"
    img.save()
    return img


def picture(name, rgb):
    """Save numbers as a texture (row 0 = the bottom), untouched by any colour management."""
    out = bpy.data.images.new(name, rgb.shape[1], rgb.shape[0], alpha=True)
    out.colorspace_settings.name = "Non-Color"
    out.pixels = np.dstack((rgb, np.ones(rgb.shape[:2]))).astype(np.float32).ravel()
    out.filepath_raw = os.path.join(OUT, name + ".png")
    out.file_format = "PNG"
    out.save()


def strands(name, source, size, grey):
    """A hair texture the game can tint: the source's alpha over grey strands, or over plain white for brows and lashes."""
    import numpy as np
    img = bpy.data.images.load(f"{DATA}/{source}")
    img.scale(size, size)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
    if grey:
        light = px[:, :3] @ np.array([0.3, 0.6, 0.1], dtype=np.float32)
        px[:, :3] = np.clip(light / max(1e-3, np.percentile(light[px[:, 3] > 0.5], 85)), 0, 1)[:, None]
    else:
        px[:, :3] = 1.0
    out = bpy.data.images.new(name, size, size, alpha=True)
    out.pixels = px.ravel()
    out.filepath_raw = os.path.join(OUT, name + ".png")
    out.file_format = "PNG"
    out.save()


def brown_iris(img):
    """The stock brown iris is red, which reads as red eyes in a fight: make it a plain dark brown."""
    import numpy as np
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
    iris = px[:, 0] > 1.8 * px[:, 1]           # the whites and their veins are far paler
    px[iris, :3] = (px[iris, :3] @ np.array([0.3, 0.6, 0.1], dtype=np.float32))[:, None] * np.array([1.25, 0.85, 0.6], dtype=np.float32)
    img.pixels = px.ravel()
    img.save()


def average(img, faces):
    """Mean skin colour under the body's UVs, so the game can tint one texture to any skin tone."""
    w, h = img.size
    px = img.pixels[:]
    total, n = [0.0, 0.0, 0.0], 0
    for f in faces:
        for _, (u, v) in f:
            i = (min(int(v % 1 * h), h - 1) * w + min(int(u % 1 * w), w - 1)) * 4
            total = [total[c] + px[i + c] for c in range(3)]
            n += 1
    return [t / n for t in total]


def write(path, joints, meshes, head_up, chest_up, skin_name, skin_average, binding):
    with open(path, "wb") as f:
        f.write(b"PHM2" + struct.pack("<B", len(JOINTS)))
        for name, parent in JOINTS:
            text(f, name)
            f.write(struct.pack("<b3f", INDEX[parent] if parent else -1, *unity(joints[name])))
        f.write(struct.pack("<2f", head_up, chest_up))
        f.write(struct.pack("<3f", *unity(joints["Mouth"] - joints["Head"])))
        text(f, skin_name)
        f.write(struct.pack("<3fH", *skin_average, len(meshes)))
        for m in meshes:
            if m.name in ("Brows", "Lashes"):
                m.joint = None
            text(f, m.name)
            text(f, m.material)
            f.write(struct.pack("<b", INDEX[m.joint] if m.joint else -1))
            at = joints[m.joint] if m.joint else Vector()
            keys, verts, tris = {}, [], []
            for face in m.faces:
                ids = []
                for v, uv in face:
                    k = (v, round(uv[0], 5), round(uv[1], 5))
                    if k not in keys:
                        keys[k] = len(verts)
                        verts.append((v, uv))
                    ids.append(keys[k])
                for i in range(1, len(ids) - 1):
                    tris += [ids[0], ids[i + 1], ids[i]]
            assert len(verts) < 65536, m.name
            f.write(struct.pack("<H", len(verts)))
            for v, _ in verts:
                f.write(struct.pack("<3f", *unity(v.p - at)))
            for v, _ in verts:
                f.write(struct.pack("<3f", *unity(v.n)))
            for _, uv in verts:
                f.write(struct.pack("<2f", *uv))
            if m.material in ("Hair", "Stubble"):          # the game frays the hairline with this
                for v, _ in verts:
                    f.write(struct.pack("<f", v.e))
            if not m.joint:
                for v, _ in verts:
                    w = list(v.w.items())[:4] + [("Root", 0.0)] * (4 - len(v.w))
                    f.write(struct.pack("<4B4B", *[INDEX[n] for n, _ in w], *[round(x * 255) for _, x in w]))
            f.write(struct.pack("<I", len(tris)) + struct.pack(f"<{len(tris)}H", *tris))
            expressions.write(f, m, verts, binding)


def build(tag, height):
    gender, race = tag[0], RACES[tag[1]]
    g = "male" if gender == "M" else "female"
    age = "middleage" if tag[1] == "C" else "young"
    verts, faces, joints, eye_verts, eye_faces, extras, binding = person(gender, race, height, muscle=0.92 if gender == "M" else 0.8, weight=0.52 if gender == "M" else 0.47)
    meshes = kit(gender, verts, faces, joints)
    eyes = Mesh("Eyes", "Eyes", "Head")
    eyes.faces = eye_faces
    meshes.append(eyes)
    features, (above, forehead, sideburns) = head_features(gender, verts, faces, joints, eye_verts)
    meshes += features + list(extras.values())
    skin_name = "skin_" + tag.lower()
    img = texture(skin_name, f"{DATA}/skins/{age}_" + SKINS[tag[1]].format(g=g), paint.SKIN_SIZE)
    arms = {"UpperArmL", "UpperArmR", "ForearmL", "ForearmR"}
    bare = [f for f in faces if not all(v.dom.startswith("Glove") for v, _ in f)]
    of_arm = lambda f: all(v.dom in arms for v, _ in f)
    factor, normal = paint.muscle([f for f in bare if not of_arm(f)], [f for f in bare if of_arm(f)], verts, joints, gender == "F")
    px = np.array(img.pixels[:], dtype=np.float32).reshape(paint.SKIN_SIZE, paint.SKIN_SIZE, 4)
    paint.scalp(px[..., :3], above, forehead, sideburns)
    px[..., :3] *= factor.repeat(2, 0).repeat(2, 1)[..., None]
    img.pixels = px.ravel()
    img.save()
    picture("nrm_" + tag.lower(), normal)
    piece = {m.name: m.faces for m in meshes}
    picture("kit_" + tag.lower(), paint.marks([(n, piece[n]) for n in ("Trunks", "Hem", "Waistband", "Boot", "BootTop") if n in piece], joints))
    tone = average(img, [f for m in meshes if m.name == "Body" for f in m.faces])
    crown = max(v.p.z for v in verts)
    head_up = (crown - joints["Head"].z) * 0.42
    chest_up = (joints["UpperArmL"].z - 0.11) - joints["Spine"].z
    write(os.path.join(OUT, f"{tag}.bytes"), joints, meshes, head_up, chest_up, skin_name, tone, binding)
    print("BUILT", tag, "height", round(crown, 3), "hips", round(joints["Hips"].z, 3), "ankle", round(joints["FootL"].z, 3),
          "headUp", round(head_up, 3), "tone", [round(c, 2) for c in tone], "verts", sum(len({v for f in m.faces for v, _ in f}) for m in meshes))
    return joints, meshes


def build_referee():
    verts, faces, joints, eye_verts, eye_faces, extras, binding = person("M", "caucasian", 1.79, muscle=0.55, weight=0.58, age=0.62, fighter=False)
    meshes = referee_kit(verts, faces, joints)
    eyes = Mesh("Eyes", "Eyes", "Head")
    eyes.faces = eye_faces
    meshes.append(eyes)
    meshes += [m for m in head_features("M", verts, faces, joints, eye_verts)[0] if m.name == "Hair_Short"] + list(extras.values())
    img = bpy.data.images.load(os.path.join(OUT, "skin_mc.png"))         # shares the boxers' texture
    tone = average(img, [f for m in meshes if m.name == "Arms" for f in m.faces])
    crown = max(v.p.z for v in verts)
    head_up, chest_up = (crown - joints["Head"].z) * 0.42, (joints["UpperArmL"].z - 0.11) - joints["Spine"].z
    write(os.path.join(OUT, "REF.bytes"), joints, meshes, head_up, chest_up, "skin_mc", tone, binding)
    print("BUILT REF height", round(crown, 3), "hips", round(joints["Hips"].z, 3), "tone", [round(c, 2) for c in tone])
    return meshes


# ---------------------------------------------------------------- preview
COLOURS = {"Hair": (0.03, 0.02, 0.015), "Stubble": (0.2, 0.12, 0.09), "Skin": (0.55, 0.33, 0.22), "Trunks": (0.6, 0.02, 0.02), "Shoes": (0.8, 0.8, 0.8), "Dark": (0.02, 0.02, 0.02),
           "Gloves": (0.45, 0.01, 0.01), "Eyes": (0.8, 0.8, 0.8), "Shirt": (0.35, 0.55, 0.85), "Trousers": (0.03, 0.03, 0.04),
           "brow_m": (0.03, 0.02, 0.015), "brow_f": (0.03, 0.02, 0.015), "lash_m": (0.01, 0.008, 0.006), "lash_f": (0.01, 0.008, 0.006), "hair_short": (0.05, 0.035, 0.025),
           "hair_long": (0.05, 0.035, 0.025), "hair_pony": (0.05, 0.035, 0.025)}


def preview(meshes, folder, tag, keep=()):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in meshes:
        if m.name.startswith(("Hair_", "Beard_")) and m.name not in keep:
            continue
        ids, pts, polys = {}, [], []
        for f in m.faces:
            poly = []
            for v, _ in f:
                if v not in ids:
                    ids[v] = len(pts)
                    pts.append(v.p)
                poly.append(ids[v])
            polys.append(poly)
        me = bpy.data.meshes.new(m.name)
        me.from_pydata(pts, [], polys)
        for p in me.polygons:
            p.use_smooth = True
        mat = bpy.data.materials.new(m.material)
        mat.diffuse_color = (*COLOURS.get(m.material, (0.5, 0.5, 0.5)), 1)
        me.materials.append(mat)
        o = bpy.data.objects.new(m.name, me)
        bpy.context.collection.objects.link(o)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light, sc.display.shading.color_type = "STUDIO", "MATERIAL"
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type, cam.data.ortho_scale = "ORTHO", 2.0
    sc.render.resolution_x, sc.render.resolution_y = 500, 900
    centre = 0.92
    if keep:          # head close-ups
        head = next(m for m in meshes if m.name == "Eyes")
        centre = sum(v.p.z for f in head.faces for v, _ in f) / sum(len(f) for f in head.faces) - 0.01
        cam.data.ortho_scale, sc.render.resolution_x, sc.render.resolution_y = 0.42, 420, 420
    for n, a in (("front", 0.0), ("side", math.radians(70)), ("back", math.radians(180))):
        cam.location = (4 * math.sin(a), -4 * math.cos(a), centre)
        cam.rotation_euler = (math.radians(90), 0, a)
        sc.render.filepath = os.path.join(folder, f"{tag}_{n}.png")
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    folder = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
    os.makedirs(OUT, exist_ok=True)
    only = os.environ.get("ONLY")
    if only != "REF":
        for i, colour in enumerate(("brown", "deepblue", "green")):
            eye = texture(f"eyes{i}", f"{DATA}/eyes/materials/{colour}_eye.png", 256)
            if colour == "brown":
                brown_iris(eye)
        for sex, pieces in FINE.items():
            for folder_, asset, name in pieces.values():
                strands(name, f"{folder_}/{asset}/{asset}.png", 256, grey=False)
        for folder_, asset, name in CARDS["F"].values():
            strands(name, f"{folder_}/{asset}/{asset}_diffuse.png", 512, grey=True)
    heights = {"MA": 1.83, "MC": 1.82, "MS": 1.79, "FA": 1.73, "FC": 1.72, "FS": 1.69}
    for tag, height in ((t, h) for t, h in heights.items() if not only or t in only.split(",")):
        joints, meshes = build(tag, height)
        if folder:
            preview(meshes, folder, tag)
            for i, keep in enumerate(os.environ.get("LOOKS", "").split(";")):
                if keep:
                    preview(meshes, folder, f"{tag}_look{i}", tuple(keep.split(",")))
    if not only or "REF" in only.split(","):
        meshes = build_referee()
        if folder:
            preview(meshes, folder, "REF")
            preview(meshes, folder, "REFhead", ("Hair_Short",))
