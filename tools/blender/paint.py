"""What the boxers' textures carry beyond MakeHuman's skin, painted straight into their UV layout from 3D positions:
muscle definition (a shadow in the albedo and a normal map) and the marks on the kit (stripes, lettering, laces)."""
import numpy as np

SIZE = 1024
SKIN_SIZE = SIZE * 2


def raster(faces, size=SIZE, out=None, tag=None):
    """Texel -> where it is on the body. faces: lists of (vert, uv). Later calls paint over earlier ones."""
    if out is None:
        out = {k: np.zeros((size, size, 3), np.float32) for k in "PNTB"}
        out["E"] = np.zeros((size, size), np.float32)         # each corner's own number (vert.e)
        out["tag"] = np.zeros((size, size), np.int16)          # 0 = nothing there
    for f in faces:
        for i in range(1, len(f) - 1):
            corners = (f[0], f[i], f[i + 1])
            p = np.array([tuple(v.p) for v, _ in corners])
            n = np.array([tuple(v.n) for v, _ in corners])
            uv = np.array([uv for _, uv in corners]) * size - 0.5
            lo = np.maximum(np.floor(uv.min(0)).astype(int) - 1, 0)
            hi = np.minimum(np.ceil(uv.max(0)).astype(int) + 1, size - 1)
            (ax, ay), (bx, by), (cx, cy) = uv
            d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(d) < 1e-9 or (hi < lo).any():
                continue
            xs, ys = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
            w0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
            w1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
            w = np.stack((w0, w1, 1 - w0 - w1), -1)
            inside = (w > -0.02).all(-1)
            if not inside.any():
                continue
            at = (ys[inside], xs[inside])
            out["P"][at] = w[inside] @ p
            out["N"][at] = w[inside] @ n
            out["E"][at] = w[inside] @ np.array([v.e for v, _ in corners])
            e1, e2, d1, d2 = p[1] - p[0], p[2] - p[0], uv[1] - uv[0], uv[2] - uv[0]
            r = d1[0] * d2[1] - d2[0] * d1[1]
            if abs(r) > 1e-9:
                t, b = (e1 * d2[1] - e2 * d1[1]) / r, (e2 * d1[0] - e1 * d2[0]) / r      # metres per texel along u and v
                out["T"][at] = t / (np.linalg.norm(t) or 1)
                out["B"][at] = b / (np.linalg.norm(b) or 1)
            out["tag"][at] = 1 if tag is None else tag
    return out


def spread(img, known, rounds=6):
    """Grow painted texels into the gutter between UV islands, so no seam shows."""
    img, known = img.copy(), known.copy()
    for _ in range(rounds):
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            take = ~known & np.roll(known, step, axis)
            img[take] = np.roll(img, step, axis)[take]
            known |= take
    return img


def ramp(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(d, s):
    return np.exp(-(d / (s * 1.3)) ** 2)          # wide and soft: a drawn line reads as paint, not muscle


def scalp(rgb, above, below, sides):
    """Paint out the hair MakeHuman draws on the head: every hairstyle is its own piece, so under them is skin.
    rgb: SKIN_SIZE x SKIN_SIZE x 3, changed in place. above: faces over the hairline, vert.e = how far over.
    below: faces of the forehead, whose colour the scalp takes. sides: faces where only drawn hair is removed."""
    top, front = raster(above, SKIN_SIZE), raster(below, SKIN_SIZE)
    skin = rgb[front["tag"] > 0].mean(0)
    on = top["tag"] > 0
    rng = np.random.default_rng(3)
    lo = rng.random((SKIN_SIZE // 3, SKIN_SIZE // 3))                                        # pores, so it isn't a flat cap
    x = np.linspace(0, len(lo) - 1.001, SKIN_SIZE); i = x.astype(int); f = x - i          # blended, or they show as squares
    rows = lo[i] * (1 - f)[:, None] + lo[i + 1] * f[:, None]
    coarse = rows[:, i] * (1 - f) + rows[:, i + 1] * f
    share = np.where(on, ramp(-0.002, 0.014, top["E"]), 0.0)
    share, on = spread(share, on, 3), spread(on, on, 3)
    share = np.where(on, share, 0.0)[..., None]
    rgb[...] = rgb * (1 - share) + skin * (0.96 + 0.08 * coarse[..., None]) * share
    on = raster(sides, SKIN_SIZE)["tag"] > 0
    lum = lambda c: c @ np.array([0.3, 0.6, 0.1], np.float32)
    dark = spread(np.where(on, ramp(0.03, 0.17, 1 - lum(rgb) / lum(skin)), 0.0), on, 3)[..., None]
    rgb[...] = rgb * (1 - dark) + skin * dark


def landmarks(verts, joints):
    j = joints
    hips, spine, shoulder = j["Hips"].z, j["Spine"].z, j["UpperArmL"].z
    line = sorted((v.p for v in verts if abs(v.p.x) < 0.006 and v.n.y < -0.3 and hips + 0.03 < v.p.z < spine + 0.16), key=lambda p: p.z)
    dips = [(line[i].y - (line[i - 1].y + line[i + 1].y) / 2, line[i].z) for i in range(1, len(line) - 1)]
    navel = max(dips)[1] if dips else hips + 0.1
    torso = shoulder - hips          # MakeHuman has no nipple bump to find: these are proportions, checked on its chest profile
    L = {"hips": hips, "shoulder": shoulder, "nx": 0.21 * torso, "pec": shoulder - 0.375 * torso, "navel": navel,
         "arm": (np.array(j["UpperArmL"]), np.array(j["ForearmL"]))}
    print("LANDMARKS pec", round(L["nx"], 3), round(L["pec"], 3), "navel", round(navel, 3), "shoulder", round(shoulder, 3), "hips", round(hips, 3))
    return L


def relief(P, N, arm, L, female):
    """Height in metres off the skin, and how much each point lies in a groove (0..1)."""
    x, z = P[..., 0], P[..., 2]
    ax = np.abs(x)
    front, back = ramp(0.2, 0.6, -N[..., 1]), ramp(0.2, 0.6, N[..., 1])
    torso = 1.0 - arm
    nx, pec, n0, shoulder, hips = L["nx"], L["pec"], L["navel"], L["shoulder"], L["hips"]
    h, dark = np.zeros_like(x), np.zeros_like(x)
    soft = 0.45 if female else 1.0

    def groove(where, depth, shade):
        nonlocal h, dark
        h = h - depth * soft * where
        dark = dark + shade * soft * where

    def swell(where, height):
        nonlocal h
        h = h + height * soft * where

    if not female:
        # the line under each chest muscle, curving up to the armpit, and the cleft of the breastbone
        under = np.interp(ax, [0.0, nx * 0.5, nx, nx + 0.045, nx + 0.085], [pec + 0.012, pec - 0.002, pec, pec + 0.022, pec + 0.072])
        across = ramp(0.004, 0.022, ax) * (1 - ramp(nx + 0.065, nx + 0.095, ax))
        groove(bell(z - under, 0.009) * front * torso * across, 0.0065, 1.0)
        swell(bell(z - under - 0.032, 0.022) * front * torso * across, 0.0025)
        groove(bell(x, 0.008) * front * ramp(pec - 0.002, pec + 0.028, z) * (1 - ramp(shoulder - 0.01, shoulder + 0.03, z)), 0.0045, 0.6)

    top = pec - (0.05 if female else 0.022)          # where the stomach muscles begin
    groove(bell(x, 0.0065) * front * ramp(n0 - 0.035, n0, z) * (1 - ramp(top, top + 0.03, z)), 0.004, 0.85)
    edge = np.interp(z, [n0 - 0.07, n0, top], [0.052, 0.074, 0.068])
    groove(bell(ax - edge, 0.009) * front * torso * ramp(n0 - 0.075, n0 - 0.035, z) * (1 - ramp(top, top + 0.04, z)), 0.0035, 0.65)
    for k in (0.03, 0.40, 0.74):          # three bands across, and the blocks that swell between them
        zk = n0 + (top - n0) * k
        groove(bell(z - zk - 1.6 * x * x, 0.0065) * front * ramp(0.004, 0.014, ax) * (1 - ramp(0.055, 0.075, ax)), 0.0032, 0.6)
    for k in (0.215, 0.57, 0.90):
        swell(bell(ax - 0.035, 0.024) * bell(z - n0 - (top - n0) * k, 0.021) * front * torso, 0.0024)

    if not female:          # the fingers of muscle down the side of the ribs
        for k in range(3):
            s = ax - (nx + 0.032)
            groove(bell(z - (pec - 0.032 - 0.034 * k) - 0.7 * s, 0.007) * bell(s, 0.026) * ramp(-0.1, 0.35, -N[..., 1]) * torso, 0.0025, 0.5)

    # the furrow of the spine and the inner edges of the shoulder blades
    groove(bell(x, 0.012) * back * ramp(hips + 0.05, hips + 0.12, z) * (1 - ramp(shoulder - 0.01, shoulder + 0.05, z)), 0.005, 0.75)
    blade = np.interp(z, [pec - 0.04, pec + 0.05, shoulder], [0.095, 0.072, 0.035])
    groove(bell(ax - blade, 0.011) * back * torso * ramp(pec - 0.06, pec, z) * (1 - ramp(shoulder - 0.03, shoulder + 0.02, z)), 0.003, 0.45)

    # the arm, hanging: how far down it (t) and how far round from the outside (turn)
    S, E = L["arm"]
    side = np.where(x >= 0, 1.0, -1.0)
    mirrored = np.stack((ax, P[..., 1], z), -1)
    along = E - S
    length = float(np.linalg.norm(along))
    t = np.clip(((mirrored - S) @ along) / length ** 2, -0.2, 1.2)
    radial = mirrored - S - t[..., None] * along
    turn = np.arctan2(-radial[..., 1], radial[..., 0])          # 0 = outside, +90 degrees = front
    girth = np.linalg.norm(radial, axis=-1)
    deltoid = 0.55 - 0.22 * np.minimum(np.abs(turn) / (np.pi / 2), 1)          # its lower edge: a V with the point outside
    groove(bell((t - deltoid) * length, 0.009) * (1 - ramp(1.8, 2.4, np.abs(turn))) * arm, 0.0045, 0.75)
    swell(bell((t - deltoid + 0.2) * length, 0.035) * (1 - ramp(1.6, 2.2, np.abs(turn))) * arm, 0.0022)
    groove(bell(turn * girth, 0.0075) * ramp(0.55, 0.66, t) * (1 - ramp(0.86, 0.98, t)) * arm, 0.003, 0.55)          # biceps against triceps
    return h, np.clip(dark, 0, 1)


def muscle(body_faces, arm_faces, verts, joints, female):
    """(albedo factor SIZE x SIZE, normal map SIZE x SIZE x 3), row 0 = the bottom of the texture."""
    tex = raster(body_faces, tag=1)
    raster(arm_faces, out=tex, tag=2)
    known = tex["tag"] > 0
    P, N, T, B = (tex[k][known] for k in "PNTB")
    arm = (tex["tag"][known] == 2).astype(np.float32)
    N = N / np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-6)
    L = landmarks(verts, joints)
    _, dark = relief(P, N, arm, L, female)
    e = 0.0016
    slope = [(relief(P + e * d, N, arm, L, female)[0] - relief(P - e * d, N, arm, L, female)[0]) / (2 * e) for d in (T, B)]
    normal = np.stack((-slope[0], -slope[1], np.ones_like(dark)), -1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)

    factor = np.ones((SIZE, SIZE), np.float32)
    factor[known] = 1.0 - (0.06 if female else 0.085) * dark
    colour = np.zeros((SIZE, SIZE, 3), np.float32)
    colour[...] = (0.5, 0.5, 1.0)
    colour[known] = normal * 0.5 + 0.5
    return spread(factor, known), spread(colour, known)


# ---------------------------------------------------------------- kit marks
LETTERS = {"P": ("1111.", "1...1", "1...1", "1111.", "1....", "1....", "1...."), "U": ("1...1",) * 6 + (".111.",),
           "G": (".111.", "1...1", "1....", "1.111", "1...1", "1...1", ".111."), "N": ("1...1", "11..1", "11..1", "1.1.1", "1..11", "1..11", "1...1"),
           "O": (".111.", "1...1", "1...1", "1...1", "1...1", "1...1", ".111."), "R": ("1111.", "1...1", "1...1", "1111.", "1.1..", "1..1.", "1...1"),
           "A": (".111.", "1...1", "1...1", "11111", "1...1", "1...1", "1...1")}


def lettering(word, u, v, height):
    """1 where the word covers the point (u to the reader's right of its middle, v up from its middle), in metres."""
    cell = height / 7.0
    wide = len(word) * 6 - 1
    col = np.floor(u / cell + wide / 2).astype(int)
    row = np.floor(3.5 - v / cell).astype(int)
    bits = np.zeros((7, wide), bool)
    for i, ch in enumerate(word):
        for r, line in enumerate(LETTERS[ch]):
            bits[r, i * 6:i * 6 + 5] = [c == "1" for c in line]
    inside = (col >= 0) & (col < wide) & (row >= 0) & (row < 7)
    out = np.zeros(u.shape, np.float32)
    out[inside] = bits[row[inside], col[inside]]
    return out


def marks(pieces, joints):
    """Red: the second colour (stripes, lettering, laces). Green: folds and seams as shade, 1 = none."""
    tex, order = None, []
    for name, faces in pieces:          # later pieces lie on top
        order.append(name)
        tex = raster(faces, out=tex, tag=len(order))
    known = tex["tag"] > 0
    P, N, tag = tex["P"][known], tex["N"][known], tex["tag"][known]
    N = N / np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-6)
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    side = np.where(x >= 0, 1.0, -1.0)
    accent, shade = np.zeros_like(x), np.ones_like(x)
    piece = lambda name: tag == (order.index(name) + 1) if name in order else np.zeros_like(x, bool)

    trunks = piece("Trunks")
    if trunks.any():
        leg = joints["ThighL"]
        outer = ramp(0.55, 0.8, N[:, 0] * side) * (np.abs(x) > leg.x + 0.02)
        cy = leg.y
        accent[trunks] = (outer * np.maximum(ramp(0.007, 0.004, np.abs(y - cy - 0.017)), ramp(0.007, 0.004, np.abs(y - cy + 0.017))))[trunks]
        round_ = np.arctan2(y - cy, np.abs(x) - leg.x)
        low = ramp(joints["Hips"].z, joints["ShinL"].z + 0.2, z)          # cloth hangs in folds, most near the hem
        shade[trunks] = (1.0 - low * 0.16 * np.maximum(0, np.sin(round_ * 9.0 + z * 40.0)) ** 2)[trunks]
    band = piece("Waistband")
    if band.any():
        mid = (z[band].min() + z[band].max()) / 2
        front = (N[:, 1] < -0.3)
        word = lettering("PUGNORA", x, z - mid, 0.031)
        accent[band] = (word * front)[band]
    boot = piece("Boot")
    if boot.any():
        cx = side * joints["FootL"].x
        u = x - cx
        lace = ((np.abs(u) < 0.017) & (N[:, 1] < -0.6) & (z > 0.085) & (z < 0.258)).astype(np.float32)
        crossed = np.maximum(ramp(0.11, 0.07, np.abs(((z + u * 0.85) / 0.034) % 1 - 0.5)), ramp(0.11, 0.07, np.abs(((z - u * 0.85) / 0.034) % 1 - 0.5)))
        accent[boot] = (lace * crossed)[boot]
        shade[boot] = (1.0 - 0.22 * ramp(0.05, 0.0, np.abs(z - 0.115)))[boot]          # the crease over the ankle

    out = np.zeros((SIZE, SIZE, 3), np.float32)
    out[..., 1] = 1.0
    out[known] = np.stack((accent, shade, np.zeros_like(x)), -1)
    return spread(out, known)
