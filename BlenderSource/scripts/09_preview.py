"""Render previews of a saved .blend. usage: blender -b --factory-startup X.blend -P 09_preview.py -- face front back cast hands"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vlib import *
want = sys.argv[sys.argv.index('--') + 1:]; sc = bpy.context.scene; cam = studio(bg=(.09, .10, .12), res=(480, 600)); sc.render.film_transparent = False
try: sc.eevee.taa_render_samples = 16
except Exception: pass
rig = bpy.data.objects.get('VampireRig'); V = {'face': ((.16, -.95, 1.58), (0, -.06, 1.56), 75), 'front': ((.5, -3.0, 1.2), (0, 0, .87), 55), 'back': ((-1.4, 2.7, 1.5), (0, 0, .87), 55), 'cast': ((1.4, -2.8, 1.4), (0, -.1, .95), 55)}
for w in want:
    rig.animation_data.action = bpy.data.actions['Cast' if w == 'cast' else 'Idle']; sc.frame_set(45 if w == 'cast' else 0); shot(cam, 'vampire_' + w, *V[w])
