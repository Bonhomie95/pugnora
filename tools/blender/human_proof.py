"""First step of the human boxers: renders two MakeHuman (MPFB) characters.
Usage: Blender -b --factory-startup -P tools/blender/human_proof.py -- out.png"""
import bpy, os, sys
from mathutils import Vector

bpy.ops.preferences.addon_enable(module="bl_ext.user_default.mpfb")
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService

D = os.path.expanduser("~/Library/Application Support/Blender/5.2/extensions/.user/user_default/mpfb/data")
OUT = sys.argv[sys.argv.index("--") + 1]
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)


def make(x, race, skin, hair, brow, age):
    m = TargetService.get_default_macro_info_dict()
    m.update(gender=1.0, age=age, muscle=0.92, weight=0.56)
    m["race"] = {"asian": 0.0, "caucasian": 0.0, "african": 0.0, race: 1.0}
    body = HumanService.create_human(macro_detail_dict=m)
    HumanService.set_character_skin(f"{D}/skins/{skin}/{skin}.mhmat", body, skin_type="MAKESKIN")
    for folder, name, kind in (("eyes", "low-poly", "Eyes"), ("eyebrows", brow, "Eyebrows"), ("hair", hair, "Hair")):
        if name is None:
            continue                                   # shaved head
        HumanService.add_mhclo_asset(f"{D}/{folder}/{name}/{name}.mhclo", body, asset_type=kind, material_type="MAKESKIN")
    body.location.x += x
    return body


a = make(-0.31, "african", "young_african_male", None, "eyebrow001", 0.5)
b = make(0.31, "caucasian", "middleage_caucasian_male", "short02", "eyebrow009", 0.55)
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()          # shape keys and masks applied
top = max((o.matrix_world @ v.co).z for o in (a, b) for v in o.evaluated_get(dg).to_mesh().vertices)

scene = bpy.context.scene
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.lens = 85
target = Vector((0, 0, top - 0.26))           # framed from mid-chest up
cam.location = target + Vector((0, -3.1, 0.02))
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam


def light(name, loc, energy, colour, size=1.0):
    l = bpy.data.lights.new(name, "AREA")
    l.energy, l.color, l.size = energy, colour, size
    o = bpy.data.objects.new(name, l)
    scene.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (target - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


light("key", (-1.6, -1.8, top + 0.5), 45, (1.0, 0.94, 0.86))
light("fill", (1.8, -1.6, top - 0.3), 14, (0.82, 0.88, 1.0), 2.0)
light("rim", (1.2, 1.2, top + 0.4), 60, (0.55, 0.7, 1.0), 0.6)

world = scene.world or bpy.data.worlds.new("w")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.012, 0.016, 0.03, 1)

try:
    scene.render.engine = "BLENDER_EEVEE"
except TypeError:
    scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.render.resolution_x, scene.render.resolution_y = 1100, 720
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("RENDERED", OUT)
