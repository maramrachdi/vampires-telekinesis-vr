"""The Guide: an ancient hooded hermit who gives the mission. Two objects (body, head) so the head can follow the player.
run: blender -b --factory-startup -P 03_guide.py"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vlib import *
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, 'BlenderSource', 'base', 'human_base.blend')); rng = np.random.default_rng(5)
src = bpy.data.objects['Body']; [bpy.data.objects.remove(bpy.data.objects[n]) for n in ('EyeL', 'EyeR')]
V = coords(src); S = np.stack([np.abs(V[:, 0]), V[:, 1], V[:, 2]], 1); sg = np.sign(V[:, 0])
for c, r, d in (((.050, -.105, 1.508), (.022, .035, .028), (-.013, .008, .002)), ((0, -.16, 1.55), (.010, .02, .022), (0, -.012, -.004)), ((.030, -.135, 1.594), (.024, .02, .010), (0, -.007, -.003)), ((.033, -.13, 1.560), (.016, .02, .008), (0, .004, -.004)), ((0, -.145, 1.463), (.02, .03, .02), (0, -.008, -.006))):
    g = gauss(S, c, r)[:, None] * np.array(d); g[:, 0] *= sg; V += g
V += normals(src) * (.0022 * (np.abs(noise3(V * [1, 1, 2.2], 95, 2) - .5) * 2 - .5) * (V[:, 2] > 1.44))[:, None]; set_coords(src, V)       # wrinkles
SIZE = 1024
def paint(o, name, skin_scale):
    bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=.004); bpy.ops.object.mode_set(mode='OBJECT'); o.select_set(False)
head = dup(src, 'GuideHead'); keep_faces(head, lambda c: (c[:, 2] > 1.42) & (np.hypot(c[:, 0], c[:, 1] + .05) < .14)); hands = dup(src, 'Hands'); keep_faces(hands, lambda c: (np.abs(c[:, 0]) > .30) & (c[:, 2] < .95))
# pose hands forward: right one grips the staff, left one is offered to the player
P = coords(hands); out = P.copy()
for sx in (1, -1):
    m = P[:, 0] * sx > 0; q = P[m] - [.366 * sx, -.048, .912]; a = math.radians(-78 if sx > 0 else -66); c, s = math.cos(a), math.sin(a); q = np.stack([q[:, 0], q[:, 1]*c - q[:, 2]*s, q[:, 1]*s + q[:, 2]*c], 1); q[:, 1] *= 1; out[m] = q + [.30 * sx, -.30, 1.08]
set_coords(hands, out); src.hide_render = True
skin = join([dup(head, 'a'), hands], 'skin'); skin['x'] = 1; paint(skin, 'Guide', 1); me = skin.data
vi = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); G, mask = raster(skin, SIZE, coords(skin)[vi]); P = G[mask].astype(float); X = np.abs(P[:, 0]); S = np.stack([X, P[:, 1], P[:, 2]], 1)
mix = lambda c, k, w: c * (1 - np.clip(w, 0, 1)[:, None]) + np.asarray(k) * np.clip(w, 0, 1)[:, None]
col = np.tile([.46, .40, .355], (len(P), 1)) * (.7 + .55 * fbm(P, 45, 4, 3))[:, None]; wr = np.abs(noise3(P * [1, 1, 2.2], 95, 2) - .5); col = mix(col, (.20, .15, .13), .75 * (1 - smooth(0, .09, wr))); col = mix(col, (.30, .20, .15), .6 * smooth(.62, .70, noise3(P, 140, 8)))
col = mix(col, (.07, .05, .06), .9 * gauss(S, (.033, -.13, 1.572), (.021, .03, .013))); col = mix(col, (.27, .13, .12), .7 * gauss(S, (0, -.15, 1.503), (.022, .03, .007))); col = mix(col, (.10, .08, .08), (P[:, 2] > 1.62) * .5)
A = np.zeros((SIZE, SIZE, 3), np.float32); A[mask] = col; img = save_png('Guide_Skin', dilate(A, mask)); M_skin = material('M_GuideSkin', img, rough=.75)
def tile(fn, n=512):
    g = np.arange(n) / n; x, y = np.meshgrid(g, g); wx, wy = smooth(0, 1, x), smooth(0, 1, y); f = lambda a, b: fn(np.stack([a, b, a * 0], -1)); return (f(x, y)*(1-wx) + f(x-1, y)*wx)*(1-wy) + (f(x, y-1)*(1-wx) + f(x-1, y-1)*wx)*wy
n = tile(lambda p: fbm(p, 7, 5, 4)); yy, xx = np.mgrid[0:512, 0:512]; weave = .85 + .15 * np.sin(xx * np.pi / 2) * np.sin(yy * np.pi / 2); T_robe = save_png('Guide_Robe', np.array([.215, .185, .155]) * ((.35 + 1.1 * n) * weave)[..., None])
M_robe = material('M_GuideRobe', T_robe, rough=.95); M_beard = material('M_GuideBeard', color=(.50, .49, .47), rough=.9); M_eye = material('M_GuideEyes', color=(.7, .85, .9), emission=(.45, .85, 1), strength=3); M_wood = material('M_GuideStaff', color=(.13, .085, .055), rough=.85); M_cry = material('M_GuideCrystal', color=(.1, .3, .5), emission=(.25, .65, 1), strength=4)
def loft(name, zs, rx, ry, cy, half, cols, fold, jag=0, mat=M_robe, closed=True, freq=13):
    t = np.linspace(-1, 1, cols); V = []; n = len(zs)
    for r, z in enumerate(zs):
        k = r / (n - 1); f = 1 + fold[r] * (np.sin(np.pi * t * freq) + .5 * np.sin(np.pi * t * (freq * 2 - 3) + 1)); V.append(np.stack([np.sin(t * half[r]) * rx[r] * f, cy[r] + np.cos(t * half[r]) * ry[r] * f, z + jag * k ** 4 * rng.uniform(0, 1, cols)], 1))
    V = np.concatenate(V); F = [(r*cols+c, r*cols+c+1, (r+1)*cols+c+1, (r+1)*cols+c) for r in range(n-1) for c in range(cols-1)]; uv = np.stack([np.tile(np.linspace(0, 3, cols), n), np.repeat(np.linspace(3, 0, n), cols)], 1); o = mesh_obj(name, V, F, uv); o.data.materials.append(mat); return o
k = np.linspace(0, 1, 14); full = np.full(14, np.pi); robe = loft('Robe', 1.43 - k * 1.43, .10 + .125 * smooth(0, .10, k) + .17 * k ** 1.4, .085 + .06 * smooth(0, .12, k) + .19 * k ** 1.3, -.005 - .03 * k, full, 64, .055 * k ** .7, .07)
rope = loft('Rope', np.array([1.03, 1.0, .97]), np.full(3, .262), np.full(3, .195), np.full(3, -.02), np.full(3, np.pi), 40, np.zeros(3), 0, M_wood); mantle_k = np.linspace(0, 1, 7); mantle = loft('Mantle', 1.455 - mantle_k * .33, .095 + .255 * mantle_k ** .55, .10 + .115 * mantle_k ** .7, -.01 + 0 * mantle_k, np.full(7, np.pi), 52, .035 * mantle_k, .07)
parts = [robe, rope, mantle]
for sx in (1, -1):   # wide hanging sleeves
    t = np.linspace(0, 1, 9); path = np.stack([sx * (.17 + .13 * np.sin(t * 1.57)), .0 - .27 * t ** 1.3, 1.34 - .52 * t + .25 * t ** 2.2], 1); v, f, u = tube(path, .075 + .055 * t ** 2, 14); v = v.reshape(9, 14, 3); low = np.clip(path[:, None, 2] - v[..., 2], 0, 1); v[..., 2] -= low * (t[:, None] ** 2) * 1.1; o = mesh_obj('Sleeve', v.reshape(-1, 3), f, u * [2, 3]); o.data.materials.append(M_robe); parts.append(o)
t = np.linspace(0, 1, 12); v, f, u = tube(np.stack([-.315 + .012 * np.sin(t * 9), -.385 + .01 * np.sin(t * 7 + 1), t * 1.92], 1), .017 + .004 * np.sin(t * 23) + .006 * t, 8, True); o = mesh_obj('Staff', v, f, u); o.data.materials.append(M_wood); parts.append(o)
for a in range(3): th = np.linspace(0, 1, 8); an = a * 2.094; rr = .055 * np.sin(th * 2.9); v, f, u = tube(np.stack([-.31 + rr * np.cos(an), -.385 + rr * np.sin(an), 1.90 + th * .20], 1), .010 * (1 - .7 * th), 5, True); o = mesh_obj('Claw', v, f, u); o.data.materials.append(M_wood); parts.append(o)
v = np.array([(0, 0, -.06), (.028, 0, 0), (0, .028, 0), (-.028, 0, 0), (0, -.028, 0), (0, 0, .075)]) + [-.31, -.385, 2.0]; o = mesh_obj('Crystal', v, [(0, 2, 1), (0, 3, 2), (0, 4, 3), (0, 1, 4), (5, 1, 2), (5, 2, 3), (5, 3, 4), (5, 4, 1)], np.zeros((6, 2)), False); o.data.materials.append(M_cry); parts.append(o)
skin.data.materials.clear(); skin.data.materials.append(M_skin); hd = dup(skin, 'HeadSkin'); keep_faces(hd, lambda c: c[:, 2] > 1.40); keep_faces(skin, lambda c: c[:, 2] < 1.40); parts.append(skin); body = join(parts, 'GuideBody')
hp = [hd]; M = Merge(); d = np.array([[math.sin(a)*math.cos(b), -math.cos(a), math.sin(a)*math.sin(b)] for a in np.linspace(0, 1.5, 6) for b in np.linspace(0, 6.283, 13)[:-1]])
for sx in (1, -1): M.add(d * .0126 + [sx*.0329, -.1222, 1.5737], [(i*12+j, (i+1)*12+j, (i+1)*12+(j+1) % 12, i*12+(j+1) % 12) for i in range(5) for j in range(12)], d[:, :2])
o = M.obj('Eyes'); o.data.materials.append(M_eye); hp.append(o)
M = Merge()                                                                                  # long layered beard and brows
for i in range(120):
    x = rng.uniform(-.052, .052); u0 = abs(x) / .052; z0 = 1.476 + .030 * u0 ** 2 + rng.uniform(-.012, .010); y0 = -.146 + .055 * u0 ** 2; L = (.27 - .13 * u0) * rng.uniform(.7, 1.05); t = np.linspace(0, 1, 7); path = np.stack([x * (1 - .55 * t) + .006 * np.sin(t * 8 + i), y0 - .030 * np.sin(t * 2.4) + .012 * t + rng.uniform(-.006, .004), z0 - L * t], 1); v, f, u = tube(path, .0062 * (1 - .85 * t ** 1.5), 3); M.add(v, f, u)
for sx in (1, -1):
    for i in range(16): t = np.linspace(0, 1, 5); x = .014 + .040 * i / 15; path = np.stack([sx * (x + .016 * t), -.147 + .026 * (i / 15) ** 2 - .004 * t, 1.594 + .003 * i / 15 - .010 * t ** 2], 1); v, f, u = tube(path, .0026 * (1 - .8 * t), 3); M.add(v, f, u)
    for i in range(14): t = np.linspace(0, 1, 6); x = .004 + .002 * i; path = np.stack([sx * (x + .030 * t), -.158 + .02 * t, 1.518 - .060 * t ** 1.4 - .002 * i], 1); v, f, u = tube(path, .0045 * (1 - .8 * t), 3); M.add(v, f, u)
o = M.obj('Beard'); o.data.materials.append(M_beard); hp.append(o)
k = np.linspace(0, 1, 12); th = np.linspace(-1, 1, 27); V = []                                 # deep hood: arcs over the head swept from the front rim to the back
for i, q in enumerate(k):
    y = -.185 + .285 * q; w = .122 * (1 - .62 * smooth(.45, 1, q)); h = 1.712 + .035 * math.sin(q * 2.2) - .16 * smooth(.55, 1, q); b = 1.40; V.append(np.stack([np.sin(th * 2.05) * w * (1 + .10 * (np.abs(th) > .8)), y + .05 * np.abs(th) ** 3 * (1 - q), b + (h - b) * np.clip((np.cos(th * 2.05) + .46) / 1.46, 0, 1) ** .62 + .006 * np.sin(th * 21 + q * 6) * q], 1))
V = np.concatenate(V); V[(np.tile(np.abs(th), 12) < .05) & (np.repeat(k, 27) < .05), 2] += .012; F = [(i*27+j, i*27+j+1, (i+1)*27+j+1, (i+1)*27+j) for i in range(11) for j in range(26)]; o = mesh_obj('Hood', V, F, np.stack([np.tile(th, 12), np.repeat(k, 27)], 1)); o.data.materials.append(M_robe); hp.append(o)
hm = join(hp, 'GuideHead_'); bpy.data.objects.remove(head); hm.name = 'GuideHead'; P = coords(hm); pivot = np.array([0, -.03, 1.47]); set_coords(hm, P - pivot); hm.location = pivot
export([body, hm], 'Characters', 'Guide'); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'BlenderSource', 'Guide.blend'), compress=True)
cam = studio(bg=(.16, .17, .20), res=(480, 600)); bpy.context.scene.eevee.taa_render_samples = 16; shot(cam, 'guide_front', (.9, -3.2, 1.4), (0, -.1, 1.0), 50); shot(cam, 'guide_face', (.25, -1.25, 1.58), (0, -.05, 1.52), 62)
