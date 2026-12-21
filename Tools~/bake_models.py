#!/usr/bin/env python3
"""Bakes Poly Haven glTF models (CC0) into the compact assets the game loads from Assets/PanelGame/Resources/Models
(Runtime/ModelLib.cs reads them; Editor/ModelImport.cs sets the texture import settings).

    python3 Tools~/bake_models.py <folder of downloaded models> [id ...]     bake all models in MODELS, or only the ids
    python3 Tools~/bake_models.py --render <out.jpg> [id ...]                read the baked files back and draw them

Download a model first: https://api.polyhaven.com/files/<id> lists the files; take gltf / 1k / gltf and every file in
its "include" list, keeping the relative paths, into <folder>/<id>/. Needs numpy and Pillow.
For plants, also download the 1k jpg of the "Alpha" (or "leaves_alpha") map into <folder>/<id>/textures/: the glTF's
color map has no cut-out in it.

What comes out, per model:
  <id>.bytes   the mesh, little-endian, already in Unity's space (left-handed: glTF x negated, triangle winding
               reversed, v = 1 - v), in meters, origin on the floor under the model's center (wall models: centered on
               their back face), FRONT FACING +Z.
        "PGM2", int32 submesh count, 6 float32 bounds (min xyz, max xyz), then per submesh:
        int32 material slot k, int32 flags (1 = cutout), int32 vertex count,
        6 float32 position min xyz and size xyz, 4 float32 uv min uv and size uv,
        vertices: uint16 x 3 position (0..65535 across the box), int8 x 3 normal (/127), uint16 x 2 uv,
        int32 index count, int32 index size in bytes (2 or 4), indices.
        Cutout submeshes carry every triangle twice (front and back), because the Standard shader shows one side only.
  <id>[_k]_d.jpg / .png   color map of material slot k (the first slot has no _k); PNG with alpha for cutout materials
  <id>[_k]_n.jpg          normal map, OpenGL convention (the one Unity uses)
  <id>[_k]_m.png          R = metallic, G = ambient occlusion, A = smoothness (1 - roughness): the Standard shader's
                          metallic-gloss map and occlusion map in one file
"""
import json, os, struct, sys
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'PanelGame', 'Resources', 'Models')

# id: scale = meters per model unit, yaw = degrees to turn the model (about the up axis, in Unity's space) so that its
# front faces +Z, tex = longest texture side, drop = materials left out (glass panes), wall = hangs on a wall,
# patch = rectangles of the color map (0..1, from the top left) painted over with the color around them: the maker's
# mark on a clock face, so no brand-like lettering ships with the game
MODELS = {
    'sofa_03': {},
    'modern_arm_chair_01': {},
    'mid_century_lounge_chair': {},
    'modern_coffee_table_01': {'yaw': 90},
    'dining_table': {},
    'wooden_table_02': {},
    'metal_office_desk': {},
    'dining_chair_02': {},
    'painted_wooden_chair_02': {},
    'bar_chair_round_01': {'tex': 512},
    'side_table_01': {'tex': 512},
    'painted_wooden_cabinet': {},
    'modern_wooden_cabinet': {},
    'drawer_cabinet': {},
    'potted_plant_02': {'alphamaps': True},   # v1.15: its leaves now carry their cut-out
    'potted_plant_04': {'tex': 512},
    'wall_clock': {'tex': 512, 'drop': ('wall_clock_glass',), 'wall': True, 'patch': ((0.235, 0.595, 0.31, 0.65),)},
    'steel_frame_shelves_01': {'scale': 0.1},
    'metal_tool_chest': {},
    'cardboard_box_01': {'tex': 512},
    # v1.15: yard plants. alphamaps = the cut-out comes from the separate alpha map; cards = (share of leaves kept, how much
    # the kept ones grow), each leaf turned into one flat card; cluster = grid size in meters per material for thinning twigs
    'island_tree_02': {'alphamaps': True, 'cards': (0.3, 1.7), 'cluster': {'island_tree_02_branches': 0.035, 'island_tree_02': 0.02}},
    'planter_box_01': {'tex': 512},
    'outdoor_table_chair_set_01': {},
    # v1.15: decor
    'hanging_picture_frame_02': {'drop': ('hanging_picture_frame_02_glass',), 'wall': True, 'tex': 512},
    'hanging_picture_frame_03': {'drop': ('hanging_picture_frame_03_glass',), 'wall': True, 'tex': 512},
    'fancy_picture_frame_01': {'wall': True, 'tex': 512},
    'standing_picture_frame_01': {'drop': ('standing_picture_frame_01_glass',), 'tex': 512, 'yaw': 90},
    'book_encyclopedia_set_01': {'tex': 512, 'cluster': {'book_encyclopedia_set_01_cover': 0.006, 'book_encyclopedia_set_01_paper': 0.006}},
    'ceramic_vase_01': {'tex': 512},
    'ceramic_vase_03': {'tex': 512},
    'desk_lamp_arm_01': {'tex': 512},
    # v1.15: garage
    'metal_trash_can': {'nodes': ('metal_trash_can', 'metal_trash_can_handle_left', 'metal_trash_can_handle_right', 'metal_trash_can_lid')},
    'metal_toolbox': {'tex': 512},
    'bench_vice_01': {'tex': 512},
}

CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}


def load_gltf(folder, id, nodes=None):
    d = os.path.join(folder, id) + '/'
    g = json.load(open(d + id + '.gltf'))
    bufs = [open(d + b['uri'], 'rb').read() for b in g['buffers']]

    def acc(i):
        a = g['accessors'][i]; bv = g['bufferViews'][a['bufferView']]
        off = bv.get('byteOffset', 0) + a.get('byteOffset', 0); n = NC[a['type']]; dt = CT[a['componentType']]
        stride = bv.get('byteStride', 0); size = np.dtype(dt).itemsize * n
        buf = bufs[bv['buffer']]
        if stride and stride != size:
            arr = np.stack([np.frombuffer(buf, dt, n, off + k * stride) for k in range(a['count'])])
        else:
            arr = np.frombuffer(buf, dt, a['count'] * n, off).reshape(a['count'], n)
        if a.get('normalized'): arr = arr.astype(np.float32) / np.iinfo(dt).max
        return arr

    def mat(n):
        if 'matrix' in n: return np.array(n['matrix'], np.float64).reshape(4, 4).T
        T = np.eye(4); R = np.eye(4); S = np.eye(4)
        if 'translation' in n: T[:3, 3] = n['translation']
        if 'rotation' in n:
            x, y, z, w = n['rotation']
            R[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
        if 'scale' in n: S[0, 0], S[1, 1], S[2, 2] = n['scale']
        return T @ R @ S

    parts = []   # (material index, positions, normals, uvs, triangles)

    def uvset(mi):   # which TEXCOORD a material's color map reads, and its KHR_texture_transform (scale, offset)
        t = (g.get('materials') or [{}])[mi].get('pbrMetallicRoughness', {}).get('baseColorTexture') or {}
        x = t.get('extensions', {}).get('KHR_texture_transform', {})
        return t.get('texCoord', 0), np.array(x.get('scale', [1, 1]), np.float64), np.array(x.get('offset', [0, 0]), np.float64)

    def walk(ni, M):
        n = g['nodes'][ni]; M2 = M @ mat(n)
        if 'mesh' in n:
            for p in g['meshes'][n['mesh']]['primitives']:
                at = p['attributes']; pos = acc(at['POSITION']).astype(np.float64)
                pos = (M2[:3, :3] @ pos.T).T + M2[:3, 3]
                nrm = acc(at['NORMAL']).astype(np.float64) if 'NORMAL' in at else np.zeros_like(pos)
                nrm = (np.linalg.inv(M2[:3, :3]).T @ nrm.T).T
                nrm /= np.maximum(1e-9, np.linalg.norm(nrm, axis=1, keepdims=True))
                tc, usc, uof = uvset(p.get('material', 0))
                uv = acc(at['TEXCOORD_%d' % tc]).astype(np.float64) if 'TEXCOORD_%d' % tc in at else np.zeros((len(pos), 2))
                uv = uv * usc + uof
                idx = acc(p['indices']).astype(np.int64).reshape(-1, 3) if 'indices' in p else np.arange(len(pos)).reshape(-1, 3)
                if np.linalg.det(M2[:3, :3]) < 0: idx = idx[:, ::-1]
                parts.append((p.get('material', 0), pos, nrm, uv, idx))
        for c in n.get('children', []): walk(c, M2)

    for r in g['scenes'][g.get('scene', 0)]['nodes']:
        # a file can hold several variants side by side, one per root node: nodes = the names to take
        if nodes is None or g['nodes'][r].get('name') in nodes: walk(r, np.eye(4))
    mats = []
    for m in g.get('materials', []):
        pbr = m.get('pbrMetallicRoughness', {})
        tex = lambda t: None if t is None else d + g['images'][g['textures'][t['index']]['source']]['uri']
        mats.append({'name': m.get('name'), 'diff': tex(pbr.get('baseColorTexture')), 'nor': tex(m.get('normalTexture')),
                     'arm': tex(pbr.get('metallicRoughnessTexture')), 'alpha': m.get('alphaMode', 'OPAQUE')})
        # Poly Haven keeps the leaf cut-out in its own map (download "Alpha" or "leaves_alpha", 1k jpg, into textures/)
        am = mats[-1]['diff'].replace('_diff_', '_alpha_') if mats[-1]['diff'] else None
        mats[-1]['amap'] = am if am and am != mats[-1]['diff'] and os.path.exists(am) and mats[-1]['alpha'] != 'OPAQUE' else None
    return parts, mats


def fit(im, size):
    w, h = im.size; s = size / max(w, h)
    return im if s >= 1 else im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)


def components(P, I):
    """Labels each triangle with the connected piece it belongs to (vertices welded by position). One leaf = one piece."""
    _, w = np.unique(np.round(P / 1e-5).astype(np.int64), axis=0, return_inverse=True)
    T = w.reshape(-1)[I]; lab = np.arange(T.max() + 1)
    while True:
        m = lab[T].min(1)
        new = lab.copy()
        for k in range(3): np.minimum.at(new, T[:, k], m)
        new = new[new]
        if np.array_equal(new, lab): break
        lab = new
    return np.unique(lab[T[:, 0]], return_inverse=True)[1].reshape(-1)


def leaf_cards(P, N, U, I, keep, grow, seed=7):
    """Thins foliage the way a game's distant tree is thinned: each leaf (a connected piece of the cut-out mesh) becomes
    one flat four-cornered card that carries the same piece of the leaf map, only the share `keep` of the leaves stays,
    and the ones that stay grow by `grow` so the crown keeps its cover."""
    comp = components(P, I); n = comp.max() + 1
    rng = np.random.default_rng(seed); chosen = rng.random(n) < keep
    vc = np.zeros(len(P), np.int64); vc[I.reshape(-1)] = np.repeat(comp, 3)
    order = np.argsort(vc, kind='stable'); bounds = np.searchsorted(vc[order], np.arange(n + 1))
    used = np.zeros(len(P), bool); used[I.reshape(-1)] = True
    oP, oN, oU, oI = [], [], [], []
    for c in np.nonzero(chosen)[0]:
        v = order[bounds[c]:bounds[c + 1]]; v = v[used[v]]
        if len(v) < 3: continue
        p, u = P[v], U[v]; u0, u1 = u.min(0), u.max(0)
        if (u1 - u0).min() < 1e-5: continue
        A = np.concatenate([u, np.ones((len(u), 1))], 1)
        M, *_ = np.linalg.lstsq(A, p, rcond=None)                    # position as a flat function of the map position
        cu = np.array([[u0[0], u0[1]], [u1[0], u0[1]], [u1[0], u1[1]], [u0[0], u1[1]]])
        q = np.concatenate([cu, np.ones((4, 1))], 1) @ M
        ctr = p.mean(0); q = ctr + (q - q.mean(0)) * grow
        nn = N[v].mean(0); nn /= max(1e-9, np.linalg.norm(nn))
        geo = np.cross(q[1] - q[0], q[2] - q[0])
        tri = [[0, 1, 2], [0, 2, 3]] if geo @ nn >= 0 else [[0, 2, 1], [0, 3, 2]]   # same facing as the leaf it stands for
        b = 4 * len(oP); oP.append(q); oN.append(np.tile(nn, (4, 1))); oU.append(cu); oI.append(np.array(tri) + b)
    return np.concatenate(oP), np.concatenate(oN), np.concatenate(oU), np.concatenate(oI)


def cluster(P, N, U, I, cell):
    """Vertex clustering: every vertex in one cell of a grid becomes one vertex. Coarse, and fine for twigs seen from a yard away."""
    key = np.floor(P / cell).astype(np.int64)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.reshape(-1)
    cnt = np.bincount(inv).astype(np.float64)[:, None]
    P2 = np.stack([np.bincount(inv, P[:, k]) for k in range(3)], 1) / cnt
    I2 = inv[I]; ok = (I2[:, 0] != I2[:, 1]) & (I2[:, 1] != I2[:, 2]) & (I2[:, 0] != I2[:, 2]); I2 = I2[ok]
    I2 = I2[np.unique(np.sort(I2, 1), axis=0, return_index=True)[1]]
    used = np.unique(I2); remap = np.zeros(len(P2), np.int64); remap[used] = np.arange(len(used))
    P3, I3 = P2[used], remap[I2]
    fn = np.cross(P3[I3[:, 1]] - P3[I3[:, 0]], P3[I3[:, 2]] - P3[I3[:, 0]])   # glTF winding here: counter-clockwise faces out
    N3 = np.zeros_like(P3)
    for k in range(3): np.add.at(N3, I3[:, k], fn)
    N3 /= np.maximum(1e-12, np.linalg.norm(N3, axis=1, keepdims=True))
    return P3, N3, U[first][used], I3


def bake(folder, id):
    cfg = MODELS[id]
    scale, yaw, tex = cfg.get('scale', 1.0), cfg.get('yaw', 0), cfg.get('tex', 1024)
    parts, mats = load_gltf(folder, cfg.get('src', id), cfg.get('nodes'))
    keep = [i for i, m in enumerate(mats) if m['name'] not in cfg.get('drop', ())]
    slot = {mi: k for k, mi in enumerate(keep)}
    a = np.radians(yaw); c, s = np.cos(a), np.sin(a)
    R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])   # Unity: a positive yaw turns +Z toward +X
    subs = []
    for mi in keep:
        P, N, U, I = [], [], [], []; base = 0
        for pm, pos, nrm, uv, idx in parts:
            if pm != mi: continue
            p = pos * scale; p[:, 0] = -p[:, 0]; n = nrm.copy(); n[:, 0] = -n[:, 0]     # into Unity's left-handed space
            P.append((R @ p.T).T); N.append((R @ n.T).T); U.append(np.stack([uv[:, 0], 1 - uv[:, 1]], 1))
            I.append(idx[:, ::-1] + base); base += len(pos)
        if not P: continue
        P, N, U, I = np.concatenate(P), np.concatenate(N), np.concatenate(U), np.concatenate(I)
        cut = mats[mi]['alpha'] != 'OPAQUE' and not (cfg.get('alphamaps') and not mats[mi]['amap'])
        if cut and cfg.get('cards'): P, N, U, I = leaf_cards(P, N, U, I, *cfg['cards'])
        if mats[mi]['name'] in cfg.get('cluster', {}): P, N, U, I = cluster(P, N, U, I, cfg['cluster'][mats[mi]['name']])
        if cut:   # both sides, by geometry
            n0 = len(P); P = np.concatenate([P, P]); N = np.concatenate([N, -N]); U = np.concatenate([U, U])
            I = np.concatenate([I, I[:, ::-1] + n0])
        subs.append([slot[mi], cut, P, N, U, I])
    allp = np.concatenate([s_[2] for s_ in subs]); mn, mx = allp.min(0), allp.max(0)
    off = np.array([(mn[0] + mx[0]) / 2, mn[1], (mn[2] + mx[2]) / 2])
    if cfg.get('wall'): off = np.array([(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, mn[2]])
    for s_ in subs: s_[2] = s_[2] - off
    mn, mx = mn - off, mx - off
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, id + '.bytes'), 'wb') as f:
        f.write(b'PGM2'); f.write(struct.pack('<i6f', len(subs), *mn, *mx))
        for k, cut, P, N, U, I in subs:
            pmin, psz = P.min(0), np.maximum(P.max(0) - P.min(0), 1e-6)
            umin, usz = U.min(0), np.maximum(U.max(0) - U.min(0), 1e-6)
            f.write(struct.pack('<3i', k, 1 if cut else 0, len(P)))
            f.write(struct.pack('<6f4f', *pmin, *psz, *umin, *usz))
            v = np.zeros(len(P), dtype=[('p', '<u2', 3), ('n', 'i1', 3), ('u', '<u2', 2)])
            v['p'] = np.round((P - pmin) / psz * 65535); v['n'] = np.round(np.clip(N, -1, 1) * 127)
            v['u'] = np.round((U - umin) / usz * 65535)
            f.write(v.tobytes())
            isz = 2 if len(P) <= 65535 else 4
            f.write(struct.pack('<2i', I.size, isz)); f.write(I.astype('<u2' if isz == 2 else '<u4').tobytes())
    for mi in keep:
        m = mats[mi]; name = id + ('' if slot[mi] == 0 else '_%d' % slot[mi])
        if not any(s_[0] == slot[mi] for s_ in subs): continue
        for e in ('_d.jpg', '_d.png', '_n.jpg', '_m.png'):
            if os.path.exists(os.path.join(OUT, name + e)): os.remove(os.path.join(OUT, name + e))
        if m['diff']:
            im = Image.open(m['diff'])
            for x0, y0, x1, y1 in cfg.get('patch', ()):
                im = im.convert('RGB'); w, h = im.size; box = (int(x0 * w), int(y0 * h), int(x1 * w), int(y1 * h))
                ring = np.asarray(im.crop((box[0] - 4, box[1] - 4, box[2] + 4, box[3] + 4))).astype(np.float32)
                edge = np.concatenate([ring[:4].reshape(-1, 3), ring[-4:].reshape(-1, 3), ring[:, :4].reshape(-1, 3), ring[:, -4:].reshape(-1, 3)])
                im.paste(tuple(int(v) for v in np.median(edge, 0)), box)
            if m['amap']:   # color where the leaf is, spread a little past its edge so no dark fringe shows, and the cut-out in alpha
                a = np.asarray(Image.open(m['amap']).convert('L').resize(im.size, Image.LANCZOS)); rgb = np.asarray(im.convert('RGB')).astype(np.float32)
                w = (a > 128).astype(np.float32)[..., None]; acc_c = rgb * w; acc_w = w.copy()
                for _ in range(24):
                    sc = sum(np.roll(acc_c, d, ax) for ax in (0, 1) for d in (-1, 1)); sw = sum(np.roll(acc_w, d, ax) for ax in (0, 1) for d in (-1, 1))
                    grow = (acc_w == 0) & (sw > 0); acc_c = np.where(grow, sc / np.maximum(sw, 1), acc_c); acc_w = np.where(grow, 1, acc_w)
                rgb = np.where(acc_w > 0, acc_c, rgb.reshape(-1, 3)[a.reshape(-1) > 128].mean(0))
                fit(Image.fromarray(np.dstack([rgb.clip(0, 255).astype(np.uint8), a]), 'RGBA'), tex).save(os.path.join(OUT, name + '_d.png'), optimize=True)
            elif m['alpha'] != 'OPAQUE' and not cfg.get('alphamaps'): fit(im.convert('RGBA'), tex).save(os.path.join(OUT, name + '_d.png'), optimize=True)
            else: fit(im.convert('RGB'), tex).save(os.path.join(OUT, name + '_d.jpg'), quality=cfg.get('q', 84))
        if m['nor']: fit(Image.open(m['nor']).convert('RGB'), tex).save(os.path.join(OUT, name + '_n.jpg'), quality=cfg.get('q', 84))
        if m['arm']:
            arm = np.asarray(fit(Image.open(m['arm']).convert('RGB'), tex // 2))
            out = np.zeros(arm.shape[:2] + (4,), np.uint8)
            out[..., 0] = arm[..., 2]; out[..., 1] = arm[..., 0]; out[..., 3] = 255 - arm[..., 1]
            out[..., :2] &= 0xFC; out[..., 3] &= 0xFC   # drop two bits of noise: the PNG packs much smaller
            Image.fromarray(out, 'RGBA').save(os.path.join(OUT, name + '_m.png'), optimize=True)
    size = mx - mn
    print('%-28s %.2f x %.2f x %.2f m  %d submesh(es)  %d triangles' % (id, size[0], size[1], size[2], len(subs), sum(len(s_[5]) for s_ in subs)))


# ---------------- reading the baked files back, to check them ----------------

def read_baked(id):
    f = open(os.path.join(OUT, id + '.bytes'), 'rb')
    assert f.read(4) == b'PGM2'
    n, = struct.unpack('<i', f.read(4)); bounds = struct.unpack('<6f', f.read(24)); subs = []
    for _ in range(n):
        k, flags, nv = struct.unpack('<3i', f.read(12))
        pmin = np.array(struct.unpack('<3f', f.read(12))); psz = np.array(struct.unpack('<3f', f.read(12)))
        umin = np.array(struct.unpack('<2f', f.read(8))); usz = np.array(struct.unpack('<2f', f.read(8)))
        v = np.frombuffer(f.read(nv * 13), dtype=[('p', '<u2', 3), ('n', 'i1', 3), ('u', '<u2', 2)])
        ni, isz = struct.unpack('<2i', f.read(8))
        idx = np.frombuffer(f.read(ni * isz), '<u2' if isz == 2 else '<u4').astype(np.int64).reshape(-1, 3)
        subs.append((k, flags, v['p'] / 65535.0 * psz + pmin, v['n'] / 127.0, v['u'] / 65535.0 * usz + umin, idx))
    assert f.read() == b''
    return bounds, subs


def render(id, size=360):
    """Three views in Unity's space: from the front (the camera stands at +Z and looks back at the model, so the model's
    own right, -X as seen from there, is on the left), from above with +Z (the front) toward the bottom, and a 3/4 view."""
    bounds, subs = read_baked(id)
    rng = np.random.default_rng(1); P = []; C = []; Nn = []
    for k, flags, pos, nrm, uv, idx in subs:
        idx = idx[:len(idx) // 2] if flags & 1 else idx
        a, b, c = pos[idx[:, 0]], pos[idx[:, 1]], pos[idx[:, 2]]
        geo = np.cross(b - a, c - a); area = np.linalg.norm(geo, axis=1) / 2
        n = 900000
        t = rng.choice(len(idx), n, p=area / area.sum())
        r1 = np.sqrt(rng.random(n)); r2 = rng.random(n)
        w = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1)
        p = a[t] * w[:, :1] + b[t] * w[:, 1:2] + c[t] * w[:, 2:3]
        u = uv[idx[t, 0]] * w[:, :1] + uv[idx[t, 1]] * w[:, 1:2] + uv[idx[t, 2]] * w[:, 2:3]
        nn = nrm[idx[t, 0]]
        # winding check: in Unity a front face is clockwise, so cross(b - a, c - a) points along the normal
        agree = np.mean(np.sum(geo * nrm[idx[:, 0]], axis=1) > 0)
        name = id + ('' if k == 0 else '_%d' % k)
        dp = [os.path.join(OUT, name + e) for e in ('_d.png', '_d.jpg')]; dp = [x for x in dp if os.path.exists(x)]
        keep = np.ones(n, bool)
        if dp:
            im = np.asarray(Image.open(dp[0]).convert('RGBA')).astype(np.float32) / 255
            h, wd = im.shape[:2]
            # Unity's v runs up from the bottom row of the image
            col = im[(np.floor((1 - u[:, 1]) % 1 * h).astype(int)) % h, (np.floor(u[:, 0] % 1 * wd).astype(int)) % wd]
            if flags & 1: keep = col[:, 3] > 0.5
            col = col[:, :3]
        else: col = np.full((n, 3), 0.6, np.float32)
        P.append(p[keep]); C.append(col[keep]); Nn.append(nn[keep])
        print('   %s slot %d: winding agrees with normals on %.0f%% of triangles' % (id, k, agree * 100))
    P = np.concatenate(P); C = np.concatenate(C); Nn = np.concatenate(Nn)
    mn, mx = np.array(bounds[:3]), np.array(bounds[3:]); ctr = (mn + mx) / 2; ext = (mx - mn).max()
    L = np.array([0.3, 0.8, 0.5]); L /= np.linalg.norm(L)
    views = []
    def draw(right, up, fwd, light):
        Q = P - ctr; x = Q @ right; y = Q @ up; z = Q @ fwd
        sh = 0.4 + 0.6 * np.clip(Nn @ light, 0, 1)
        s = size * 0.86 / ext
        px = (x * s + size / 2).astype(int); py = (size / 2 - y * s).astype(int)
        ok = (px >= 0) & (px < size - 1) & (py >= 0) & (py < size - 1); o = np.argsort(-z[ok])
        img = np.full((size, size, 3), 0.93, np.float32); cc = (C * sh[:, None])[ok][o]; px = px[ok][o]; py = py[ok][o]
        for dx in (0, 1):
            for dy in (0, 1): img[py + dy, px + dx] = cc
        return img
    X, Y, Z = np.eye(3)
    views.append(draw(-X, Y, -Z, L))                         # front: camera at +Z looking toward -Z
    views.append(draw(X, -Z, -Y, np.array([0, 1, 0.])))      # top: +X right, +Z toward the bottom
    a = np.radians(35); t = np.radians(22)
    fwd = np.array([np.sin(a) * np.cos(t), -np.sin(t), -np.cos(a) * np.cos(t)]); right = np.cross(Y, fwd); right /= np.linalg.norm(right)
    views.append(draw(right, np.cross(fwd, right), fwd, L))  # 3/4 from the front, a little to one side, above
    img = Image.fromarray((np.concatenate(views, 1).clip(0, 1) * 255).astype(np.uint8))
    return img, mn, mx


if __name__ == '__main__':
    if len(sys.argv) > 2 and sys.argv[1] == '--render':
        from PIL import ImageDraw
        ids = sys.argv[3:] or list(MODELS)
        ims = []
        for id in ids:
            im, mn, mx = render(id); ImageDraw.Draw(im).text((4, 2), '%s   x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f   [front | top, +Z down | 3/4]' % (id, mn[0], mx[0], mn[1], mx[1], mn[2], mx[2]), fill='black')
            ims.append(im)
        sheet = Image.new('RGB', (ims[0].width, sum(i.height for i in ims)), 'white'); y = 0
        for im in ims: sheet.paste(im, (0, y)); y += im.height
        sheet.save(sys.argv[2], quality=88)
    elif len(sys.argv) > 1:
        for id in sys.argv[2:] or list(MODELS): bake(sys.argv[1], id)
        total = sum(os.path.getsize(os.path.join(OUT, f)) for f in os.listdir(OUT) if not f.endswith('.meta'))
        print('Resources/Models: %.1f MB' % (total / 1e6))
    else: print(__doc__)
