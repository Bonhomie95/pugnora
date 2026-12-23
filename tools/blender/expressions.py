"""Bake MPFB face targets and cavity shading into a PHM2 model. Distances in metres."""
import gzip
import math
import struct
from mathutils import Vector
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree


def surface(verts, faces):
    tree = BVHTree.FromPolygons([v.p for v in verts], [[verts.index_of[v] for v, _ in f] for f in faces])
    # A cosine-weighted hemisphere around each rest normal. Limit the ray length so a
    # hanging arm doesn't permanently shadow the side of the torso when it comes up.
    count = 48
    rays = []
    for i in range(count):
        a, r = i * 2.39996323, math.sqrt((i + 0.5) / count)
        rays.append(Vector((math.cos(a) * r, math.sin(a) * r, math.sqrt(1 - r*r))))
    shade = {}
    for v in verts:
        normal = v.n
        rot = Vector((0, 0, 1)).rotation_difference(normal)
        start = v.p + normal * 0.00045
        radius = 0.043 if v.dom == "Head" else 0.09
        shadow = 0
        for ray in rays:
            dist = tree.ray_cast(start, rot @ ray, radius)[3]
            if dist is not None:
                shadow += 1 - dist / radius
        shade[v] = round(255 * (1 - min(0.88, shadow / count)))
    return shade


def bind(full, verts, faces, place, race, targets, scale):
    # The mask removes helper vertices. Match positions before using original MPFB indices.
    tree = KDTree(len(full))
    for i, p in enumerate(full):
        tree.insert(place(p), i)
    tree.balance()
    head = {v: tree.find(v.p)[1] for v in verts if v.dom == "Head"}
    nearby = KDTree(len(head))
    for v, i in head.items():
        nearby.insert(v.p, i)
    nearby.balance()
    units = "expression/units/" + race + "/"
    def both(part, move):
        return {units + part + "-" + s + "-" + move: 1 for s in ("left", "right")}
    recipes = {
        "Blink": {**both("eye", "closure"), **{k: -0.15 for k in both("eye", "slit")}},
        "Breath": {units + "mouth-open": 1},
        "Sip": {units + "mouth-pursing": 0.65, units + "mouth-protusion": 0.35},
        "Strain": {**both("eyebrows", "down"), units + "nose-compression": 0.4, units + "mouth-compression": 0.4},
        "Face1": {"nose/nose-curve-convex": 0.65, "chin/chin-height-incr": 0.5, "chin/chin-width-decr": 0.45},
        "Face2": {"chin/chin-width-incr": 0.8, "nose/nose-scale-horiz-incr": 0.42, "chin/chin-cleft-incr": 0.48},
        "Face3": {"nose/nose-point-up": 0.47, "nose/nose-scale-depth-decr": 0.43, "chin/chin-triangle": 0.5},
        "Face4": {"chin/chin-prominent-incr": 0.67, "nose/nose-hump-incr": 0.52, "nose/nose-point-down": 0.48}
    }
    for name, amount in (("Face1", 0.5), ("Face2", 0.3), ("Face3", 0.55), ("Face4", -0.55)):
        for side in "lr":
            recipes[name]["cheek/" + side + "-cheek-bones-incr"] = amount
    morphs = {}
    for name, recipe in recipes.items():
        shifts = {}
        for path, weight in recipe.items():
            with gzip.open(targets + "/" + path + ".target.gz", "rt") as src:
                for line in src:
                    if not line.strip() or line.startswith("#"):
                        continue
                    index, x, y, z = line.split()
                    delta = Vector((-float(x), float(y), float(z))) * (scale * weight)
                    key = int(index)
                    shifts[key] = shifts.get(key, Vector()) + delta
        morphs[name] = shifts
    return surface(verts, faces), head, nearby, morphs


def write(f, mesh, verts, binding):
    shade, head, nearby, morphs, hands = binding
    if mesh.material == "Skin":
        f.write(bytes(shade.get(v, 255) for v, _ in verts))
    if mesh.name == "Arms" and hands:
        f.write(struct.pack("<B", len(hands)))
        for name, offsets in hands.items():
            records = [struct.pack("<H3h", j, *(round(c * 100000) for c in offsets[v])) for j, (v, _) in enumerate(verts) if v in offsets]
            assert records
            f.write(struct.pack("<B", len(name)) + name.encode() + struct.pack("<H", len(records)) + b"".join(records))
        return
    if mesh.name not in ("Body", "Lashes", "Brows") and not mesh.name.startswith("Beard_"):
        f.write(b"\0")
        return
    # Eyelashes, brows and facial hair follow the skin instead of hovering over it.
    mappings = []
    for v, _ in verts:
        if v in head:
            mappings.append([(head[v], 1)])
        elif mesh.name == "Body":
            mappings.append([])
        else:
            near = [(i, 1 / max(0.0001, dist)**2) for _, i, dist in nearby.find_n(v.p, 3)]
            total = sum(w for _, w in near)
            mappings.append([(i, w/total) for i, w in near])
    frames = []
    for name, shifts in morphs.items():
        changed = []
        for j, links in enumerate(mappings):
            p = sum((shifts[i] * w for i, w in links if i in shifts), Vector())
            if p.length > 0.00004:
                changed.append(struct.pack("<H3h", j, *(round(c * 100000) for c in p)))
        if changed:
            frames.append(struct.pack("<B", len(name)) + name.encode() + struct.pack("<H", len(changed)) + b"".join(changed))
    f.write(struct.pack("<B", len(frames)) + b"".join(frames))


def fingers(body, rig, verts, original, place):
    """Curl the finger chains around the palm. Each finger gets its own target,
    so coaches can grip props and the referee can show numbers with either hand."""
    from mathutils import Matrix
    groups = {g.index: g.name for g in body.vertex_groups}
    frames = {}
    for side, sign in (("l", 1), ("r", -1)):
        for number, digit in enumerate(("index", "middle", "ring", "pinky", "thumb")):
            transforms = {}
            m = Matrix.Identity(4)
            for k, angle in enumerate((52, 66, 38) if number < 4 else (24, 26, 22)):
                key = f"{digit}_0{k+1}_{side}"
                pivot = place(rig.matrix_world @ rig.pose.bones[key].head)
                axis = Vector((0, sign, 0)) if number < 4 else Vector((1, 0, 0))
                m = m @ Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(angle), 4, axis) @ Matrix.Translation(-pivot)
                transforms[key] = m
            offsets = {}
            for v, src in zip(verts, original):
                if v.dom != "Glove" + side.upper():
                    continue
                d = Vector()
                for g in src.groups:
                    if groups[g.group] in transforms:
                        d += (transforms[groups[g.group]] @ v.p - v.p) * g.weight
                if d.length > .00004:
                    offsets[v] = Vector((-d.x, d.z, -d.y))
            frames["Curl" + side.upper() + str(number)] = offsets
    return frames
