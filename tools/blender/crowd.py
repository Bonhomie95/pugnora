"""Ringside spectators: MakeHuman (MPFB) people, dressed, posed (seated, clapping, cheering on their feet) and cut down
to a few hundred triangles, with colour and soft shading baked into the vertices -> game/Assets/Resources/Crowd/people.bytes

Usage: Blender -b --factory-startup -P tools/blender/crowd.py [-- preview_dir]
Needs the MPFB add-on with its CC0 asset pack. Coordinates in the file are Unity's (faces +Z, feet at y = 0).

Colour byte 4 is the region (skin, shirt, trousers, hair, shoes, eyes). Skin and eyes keep their own colour; the rest
store brightness around 128, so the game can dress each spectator in any colour.
"""
import bpy, glob, math, os, random, struct, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import human_boxer as hb
from human_boxer import DATA, point
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService

OUT = os.path.join(hb.HERE, "../../game/Assets/Resources/Crowd")
SKIN, SHIRT, TROUSERS, HAIR, SHOES, EYES = range(6)
POSES = ("sit", "clap", "cheer")
BUDGET = ({SKIN: 520, SHIRT: 520, HAIR: 170, EYES: 24}, {SKIN: 230, SHIRT: 240, HAIR: 70, EYES: 0})   # triangles, near and far

# gender, race, age, height, weight, skin, outfit, hair
PEOPLE = (
    ("M", "caucasian", 0.45, 1.79, 0.55, "middleage_caucasian_male", "male_casualsuit01", "short01"),
    ("M", "african", 0.60, 1.80, 0.65, "middleage_african_male", "male_casualsuit02", "short03"),
    ("M", "asian", 0.42, 1.73, 0.45, "young_asian_male", "male_casualsuit03", "short02"),
    ("M", "caucasian", 0.85, 1.74, 0.72, "old_caucasian_male", "male_elegantsuit01", "short04"),
    ("M", "african", 0.40, 1.77, 0.50, "young_african_male", "male_casualsuit04", "afro01"),
    ("M", "caucasian", 0.62, 1.83, 0.80, "middleage_caucasian_male", "male_casualsuit05", None),
    ("F", "caucasian", 0.45, 1.66, 0.50, "middleage_caucasian_female", "female_casualsuit01", "ponytail01"),
    ("F", "african", 0.45, 1.68, 0.60, "young_african_female", "female_sportsuit01", "braid01"),
    ("F", "asian", 0.55, 1.61, 0.45, "middleage_asian_female", "female_elegantsuit01", "bob01"),
    ("F", "caucasian", 0.65, 1.65, 0.65, "middleage_caucasian_female", "female_casualsuit02", "long01"),
)


def pixels(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    return px.reshape(h, w, 4)


def sample(px, u, v):
    h, w = px.shape[:2]
    return px[min(int(v % 1.0 * h), h - 1), min(int(u % 1.0 * w), w - 1)]


def create(spec):
    gender, race, age, height, weight, skin, suit, hair = spec
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    m = TargetService.get_default_macro_info_dict()
    m.update(gender=1.0 if gender == "M" else 0.0, age=age, muscle=0.45, weight=weight)
    m["race"] = {"asian": 0.0, "caucasian": 0.0, "african": 0.0, race: 1.0}
    body = HumanService.create_human(macro_detail_dict=m)
    rig = HumanService.add_builtin_rig(body, "game_engine")

    def wear(path, kind):
        return HumanService.add_mhclo_asset(path, body, asset_type=kind, subdiv_levels=0, material_type="MAKESKIN")

    skin_tex = glob.glob(f"{DATA}/skins/{skin}/*diffuse*.png")[0]
    parts = [(body, pixels(skin_tex), SKIN),
             (wear(f"{DATA}/clothes/{suit}/{suit}.mhclo", "Clothes"), pixels(f"{DATA}/clothes/{suit}/{suit}_diffuse.png"), SHIRT),
             (wear(f"{DATA}/eyes/low-poly/low-poly.mhclo", "Eyes"), pixels(f"{DATA}/eyes/materials/brown_eye.png"), EYES)]
    if hair:
        parts.append((wear(f"{DATA}/hair/{hair}/{hair}.mhclo", "Hair"), pixels(glob.glob(f"{DATA}/hair/{hair}/*diffuse*.png")[0]), HAIR))
    bpy.context.view_layer.update()
    return rig, parts


def evaluated(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    return bpy.data.meshes.new_from_object(obj.evaluated_get(dg), depsgraph=dg)


def pose(rig, kind):
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()
    for s, sx in (("l", 1), ("r", -1)):
        foot = (rig.pose.bones[f"ball_{s}"].head - rig.pose.bones[f"foot_{s}"].head).copy()
        seated = kind != "cheer"
        point(rig, f"thigh_{s}", f"calf_{s}", Vector((sx * 0.14, -1.0, -0.02) if seated else (sx * 0.07, 0.0, -1.0)))
        point(rig, f"calf_{s}", f"foot_{s}", Vector((sx * 0.02, 0.06, -1.0) if seated else (0.0, 0.0, -1.0)))
        point(rig, f"foot_{s}", f"ball_{s}", foot)
        upper, fore = {"sit": ((sx * 0.20, -0.22, -0.95), (-sx * 0.22, -0.92, -0.30)),
                       "clap": ((sx * 0.16, -0.40, -0.90), (-sx * 0.60, -0.62, 0.50)),
                       "cheer": ((sx * 0.55, -0.10, 0.83), (sx * 0.12, -0.12, 0.99))}[kind]
        point(rig, f"upperarm_{s}", f"lowerarm_{s}", Vector(upper))
        point(rig, f"lowerarm_{s}", f"hand_{s}", Vector(fore))


def regions(rig, parts):
    """Which region each vertex belongs to, read in the standing rest pose where height tells shirt from trousers."""
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()
    waist = (rig.matrix_world @ rig.pose.bones["thigh_l"].head).z + 0.09
    ankle = (rig.matrix_world @ rig.pose.bones["foot_l"].head).z + 0.035
    out = []
    for obj, _, kind in parts:
        me = evaluated(obj)
        z = [(obj.matrix_world @ v.co).z for v in me.vertices]
        if kind == SHIRT:
            out.append([SHOES if h < ankle else TROUSERS if h < waist else SHIRT for h in z])
        elif kind == SKIN:
            out.append([SHOES if h < ankle else SKIN for h in z])
        else:
            out.append([kind] * len(z))
        bpy.data.meshes.remove(me)
    return out


def coloured(obj, texture, region, kind):
    """The posed piece with its texture colour and region on each vertex, ready to be thinned."""
    me = evaluated(obj)
    me.transform(obj.matrix_world)
    uv = me.uv_layers.active.uv
    total = np.zeros((len(me.vertices), 4), np.float32)
    count = np.zeros(len(me.vertices), np.float32)
    for loop in me.loops:
        total[loop.vertex_index] += sample(texture, *uv[loop.index].vector)
        count[loop.vertex_index] += 1
    colour = total / np.maximum(count, 1)[:, None]
    attr = me.color_attributes.new("bake", "FLOAT_COLOR", "POINT")
    for i in range(len(me.vertices)):
        attr.data[i].color = (*colour[i][:3], 1.0)
    for slot in range(6):
        if len(me.materials) <= slot:
            me.materials.append(None)
    thrown = []
    for p in me.polygons:
        votes = [region[i] for i in p.vertices]
        p.material_index = max(set(votes), key=votes.count)
        if kind == HAIR:          # strand cards: drop the see-through ones
            alpha = sum(sample(texture, *uv[i].vector)[3] for i in p.loop_indices) / len(p.loop_indices)
            if alpha < 0.25:
                thrown.append(p.index)
    if thrown:
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in thrown], context="FACES")
        bm.to_mesh(me)
        bm.free()
    return me


def thinned(me, target):
    """Collapse-decimate to about the target triangle count; returns (points, normals, colours, regions, triangles)."""
    obj = bpy.data.objects.new("thin", me.copy())
    bpy.context.collection.objects.link(obj)
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    mod = obj.modifiers.new("decimate", "DECIMATE")
    mod.ratio = min(1.0, target / max(tris, 1))
    out = evaluated(obj)
    out.calc_loop_triangles()
    colour = out.color_attributes["bake"].data
    keys, pts, nor, col, reg, idx = {}, [], [], [], [], []
    for t in out.loop_triangles:
        region = out.polygons[t.polygon_index].material_index
        for i in t.vertices:
            k = (i, region)
            if k not in keys:
                keys[k] = len(pts)
                pts.append(out.vertices[i].co.copy())
                nor.append(Vector(out.vertex_normals[i].vector))
                col.append(list(colour[i].color)[:3])
                reg.append(region)
            idx.append(keys[k])
    bpy.data.objects.remove(obj)
    bpy.data.meshes.remove(out)
    return pts, nor, col, reg, idx


def occlusion(pts, nor, tris, rays=28, reach=0.28):
    """How open each vertex is to the light: folds, armpits and the underside of chins go darker."""
    bvh = BVHTree.FromPolygons(pts, [tris[i:i + 3] for i in range(0, len(tris), 3)])
    rnd = random.Random(1)
    dirs = []
    while len(dirs) < rays:
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))
        if 0.05 < d.length <= 1:
            dirs.append(d.normalized())
    open_ = []
    for p, n in zip(pts, nor):
        hit = 0
        for d in dirs:
            if d.dot(n) < 0:
                d = -d
            if bvh.ray_cast(p + n * 0.004, d, reach)[0] is not None:
                hit += 1
        open_.append(1.0 - 0.62 * hit / rays)
    return open_


def build(spec):
    rig, parts = create(spec)
    where = regions(rig, parts)
    meshes = {}
    for kind in POSES:
        pose(rig, kind)
        posed = [(coloured(obj, tex, where[i], part), part) for i, (obj, tex, part) in enumerate(parts)]
        floor = min(v.co.z for me, _ in posed for v in me.vertices)
        seat = (rig.matrix_world @ rig.pose.bones["thigh_l"].head).y
        shift = Vector((0, -seat, -floor))
        for me, _ in posed:
            me.transform(hb.Matrix.Translation(shift))
        for lod, budget in enumerate(BUDGET):
            pts, nor, col, reg, idx = [], [], [], [], []
            for me, part in posed:
                if budget[part] == 0:
                    continue
                p, n, c, r, t = thinned(me, budget[part])
                idx += [i + len(pts) for i in t]
                pts += p
                nor += n
                col += c
                reg += r
            meshes[(kind, lod)] = [pts, nor, col, reg, idx]
        for me, _ in posed:
            bpy.data.meshes.remove(me)

    # brightness around each region's own average, so the game can recolour it; skin and eyes keep their colour
    mean = {}
    pts, nor, col, reg, idx = meshes[("sit", 0)]
    for region in range(6):
        lum = [0.3 * c[0] + 0.6 * c[1] + 0.1 * c[2] for c, r in zip(col, reg) if r == region]
        mean[region] = max(sum(lum) / len(lum), 0.02) if lum else 1.0
    for m in meshes.values():
        pts, nor, col, reg, idx = m
        ao = occlusion(pts, nor, idx)
        rgba = np.zeros((len(pts), 4), np.uint8)
        for i, (c, r) in enumerate(zip(col, reg)):
            if r in (SKIN, EYES):
                rgb = np.array(c) * ao[i]
            else:
                lum = 0.3 * c[0] + 0.6 * c[1] + 0.1 * c[2]
                rgb = np.full(3, 0.5 * min(max(lum / mean[r], 0.4), 1.9) * ao[i])
            rgba[i] = (*np.clip(rgb * 255, 0, 255).astype(np.uint8), r)
        m[2] = rgba
    return meshes


def write(path, people):
    with open(path, "wb") as f:
        f.write(b"PCR1" + struct.pack("<B", len(people)))
        for female, meshes in people:
            f.write(struct.pack("<B", female))
            for kind in POSES:
                for lod in range(len(BUDGET)):
                    pts, nor, col, reg, idx = meshes[(kind, lod)]
                    assert len(pts) < 65536
                    f.write(struct.pack("<H", len(pts)))
                    f.write(np.array([hb.unity(p) for p in pts], np.float32).__mul__(1000).round().astype("<i2").tobytes())
                    f.write(np.array([hb.unity(n) for n in nor], np.float32).__mul__(127).round().astype(np.int8).tobytes())
                    f.write(col.tobytes())
                    flipped = np.array(idx, "<u2").reshape(-1, 3)[:, [0, 2, 1]]      # the axes are mirrored
                    f.write(struct.pack("<I", flipped.size) + flipped.tobytes())


def preview(people, folder):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    tint = {SHIRT: (0.45, 0.1, 0.1), TROUSERS: (0.08, 0.1, 0.18), HAIR: (0.12, 0.08, 0.05), SHOES: (0.05, 0.05, 0.05)}
    for row, (kind, lod) in enumerate((("sit", 0), ("clap", 0), ("cheer", 0), ("sit", 1))):
        for n, (_, meshes) in enumerate(people):
            pts, nor, col, reg, idx = meshes[(kind, lod)]
            me = bpy.data.meshes.new("p")
            me.from_pydata(pts, [], [idx[i:i + 3] for i in range(0, len(idx), 3)])
            for p in me.polygons:
                p.use_smooth = True
            attr = me.color_attributes.new("c", "FLOAT_COLOR", "POINT")
            for i, c in enumerate(col):
                rgb = [c[0] / 255, c[1] / 255, c[2] / 255]
                if c[3] in tint:
                    rgb = [min(1.0, t * c[0] / 128) for t in tint[c[3]]]
                attr.data[i].color = (*[x ** 2.2 for x in rgb], 1.0)
            o = bpy.data.objects.new("p", me)
            bpy.context.collection.objects.link(o)
            o.location = (n * 0.8, 0, -row * 2.3)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light, sc.display.shading.color_type = "STUDIO", "VERTEX"
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type, cam.data.ortho_scale = "ORTHO", 9.6
    sc.render.resolution_x, sc.render.resolution_y = 1700, 1900
    for name, a in (("front", 0.0), ("quarter", math.radians(35))):
        centre = Vector((0.8 * (len(people) - 1) / 2, 0, -2.6))
        cam.location = centre + Vector((8 * math.sin(a), -8 * math.cos(a), 0))
        cam.rotation_euler = (math.radians(90), 0, a)
        sc.render.filepath = os.path.join(folder, f"crowd_{name}.png")
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    folder = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
    only = int(os.environ.get("ONLY", "-1"))
    people = []
    for i, spec in enumerate(PEOPLE):
        if only >= 0 and i != only:
            continue
        meshes = build(spec)
        people.append((spec[0] == "F", meshes))
        print("CROWD", i, spec[6], " ".join(f"{k}{l}:{len(m[4]) // 3}t/{len(m[0])}v" for (k, l), m in meshes.items()))
    if only < 0:
        os.makedirs(OUT, exist_ok=True)
        write(os.path.join(OUT, "people.bytes"), people)
    if folder:
        preview(people, folder)
