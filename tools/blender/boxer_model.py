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

def build(gender="M"):
    clear()
    fem = gender == "F"
    skin = mat("Skin", (0.78, 0.55, 0.42)); trunks = mat("Trunks", (0.8, 0.1, 0.1)); gloves = mat("Gloves", (0.8, 0.1, 0.1), 0.35)
    dark = mat("Dark", (0.05, 0.04, 0.04), 0.8); shoe = mat("Shoes", (0.9, 0.9, 0.9), 0.6)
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
    head = joint("Head", spine, (0, 0, 0.56))
    loft("Neck", head, [(-0.05, 0.07 * w, 0.068), (0.02, 0.055 * w, 0.055), (0.08, 0.055 * w, 0.055)], skin, 12)
    shape("Skull", head, "sphere", (0.102 * w, 0.115, 0.128), (0, 0.005, 0.185), skin, 20)
    shape("Jaw", head, "sphere", (0.082 * w, 0.088, 0.062), (0, -0.022, 0.118), skin, 16)
    shape("Hair", head, "sphere", (0.108 * w, 0.12, 0.095), (0, 0.018, 0.238), dark, 20)
    for n, x in (("L", 1), ("R", -1)):
        shape("Ear" + n, head, "sphere", (0.015, 0.025, 0.034), (x * 0.103 * w, 0.01, 0.175), skin, 8)
        shape("Eye" + n, head, "sphere", (0.015, 0.008, 0.01), (x * 0.038, -0.106, 0.186), dark, 8)
        shape("Brow" + n, head, "cube", (0.026, 0.008, 0.006), (x * 0.04, -0.108, 0.212), dark)
    loft("Nose", head, [(0.142, 0.019, 0.014, -0.11), (0.158, 0.015, 0.016, -0.114), (0.195, 0.007, 0.008, -0.106)], skin, 8)
    shape("Mouth", head, "cube", (0.026, 0.006, 0.005), (0, -0.106, 0.112), dark)
    if fem:
        loft("Ponytail", head, [(0.27, 0.035, 0.03, 0.1), (0.21, 0.05, 0.042, 0.155), (0.11, 0.04, 0.035, 0.165), (0.02, 0.014, 0.012, 0.15)], dark, 10)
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

J = build("M")
print("built", len(bpy.data.objects))
# Headless: Blender -b -P boxer_model.py  -> writes Boxer_M/F.fbx into the game, plus a preview render
if __name__ == "__main__":
    import os
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(here, "../../game/Assets/Resources/Boxers")
    for g in "FM":
        build(g)
        export(os.path.join(out, "Boxer_%s.fbx" % g))
        if os.environ.get("PREVIEW"):
            sc = bpy.context.scene; sc.render.engine = "BLENDER_WORKBENCH"
            sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "MATERIAL"
            cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
            cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.1
            sc.render.resolution_x = 700; sc.render.resolution_y = 900
            for n, a in (("front", 0.0), ("q", math.radians(55))):
                cam.location = (4 * math.sin(a), -4 * math.cos(a), 0.95); cam.rotation_euler = (math.radians(90), 0, a)
                sc.render.filepath = os.path.join(os.environ["PREVIEW"], "model_%s_%s.png" % (g, n))
                bpy.ops.render.render(write_still=True)
