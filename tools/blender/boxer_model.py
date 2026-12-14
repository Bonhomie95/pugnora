# Builds a stylized low-poly boxer as an empty-joint hierarchy (meshes rigidly parented to joints).
# Character faces -Y in Blender (becomes +Z in Unity after FBX export). Character LEFT is +X.
import bpy, bmesh, math
from mathutils import Vector, Matrix

def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)

def mat(name, color, rough=0.55):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*color, 1); return m

def joint(name, parent, loc):
    e = bpy.data.objects.new(name, None); e.empty_display_type = 'PLAIN_AXES'; e.empty_display_size = 0.05
    bpy.context.collection.objects.link(e); e.parent = parent; e.location = loc; return e

def shape(name, parent, kind, scale, offset, material, seg=16):
    bm = bmesh.new()
    if kind == "sphere": bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(8, seg // 2), radius=1.0)
    elif kind == "cube": bmesh.ops.create_cube(bm, size=2.0)
    elif kind == "cyl": bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=1.0, radius2=1.0, depth=2.0)
    elif kind == "cone": bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=1.0, radius2=0.45, depth=2.0)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(offset), verts=bm.verts)
    for f in bm.faces: f.smooth = True
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.parent = parent
    o.data.materials.append(material); return o

def loft(name, parent, rings, material, seg=16):
    """Smooth tapered tube. rings: (z, radius_x, radius_y[, y_offset]) from one end to the other; ends are capped."""
    bm = bmesh.new(); loops = []
    for r in rings:
        z, rx, ry = r[0], r[1], r[2]; oy = r[3] if len(r) > 3 else 0.0
        loops.append([bm.verts.new((rx * math.cos(2 * math.pi * k / seg), oy + ry * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)])
    for a, b in zip(loops, loops[1:]):
        for k in range(seg): bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bm.faces.new(loops[0]); bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces: f.smooth = len(f.verts) == 4
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.parent = parent
    o.data.materials.append(material); return o

# ---------------- head, face, hair and beards ----------------
# Profile of the head from chin to crown: (z, half width, half depth, depth centre). The face looks towards -Y.
HEAD = [(0.072, 0.020, 0.018, -0.070), (0.082, 0.042, 0.040, -0.055), (0.100, 0.062, 0.064, -0.034), (0.122, 0.076, 0.084, -0.016),
        (0.145, 0.086, 0.097, -0.006), (0.170, 0.093, 0.106, 0.000), (0.195, 0.097, 0.111, 0.004), (0.222, 0.100, 0.113, 0.007),
        (0.250, 0.097, 0.109, 0.009), (0.276, 0.085, 0.096, 0.010), (0.297, 0.064, 0.073, 0.010), (0.310, 0.038, 0.044, 0.010), (0.316, 0.006, 0.007, 0.010)]

def profile(z):
    if z <= HEAD[0][0]: return HEAD[0][1:]
    for a, b in zip(HEAD, HEAD[1:]):
        if z <= b[0]:
            u = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * u for i in (1, 2, 3))
    return HEAD[-1][1:]

def smooth(a, b, x):
    u = max(0.0, min(1.0, (x - a) / (b - a))); return u * u * (3 - 2 * u)

def keyed(keys, x):
    if x <= keys[0][0]: return keys[0][1]
    for (xa, ya), (xb, yb) in zip(keys, keys[1:]):
        if x <= xb: return ya + (yb - ya) * (x - xa) / (xb - xa)
    return keys[-1][1]

def mesh_object(name, parent, bm, material):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces: f.smooth = True
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.parent = parent
    o.data.materials.append(material); return o

def surface(z, theta, w, t=0.0, fall=None):
    """Point on the head at height z and angle theta (front = 270 degrees), pushed t outwards. fall: below this height drop straight."""
    rx, ry, oy = profile(max(z, fall) if fall else z); rx *= w
    p = Vector((rx * math.cos(theta), oy + ry * math.sin(theta), z))
    n = p - Vector((0, oy, 0.185 if not fall or z >= fall else z))
    return p + n.normalized() * t

def shell(name, parent, material, w, thetas, lo, hi, thick, rings=14, closed=True, fall=None):
    """A layer over the head between the curves lo(theta) and hi(theta), thick(theta, z, x) outwards, soft at the edges."""
    bm = bmesh.new(); cols = []
    for th in thetas:
        a, b = lo(th), hi(th); col = []
        for j in range(rings + 1):
            z = a + (b - a) * j / rings
            x = profile(z)[0] * w * math.cos(th)
            edge = 0.12 if j == 0 else 0.7 if j == 1 else 1.0
            col.append(bm.verts.new(surface(z, th, w, 0.0008 + thick(th, z, x) * edge, fall)))
        cols.append(col)
    pairs = list(zip(cols, cols[1:])) + ([(cols[-1], cols[0])] if closed else [])
    for a, b in pairs:
        for j in range(rings): bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
    return mesh_object(name, parent, bm, material)

def from_front(theta):
    """Degrees away from straight ahead, 0..180."""
    d = abs((math.degrees(theta) - 270 + 180) % 360 - 180); return d

def tube(name, parent, material, path, radius, seg=8):
    bm = bmesh.new(); loops = []
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        u = t.orthogonal().normalized(); v = t.cross(u)
        r = radius * (0.5 if i in (0, len(path) - 1) else 1.0)
        loops.append([bm.verts.new(p + (u * math.cos(2 * math.pi * k / seg) + v * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
    for a, b in zip(loops, loops[1:]):
        for k in range(seg): bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bm.faces.new(loops[0]); bm.faces.new(loops[-1])
    return mesh_object(name, parent, bm, material)

def join(name, parts):
    bm = bmesh.new()
    for o in parts:
        bm.from_mesh(o.data)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for f in me.polygons: f.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); o.parent = parts[0].parent
    o.data.materials.append(parts[0].data.materials[0])
    for p in parts: bpy.data.objects.remove(p, do_unlink=True)
    o.name = name
    return o

HAIR = ["Buzz", "Short", "Fade", "Afro", "Mohawk", "Braids", "Long", "Bun", "Pony"]
BEARDS = ["Stubble", "Goatee", "Full", "Mustache"]

def face(head, fem, w, skin, mats):
    hair, dark, lips, eyew, iris, stubble = (mats[k] for k in ("Hair", "Dark", "Lips", "EyeW", "Iris", "Stubble"))
    n = 32
    full = [2 * math.pi * k / n for k in range(n)]
    shell("Skull", head, skin, w, full, lambda t: 0.072, lambda t: 0.316, lambda t, z, x: 0.0, rings=22)
    for side, sx in (("L", 1), ("R", -1)):
        shape("Ear" + side, head, "sphere", (0.014, 0.024, 0.032), (sx * 0.097 * w, 0.012, 0.175), skin, 10)
        shape("EyeWhite" + side, head, "sphere", (0.0175, 0.007, 0.0095), (sx * 0.036 * w, -0.1005, 0.186), eyew, 12)
        shape("Iris" + side, head, "sphere", (0.0078, 0.0035, 0.0082), (sx * 0.035 * w, -0.1068, 0.186), iris, 10)
        shape("Pupil" + side, head, "sphere", (0.0038, 0.002, 0.004), (sx * 0.035 * w, -0.1098, 0.186), dark, 8)
        shape("Lid" + side, head, "cube", (0.019 if fem else 0.017, 0.0035, 0.0024 if fem else 0.0017), (sx * 0.036 * w, -0.1065, 0.1958), dark if fem else skin)
        brow = shape("Brow" + side, head, "cube", (0.022, 0.006, 0.0036 if fem else 0.0058), (0, 0, 0), hair)
        brow.location = (sx * 0.039 * w, -0.1065, 0.2125 if fem else 0.2095); brow.rotation_euler = (0, sx * math.radians(4 if fem else -2), sx * math.radians(14))
    loft("Nose", head, [(0.140, 0.020 if not fem else 0.016, 0.013, -0.100), (0.150, 0.017 if not fem else 0.013, 0.017, -0.106), (0.168, 0.010, 0.012, -0.106), (0.198, 0.006, 0.006, -0.101)], skin, 10)
    shape("LipUp", head, "sphere", (0.024, 0.0075, 0.0046), (0, -0.0985, 0.1185), lips, 12)
    shape("LipLow", head, "sphere", (0.021, 0.008, 0.0062 if fem else 0.0052), (0, -0.0962, 0.1082), lips, 12)

    # ---- hair: one object per style, the game keeps one ----
    hairline = lambda t: keyed([(0, 0.264), (30, 0.258), (52, 0.238), (68, 0.176), (80, 0.214), (100, 0.208), (130, 0.160), (180, 0.130)], from_front(t))
    top = lambda t: 0.316
    cap = lambda name, thick, lo=hairline, fall=None: shell(name, head, hair, w, full, lo, top, thick, fall=fall)
    cap("Hair_Buzz", lambda t, z, x: 0.0035)
    cap("Hair_Short", lambda t, z, x: 0.007 + 0.010 * smooth(0.235, 0.29, z) + 0.006 * smooth(40, 0, from_front(t)) * smooth(0.25, 0.29, z))
    cap("Hair_Fade", lambda t, z, x: 0.0022 + 0.027 * smooth(0.252, 0.284, z))
    cap("Hair_Afro", lambda t, z, x: 0.026 + 0.030 * smooth(0.20, 0.30, z), lo=lambda t: max(hairline(t), 0.15) + 0.006)
    cap("Hair_Mohawk", lambda t, z, x: 0.0022 + 0.058 * max(0.0, 1.0 - (x / 0.026) ** 2) * smooth(0.235, 0.27, z) * (0.55 + 0.45 * smooth(0, 70, from_front(t))))
    long_lo = lambda t: keyed([(0, 0.264), (30, 0.256), (50, 0.215), (62, 0.10), (80, 0.055), (130, 0.02), (180, 0.0)], from_front(t))
    cap("Hair_Long", lambda t, z, x: 0.012 + 0.008 * smooth(0.22, 0.29, z), lo=long_lo, fall=0.165)
    bun = [shell("BunCap", head, hair, w, full, hairline, top, lambda t, z, x: 0.0065), shape("BunKnot", head, "sphere", (0.05, 0.048, 0.042), (0, 0.072, 0.305), hair, 16)]
    join("Hair_Bun", bun)
    pony = [shell("PonyCap", head, hair, w, full, hairline, top, lambda t, z, x: 0.009),
            loft("PonyTail", head, [(0.285, 0.036, 0.032, 0.105), (0.225, 0.052, 0.044, 0.158), (0.12, 0.042, 0.036, 0.170), (0.02, 0.014, 0.012, 0.152)], hair, 12)]
    join("Hair_Pony", pony)
    rows = [shell("BraidCap", head, hair, w, full, hairline, top, lambda t, z, x: 0.001)]
    for i, x0 in enumerate((-0.068, -0.045, -0.022, 0.0, 0.022, 0.045, 0.068)):
        path = []
        for k in range(17):
            phi = math.radians(60 + (205 - 60) * k / 16)          # from the front hairline, over the crown, to the nape
            direction = Vector((0, -math.cos(phi), math.sin(phi))); centre = Vector((x0 * w, 0.006, 0.185))
            lo, hi = 0.0, 0.2
            for _ in range(24):
                mid = (lo + hi) / 2; q = centre + direction * mid
                rx, ry, oy = profile(q.z)
                if q.z < 0.316 and (q.x / (rx * w)) ** 2 + ((q.y - oy) / ry) ** 2 < 1: lo = mid
                else: hi = mid
            path.append(centre + direction * (lo + 0.0015))
        rows.append(tube("Row%d" % i, head, hair, path, 0.0078))
    for i, x0 in enumerate((-0.05, -0.017, 0.017, 0.05)):
        rows.append(tube("Tail%d" % i, head, hair, [Vector((x0 * w, 0.092, 0.17)), Vector((x0 * 1.15 * w, 0.112, 0.11)), Vector((x0 * 1.2 * w, 0.108, 0.04)), Vector((x0 * 1.2 * w, 0.10, -0.015))], 0.012))
    join("Hair_Braids", rows)

    if fem: return
    # ---- beards ----
    front = [math.radians(270 + d) for d in range(-92, 93, 8)]
    jaw_top = lambda t: keyed([(0, 0.101), (14, 0.103), (24, 0.128), (45, 0.140), (70, 0.160), (92, 0.190)], from_front(t))
    jaw_low = lambda t: keyed([(0, 0.070), (60, 0.088), (80, 0.120), (92, 0.160)], from_front(t))
    shell("Beard_Stubble", head, stubble, w, front, jaw_low, jaw_top, lambda t, z, x: 0.0012, rings=8, closed=False)
    shell("Beard_Full", head, hair, w, front, jaw_low, jaw_top, lambda t, z, x: 0.009 + 0.012 * smooth(0.11, 0.075, z), rings=8, closed=False)
    chin = [math.radians(270 + d) for d in range(-24, 25, 6)]
    shell("Beard_Goatee", head, hair, w, chin, lambda t: 0.070, lambda t: keyed([(0, 0.100), (18, 0.104), (24, 0.090)], from_front(t)), lambda t, z, x: 0.012, rings=6, closed=False)
    stache = [shape("StacheL", head, "sphere", (0.0165, 0.0065, 0.0042), (0.0125, -0.1005, 0.1258), hair, 10), shape("StacheR", head, "sphere", (0.0165, 0.0065, 0.0042), (-0.0125, -0.1005, 0.1258), hair, 10)]
    join("Beard_Mustache", stache)

def build(gender="M", clear_first=True):
    if clear_first: clear()
    fem = gender == "F"
    skin = mat("Skin", (0.78, 0.55, 0.42)); trunks = mat("Trunks", (0.8, 0.1, 0.1)); gloves = mat("Gloves", (0.8, 0.1, 0.1), 0.35)
    dark = mat("Dark", (0.05, 0.04, 0.04), 0.8); shoe = mat("Shoes", (0.9, 0.9, 0.9), 0.6)
    mats = {"Dark": dark, "Hair": mat("Hair", (0.09, 0.05, 0.03), 0.7), "Lips": mat("Lips", (0.62, 0.3, 0.28), 0.4), "EyeW": mat("EyeW", (0.86, 0.85, 0.83), 0.3),
            "Iris": mat("Iris", (0.16, 0.09, 0.05), 0.3), "Stubble": mat("Stubble", (0.42, 0.3, 0.24), 0.8)}
    w = 0.93 if fem else 1.0
    root = joint("Root", None, (0, 0, 0))
    hips = joint("Hips", root, (0, 0, 0.95))
    hw = 1.06 if fem else 1.0
    loft("Pelvis", hips, [(-0.09, 0.11 * hw, 0.085), (-0.04, 0.165 * hw, 0.118), (0.03, 0.172 * hw, 0.122), (0.11, 0.15, 0.105)], trunks)
    loft("Waistband", hips, [(0.085, 0.157, 0.112), (0.125, 0.152, 0.108)], shoe)
    spine = joint("Spine", hips, (0, 0, 0.1))
    chest = [(-0.02, 0.15, 0.102), (0.07, 0.125, 0.09), (0.17, 0.138, 0.098), (0.29, 0.17, 0.13, -0.012), (0.37, 0.188, 0.135, -0.012), (0.45, 0.195, 0.108), (0.50, 0.15, 0.085), (0.545, 0.065, 0.06)] if fem else \
            [(-0.02, 0.155, 0.105), (0.07, 0.142, 0.098), (0.17, 0.158, 0.105), (0.28, 0.19, 0.128, -0.008), (0.37, 0.222, 0.138, -0.012), (0.45, 0.228, 0.118), (0.50, 0.17, 0.095), (0.545, 0.07, 0.065)]
    loft("Torso", spine, chest, skin, 20)
    if fem:
        loft("Top", spine, [(0.245, 0.166, 0.128, -0.008), (0.29, 0.176, 0.137, -0.012), (0.37, 0.194, 0.141, -0.012), (0.44, 0.198, 0.116), (0.47, 0.182, 0.106)], trunks, 20)
    head = joint("Head", spine, (0, 0, 0.535))
    nw = 0.98 if fem else 1.27
    loft("Neck", head, [(-0.05, 0.074 * nw, 0.066 * nw), (0.02, 0.060 * nw, 0.060 * nw), (0.10, 0.056 * nw, 0.057 * nw)], skin, 14)
    loft("Traps", spine, [(0.42, 0.175 * w, 0.088), (0.49, 0.13 * w, 0.08), (0.545, 0.082 * nw, 0.067), (0.585, 0.057 * nw, 0.055)], skin, 20)
    face(head, fem, 0.94 if fem else 1.0, skin, mats)
    J = {"Root": root, "Hips": hips, "Spine": spine, "Head": head}
    arm = 0.95 if fem else 1.15
    for side, sx in (("L", 1), ("R", -1)):
        ua = joint("UpperArm" + side, spine, (sx * 0.215 * w, 0, 0.45))
        shape("Shoulder" + side, ua, "sphere", (0.07 * arm, 0.068 * arm, 0.09 * arm), (-sx * 0.006, 0, -0.025), skin, 14)
        loft("Bicep" + side, ua, [(0.0, 0.06 * arm, 0.06 * arm), (-0.09, 0.058 * arm, 0.064 * arm), (-0.16, 0.05 * arm, 0.055 * arm), (-0.29, 0.038 * arm, 0.04 * arm)], skin, 12)
        fa = joint("Forearm" + side, ua, (0, 0, -0.28))
        loft("Fore" + side, fa, [(0.012, 0.04 * arm, 0.042 * arm), (-0.07, 0.05 * arm, 0.052 * arm), (-0.18, 0.036 * arm, 0.038 * arm), (-0.25, 0.03 * arm, 0.032 * arm)], skin, 12)
        gl = joint("Glove" + side, fa, (0, 0, -0.26))
        shape("GloveMesh" + side, gl, "sphere", (0.088, 0.1, 0.11), (0, -0.006, -0.085), gloves, 18)
        shape("GloveMeshThumb" + side, gl, "sphere", (0.038, 0.042, 0.066), (-sx * 0.068, -0.045, -0.07), gloves, 12)
        loft("Cuff" + side, gl, [(0.045, 0.043, 0.045), (0.035, 0.052, 0.055), (-0.02, 0.056, 0.06)], gloves, 14)
        shape("CuffTape" + side, gl, "cyl", (0.058, 0.062, 0.008), (0, 0, 0.012), shoe, 14)
        th = joint("Thigh" + side, hips, (sx * 0.095 * w, 0, -0.02))
        loft("ThighMesh" + side, th, [(0.02, 0.082, 0.088), (-0.12, 0.08, 0.088), (-0.3, 0.062, 0.066), (-0.46, 0.05, 0.052)], skin, 14)
        loft("Short" + side, th, [(0.04, 0.09, 0.1), (-0.1, 0.095, 0.102), (-0.23, 0.092, 0.097)], trunks, 14)
        loft("Hem" + side, th, [(-0.212, 0.0945, 0.0995), (-0.238, 0.094, 0.099)], shoe, 14)
        sh = joint("Shin" + side, th, (0, 0, -0.45))
        loft("ShinMesh" + side, sh, [(0.01, 0.05, 0.053), (-0.12, 0.056, 0.066, 0.012), (-0.28, 0.04, 0.043), (-0.44, 0.033, 0.035)], skin, 12)
        loft("Boot" + side, sh, [(-0.29, 0.046, 0.05), (-0.36, 0.043, 0.047), (-0.46, 0.047, 0.055, -0.005)], shoe, 12)
        ft = joint("Foot" + side, sh, (0, 0, -0.44))
        shape("Shoe" + side, ft, "sphere", (0.055, 0.125, 0.048), (0, -0.045, 0.005), shoe, 14)
        shape("Sole" + side, ft, "cube", (0.048, 0.1, 0.01), (0, -0.045, -0.035), dark)
        J.update({"UpperArm" + side: ua, "Forearm" + side: fa, "Glove" + side: gl, "Thigh" + side: th, "Shin" + side: sh, "Foot" + side: ft})
    return J

def export(path):
    bpy.ops.export_scene.fbx(filepath=path, use_selection=False, object_types={'EMPTY', 'MESH'}, bake_anim=False,
        add_leaf_bones=False, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', apply_unit_scale=True, global_scale=1.0)

# Headless: Blender -b -P boxer_model.py  -> writes Boxer_M/F.fbx into the game, plus preview renders when PREVIEW is set
if __name__ == "__main__":
    import os
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(here, "../../game/Assets/Resources/Boxers")
    for g in "FM":
        build(g)
        export(os.path.join(out, "Boxer_%s.fbx" % g))
    preview = os.environ.get("PREVIEW")
    if preview:
        clear()
        combos = {"M": [("Buzz", []), ("Short", ["Stubble"]), ("Fade", ["Goatee", "Mustache"]), ("Afro", ["Full", "Mustache"]), ("Mohawk", ["Mustache"]), ("Braids", ["Stubble"]), (None, ["Full", "Mustache"])],
                  "F": [("Short", []), ("Braids", []), ("Long", []), ("Bun", []), ("Pony", []), ("Afro", []), ("Fade", [])]}
        for row, g in enumerate("MF"):
            for i, (hair, beard) in enumerate(combos[g]):
                before = set(bpy.data.objects)
                J = build(g, clear_first=False)
                J["Root"].location = (i * 0.36 - 1.08, 0, -row * 0.82)
                for o in set(bpy.data.objects) - before:
                    base = o.name.split(".")[0]
                    if base.startswith("Hair_"): o.hide_render = base != "Hair_%s" % hair
                    elif base.startswith("Beard_"): o.hide_render = base[6:] not in beard
                    elif o.type == "MESH" and o.parent and not o.parent.name.startswith(("Head",)) and base != "Torso": o.hide_render = True
        sc = bpy.context.scene; sc.render.engine = "BLENDER_WORKBENCH"
        sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "MATERIAL"
        cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.55
        sc.render.resolution_x = 1680; sc.render.resolution_y = 1100
        for n, a in (("front", 0.0), ("q", math.radians(35))):
            cam.location = (4 * math.sin(a), -4 * math.cos(a), 1.1); cam.rotation_euler = (math.radians(90), 0, a)
            sc.render.filepath = os.path.join(preview, "faces_%s.png" % n)
            bpy.ops.render.render(write_still=True)
