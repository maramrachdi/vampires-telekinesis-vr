"""Forest, magic stones, key, castle, animals, sky discs. All low-poly, one shared 1k tiling atlas ("Trim") + vertex-free materials.
run: blender -b --factory-startup -P 02_world.py [-- noprev]"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vlib import *
import time; T0 = time.time(); reset(); rng = np.random.default_rng(11)
def stage(n): print(f'STAGE {time.time()-T0:5.1f}s {n}', flush=True)

# ---------------------------------------------------------------- tiling textures (periodic noise by blending wrapped copies)
def tile(fn, n=512):
    g = np.arange(n) / n; x, y = np.meshgrid(g, g); wx, wy = smooth(0, 1, x)[..., None], smooth(0, 1, y)[..., None]
    f = lambda a, b: np.atleast_3d(fn(np.stack([a, b, a * 0], -1)))
    return (f(x, y) * (1-wx) + f(x-1, y) * wx) * (1-wy) + (f(x, y-1) * (1-wx) + f(x-1, y-1) * wx) * wy
def ramp(v, stops):
    v = np.asarray(v)[..., 0]; xs = [s[0] for s in stops]; return np.stack([np.interp(v, xs, [s[1][c] for s in stops]) for c in range(3)], -1)
def normal_map(h, k):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k; n = np.stack([-gx, -gy, np.ones_like(gx)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5
hb = tile(lambda P: fbm(P * [1, .16, 1], 26, 4, 1)); ridge = 1 - np.abs(hb - .5) * 3.2; T_bark = save_png('Bark_BaseColor', ramp(ridge, [(0, (.045, .042, .045)), (.55, (.15, .135, .13)), (1, (.27, .25, .24))])); save_png('Bark_Normal', normal_map(ridge[..., 0], 2.2), False)
hr_ = tile(lambda P: fbm(P, 9, 5, 2)); moss = smooth(.53, .66, tile(lambda P: fbm(P, 5, 4, 7))); c = ramp(hr_, [(.2, (.10, .10, .115)), (.5, (.25, .25, .27)), (.8, (.42, .42, .43))]); c = c * (1 - moss * .7) + np.array([.12, .16, .10]) * moss * .7
T_rock = save_png('Rock_BaseColor', c); save_png('Rock_Normal', normal_map(hr_[..., 0], 5), False)
hg = tile(lambda P: fbm(P, 14, 5, 3)); leaf = smooth(.58, .68, tile(lambda P: noise3(P, 45, 5))); c = ramp(hg, [(.25, (.05, .055, .045)), (.5, (.115, .12, .09)), (.8, (.20, .20, .16))]); c = c * (1 - leaf * .6) + np.array([.20, .13, .08]) * leaf * .6; T_ground = save_png('Ground_BaseColor', c); save_png('Ground_Normal', normal_map(hg[..., 0], 4), False)
hp = tile(lambda P: fbm(P, 20, 4, 13)); T_path = save_png('Path_BaseColor', ramp(hp, [(.25, (.10, .09, .085)), (.5, (.21, .19, .17)), (.8, (.36, .33, .30))]))
n = 512; yy, xx = np.mgrid[0:n, 0:n] / n; rows = 8; r = np.floor(yy * rows); bx = (xx * 4 + .5 * (r % 2)) % 4; col_i = np.floor(bx); fx, fy = bx % 1, (yy * rows) % 1
mort = np.minimum(np.minimum(fx, 1 - fx) * 2, np.minimum(fy, 1 - fy)); hk = smooth(.02, .12, mort + .07 * (tile(lambda P: noise3(P, 40, 6))[..., 0] - .5)); tone = noise3(np.stack([col_i, r, r * 0], -1), 1.7, 4); body_ = hr_[..., 0]
c = (np.array([.29, .285, .30]) * (.55 + .5 * tone + .5 * (body_ - .5))[..., None]) * (.28 + .72 * hk)[..., None]; c = c * (1 - moss * .45) + np.array([.10, .13, .09]) * moss * .45
T_brick = save_png('CastleStone_BaseColor', c); save_png('CastleStone_Normal', normal_map(hk * .7 + body_ * .5, 4), False)
pl = np.floor(xx * 6); fx = (xx * 6) % 1; gr = tile(lambda P: fbm(P * [1, .1, 1], 40, 4, 9))[..., 0]; hk = smooth(0, .08, np.minimum(fx, 1 - fx)); T_wood = save_png('Wood_BaseColor', (np.array([.20, .125, .08]) * (.45 + .9 * gr + .25 * noise3(np.stack([pl, pl * 0, pl * 0], -1), 1.9, 3))[..., None]) * (.25 + .75 * hk)[..., None]); save_png('Wood_Normal', normal_map(hk + gr * .5, 3), False)
# alpha card atlas: left = pine branch, right = grass tuft
n = 512; A = np.zeros((n, n, 4), np.float32); A[..., :3] = (.07, .09, .07)
def line(p, q, w0, w1, col):
    L = int(max(abs(np.array(q) - p)) * n * 1.5) + 2
    for t in np.linspace(0, 1, L):
        x, y = (np.array(p) * (1-t) + np.array(q) * t) * n; w = (w0 * (1-t) + w1 * t) * n; r = int(w) + 1; X0, Y0 = int(x), int(y)
        if not (r + 2 < X0 < n - r - 2 and r < Y0 < n - r - 2) or (p[0] < .5 and X0 > n * .497): continue
        ys, xs = np.mgrid[max(Y0-r, 0):min(Y0+r+1, n), max(X0-r, 0):min(X0+r+1, n)]; m = (xs-x)**2 + (ys-y)**2 <= max(w, .6)**2; A[ys[m], xs[m]] = (*(np.array(col) * (.7 + .6 * t)), 1)
line((.25, .01), (.25, .97), .008, .002, (.10, .08, .07))
for i in range(38):
    y = .04 + i / 38 * .90; L = .225 * (1 - (i / 40) ** 1.7) * rng.uniform(.75, 1)
    for sx in (-1, 1):
        e = np.array([.25 + sx * L, y + .10 * rng.uniform(.5, 1.1)]); line((.25, y), e, .0035, .0015, (.09, .10, .08))
        for t in np.linspace(.15, 1, 9): b = np.array([.25, y]) * (1-t) + e * t; [line(b, b + np.array([sx * .016 + d * .012, .030 * (1 if d else -.6)]), .0022, .001, (.085, .125, .095)) for d in (-1, 0, 1)]
for i in range(60):
    x = rng.uniform(.56, .94); h = rng.uniform(.4, .95); b = rng.uniform(-.10, .10); g = rng.uniform(.8, 1.3); pts = [np.array([np.clip(x + b * t * t, .505, .995), h * t]) for t in np.linspace(0, 1, 6)]
    for j in range(5): line(pts[j], pts[j+1], .007 * (1 - j / 5.2), .007 * (1 - (j+1) / 5.2), np.array([.11, .125, .085]) * g * (.6 + .13 * j))
T_fol = save_png('Foliage', A)
yy, xx = np.mgrid[0:512, 0:512] / 511 * 2 - 1; R = np.hypot(xx, yy); cr = fbm(np.stack([xx, yy, R * 0], -1), 3.2, 5, 3); d = np.zeros_like(R)
for _ in range(26):
    q = rng.uniform(-.8, .8, 2); s = rng.uniform(.03, .16); k = np.hypot(xx - q[0], yy - q[1]) / s; d += np.exp(-((k - 1) / .16) ** 2) * .16 - (k < 1) * .10
limb = np.sqrt(np.clip(1 - R ** 2, 0, 1)); save_png('Moon', np.concatenate([np.clip(np.array([.86, .88, .95]) * (.55 + .75 * (cr - .2) + d)[..., None], .1, 1) * (.55 + .45 * limb)[..., None], smooth(1, .975, R)[..., None]], 2))
stage('textures')

MAT = {'Bark': material('M_Bark', T_bark, rough=.95), 'Rock': material('M_Rock', T_rock, rough=.9), 'Foliage': material('M_Foliage', T_fol, rough=.9), 'Castle': material('M_CastleStone', T_brick, rough=.92), 'Wood': material('M_Wood', T_wood, rough=.8),
       'Iron': material('M_Iron', color=(.055, .055, .065), rough=.42, metal=.9), 'Gold': material('M_KeyGold', color=(.95, .58, .16), rough=.25, metal=1, emission=(1, .5, .1), strength=.5), 'Gem': material('M_KeyGem', color=(.8, .02, .04), rough=.1, emission=(1, .03, .05), strength=5),
       'Stone': material('M_MagicStone', T_rock, rough=.8), 'Rune': material('M_Rune', color=(.05, .2, .3), emission=(.15, .7, 1), strength=4), 'Window': material('M_WindowGlow', color=(.3, .08, .02), emission=(1, .32, .08), strength=3), 'Fur': material('M_Fur', color=(.045, .045, .055), rough=.95), 'Eyes': material('M_AnimalEyes', color=(.4, .3, .02), emission=(1, .75, .15), strength=4)}
nt = MAT['Foliage'].node_tree; g = nt.nodes.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .5; nt.links.new(next(x for x in nt.nodes if x.type == 'TEX_IMAGE').outputs['Alpha'], g.inputs[0]); nt.links.new(g.outputs[0], next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Alpha'])

class Part:
    """Collects geometry per material and emits one multi-material object."""
    def __init__(s): s.m = {}
    def add(s, mat, V, F, U): s.m.setdefault(mat, Merge()).add(V, F, U); return s
    def box(s, mat, c, size, uvs=1.0, rot=0.0, taper=1.0):
        x, y, z = np.array(size) / 2; Vv, Ff, Uu = [], [], []
        for ax, sg in ((0, 1), (0, -1), (1, 1), (1, -1), (2, 1), (2, -1)):
            a, b = [(1, 2), (0, 2), (0, 1)][ax]; h = np.array([x, y, z]); q = []
            for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = np.zeros(3); p[ax] = sg * h[ax]; p[a] = i * h[a]; p[b] = j * h[b]
                if p[2] > 0: p[:2] *= taper
                q.append(p)
            flip = (sg > 0) != (ax != 1); k = len(Vv); Vv += q; Uu += [((p[a] + c[a]) * uvs, (p[b] + c[b]) * uvs) for p in q]; Ff.append((k, k+1, k+2, k+3)[::-1 if flip else 1])
        Vv = np.array(Vv); cc, ss = math.cos(rot), math.sin(rot); Vv = Vv @ np.array([[cc, ss, 0], [-ss, cc, 0], [0, 0, 1]]); return s.add(mat, Vv + c, Ff, np.array(Uu))
    def lathe(s, mat, c, prof, sides, uvs=1.0, flat=True, sq=None):
        """prof = [(radius, z)...]"""
        Vv, Ff, Uu = [], [], []; a = np.arange(sides + 1) / sides * 2 * np.pi; L = 0
        for i in range(len(prof) - 1):
            (r0, z0), (r1, z1) = prof[i], prof[i+1]; dl = math.hypot(r1-r0, z1-z0); rm = max(r0, r1)
            for j in range(sides):
                k = len(Vv); Vv += [(r0*math.cos(a[j]), r0*math.sin(a[j]), z0), (r0*math.cos(a[j+1]), r0*math.sin(a[j+1]), z0), (r1*math.cos(a[j+1]), r1*math.sin(a[j+1]), z1), (r1*math.cos(a[j]), r1*math.sin(a[j]), z1)]
                u0, u1 = a[j] * rm * uvs, a[j+1] * rm * uvs; Uu += [(u0, L*uvs), (u1, L*uvs), (u1, (L+dl)*uvs), (u0, (L+dl)*uvs)]; Ff.append((k, k+1, k+2, k+3))
            L += dl
        return s.add(mat, np.array(Vv) + c, Ff, np.array(Uu))
    def obj(s, name, smooth_shade=False, weld=False):
        os_ = []
        for m, g in s.m.items():
            o = g.obj(name + m, smooth_shade=smooth_shade); o.data.materials.append(MAT[m]); os_.append(o)
        o = join(os_, name) if len(os_) > 1 else os_[0]; o.name = o.data.name = name
        bm = bmesh.new(); bm.from_mesh(o.data)
        if weld: bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6); bm.to_mesh(o.data); bm.free(); return o

# ---------------------------------------------------------------- trees (3 dead/twisted, 2 pines), each with a cheap LOD1
def branchy(P, p, d, L, r, depth, sides, kids, rg):
    n = 7 if depth == 0 else 4; path = [np.array(p, float)]; d = np.array(d, float)
    for i in range(n - 1): d = d + rg.normal(0, .16 if depth == 0 else .26, 3) + [0, 0, .10 if depth else .05]; d /= np.linalg.norm(d); path.append(path[-1] + d * L / (n - 1))
    path = np.array(path); t = np.linspace(0, 1, n); rad = r * (1 - .72 * t)
    if depth == 0: rad[0] *= 1.9; rad[1] *= 1.08
    v, f, u = tube(path, rad, max(sides - depth * 2, 3)); P.add('Bark', v, f, np.stack([u[:, 0] * 2, u[:, 1] * L * .6], 1))
    if depth < 2:
        for k in range(kids[depth]):
            t0 = rg.uniform(.38, .97); q = np.array([np.interp(t0, t, path[:, a]) for a in range(3)]); an = k * 2.4 + rg.uniform(0, 1); branchy(P, q, [math.cos(an), math.sin(an), rg.uniform(.15, .8)], L * rg.uniform(.30, .52), np.interp(t0, t, rad) * .62, depth + 1, sides, kids, rg)
trees = []
for i, h in enumerate((9.5, 11.5, 8.0)):
    for lod, (sd, kd) in enumerate((((9), (10, 4)), ((5), (7, 0)))):
        P = Part(); branchy(P, (0, 0, -.25), (0, 0, 1), h, .30 + .04 * i, 0, sd, kd, np.random.default_rng(40 + i)); trees.append(P.obj(f'TreeDead{i+1}_LOD{lod}', True))
def card(P, base, d, L, w, u0=0.0, u1=.5, droop=.25):
    d = np.array(d, float); d /= np.linalg.norm(d); s = np.cross(d, [0, 0, 1]); s /= np.linalg.norm(s) + 1e-9; b = np.array(base, float); m = b + d * L * .55 + [0, 0, .02 * L]; e = b + d * L - [0, 0, droop * L]
    V = np.array([b - s*w*.5, b + s*w*.5, m - s*w*.5, m + s*w*.5, e - s*w*.5, e + s*w*.5]); P.add('Foliage', V, [(0, 1, 3, 2), (2, 3, 5, 4)], np.array([(u0, 0), (u1, 0), (u0, .55), (u1, .55), (u0, 1), (u1, 1)]))
for i, (h, w) in enumerate(((12, 3.0), (15, 3.4))):
    for lod, (rings, per) in enumerate(((18, 9), (8, 5))):
        rg = np.random.default_rng(60 + i); P = Part(); t = np.linspace(0, 1, 6); path = np.stack([.12 * np.sin(t * 3), .1 * np.sin(t * 4 + 1), -.25 + t * h], 1); v, f, u = tube(path, .24 * (1 - .93 * t) * np.where(t == 0, 1.6, 1), 7 if lod == 0 else 4); P.add('Bark', v, f, np.stack([u[:, 0] * 2, u[:, 1] * h * .5], 1))
        for r in range(rings):
            k = r / (rings - 1); z = h * (.17 + .80 * k); L = w * (1 - .86 * k)
            for j in range(per): a = j / per * 6.283 + r * 1.1 + rg.uniform(-.2, .2); card(P, (0, 0, z), (math.cos(a), math.sin(a), .12), L * rg.uniform(.8, 1.1), L * (.75 if lod == 0 else 1.2))
        trees.append(P.obj(f'TreePine{i+1}_LOD{lod}'))
grass = []
for i in range(2):
    P = Part()
    for j in range(3):
        a = j * math.pi / 3 + i * .4; s = np.array([math.cos(a), math.sin(a), 0]) * .34; h = .42 + .2 * i; P.add('Foliage', np.array([-s, s, s + [0, 0, h], -s + [0, 0, h]]), [(0, 1, 2, 3)], np.array([(.505, 0), (.995, 0), (.995, 1), (.505, 1)]))
    grass.append(P.obj(f'Grass{i+1}'))
stage('trees')

# ---------------------------------------------------------------- rocks, magic stones (whole + matching fractured halves)
def ico(sub):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1); V = np.array([v.co[:] for v in bm.verts]); F = [[v.index for v in f.verts] for f in bm.faces]; bm.free(); return V, F
def boxuv(o, k):
    me = o.data; lay = me.uv_layers.active or me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        a = int(np.argmax(np.abs(p.normal[:]))); ij = [(1, 2), (0, 2), (0, 1)][a]
        for l in p.loop_indices: c = me.vertices[me.loops[l].vertex_index].co; lay.data[l].uv = (c[ij[0]] * k, c[ij[1]] * k)
def rocky(sub, seed, planes, amt):
    rg = np.random.default_rng(seed); V, F = ico(sub)
    for _ in range(planes): d = rg.normal(size=3); d /= np.linalg.norm(d); h = rg.uniform(.62, .88); k = V @ d; V = V - np.outer(np.maximum(k - h, 0), d)
    return V * (1 + amt * (fbm(V, 2.2, 3, seed) - .5))[:, None], F
rocks = []
for i, s in enumerate(((1, .8, .6), (.8, 1.1, .9), (1.3, .9, .5))):
    V, F = rocky(3, 80 + i, 9, .5); o = mesh_obj(f'Rock{i+1}', V * s, F); boxuv(o, .6); o.data.materials.append(MAT['Rock']); rocks.append(o)
stones = []
for i in range(3):
    V, F = rocky(3, 90 + i, 14, .35); V *= .16 * np.array([1, .9, 1.12]); o = mesh_obj(f'MagicStone{i+1}', V, F, smooth_shade=False); boxuv(o, 3); o.data.materials.append(MAT['Stone']); o.data.materials.append(MAT['Rune'])
    c = np.array([p.center[:] for p in o.data.polygons]); vein = np.abs(noise3(c, 13, 50 + i) - .5) < .035; o.data.polygons.foreach_set('material_index', vein.astype(int)); stones.append(o)
    # fracture: recursive random plane cuts -> 9 closed shards, origin at their centroid
    pieces = [o]; rg = np.random.default_rng(100 + i); sh = [dup(o, 'tmp')]
    while len(sh) < 9:
        sh.sort(key=lambda q: -np.prod(q.dimensions[:])); q = sh.pop(0); P = coords(q); pc = P.mean(0); d = rg.normal(size=3); ok = []
        for sg in (1, -1):
            h = dup(q, 'tmp'); bm = bmesh.new(); bm.from_mesh(h.data); r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=pc, plane_no=d * sg, clear_inner=True)
            ed = [e for e in bm.edges if e.is_boundary]; fr = bmesh.ops.holes_fill(bm, edges=ed, sides=0)
            for f in fr['faces']: f.material_index = 1 if rg.random() < .35 else 0
            bm.to_mesh(h.data); bm.free(); h.data.update(); ok.append(h)
        bpy.data.objects.remove(q); sh += [h for h in ok if len(h.data.vertices) > 3]
        bpy.context.view_layer.update()
    for j, h in enumerate(sh):
        P = coords(h); c = P.mean(0); set_coords(h, P - c); h.location = c; h.name = h.data.name = f'Stone{i+1}Shard{j+1}'; boxuv(h, 3); stones.append(h)
stage('stones')

# ---------------------------------------------------------------- the castle key: 26 cm, shaft along -Y (points forward in Unity), origin at the grip
P = Part(); y = lambda a: np.asarray(a)
def ring(c, R, r, n=20, sq=1.0): a = np.linspace(0, 2*np.pi, n + 1); return np.stack([c[0] + R*np.cos(a), c[1] + R*sq*np.sin(a), np.full(n+1, c[2])], 1), np.full(n+1, r)
def tb(mat, path, r, s=8): v, f, u = tube(path, r, s); P.add(mat, v, f, u)
for cx, cy in ((-.030, .030), (.030, .030), (0, .062)): tb('Gold', *ring((cx, cy, 0), .027, .0055))
tb('Gold', *ring((0, .034, 0), .016, .004))
t = np.linspace(0, 1, 13); tb('Gold', np.stack([0*t, .008 - t * .190, 0*t], 1), .0075 + .004 * (np.abs(((t * 12) % 4) - 0) < .1) + .003 * (t < .1), 10)
for yy_, w, h in ((-.150, .034, .012), (-.166, .024, .010), (-.178, .038, .007)): P.box('Gold', (w / 2 + .004, yy_, 0), (w, h, .009), 1)
V, F = ico(2); P.add('Gem', V * [.0125, .0125, .009] + [0, .034, 0], F, V[:, :2]); key = P.obj('CastleKey', True, True)
stage('key')

# ---------------------------------------------------------------- castle: gate front on y=0 facing -Y (faces the path)
C = Part(); K = .5
def merlons(c, half, z, n, axis):
    for i in range(n): u = (i / (n-1) * 2 - 1) * half; p = [c[0], c[1], z + .55]; p[axis] += u; C.box('Castle', p, (.8, .8, 1.1), K)
def arch(w, spring, top, n=8):   # pointed gothic arch outline, right half from spring to apex
    a = np.linspace(0, 1, n + 1); return [(w * (1 - t ** 1.75), spring + (top - spring) * math.sin(t * math.pi / 2)) for t in a]
DW, DS, DT = 1.9, 3.3, 5.4                                   # door half width, spring height, apex
def wall_with_arch(y0, y1, half, H):
    """Flat wall slab pierced by the pointed doorway."""
    out = arch(DW, DS, DT); pts = [(DW, 0)] + out
    for yv, fl in ((y0, 1), (y1, 0)):
        for sx in (1, -1):
            for (x0, z0), (x1, z1) in zip(pts[:-1], pts[1:]):
                q = np.array([(sx*x0, yv, z0), (sx*half, yv, z0), (sx*half, yv, z1), (sx*x1, yv, z1)]); C.add('Castle', q, [(0, 1, 2, 3) if (sx > 0) == bool(fl) else (3, 2, 1, 0)], q[:, [0, 2]] * K)
        q = np.array([(-half, yv, DT), (half, yv, DT), (half, yv, H), (-half, yv, H)]); C.add('Castle', q, [(0, 1, 2, 3) if fl else (3, 2, 1, 0)], q[:, [0, 2]] * K)
    for sx in (1, -1):
        for (x0, z0), (x1, z1) in zip(pts[:-1], pts[1:]): q = np.array([(sx*x0, y0, z0), (sx*x0, y1, z0), (sx*x1, y1, z1), (sx*x1, y0, z1)]); C.add('Castle', q, [(0, 1, 2, 3) if sx < 0 else (3, 2, 1, 0)], np.stack([q[:, 1], q[:, 2]], 1) * K)
wall_with_arch(0, 1.6, 4.2, 9.0); C.box('Castle', (0, .8, 9.2), (9.0, 2.2, .5), K); merlons((0, .1), 3.8, 9.4, 6, 0)
for k, (d, m) in enumerate(((.0, .28), (.30, .20))):         # stepped, projecting arch mouldings
    for sx in (1, -1): p = [(sx*(DW + .12 + d), -.10 + .08*k, z) for z in (0, 1.6)] + [(sx*(x + .12 + d), -.10 + .08*k, z + d * .6) for x, z in arch(DW, DS, DT + .1)]; v, f, u = tube(np.array(p), np.full(len(p), m), 6); C.add('Castle', v, f, u * [1, 6])
def tower(x, y_, r, H, cone, win=()):
    C.lathe('Castle', (x, y_, 0), [(r*1.18, 0), (r*1.12, .9), (r, 1.5), (r, H), (r*1.2, H+.8), (r*1.2, H+1.6)], 12, K); C.lathe('Iron', (x, y_, 0), [(r*1.32, H+1.5), (r*.62, H+1.6+cone*.42), (r*.16, H+1.6+cone*.86), (.02, H+1.6+cone)], 12, K)
    for z, an in win: c, s = math.cos(an), math.sin(an); C.box('Window', (x + c*r*.985, y_ + s*r*.985, z), (.10, .42, 1.3), 1, an); C.box('Castle', (x + c*r*1.0, y_ + s*r*1.0, z - .8), (.4, .8, .2), K, an)
F_ = -math.pi / 2
tower(-5.6, .8, 2.0, 11.5, 6.5, ((7.5, F_), (4.6, F_ + .4))); tower(5.6, .8, 2.0, 11.5, 6.5, ((7.5, F_), (4.6, F_ - .4)))
tower(-16, 2.5, 2.3, 9.5, 6, ((6.5, F_),)); tower(16, 2.5, 2.3, 9.5, 6, ((6.5, F_),)); tower(-6.5, 17, 2.6, 19, 9, ((16, F_), (11, F_ + .3))); tower(7.5, 19, 3.1, 24, 11, ((20, F_), (14.5, F_ - .2), (9, F_)))
for sx in (1, -1):
    C.box('Castle', (sx * 10.8, 2.0, 3.6), (8.6, 1.5, 7.2), K); merlons((sx * 10.8, 1.5), 3.9, 7.2, 6, 0); C.box('Castle', (sx * 16, 12, 3.6), (1.5, 18, 7.2), K)
    for bx_ in (8.6, 12.8): C.box('Castle', (sx * bx_, 1.0, 2.7), (.9, 1.2, 5.4), K, 0, .6)
    for bx_ in (9.9, 11.7): C.box('Window', (sx * bx_, 1.24, 4.6), (.45, .06, 1.5), 1)
C.box('Castle', (0, 18, 6.5), (20, 9, 13), K)
v = np.array([(-10.6, 13, 13), (10.6, 13, 13), (10.6, 18, 19), (-10.6, 18, 19), (10.6, 23, 13), (-10.6, 23, 13)]); C.add('Iron', v, [(0, 1, 2, 3), (3, 2, 4, 5), (1, 4, 2), (5, 0, 3)], v[:, :2] * K)
for x in (-7, -3.5, 0, 3.5, 7): C.box('Window', (x, 13.48, 9), (.8, .06, 3), 1); C.lathe('Castle', (x, 13.42, 0), [(.0, 11.4), (.5, 10.6)], 4, K)
for i in range(4): C.box('Castle', (0, -1.0 - i * .45 + .9, .02 - i * .0 + (3 - i) * .06 - .12), (6.4 + i * .8, 1.4 + i * .5, .12 + (3-i) * .02), K)   # shallow threshold (<= 8 cm) so walking stays smooth
C.box('Castle', (0, 9, -.06), (30, 16, .12), K); C.lathe('Rune', (0, 9, .02), [(1.7, 0), (1.55, .02)], 32, 1)
castle = C.obj('Castle')
doors = []
for nm, sx in (('DoorLeft', 1), ('DoorRight', -1)):          # hinge at the origin; DoorLeft/Right are named from inside the castle; the lock is on DoorRight
    C = Part(); prof = [(DW, 0)] + arch(DW, DS, DT); th = .11
    for yv, fl in ((-th, 1), (th, 0)):
        for (x0, z0), (x1, z1) in zip(prof[:-1], prof[1:]): q = np.array([(0, yv, z0), (x0, yv, z0), (x1, yv, z1), (0, yv, z1)]) * [sx, 1, 1]; C.add('Wood', q, [(0, 1, 2, 3) if (sx > 0) == bool(fl) else (3, 2, 1, 0)], q[:, [0, 2]] * .5)
    q = np.array([(0, -th, 0), (0, th, 0), (0, th, DT), (0, -th, DT)]); C.add('Wood', q, [(0, 1, 2, 3) if sx < 0 else (3, 2, 1, 0)], q[:, 1:] * .5)
    for z, L in ((.7, 1.7), (2.1, 1.7), (3.5, 1.55)):
        C.box('Iron', (sx * (DW - L / 2 - .04), -th - .015, z), (L, .04, .16), 1)
        for s in np.linspace(.15, L - .15, 5): C.lathe('Iron', (sx * (DW - s), 0, 0), [(0, 0)], 3) if False else C.box('Iron', (sx * (DW - s), -th - .045, z), (.07, .05, .07), 1, 0, .6)
    if sx < 0:   # lock plate sits on the right leaf, 1.15 m up; keyhole centre is the Unity "LockSocket"
        C.box('Iron', (-.24, -th - .02, 1.15), (.30, .05, .46), 1); C.box('Gold', (-.24, -th - .05, 1.15), (.20, .02, .34), 1)
    v, f, u = tube(*(lambda pr: (pr[0][:, [0, 2, 1]], pr[1]))(ring((sx * .24, .0, 0), .10, .014, 14)), 6); C.add('Iron', v + [0, -th - .06, 1.62], f, u)
    o = C.obj(nm); P_ = coords(o); set_coords(o, P_ - [sx * DW, 0, 0]); o.location = (sx * DW, .5, 0); doors.append(o)
C = Part(); C.lathe('Iron', (0, 0, 0), [(.0, 0), (.021, .0), (.021, .004), (.0, .004)], 14); C.box('Iron', (0, -.030, .002), (.018, .055, .004), 1); hole = C.obj('Keyhole')
P_ = coords(hole); set_coords(hole, np.stack([P_[:, 0], -P_[:, 2], P_[:, 1]], 1)); hole.location = (-.24, .5 - .11 - .062, 1.15); doors.append(hole)
stage('castle')

# ---------------------------------------------------------------- animals: wolf, raven, bat (rigid parts, animated procedurally in Unity)
animals = []
def blob(P, mat, pts, rad, sides=8, sq=1.0): v, f, u = tube(np.array(pts, float), np.array(rad, float), sides, True); P.add(mat, v, f, u)
def quad(P, mat, pts): q = np.array(pts, float); P.add(mat, q, [tuple(range(len(q)))], q[:, :2])
W = Part(); blob(W, 'Fur', [(0, .52, .66), (0, .42, .70), (0, .15, .70), (0, -.15, .70), (0, -.38, .73), (0, -.52, .84), (0, -.62, .93)], [.10, .165, .165, .20, .225, .185, .125]); wb = W.obj('WolfBody', True); animals.append(wb)
W = Part(); blob(W, 'Fur', [(0, .06, .0), (0, -.02, .02), (0, -.12, .01), (0, -.17, -.02), (0, -.29, -.045), (0, -.33, -.05)], [.09, .125, .112, .066, .046, .026])
for sx in (1, -1): V = np.array([(sx*.03, 0, .08), (sx*.085, 0, .06), (sx*.07, .01, .19), (sx*.06, .05, .07)]); W.add('Fur', V, [(0, 1, 2), (1, 3, 2), (3, 0, 2)], V[:, :2]); V, F = ico(1); W.add('Eyes', V * .013 + [sx*.045, -.135, .04], F, V[:, :2])
o = W.obj('WolfHead', True); o.location = (0, -.64, .97); animals.append(o)
for nm, x, y_ in (('FL', .085, -.34), ('FR', -.085, -.34), ('BL', .085, .40), ('BR', -.085, .40)): W = Part(); b = .05 if nm[0] == 'B' else -.01; blob(W, 'Fur', [(0, 0, .05), (0, -b*.4, -.16), (0, b*1.3, -.36), (0, 0, -.60), (0, -.05, -.655)], [.105, .082, .045, .034, .042], 6); o = W.obj('WolfLeg' + nm, True); o.location = (x, y_, .66); animals.append(o)
W = Part(); blob(W, 'Fur', [(0, 0, 0), (0, .12, -.08), (0, .24, -.22), (0, .30, -.38)], [.05, .095, .085, .015], 6); o = W.obj('WolfTail', True); o.location = (0, .52, .70); animals.append(o)
for nm, span, chord, bl in (('Raven', .42, .17, .19), ('Bat', .30, .15, .07)):
    W = Part(); blob(W, 'Fur', [(0, bl, 0), (0, bl*.4, 0), (0, -bl*.4, .01), (0, -bl*.8, .02), (0, -bl*1.15, .015)], [.015, .035, .042, .028, .004], 6)
    for sx in (1, -1): V, F = ico(1); W.add('Eyes', V * .006 + [sx*.018, -bl*.85, .032], F, V[:, :2])
    if nm == 'Raven': quad(W, 'Fur', [(-.02, bl*.8, 0), (.02, bl*.8, 0), (.05, bl*1.7, 0), (-.05, bl*1.7, 0)])
    animals.append(W.obj(nm + 'Body', True))
    for s, sx in (('L', 1), ('R', -1)):
        W = Part(); e = [(0, -chord*.45), (.45, -chord*.6), (1, -chord*.05)]; tr = [(1, .02), (.78, chord*.5), (.60, chord*.32), (.42, chord*.75), (.22, chord*.45), (0, chord*.55)]
        q = [(sx*a*span, b, 0) for a, b in e + tr]; quad(W, 'Fur', q if sx > 0 else q[::-1]); o = W.obj(nm + 'Wing' + s); o.location = (sx*.025, 0, .015); animals.append(o)
stage('animals')

export(trees + grass + rocks, 'Environment', 'Forest'); export(stones, 'Props', 'MagicStones'); export([key], 'Props', 'CastleKey'); export([castle] + doors, 'Environment', 'Castle'); export(animals, 'Characters', 'Animals')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'BlenderSource', 'World.blend'), compress=True); stage('exported')
if 'noprev' in sys.argv: sys.exit()
allo = trees + grass + rocks + stones + [key, castle] + doors + animals
cam = studio(bg=(.20, .21, .24), res=(600, 450)); s = bpy.context.scene; s.eevee.taa_render_samples = 8
def only(objs): [setattr(o, 'hide_render', o not in objs) for o in allo]
only([castle] + doors); shot(cam, 'castle', (6, -26, 4), (0, 4, 7.5), 30); shot(cam, 'castle_door', (1.2, -6, 1.7), (0, .5, 2.4), 30)
sel = [o for o in trees if 'LOD0' in o.name]; home = {o: o.location.copy() for o in sel + rocks + stones + grass}
for i, o in enumerate(sel): o.location = (i * 7 - 14, 0, 0)
for i, o in enumerate(rocks + grass): o.location = (i * 3 - 6, -9, .4)
only(sel + rocks + grass); shot(cam, 'trees', (0, -34, 6), (0, 0, 6), 32)
st = [o for o in stones if o.name.startswith('Magic')]; h1 = [o for o in stones if o.name.startswith('Stone1')]
for i, o in enumerate(st): o.location = (i * .45 - .7, 0, 0)
for o in h1: o.location = home[o] * 1.5 + Vector((.72, 0, 0))
only(st + h1); shot(cam, 'stones', (0, -1.9, .5), (0, 0, 0), 45); only([key]); shot(cam, 'key', (.12, -.12, .36), (0, -.05, 0), 45); only(animals)
for o in animals:
    if o.name.startswith('Raven'): o.location += Vector((.9, 0, 1.0))
    if o.name.startswith('Bat'): o.location += Vector((-.9, 0, 1.0))
shot(cam, 'animals', (1.6, -2.8, 1.5), (0, 0, .7), 42); stage('previews')
