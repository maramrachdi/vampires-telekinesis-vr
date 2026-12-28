"""Builds the vampire mascot (mesh, atlas textures, rig, animations) and the first-person VR hands.
run: blender -b --factory-startup -P 01_vampire.py"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vlib import *
import time; T0 = time.time()
def stage(n): print(f'STAGE {time.time()-T0:6.1f}s {n}', flush=True)
FAST = os.environ.get('VAMP_FAST') == '1'          # draft mode: 1k atlas (final build is 2k)
rng = np.random.default_rng(7); SIZE = 1024 if FAST else 2048
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, 'BlenderSource', 'base', 'human_base.blend'))
body = bpy.data.objects['Body']
for n in ('EyeL', 'EyeR'): bpy.data.objects.remove(bpy.data.objects[n])

# ---------------------------------------------------------------- 1. sculpt: gaunt, angular, pointed ears
V = coords(body); N = normals(body); ax = np.abs(V[:, 0]); S = np.stack([ax, V[:, 1], V[:, 2]], 1); sg = np.sign(V[:, 0])
def push(c, r, d):
    g = gauss(S, c, r)[:, None] * np.array(d); g[:, 0] *= sg; V[:] += g
push((.052, -.105, 1.508), (.020, .032, .024), (-.0085, .004, .002))   # hollow cheeks
push((.058, -.098, 1.548), (.018, .026, .011), (.0045, -.003, .002))   # cheekbones
push((0, -.145, 1.463), (.020, .030, .020), (0, -.007, -.009))         # long chin
push((.022, -.140, 1.592), (.016, .02, .008), (0, -.0045, -.0035))     # heavy scowling brow
push((.045, -.130, 1.598), (.016, .02, .009), (0, -.001, .0035))
push((0, -.158, 1.560), (.009, .02, .018), (0, -.004, .001))           # aquiline nose
ear = smooth(.070, .080, S[:, 0]) * smooth(1.565, 1.600, S[:, 2]) * (S[:, 2] < 1.63) * smooth(-.10, -.07, V[:, 1])
V += ear[:, None] * np.stack([sg * .012, np.full(len(V), .012), np.full(len(V), .034)], 1)
stage('start'); arm = smooth(.19, .23, S[:, 0]); V -= N * (.004 * arm * (S[:, 2] > .92))[:, None]            # leaner limbs
set_coords(body, V)

# ---------------------------------------------------------------- 2. rig
FING = {'Index': ((.402, -.132, .820), (.418, -.164, .740)), 'Middle': ((.415, -.114, .806), (.431, -.142, .717)),
        'Ring': ((.417, -.092, .803), (.426, -.112, .712)), 'Little': ((.410, -.068, .805), (.425, -.063, .721)),
        'Thumb': ((.376, -.100, .868), (.369, -.177, .806))}
arm_d = bpy.data.armatures.new('VampireRig'); rig = link(bpy.data.objects.new('VampireRig', arm_d))
bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT')
def bone(n, h, t, p=None):
    b = arm_d.edit_bones.new(n); b.head, b.tail = h, t; b.roll = 0
    if p: b.parent = arm_d.edit_bones[p]
bone('Hips', (0, .0, .93), (0, .0, 1.03)); bone('Spine', (0, .0, 1.03), (0, .01, 1.16), 'Hips'); bone('Chest', (0, .01, 1.16), (0, .005, 1.38), 'Spine')
bone('Neck', (0, .005, 1.38), (0, -.035, 1.49), 'Chest'); bone('Head', (0, -.035, 1.49), (0, -.05, 1.68), 'Neck')
JOINT = {}
for s, sx in (('Left', 1), ('Right', -1)):
    m = lambda p: (p[0] * sx, p[1], p[2])
    bone(s+'Shoulder', m((.03, 0, 1.36)), m((.165, 0, 1.37)), 'Chest'); bone(s+'UpperArm', m((.165, 0, 1.37)), m((.275, .004, 1.13)), s+'Shoulder')
    bone(s+'LowerArm', m((.275, .004, 1.13)), m((.366, -.048, .912)), s+'UpperArm'); bone(s+'Hand', m((.366, -.048, .912)), m((.405, -.105, .815)), s+'LowerArm')
    for f, (a, t) in FING.items():
        a, t = np.array(a), np.array(t); js = [a, a + (t-a)*.45, a + (t-a)*.74, t]; JOINT[f] = js
        for k in range(3): bone(f'{s}{f}{k+1}', m(js[k]), m(js[k+1]), s+'Hand' if k == 0 else f'{s}{f}{k}')
    bone(s+'UpperLeg', m((.098, -.005, .90)), m((.128, .002, .49)), 'Hips'); bone(s+'LowerLeg', m((.128, .002, .49)), m((.170, .052, .09)), s+'UpperLeg')
    bone(s+'Foot', m((.170, .052, .09)), m((.200, -.06, .02)), s+'LowerLeg')
bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
unw = sum(1 for v in body.data.vertices if not v.groups); stage('rigged'); print('RIG bones', len(arm_d.bones), 'unweighted verts', unw)

# ---------------------------------------------------------------- 3. region tag (stored per face so it survives joins)
def tag(o, r):
    a = o.data.attributes.get('region') or o.data.attributes.new('region', 'INT', 'FACE'); a.data.foreach_set('value', [r] * len(o.data.polygons))
SKIN, SHIRT, PANTS, BOOT, CLOAK, FIXED = range(6)
tag(body, SKIN)
def in_hand(c): return (np.abs(c[:, 0]) > .30) & (c[:, 2] < .955)
def in_arm(c): return (np.abs(c[:, 0]) > .165 + np.clip(1.36 - c[:, 2], 0, 9) * .25) & (c[:, 2] > .80)
def vneck(c, w): return (c[:, 1] < -.0) & (c[:, 2] > 1.17) & (np.abs(c[:, 0]) < (c[:, 2] - 1.17) * w)

def relax(o, it):
    bm = bmesh.new(); bm.from_mesh(o.data)
    for _ in range(it): bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(o.data); bm.free(); o.data.update()
def garment(name, region, pred, off, jag=0.0, fold=.012, it=14):
    o = dup(body, name); tag(o, region); keep_faces(o, pred); src = coords(o); relax(o, it); P = coords(o); n = normals(o)
    # hanging folds: stretched along Z, plus creases; never sink below the body surface
    f = fbm(P * [1, 1, .28], 30, 3, region) + .6 * np.abs(noise3(P * [1, 1, 1.9], 15, region + 9) - .5)
    P += n * (off + np.maximum(0, np.einsum('ij,ij->i', src - P, n)) + fold * (f - .45))[:, None]
    if jag:
        b = border_verts(o); low = b[P[b, 2] < 1.2]; P[low, 2] += rng.uniform(-jag, jag * .5, len(low)); P[low] += n[low] * .004
    set_coords(o, P); return o
shirt = garment('Shirt', SHIRT, lambda c: (c[:, 2] > .86) & (c[:, 2] < 1.425) & ~in_hand(c) & ~vneck(c, .34) & ~((np.abs(c[:, 0]) < .2) & (c[:, 2] < .9)), .011, .022)
pants = garment('Pants', PANTS, lambda c: (c[:, 2] > .30) & (c[:, 2] < .97) & (np.abs(c[:, 0]) < .27) & ~((np.abs(c[:, 2] - .50) < .035) & (c[:, 0] > .10) & (c[:, 1] < 0)), .007)
shaft = garment('Boots', BOOT, lambda c: (c[:, 2] < .42) & (c[:, 2] > .055) & (np.abs(c[:, 0]) < .3) & (c[:, 1] > -.02), .016, .012, .010)
P = coords(shaft); P[:, :2] += normals(shaft)[:, :2] * (.012 * smooth(.36, .41, P[:, 2]))[:, None]; set_coords(shaft, P)          # flared cuff
from scipy_free_hull import foot_hull
shoes = [foot_hull(body, sx, tag, BOOT) for sx in (1, -1)]
# skin under the clothes is never seen: remove it (keeps the triangle count down)
keep_faces(body, lambda c: (c[:, 2] > 1.385) | in_hand(c) | vneck(c, .46) | ((np.abs(c[:, 2] - .50) < .06) & (c[:, 0] > .07) & (c[:, 1] < .02)))

# ---------------------------------------------------------------- 4. lofted cloth: cloak, coat tails, collar
def weights(o, fn):
    """fn(P) -> {bone: weights}"""
    W = fn(coords(o)); tot = sum(W.values()) + 1e-9
    for b, w in W.items():
        g = o.vertex_groups.new(name=b); w = w / tot
        for i in np.where(w > .01)[0]: g.add([int(i)], float(w[i]), 'REPLACE')
def spineW(P):
    z = P[:, 2]; a = smooth(1.12, 1.26, z); h = 1 - smooth(.98, 1.1, z); return {'Chest': a, 'Hips': h, 'Spine': np.clip(1 - a - h, 0, 1)}
def loft(name, zs, half, rx, ry, cy, cols, folds, jag, hole=0.0):
    rows = len(zs); t = np.linspace(-1, 1, cols); V = []; phase = rng.uniform(0, 6.28, 4)
    tear = np.abs(((np.arange(cols) * .37) % 1) - .5) * jag * 1.4 + rng.uniform(0, jag, cols) * (np.arange(cols) % 2 == 0)
    for r, z in enumerate(zs):
        k = r / (rows - 1); th = t * half[r]
        fold = folds * k ** .8 * (np.sin(t * 17 + phase[0]) + .55 * np.sin(t * 31 + phase[1] + k * 2) + .3 * np.sin(t * 53 + phase[2]))
        R = 1 + fold; V.append(np.stack([np.sin(th) * rx[r] * R, cy[r] + np.cos(th) * ry[r] * R, np.full(cols, z) + tear * k ** 3], 1))
    V = np.concatenate(V); F = []
    for r in range(rows - 1):
        for c in range(cols - 1):
            if hole and r > rows * .55 and rng.random() < hole: continue
            F.append((r*cols+c, r*cols+c+1, (r+1)*cols+c+1, (r+1)*cols+c))
    uv = np.stack([np.tile(np.linspace(0, 1, cols), rows), np.repeat(np.linspace(1, 0, rows), cols)], 1)
    o = mesh_obj(name, V, F, uv); tag(o, CLOAK); weights(o, spineW); return o
k = np.linspace(0, 1, 20); zs = 1.415 - k ** 1.15 * 1.33
top = np.exp(-(k / .07) ** 2)
cloak = loft('Cloak', zs, np.radians(76 + 58 * np.exp(-(k / .13) ** 2)), .235 + .19 * k - .125 * top, .135 + .20 * k ** .9 - .05 * top, .02 + 0 * k, 72, .055, .20, .035)
k = np.linspace(0, 1, 12)
tails = loft('CoatTails', 1.02 - k * .50, np.radians(np.full(12, 152.)), .178 + .085 * k, .135 + .085 * k, -.012 + .02 * k, 52, .05, .14, .03)
k = np.linspace(0, 1, 3)
belt = loft('Belt', .985 + .042 * k, np.radians(np.full(3, 180.)), np.full(3, .172), np.full(3, .132), np.full(3, -.022), 40, 0, 0)
tag(belt, BOOT)
k = np.linspace(0, 1, 6)                                                              # tall dracula collar, flared and pointed
collar = loft('Collar', 1.395 + k * .16, np.radians(128 - 22 * k), .098 + .062 * k ** 1.3, .085 + .055 * k ** 1.3, -.012 + 0 * k, 30, 0, 0)
P = coords(collar); kk = np.repeat(k, 30); u = np.abs(np.tile(np.linspace(-1, 1, 30), 6)); P[:, 2] += kk * (.055 * u ** 2 - .035); set_coords(collar, P)

# ---------------------------------------------------------------- 5. atlas: pack islands, reserve right column for eyes / hair / fangs / blood
cloth = join([body, shirt, pants, shaft, *shoes, cloak, tails, belt, collar], 'Vampire'); stage('clothes')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
me = cloth.data; nl = len(me.loops)
vi = np.empty(nl, int); me.loops.foreach_get('vertex_index', vi); LP = coords(cloth)[vi]
reg = np.empty(len(me.polygons), int); me.attributes['region'].data.foreach_get('value', reg); tot = np.empty(len(me.polygons), int); me.polygons.foreach_get('loop_total', tot); Lreg = np.repeat(reg, tot)
uv = np.empty(nl * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
face_l = (Lreg == SKIN) & (LP[:, 2] > 1.38); hand_l = (Lreg == SKIN) & (LP[:, 2] < .96) & (np.abs(LP[:, 0]) > .28)
uv[face_l] *= 2.6; uv[hand_l] *= 1.5; uv[(Lreg == CLOAK)] *= .55; me.uv_layers[0].data.foreach_set('uv', uv.ravel())
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, margin=.003); bpy.ops.object.mode_set(mode='OBJECT')
me.uv_layers[0].data.foreach_get('uv', uv.reshape(-1)); uv = uv.reshape(-1, 2); uv = np.array([l.uv[:] for l in me.uv_layers[0].data])
stage('uv packed'); print('UV packed', uv.min(0), uv.max(0)); uv[:, 0] *= .875; me.uv_layers[0].data.foreach_set('uv', uv.ravel())
PATCH = {'eye': (.880, .005, .115, .115), 'hair': (.880, .130, .115, .50), 'fang': (.880, .64, .05, .10), 'blood': (.94, .64, .05, .10)}
def patch(name, u, v): x, y, w, h = PATCH[name]; return np.stack([x + np.asarray(u) * w, y + np.asarray(v) * h], 1)

parts = [cloth]
def rigid(o, b): tag(o, FIXED); weights(o, b if callable(b) else lambda P: {b: np.ones(len(P))}); parts.append(o)

# eyes: front hemispheres, planar mapped
M = Merge(); R = .01265
for sx in (1, -1):
    la = np.radians(np.linspace(0, 88, 9)); lo = np.linspace(0, 2*np.pi, 21)[:-1]
    d = np.array([[np.sin(a)*np.cos(b), -np.cos(a), np.sin(a)*np.sin(b)] for a in la for b in lo]); n = 20
    F = [(i*n+j, (i+1)*n+j, (i+1)*n+(j+1) % n, i*n+(j+1) % n) for i in range(8) for j in range(n)]
    ang = np.repeat(la / np.radians(90) * .48, n); th = np.tile(lo, 9)
    M.add(d * R + [sx*.0329, -.1222, 1.5737], F, patch('eye', .5 + np.cos(th)*ang, .5 + np.sin(th)*ang))
rigid(M.obj('Eyes'), 'Head')

# fangs: long curved canines + short incisors behind the lip
M = Merge()
for sx in (1, -1):
    for x, L, r in ((.0135, .030, .0034), (.0195, .013, .0026)):
        t = np.linspace(0, 1, 7); y0 = -.1505 + (x - .0135) * .6
        p = np.stack([sx * (x - .0015 * t), y0 - .0065 * np.sin(t * 2.2), 1.5065 - L * t], 1); v, f, u = tube(p, r * (1 - t ** 1.6) + .0002, 8, True)
        M.add(v, f, patch('fang', u[:, 0], 1 - u[:, 1]))
rigid(M.obj('Fangs'), 'Head')

# blood drips running from the lips, with heavy drops at the end; snapped to the skin
from mathutils.bvhtree import BVHTree
bvh = BVHTree.FromObject(cloth, bpy.context.evaluated_depsgraph_get()); M = Merge(); DRIPS = [(.0145, .046), (-.0125, .060), (.027, .030), (-.023, .038), (.003, .024)]
for x, L in DRIPS:
    pts = []
    for t in np.linspace(0, 1, 14):
        z = 1.500 - L * t; h = bvh.ray_cast(Vector((x + .0012 * math.sin(t * 9 + x * 300), -.4, z)), Vector((0, 1, 0)))
        if h[0] is None or h[0].y > -.07: break
        pts.append([h[0].x, h[0].y - .0004, h[0].z])
    if len(pts) < 4: continue
    t = np.linspace(0, 1, len(pts)); r = .0011 + .0016 * np.exp(-((t - .93) / .07) ** 2) - .0004 * t; v, f, u = tube(pts, r, 6, True); M.add(v, f, patch('blood', u[:, 0], u[:, 1]))
rigid(M.obj('BloodDrips'), 'Head')

# long curly hair: helical locks seeded on the scalp, pushed out of head / shoulders, falling with gravity
hd = [i for i, p in enumerate(me.polygons) if reg[i] == SKIN and p.center.z > 1.50]
def scalp(c):   # hairline: high at forehead (widow's peak), down behind the ears to the nape
    x, y, z = np.abs(c[:, 0]), c[:, 1], c[:, 2]; line = np.where(y < -.02, 1.637 + .06 * np.clip(-.02 - y, 0, .1) / .1 * .25 - .016 * np.exp(-(x / .012) ** 2) , 1.637 - np.clip((y + .02) / .05, 0, 1) * .125)
    return (z > line) & ~((x > .072) & (y < .0) & (z < 1.645))
pc = np.array([p.center[:] for p in me.polygons]); pn = np.array([p.normal[:] for p in me.polygons]); area = np.array([p.area for p in me.polygons])
sc = np.where((reg == SKIN) & (pc[:, 2] > 1.49) & scalp(pc))[0]; print('scalp faces', len(sc))
capo = dup(cloth, 'HairCap'); keep_faces(capo, lambda c: np.isin(np.arange(len(c)), sc)); P = coords(capo); set_coords(capo, P + normals(capo) * .005)
cu = np.stack([P[:, 0] * 4 + .5, (P[:, 2] - 1.48) * 4], 1); ci = np.empty(len(capo.data.loops), int); capo.data.loops.foreach_get('vertex_index', ci)
capo.data.uv_layers[0].data.foreach_set('uv', patch('hair', np.clip(cu[:, 0], 0, 1), np.clip(cu[:, 1], 0, .5))[ci].ravel()); tag(capo, FIXED); parts.append(capo)
M = Merge(); NL = 210; pick = rng.choice(sc, NL, p=area[sc] / area[sc].sum()); hc = np.array([0, -.052, 1.588]); hr = np.array([.080, .103, .102])
for s in pick:
    p = pc[s].copy(); side = np.sign(p[0]) if abs(p[0]) > .008 else rng.choice([-1, 1]); L = rng.uniform(.36, .54); n = 26; step = L / n; path = [p - pn[s] * .001]
    front = float(smooth(-.05, -.10, p[1])); lay = 1.05 + rng.uniform(0, .16)
    vdir = pn[s] * .7 + np.array([side * (.5 + .9 * front), .25 + .9 * front, .10 * front])          # combed back and to the sides
    vdir /= np.linalg.norm(vdir)
    for i in range(n):
        vdir = vdir * .76 + np.array([side * .06, .05 + .10 * front, -1]) * .27; vdir /= np.linalg.norm(vdir); p = p + vdir * step
        q = (p - hc) / hr; dl = np.linalg.norm(q)
        if dl < lay: p = hc + q / dl * lay * hr
        lim = 1.30 + 1.1 * float(smooth(1.63, 1.50, p[2]))
        if p[2] > 1.47 and dl > lim: p = hc + q / dl * lim * hr                                   # no stray fly-aways
        want = .080 * smooth(1.655, 1.615, p[2]) * smooth(-.045, -.085, p[1])                       # part around the face, gradually
        if abs(p[0]) < want: p[0] = side * (abs(p[0]) + (want - abs(p[0])) * .45); p[1] += .009
        if p[2] < 1.44:                                                                             # rest over shoulders / cloak
            e = (p - [0, 0, 1.30]) / [.225, .150, .155]; dl = np.linalg.norm(e)
            if dl < 1.04: p = np.array([0, 0, 1.30]) + e / dl * 1.04 * np.array([.225, .150, .155])
        path.append(p.copy())
    path = np.array(path); m = 30; ti = np.linspace(0, n, m); path = np.stack([np.interp(ti, np.arange(n + 1), path[:, c]) for c in range(3)], 1)
    for _ in range(2): path[1:-1] = (path[:-2] + 2 * path[1:-1] + path[2:]) / 4
    t = np.linspace(0, 1, m); ph = rng.uniform(0, 6.28); turns = rng.uniform(3.2, 4.8); spin = rng.choice([-1, 1]); a = ph + t ** 1.1 * turns * 2 * np.pi * spin
    T = np.gradient(path, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); A = np.cross(T, [.2, .9, .1]); A /= np.linalg.norm(A, axis=1, keepdims=True); B = np.cross(T, A)
    out = np.cos(a)[:, None] * A + np.sin(a)[:, None] * B; amp = (.002 + .0095 * smooth(.10, .45, t)) * rng.uniform(.8, 1.25); w = rng.uniform(.0095, .0135) * (1 - .55 * t ** 3)
    root = (1 - smooth(.10, .35, t))[:, None]; flat = np.cross(T, (path - hc) / hr); flat /= np.linalg.norm(flat, axis=1, keepdims=True) + 1e-9   # lie flat on the scalp, then curl
    across = T * .80 + np.cross(T, out) * .60; across = across * (1 - root) + flat * root; across /= np.linalg.norm(across, axis=1, keepdims=True)
    c = path + out * amp[:, None]; v = np.stack([c - across * w[:, None], c + across * w[:, None]], 1).reshape(-1, 3); band = rng.integers(0, 4)
    u = np.stack([np.tile([band * .25 + .01, band * .25 + .24], m), np.repeat(1 - t, 2)], 1)
    M.add(v, [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(m - 1)], u)
hair = M.obj('Hair')
def hairW(P): h = smooth(1.36, 1.50, P[:, 2]); return {'Head': h, 'Chest': 1 - h}
weights(hair, hairW); tag(hair, FIXED); stage('hair')

# ---------------------------------------------------------------- 6. paint the atlas from 3D position
LN = normals(cloth)[vi]; vals = np.concatenate([LP, LN, Lreg[:, None]], 1); G, mask = raster(cloth, SIZE, vals); stage('rasterised')
def paint(Q):          # colour + smoothness for a chunk of texels
    P = Q[:, :3].astype(float); Nn = Q[:, 3:6]; rg = np.rint(Q[:, 6]).astype(int); X = np.abs(P[:, 0]); y, z = P[:, 1], P[:, 2]; S = np.stack([X, y, z], 1); n1 = fbm(P, 38, 4, 1); n2 = fbm(P, 160, 3, 5)
    col = np.zeros((len(P), 3)); sm = np.full(len(P), .15)
    mix = lambda c, k, w: c * (1 - np.clip(w, 0, 1)[:, None]) + np.asarray(k) * np.clip(w, 0, 1)[:, None]
    sk = np.tile([.70, .675, .665], (len(P), 1)) * (.86 + .22 * n1)[:, None]; sk *= (.95 + .1 * n2)[:, None]
    sk = mix(sk, (.42, .36, .46), .55 * smooth(.60, .72, n1))                                            # mottled, bloodless patches
    vein = np.abs(noise3(P + .01 * (noise3(P, 60, 3)[:, None] - .5), 55, 9) - .5); vz = np.maximum(gauss(S, (.06, -.09, 1.60), (.035, .05, .03)), gauss(S, (.05, -.06, 1.44), (.05, .09, .05))); vz = np.maximum(vz, .8 * (z < .96) * (X > .28))
    sk = mix(sk, (.33, .27, .42), .6 * vz * (1 - smooth(.0, .035, vein)))
    eye = gauss(S, (.0329, -.132, 1.5715), (.021, .03, .0125)); sk = mix(sk, (.15, .055, .075), .95 * smooth(.12, .75, eye)); sk = mix(sk, (.45, .08, .08), .5 * smooth(.72, .97, eye))
    sk = mix(sk, (.34, .29, .34), .65 * gauss(S, (.052, -.108, 1.506), (.017, .035, .022)))                 # cheek hollows
    sk = mix(sk, (.12, .10, .11), .9 * (gauss(np.stack([X, y, z - (1.594 + .30 * (X - .02))], 1), (.036, -.135, 0), (.020, .03, .0035))))  # brows
    front = y < -.105; half = np.clip(1 - (X / .029) ** 2, 0, 1); lip = front * smooth(0, .25, half) * smooth(.013, .009, np.abs(z - 1.5035) / (.35 + .65 * np.sqrt(half + 1e-6)))
    sk = mix(sk, (.36, .035, .05), .92 * lip)
    smear = front * smooth(.42, .62, fbm(P * [1, 1, .55], 95, 3, 21) + .55 * gauss(S, (0, -.15, 1.497), (.030, .06, .014)) - .12) * gauss(S, (0, -.15, 1.492), (.036, .07, .022)); smear = smooth(.12, .4, smear)
    run = np.zeros(len(P))
    for x0, L in DRIPS + [(.008, .10), (-.006, .13), (-.017, .09)]:
        w = .0021 * (.7 + .6 * noise3(P, 90, 4)); run = np.maximum(run, (y < -.05) * (np.abs(P[:, 0] - x0 - .0016 * np.sin(z * 260 + x0 * 90)) < w) * (z < 1.503) * (z > 1.500 - L * 1.05))
    splat = smooth(.70, .75, noise3(P, 85, 31)) * gauss(S, (0, -.05, 1.33), (.10, .2, .12)); splat = np.maximum(splat, (X > .28) * (z < .84) * smooth(.52, .66, fbm(P, 70, 3, 44)) * smooth(.84, .77, z) * .9)
    bl = np.clip(np.maximum(np.maximum(smear, run), splat), 0, 1); bcol = np.array([.30, .006, .012]) * (1.25 - .7 * n1)[:, None]
    sk = sk * (1 - bl[:, None]) + bcol * bl[:, None]
    tips = np.array([FING[f][1] for f in FING]); nail = np.zeros(len(P))
    for t in tips: nail = np.maximum(nail, smooth(.020, .013, np.linalg.norm(S - t, axis=1)))
    sk = mix(sk, (.035, .025, .03), nail)
    weave = .82 + .18 * np.sin(z * 2600) * np.sin((P[:, 0] + y) * 2600); wear = fbm(P, 24, 4, 12)
    sh = np.array([.060, .052, .062]) * np.ones((len(P), 1)); vest = (X < .165) & (z < 1.40); damask = smooth(.50, .56, noise3(np.stack([np.abs(((P[:, 0] * 22) % 1) - .5) * 2, y * 0, z * 22], 1), 2.2, 3))
    sh = np.where(vest[:, None], np.array([.165, .018, .030]) * (.65 + .75 * damask)[:, None], sh); sh = mix(sh, (.42, .34, .20), ((X < .0055) & (y < 0) & (((z * 28) % 1) < .32)) * 1.)
    sh = mix(sh, (.10, .004, .008), .85 * smooth(.56, .66, fbm(P, 30, 3, 77)) * (z > 1.08) * (y < 0))
    pa = np.array([.055, .053, .062]) * np.ones((len(P), 1)); bo = np.array([.050, .034, .030]) * np.ones((len(P), 1)); bo = mix(bo, (.16, .13, .10), .7 * (z < .02))
    cl = np.array([.050, .042, .052]) * np.ones((len(P), 1)); inner = (np.einsum('ij,ij->i', Nn[:, :2], P[:, :2]) < 0); cl = mix(cl, (.19, .012, .024), ((z > 1.38) & (np.hypot(P[:, 0], P[:, 1]) > 0)) * .75)
    for r, c in ((SHIRT, sh), (PANTS, pa), (BOOT, bo), (CLOAK, cl)):
        m = rg == r; col[m] = (c * (weave * (.55 + .95 * wear))[:, None])[m]
        dust = smooth(.75, .0, z) * smooth(.45, .75, fbm(P, 14, 4, 66)); col[m] = mix(col, (.17, .155, .14), .55 * dust)[m]
    sm[rg == BOOT] = .45; sk_m = rg == SKIN; col[sk_m] = sk[sk_m]; sm[sk_m] = (.36 + .5 * bl + .3 * nail)[sk_m]
    return col, sm
allQ = G[mask]; del G; res = [paint(allQ[i:i+120000]) for i in range(0, len(allQ), 120000)]; col = np.concatenate([r[0] for r in res]); sm = np.concatenate([r[1] for r in res]); del allQ, res
stage('painted')
A = np.zeros((SIZE, SIZE, 3), np.float32); A[mask] = col; A = dilate(A, mask); MS = np.zeros((SIZE, SIZE, 1), np.float32); MS[mask] = sm[:, None]; MS = dilate(MS, mask); E_ = np.zeros((SIZE, SIZE, 3), np.float32)
def area_px(n):
    x, y0, w, h = [int(round(q * SIZE)) for q in PATCH[n]]; gx, gy = np.meshgrid(np.linspace(0, 1, w), np.linspace(0, 1, h)); return (slice(y0, y0+h), slice(x, x+w)), gx, gy
s_, gx, gy = area_px('eye'); r = np.hypot(gx-.5, gy-.5) / .48 * 90; th = np.arctan2(gy-.5, gx-.5); fib = noise3(np.stack([np.cos(th)*7, np.sin(th)*7, r*.05], -1), 2.3, 2)
scl = np.array([.55, .30, .28])[None, None] * (1 - .55 * smooth(35, 70, r))[..., None]; iris = np.array([1, .10, .03]) * (.55 + .7 * fib)[..., None]; pup = np.hypot((gx-.5) * 2.3, (gy-.5) * .75) / .48 * 90 < 13
im = smooth(37, 33, r)[..., None]; e = scl * (1 - im) + iris * im; e[pup] = .005; A[s_] = e; E_[s_] = iris * im * np.where(pup, 0, 1)[..., None] + scl * [.12, 0, 0] * (1 - im); MS[s_] = .9
s_, gx, gy = area_px('hair'); st = noise3(np.stack([gx * 60, gy * 3, gx * 0], -1), 1, 8); A[s_] = np.array([.060, .040, .040]) * (.45 + 1.2 * st)[..., None]; MS[s_] = .35
# separate cut-out hair texture: 4 bands of strand clumps, root at the top
HW, HH = 512, 1024; gx, gy = np.meshgrid((np.arange(HW) + .5) / HW, (np.arange(HH) + .5) / HH); bx = (gx * 4) % 1; band = np.floor(gx * 4)
stv = noise3(np.stack([gx * 150, gy * 5, band * 9], -1), 1, 8) * .6 + noise3(np.stack([gx * 330, gy * 9, band * 5], -1), 1, 18) * .4; edge = np.abs(bx - .5) * 2; tip = smooth(.0, .30, gy)
al = (stv * .75 + .62 * tip + .12 - smooth(.50, 1.0, edge) * 1.05 - (1 - tip) * edge * .5) > .60
hcol = np.array([.105, .066, .062]) * (.25 + 1.75 * stv ** 1.4)[..., None] + np.array([.10, .008, .014]) * (smooth(.5, 0, gy) * .9)[..., None]
hair_img = save_png('VampireHair', np.concatenate([hcol, al[..., None].astype(float)], 2))
s_, gx, gy = area_px('fang'); f = np.array([.90, .86, .74]) * (.8 + .2 * gy)[..., None]; bt = smooth(.42, .12, gy + .22 * noise3(np.stack([gx*4, gy*2, gx*0], -1), 2, 3))[..., None]; A[s_] = f * (1 - bt) + np.array([.42, .008, .015]) * bt; MS[s_] = .85
s_, gx, gy = area_px('blood'); A[s_] = np.array([.40, .006, .014]); MS[s_] = .95
base = save_png('Vampire_BaseColor', A); emi = save_png('Vampire_Emission', E_); save_png('Vampire_MetallicSmoothness', np.concatenate([np.zeros((SIZE, SIZE, 3)), MS], 2), False)
mat = material('M_Vampire', base, emi, rough=.72, strength=6); hmat = material('M_VampireHair', hair_img, rough=.55); nt = hmat.node_tree
cl_ = nt.nodes.new('ShaderNodeMath'); cl_.operation = 'GREATER_THAN'; cl_.inputs[1].default_value = .5
nt.links.new(next(n for n in nt.nodes if n.type == 'TEX_IMAGE').outputs['Alpha'], cl_.inputs[0]); nt.links.new(cl_.outputs[0], next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Alpha']); stage('textures')

# ---------------------------------------------------------------- 7. first-person VR hands (same atlas) with "Grip" and "Cast" blend shapes
def lbs(P, W, sx, curl, spread=0.0):
    """Curl the fingers of a posed copy using the rig's own weights. curl = degrees per joint."""
    out = np.zeros_like(P); used = np.zeros(len(P)); rot = lambda a: np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
    for fi, f in enumerate(FING):
        Mx = np.eye(4)
        for kj in range(3):
            j = JOINT[f][kj] * [sx, 1, 1]; an = math.radians(curl[kj]) * sx * (.55 if f == 'Thumb' else 1); T = np.eye(4); R3 = rot(an)
            if kj == 0 and spread and f != 'Thumb':
                b = math.radians(spread * (fi - 1.5)); R3 = R3 @ np.array([[1, 0, 0], [0, math.cos(b), -math.sin(b)], [0, math.sin(b), math.cos(b)]])
            T[:3, :3] = R3; T[:3, 3] = j - R3 @ j; Mx = Mx @ T; w = W.get(f'{f}{kj+1}')
            if w is not None: out += w[:, None] * (P @ Mx[:3, :3].T + Mx[:3, 3]); used += w
    return out + (1 - np.clip(used, 0, 1))[:, None] * P
hands = []
for s, sx in (('Left', 1), ('Right', -1)):
    h = dup(cloth, s + 'VampireHand'); keep_faces(h, lambda c: (c[:, 0] * sx > .27) & (((c[:, 2] < 1.02) & (reg == SHIRT)) | ((c[:, 2] < .95) & (reg == SKIN))) & (c[:, 2] > .70))
    P = coords(h); P0 = P.copy(); W = {}; names = {g.index: g.name for g in h.vertex_groups}
    for v in h.data.vertices:
        t = sum(g.weight for g in v.groups) or 1
        for g in v.groups:
            nm = names[g.group]
            if nm.startswith(s): W.setdefault(nm[len(s):], np.zeros(len(P)))[v.index] = g.weight / t
    # sharpen fingertips into claws
    for f in FING:
        t = np.array(FING[f][1]) * [sx, 1, 1]; j = JOINT[f][2] * [sx, 1, 1]; d = (t - j) / np.linalg.norm(t - j); a = smooth(-.010, .003, (P - t) @ d) * (np.linalg.norm(P - t, axis=1) < .02); c = t + np.outer((P - t) @ d, d)
        P += a[:, None] * ((c - P) * .62 + d * .013)
    origin = np.array([.366 * sx, -.048, .912])
    def fwd(P): p = P - origin; return np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1)    # fingers (-Z) -> forward (-Y); thumb (-Y) -> up
    tilt = math.radians(-24)                                                          # level the natural downward angle of the hand
    def lay(P): p = fwd(P); c, q = math.cos(tilt), math.sin(tilt); return np.stack([p[:, 0], p[:, 1]*c - p[:, 2]*q, p[:, 1]*q + p[:, 2]*c], 1)
    h.vertex_groups.clear(); h.parent = None
    for mod in list(h.modifiers): h.modifiers.remove(mod)
    set_coords(h, lay(lbs(P, W, sx, (12, 16, 12)))); h.shape_key_add(name='Basis')
    for nm, cv, sp in (('Grip', (58, 72, 48), 0), ('Cast', (-6, 34, 26), 7)):
        kb = h.shape_key_add(name=nm); kb.data.foreach_set('co', lay(lbs(P, W, sx, cv, sp)).ravel())
    h.data.materials.clear(); h.data.materials.append(mat); hands.append(h)

# ---------------------------------------------------------------- 8. join, bind, animate
for o in parts: o.data.materials.clear(); o.data.materials.append(mat); o.data.polygons.foreach_set('material_index', [0] * len(o.data.polygons))
hair.data.materials.clear(); hair.data.materials.append(hmat); vamp = join(parts + [hair], 'Vampire'); print('MATS', [m.name for m in vamp.data.materials]); vamp.data.polygons.foreach_set('use_smooth', [True] * len(vamp.data.polygons))
for mod in list(vamp.modifiers): vamp.modifiers.remove(mod)
vamp.parent = rig; vamp.modifiers.new('Armature', 'ARMATURE').object = rig
bpy.context.scene.render.fps = 30; rig.animation_data_create()
from mathutils import Quaternion, Matrix
for pb in rig.pose.bones: pb.rotation_mode = 'QUATERNION'
def turn(b, axis, deg):   # rotation about an armature-space axis, expressed in bone space
    pb = rig.pose.bones[b]; R = pb.bone.matrix_local.to_3x3(); pb.rotation_quaternion = (Quaternion(R.inverted() @ Vector(axis), math.radians(deg)) @ pb.rotation_quaternion).normalized()
def clip(name, frames, fn, step):
    a = bpy.data.actions.new(name); a.use_fake_user = True; rig.animation_data.action = a
    for fr in list(range(0, frames, step)) + [frames]:
        for pb in rig.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
        fn(fr / frames); 
        for pb in rig.pose.bones: pb.keyframe_insert('rotation_quaternion', frame=fr, group=pb.name)
    return a
Xx, Yy, Zz = (1, 0, 0), (0, 1, 0), (0, 0, 1)
def fingers(s, sx, c):
    for f in FING:
        for kj in range(3): turn(f'{s}{f}{kj+1}', Yy, sx * c[kj] * (.5 if f == 'Thumb' else 1))
def idle(t):
    b = math.sin(t * 2 * math.pi); b2 = math.sin(t * 4 * math.pi + .6)
    turn('Chest', Xx, 1.4 * b2); turn('Spine', Zz, 1.5 * b); turn('Head', Zz, 7 * b); turn('Head', Xx, 5 + 1.5 * b2)
    for s, sx in (('Left', 1), ('Right', -1)): turn(s+'UpperArm', Yy, sx * (7 + .8 * b2)); turn(s+'LowerArm', Xx, -14 - 2 * b); fingers(s, sx, (10 + 5 * b2, 22, 16))
def cast(t):
    e = float(smooth(0, .28, t) * (1 - smooth(.78, 1, t))); q = math.sin(t * 40) * .8 * e
    turn('Head', Xx, 5 - 10 * e); turn('Chest', Xx, -5 * e)
    for s, sx in (('Left', 1), ('Right', -1)):
        turn(s+'UpperArm', Yy, sx * (7 * (1-e) - 8 * e)); turn(s+'UpperArm', Xx, -62 * e + q); turn(s+'LowerArm', Xx, -14 - 26 * e); turn(s+'Hand', Xx, -8 * e); fingers(s, sx, (10 - 20 * e, 22 + 10 * e, 16 + 8 * e))
acts = [clip('Idle', 120, idle, 6), clip('Cast', 90, cast, 3)]
stage('animation'); rig.animation_data.action = acts[0]; bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, 120
export([rig, vamp], 'Characters', 'Vampire', anim=True); export(hands, 'Characters', 'VampireHands')
for h in hands: h.hide_render = True
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'BlenderSource', 'Vampire.blend'), compress=True); stage('done')
