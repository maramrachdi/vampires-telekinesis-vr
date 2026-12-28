"""Extract the CC0 'realistic male body' from Blender Studio's Human Base Meshes bundle.
usage: blender -b --factory-startup --disable-autoexec bundle.blend -P 00_extract_base.py -- out.blend"""
import bpy, sys
from mathutils import Matrix
out = sys.argv[sys.argv.index('--') + 1]
names = ['GEO-body_male_realistic', 'GEO-body_male_realistic.eye.L', 'GEO-body_male_realistic.eye.R']
keep = []
body = bpy.data.objects[names[0]]
print('BODY mods', [(m.type, getattr(m, 'total_levels', None)) for m in body.modifiers], 'attrs', [a.name for a in body.data.attributes][:20])
inv = Matrix.Translation(-body.matrix_world.translation)
for n in names:
    o = bpy.data.objects[n]
    mw = inv @ o.matrix_world
    o.modifiers.clear()
    me = o.data.copy(); me.transform(mw)
    keep.append(bpy.data.objects.new({0: 'Body', 1: 'EyeL', 2: 'EyeR'}[names.index(n)], me))
for o in list(bpy.data.objects):
    if o not in keep: bpy.data.objects.remove(o)
for c in list(bpy.data.collections): bpy.data.collections.remove(c)
for o in keep:
    o.asset_clear(); bpy.context.scene.collection.objects.link(o)
bpy.data.orphans_purge(do_recursive=True)
for o in keep: print('KEPT', o.name, len(o.data.vertices), [round(x, 3) for x in o.dimensions])
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
