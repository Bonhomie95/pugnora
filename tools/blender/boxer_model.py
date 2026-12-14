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

def build(gender="M"):
    clear()
    fem = gender == "F"
    skin = mat("Skin", (0.78, 0.55, 0.42)); trunks = mat("Trunks", (0.8, 0.1, 0.1)); gloves = mat("Gloves", (0.8, 0.1, 0.1), 0.35)
    dark = mat("Dark", (0.05, 0.04, 0.04), 0.8); shoe = mat("Shoes", (0.9, 0.9, 0.9), 0.6)
    w = 0.92 if fem else 1.0
    root = joint("Root", None, (0, 0, 0))
    hips = joint("Hips", root, (0, 0, 0.95))
    shape("Pelvis", hips, "sphere", (0.2 * w, 0.14, 0.13), (0, 0, 0.02), trunks)
    spine = joint("Spine", hips, (0, 0, 0.1))
    shape("Torso", spine, "sphere", (0.21 * w, 0.13, 0.3), (0, 0, 0.26), skin)
    shape("Waist", spine, "cyl", (0.17 * w, 0.11, 0.08), (0, 0, 0.0), skin, 14)
    head = joint("Head", spine, (0, 0, 0.56))
    shape("Neck", head, "cyl", (0.06, 0.06, 0.05), (0, 0, 0.02), skin, 10)
    shape("Skull", head, "sphere", (0.115 * w, 0.125, 0.14), (0, 0, 0.17), skin)
    shape("Hair", head, "sphere", (0.12 * w, 0.13, 0.1), (0, 0.015, 0.23), dark)
    shape("EyeL", head, "sphere", (0.018, 0.012, 0.018), (0.05, -0.115, 0.19), dark, 8)
    shape("EyeR", head, "sphere", (0.018, 0.012, 0.018), (-0.05, -0.115, 0.19), dark, 8)
    shape("Nose", head, "cone", (0.02, 0.02, 0.03), (0, -0.125, 0.15), skin, 8)
    if fem: shape("Ponytail", head, "cone", (0.045, 0.045, 0.16), (0, 0.15, 0.17), dark, 8).rotation_euler = (math.radians(-35), 0, 0)
    J = {"Root": root, "Hips": hips, "Spine": spine, "Head": head}
    for side, sx in (("L", 1), ("R", -1)):
        ua = joint("UpperArm" + side, spine, (sx * 0.215 * w, 0, 0.45))
        shape("Shoulder" + side, ua, "sphere", (0.065, 0.065, 0.065), (0, 0, 0), skin, 10)
        shape("Bicep" + side, ua, "cyl", (0.052, 0.052, 0.14), (0, 0, -0.14), skin, 10)
        fa = joint("Forearm" + side, ua, (0, 0, -0.28))
        shape("Fore" + side, fa, "cyl", (0.045, 0.045, 0.125), (0, 0, -0.12), skin, 10)
        gl = joint("Glove" + side, fa, (0, 0, -0.26))
        shape("GloveMesh" + side, gl, "sphere", (0.105, 0.115, 0.115), (0, 0, -0.07), gloves, 14)
        shape("Cuff" + side, gl, "cyl", (0.065, 0.065, 0.03), (0, 0, 0.0), trunks, 10)
        th = joint("Thigh" + side, hips, (sx * 0.095 * w, 0, -0.02))
        shape("ThighMesh" + side, th, "cyl", (0.075 * w, 0.075, 0.22), (0, 0, -0.22), skin, 12)
        shape("Short" + side, th, "cyl", (0.085 * w, 0.085, 0.1), (0, 0, -0.08), trunks, 12)
        sh = joint("Shin" + side, th, (0, 0, -0.45))
        shape("ShinMesh" + side, sh, "cyl", (0.055, 0.055, 0.22), (0, 0, -0.22), skin, 12)
        ft = joint("Foot" + side, sh, (0, 0, -0.44))
        shape("Shoe" + side, ft, "cube", (0.055, 0.12, 0.04), (0, -0.05, 0.0), shoe)
        J.update({"UpperArm" + side: ua, "Forearm" + side: fa, "Glove" + side: gl, "Thigh" + side: th, "Shin" + side: sh, "Foot" + side: ft})
    for o in bpy.data.objects:
        if o.type == 'MESH':
            for p in o.data.polygons: p.use_smooth = True
    return J

J = build("M")
print("built", len(bpy.data.objects))
