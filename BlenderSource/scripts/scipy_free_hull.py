"""Boot foot built from the convex hull of the bare foot (hides the toes, gives a real boot silhouette)."""
import bmesh, numpy as np
from vlib import coords, mesh_obj
def foot_hull(body, sx, tag, region):
    P = coords(body); P = P[(P[:, 0] * sx > 0) & (P[:, 2] < .125)]; c = P.mean(0)
    Q = P.copy(); Q[:, :2] = c[:2] + (Q[:, :2] - c[:2]) * [1.10, 1.09]; Q[:, 2] = np.where(Q[:, 2] < .02, -.012, Q[:, 2] + .012)
    bm = bmesh.new(); [bm.verts.new(q) for q in Q]; r = bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.delete(bm, geom=list({g for g in r['geom_interior'] + r['geom_unused'] if isinstance(g, bmesh.types.BMVert)}), context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=.09, verts=bm.verts, edges=bm.edges); bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.verts.index_update()
    V = np.array([v.co[:] for v in bm.verts]); F = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
    uv = np.stack([(V[:, 1] + .2) * 2 + (0 if sx > 0 else 1), V[:, 2] * 3 + V[:, 0] * .8], 1)
    o = mesh_obj('Shoe', V, F, uv); tag(o, region)
    s = 'Left' if sx > 0 else 'Right'; g = o.vertex_groups.new(name=s + 'Foot'); g.add(list(range(len(V))), 1.0, 'REPLACE'); return o
