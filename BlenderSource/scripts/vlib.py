"""Shared helpers for The Vampire's Telekinesis asset pipeline (Blender 5.x, headless)."""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MODELS = os.path.join(ROOT, 'Assets', '_Vampire', 'Models')
TEX = os.path.join(ROOT, 'Assets', '_Vampire', 'Textures')
PREV = os.path.join(ROOT, 'BlenderSource', 'previews')

# ---------- maths ----------
def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def gauss(P, c, r):
    d = (np.asarray(P) - np.asarray(c)) / np.asarray(r); return np.exp(-(d * d).sum(-1))

def noise3(P, scale=1.0, seed=0):
    """Trilinear value noise in [0,1] on Nx3 points."""
    P = np.asarray(P, float) * scale + 57.3; i = np.floor(P).astype(np.int64); f = P - i; f = f * f * (3 - 2 * f)
    def h(o):
        q = i + np.array(o)
        n = (q[..., 0] * 374761393 + q[..., 1] * 668265263 + q[..., 2] * 2147483647 + seed * 1274126177) & 0xffffffff
        n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
        return ((n ^ (n >> 16)) & 0xffff) / 65535.0
    x, y, z = f[..., 0], f[..., 1], f[..., 2]
    l = lambda a, b, t: a + (b - a) * t
    return l(l(l(h((0,0,0)), h((1,0,0)), x), l(h((0,1,0)), h((1,1,0)), x), y),
             l(l(h((0,0,1)), h((1,0,1)), x), l(h((0,1,1)), h((1,1,1)), x), y), z)

def fbm(P, scale=1.0, octaves=4, seed=0):
    s = 0; a = .5; t = 0
    for o in range(octaves): s = s + a * noise3(P, scale * 2 ** o, seed + o); t += a; a *= .5
    return s / t

# ---------- scene / mesh ----------
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def link(o):
    bpy.context.scene.collection.objects.link(o); return o

def mesh_obj(name, V, F, uvs=None, smooth_shade=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, v)) for v in V], [], [tuple(map(int, f)) for f in F]); me.update()
    if uvs is not None:                      # per-vertex uvs
        lay = me.uv_layers.new(name='UVMap'); uvs = np.asarray(uvs, float)
        idx = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', idx)
        lay.data.foreach_set('uv', uvs[idx].ravel())
    if smooth_shade: me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    return link(bpy.data.objects.new(name, me))

def coords(o):
    a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)

def set_coords(o, V):
    o.data.vertices.foreach_set('co', np.asarray(V, float).ravel()); o.data.update()

def normals(o):
    a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('normal', a); return a.reshape(-1, 3)

def keep_faces(o, pred):
    """Delete faces whose centre fails pred(centres Nx3)->bool mask."""
    c = np.array([p.center[:] for p in o.data.polygons]); ok = pred(c)
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.where(~ok)[0]], context='FACES')
    bm.to_mesh(o.data); bm.free()

def border_verts(o):
    from collections import Counter
    c = Counter(k for p in o.data.polygons for k in p.edge_keys)
    return np.array(sorted({v for k, n in c.items() if n == 1 for v in k}), int)

def dup(o, name):
    n = o.copy(); n.data = o.data.copy(); n.name = name; return link(n)

def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    objs[0].name = name; objs[0].data.name = name; return objs[0]

def tube(path, radii, sides=3, cap=False, twist=0.0):
    """Tube along path; returns V, F, and per-vertex (u around, v along)."""
    path = np.asarray(path, float); n = len(path); T = np.gradient(path, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-9
    ref = np.array([0.31, 0.95, 0.12]); A = np.cross(T, ref); A /= np.linalg.norm(A, axis=1, keepdims=True) + 1e-9
    B = np.cross(T, A); a = np.arange(sides) / sides * 2 * np.pi
    V = (path[:, None] + np.asarray(radii)[:, None, None] * (np.cos(a)[None, :, None] * A[:, None] + np.sin(a)[None, :, None] * B[:, None])).reshape(-1, 3)
    F = [(i*sides+j, i*sides+(j+1) % sides, (i+1)*sides+(j+1) % sides, (i+1)*sides+j) for i in range(n-1) for j in range(sides)]
    if cap: F += [tuple(range(sides))[::-1], tuple((n-1)*sides+j for j in range(sides))]
    uv = np.stack([np.tile(np.arange(sides) / sides, n), np.repeat(np.linspace(0, 1, n), sides)], 1)
    return V, F, uv

class Merge:
    def __init__(s): s.V, s.F, s.U, s.n = [], [], [], 0
    def add(s, V, F, U):
        s.V.append(np.asarray(V)); s.U.append(np.asarray(U)); s.F += [tuple(i + s.n for i in f) for f in F]; s.n += len(V)
    def obj(s, name, **k): return mesh_obj(name, np.concatenate(s.V), s.F, np.concatenate(s.U), **k)

# ---------- textures ----------
def raster(o, size, layer_values):
    """Rasterise per-loop vectors (len(loops) x C) of object o into a size x size x C UV-space map + mask."""
    me = o.data; me.calc_loop_triangles()
    tl = np.empty(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('loops', tl); tl = tl.reshape(-1, 3)
    uv = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) * size - .5
    C = layer_values.shape[1]; out = np.zeros((size, size, C), np.float32); mask = np.zeros((size, size), bool)
    for t in tl:
        a, b, c = uv[t]; lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1, 0)
        hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1, size - 1)
        if (hi < lo).any(): continue
        X, Y = np.meshgrid(np.arange(lo[0], hi[0]+1), np.arange(lo[1], hi[1]+1))
        d = (b[0]-a[0])*(c[1]-a[1]) - (c[0]-a[0])*(b[1]-a[1])
        if abs(d) < 1e-9: continue
        w1 = ((X-a[0])*(c[1]-a[1]) - (c[0]-a[0])*(Y-a[1])) / d; w2 = ((b[0]-a[0])*(Y-a[1]) - (X-a[0])*(b[1]-a[1])) / d
        w0 = 1 - w1 - w2; e = -.12; m = (w0 >= e) & (w1 >= e) & (w2 >= e)
        L = layer_values[t]; out[Y[m], X[m]] = w0[m][:, None]*L[0] + w1[m][:, None]*L[1] + w2[m][:, None]*L[2]; mask[Y[m], X[m]] = True
    return out, mask

def dilate(img, mask, n=8):
    img = img.copy(); mask = mask.copy()
    for _ in range(n):
        for ax, s in ((0, 1), (0, -1), (1, 1), (1, -1)):
            m2 = np.roll(mask, s, ax); new = m2 & ~mask; img[new] = np.roll(img, s, ax)[new]; mask |= new
    return img

def save_png(name, arr, srgb=True):
    """arr HxWx3/4 floats in display space, row 0 = bottom (UV origin)."""
    h, w = arr.shape[:2]; rgba = np.ones((h, w, 4), np.float32); rgba[..., :arr.shape[2]] = np.clip(arr, 0, 1)
    im = bpy.data.images.new(name, w, h, alpha=True, float_buffer=False)
    if not srgb: im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(rgba.ravel()); path = os.path.join(TEX, name + '.png')
    im.filepath_raw = path; im.file_format = 'PNG'; im.save(); return im

def material(name, base=None, emis=None, color=(.5, .5, .5), rough=.8, metal=0, emission=(0, 0, 0), strength=0, rough_img=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*color, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    b.inputs['Emission Color'].default_value = (*emission, 1); b.inputs['Emission Strength'].default_value = strength
    if base: t = nt.nodes.new('ShaderNodeTexImage'); t.image = base; nt.links.new(t.outputs[0], b.inputs['Base Color'])
    if emis: t = nt.nodes.new('ShaderNodeTexImage'); t.image = emis; nt.links.new(t.outputs[0], b.inputs['Emission Color'])
    return m

# ---------- output ----------
def export(objs, sub, name, anim=False):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; p = os.path.join(MODELS, sub, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=p, use_selection=True, object_types={'MESH', 'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=not anim, add_leaf_bones=False, mesh_smooth_type='FACE', use_mesh_modifiers=not anim,
        bake_anim=anim, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=anim, bake_anim_simplify_factor=0.0, path_mode='STRIP')
    tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in objs if o.type == 'MESH')
    print(f'EXPORT {name}.fbx tris={tris} kb={os.path.getsize(p)//1024}')

def studio(bg=(.05, .055, .07), key=3.5, rim=60, res=(640, 800)):
    s = bpy.context.scene; s.render.resolution_x, s.render.resolution_y = res; s.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True
    next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (*bg, 1)
    def light(kind, e, loc, col, tgt=(0, 0, 1.3)):
        l = link(bpy.data.objects.new('light', bpy.data.lights.new('l', kind))); l.data.energy = e; l.data.color = col
        l.location = loc; l.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        if kind == 'AREA': l.data.size = 1.2
    light('SUN', key, (-2, -4, 4), (.85, .9, 1)); light('AREA', rim, (1.8, 1.8, 2.4), (.5, .65, 1)); light('AREA', rim * .35, (-1.6, -1.6, .8), (1, .35, .3))
    c = link(bpy.data.objects.new('cam', bpy.data.cameras.new('c'))); s.camera = c; return c

def shot(cam, name, loc, tgt, lens=60):
    cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    bpy.context.scene.render.filepath = os.path.join(PREV, name + '.png'); bpy.ops.render.render(write_still=True)
