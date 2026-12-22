"""Builds the patient model (Assets/Models/Ayesha/Patient.fbx and its textures).

Source: Blender Studio "Human Base Meshes" bundle v1.4.1, assets "Body Male - Realistic" and
"Body Female - Realistic" by Dan Ulrich, licence CC0. See README.md in this folder for the download.
Everything else (pose, hair, gown, blanket, textures) is made here.

    blender -b --disable-autoexec --python patient_model.py -- <human_base_meshes_bundle.blend> <repo root> [preview folder]

Patient space = the PatientAvatar prefab's local space in Unity (metres): the patient lies on their back,
y = 0 is the mattress, +y is up, the head points to +z. The sockets, eye roots and wound keep their old
places, so the model is fitted to them:
    eyes (+-0.035, 0.191, 0.640)   index fingertips (+-0.23, ~0.07, -0.305)   forearm top 0.115 at z -0.01
"""
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

ARGS = sys.argv[sys.argv.index("--") + 1:]
BUNDLE, REPO = ARGS[0], ARGS[1]
PREVIEW = ARGS[2] if len(ARGS) > 2 else None
MODEL_DIR = os.path.join(REPO, "Assets", "Models", "Ayesha")
TEX_DIR = os.path.join(REPO, "Assets", "Textures", "Ayesha")

EYE_Y, EYE_Z, EYE_X = 0.191, 0.640, 0.035
T0 = time.time()


def step(name):
    print("TIME %5.1f s  %s" % (time.time() - T0, name), flush=True)

# name, eye height and eye depth in the source file, half eye distance
BODIES = {"M": ("GEO-body_male_realistic", 1.5737, 0.1218, 0.0329),
          "F": ("GEO-body_female_realistic", 1.5344, 0.1209, 0.0329)}
LIPS = {"M": dict(line=0.564, half=0.031, top=0.5745, bottom=0.5525),
        "F": dict(line=0.567, half=0.027, top=0.5765, bottom=0.5555)}


# ------------------------------------------------------------------ small helpers

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def to_blender(p):
    """Patient space (Unity, left-handed) to Blender so that the FBX export lands back in patient space."""
    p = np.asarray(p, float)
    return np.stack([-p[..., 0], -p[..., 2], p[..., 1]], -1)


def from_blender(b):
    b = np.asarray(b, float)
    return np.stack([-b[..., 0], b[..., 2], -b[..., 1]], -1)


def new_object(name, pts, faces):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in to_blender(pts)], [], [tuple(int(i) for i in f) for f in faces])
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def points(ob):
    a = np.empty(len(ob.data.vertices) * 3)
    ob.data.vertices.foreach_get("co", a)
    return from_blender(a.reshape(-1, 3))


def set_points(ob, p):
    ob.data.vertices.foreach_set("co", to_blender(p).ravel())
    ob.data.update()


def activate(ob):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def modifier(ob, kind, **kw):
    activate(ob)
    m = ob.modifiers.new(kind, kind)
    for k, v in kw.items():
        setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier=m.name)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def decimate(ob, target, keep=None):
    """Collapse to about `target` triangles. `keep` (0..1 per vertex) protects detail where it is high."""
    kw = {}
    if keep is not None:
        g = ob.vertex_groups.new(name="free")
        for i, k in enumerate(keep):
            g.add([i], float(1 - k), "REPLACE")
        kw = dict(vertex_group="free", vertex_group_factor=1.0)
    for _ in range(4):
        n = tris(ob)
        if n <= target * 1.03:
            break
        modifier(ob, "DECIMATE", ratio=target / n, use_collapse_triangulate=True, **kw)
    ob.vertex_groups.clear()


def drop_faces(ob, doomed):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.flatnonzero(doomed)], context="FACES")
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


def face_centres(ob):
    p = points(ob)
    return np.array([p[list(f.vertices)].mean(0) for f in ob.data.polygons])


def trim(ob, keep, rounds=3):
    """Cuts the surface along keep(points) = 0 (positive side stays) and pulls the cut onto a smooth line."""
    c = keep(points(ob))
    drop_faces(ob, np.array([c[list(q.vertices)].max() <= 0 for q in ob.data.polygons]))
    tidy(ob)
    for _ in range(rounds):
        p = points(ob)
        s0 = keep(p)
        edge = boundary(ob)
        move = (s0 < 0) | edge
        h = 5e-4
        g = np.stack([(keep(p + np.eye(3)[k] * h) - keep(p - np.eye(3)[k] * h)) / (2 * h) for k in range(3)], -1)
        step = -s0[:, None] * g / np.maximum((g * g).sum(1), 1e-3)[:, None]
        far = np.linalg.norm(step, axis=1, keepdims=True)
        step *= np.minimum(1, 0.010 / np.maximum(far, 1e-9))
        set_points(ob, np.where(move[:, None], p + step, p))


def boundary(ob):
    n = {}
    for q in ob.data.polygons:
        for e in q.edge_keys:
            n[e] = n.get(e, 0) + 1
    out = np.zeros(len(ob.data.vertices), bool)
    for (a, b), k in n.items():
        if k == 1:
            out[a] = out[b] = True
    return out


def hem(ob, inward, only=None):
    """Turns open edges in by a few millimetres, so cloth and hair have a visible thickness."""
    ob.data.update()
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    edges = [e for e in bm.edges if e.is_boundary and (only is None or all(only(from_blender(np.array(v.co))) for v in e.verts))]
    nrm = {v: v.normal.copy() for e in edges for v in e.verts}
    r = bmesh.ops.extrude_edge_only(bm, edges=edges)
    new = [g for g in r["geom"] if isinstance(g, bmesh.types.BMVert)]
    src = list(nrm.items())
    kd = KDTree(len(src))
    for i, (v, _) in enumerate(src):
        kd.insert(v.co, i)
    kd.balance()
    for v in new:
        v.co -= src[kd.find(v.co)[1]][1] * inward
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


def shade_smooth(ob):
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    ob.data.update()


def sphere_dirs(n):
    i = np.arange(n) + 0.5
    ph = np.arccos(1 - 2 * i / n)
    th = math.pi * (1 + 5 ** 0.5) * i
    return np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], -1)


def openness(ob, dist, n=40):
    """Per vertex, how much of the hemisphere above it is free (0 = buried, 1 = open)."""
    me = ob.data
    bvh = BVHTree.FromPolygons([v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
    dirs = [Vector(d) for d in sphere_dirs(n)]
    out = np.zeros(len(me.vertices))
    for v in me.vertices:
        o = v.co + v.normal * 0.0006
        w = hit = 0.0
        for d in dirs:
            c = d.dot(v.normal)
            if c <= 0.05:
                continue
            w += c
            if bvh.ray_cast(o, d, dist)[0] is None:
                hit += c
        out[v.index] = hit / max(w, 1e-6)
    return out


def noise(p, scale, seed=0):
    """Cheap smooth 3D noise in about -1..1."""
    r = np.random.default_rng(seed)
    out = 0
    for _ in range(6):
        k = r.normal(size=3)
        k = k / np.linalg.norm(k) * scale * r.uniform(0.7, 1.4)
        out = out + np.sin(p @ k + r.uniform(0, 6.28))
    return out / 6 * 1.6


# ------------------------------------------------------------------ source bodies

def load_bodies():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    names = [b[0] for b in BODIES.values()]
    with bpy.data.libraries.load(BUNDLE) as (src, dst):
        dst.objects = [n for n in src.objects if n in names]
    out = {}
    for key, (name, ez, ed, ex) in BODIES.items():
        ob = bpy.data.objects[name]
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = None
        ob.matrix_world.identity()
        k = EYE_X / ex

        def patient(co):
            return np.stack([co[:, 0] * k, (-co[:, 1] - ed) * k + EYE_Y, (co[:, 2] - ez) * k + EYE_Z], -1)

        me = ob.data
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        low = patient(co.reshape(-1, 3))
        faces = [tuple(p.vertices) for p in me.polygons]
        uv = me.uv_layers[0].data
        # The source spreads its UVs over tiles, one per body part: tile = 10 * column + row.
        tile = np.array([10 * int(sum(uv[i].uv.x for i in p.loop_indices) / p.loop_total) +
                         int(sum(uv[i].uv.y for i in p.loop_indices) / p.loop_total) for p in me.polygons])

        # Sculpted detail for the normal map.
        for m in list(ob.modifiers):
            if m.type == "MULTIRES":
                m.levels = m.render_levels = 2
            else:
                ob.modifiers.remove(m)
        ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        hc = np.empty(len(ev.vertices) * 3)
        ev.vertices.foreach_get("co", hc)
        high = patient(hc.reshape(-1, 3))
        hf = np.empty(len(ev.polygons) * 4, int)
        ev.polygons.foreach_get("vertices", hf)
        out[key] = dict(v=low, f=faces, tile=tile, hv=high, hf=hf.reshape(-1, 4))
        bpy.data.objects.remove(ob)
    return out


# ------------------------------------------------------------------ arms

ARM, HAND = 32, 22                    # tiles of the arm and hand on +x
TRUNK = (1, 3, 11, 13, 21, 23, 50, 52, 60, 62)


def rotation_between(a, b):
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    v, c = np.cross(a, b), a @ b
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + c)


def axis_rotation(axis, ang):
    x, y, z = axis / np.linalg.norm(axis)
    k = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return np.eye(3) + math.sin(ang) * k + (1 - math.cos(ang)) * k @ k


def pose_arm(v, f, tile):
    """The arm on +x, laid along the body, palm down. Returns (points, faces) of the visible part."""
    arm_v = set(i for q, k in zip(f, tile) if k == ARM for i in q)
    hand_v = set(i for q, k in zip(f, tile) if k == HAND for i in q)
    wrist = arm_v & hand_v
    W = v[list(wrist)].mean(0)
    # Elbow: walk ring by ring from the wrist; the ring centres make two straight lines that meet there.
    near = {}
    for q, k in zip(f, tile):
        if k == ARM:
            for a, b in zip(q, q[1:] + q[:1]):
                near.setdefault(a, set()).add(b)
                near.setdefault(b, set()).add(a)
    ring, seen, centres = set(wrist), set(wrist), []
    while ring:
        r = v[list(ring)]
        centres.append((r.min(0) + r.max(0)) / 2)
        ring = set(b for a in ring for b in near.get(a, ())) - seen
        seen |= ring
    C = np.array(centres[:-1])

    def line_error(pts):
        m = pts.mean(0)
        return np.linalg.svd(pts - m, compute_uv=False)[1:].sum()

    cut = min(range(4, len(C) - 4), key=lambda k: line_error(C[:k + 1]) + line_error(C[k:]))
    E = C[cut]
    up = C[-2] - E
    S = E + up * (0.41 - E[2]) / up[2]
    print("ARM rings", len(C), "elbow", E.round(3), "wrist", W.round(3), "shoulder", S.round(3))

    hand = v[list(hand_v)]
    along = hand - W
    far = along[np.argsort(np.linalg.norm(along, axis=1))[-150:]].mean(0)
    a = far / np.linalg.norm(far)
    palm = along[np.linalg.norm(along, axis=1) < 0.55 * np.linalg.norm(far)]
    palm = palm - palm.mean(0)
    palm = palm - np.outer(palm @ a, a)
    n = np.linalg.svd(palm, full_matrices=False)[2][1]
    thumb = hand[np.argmax(hand[:, 1] - 0.4 * np.abs(along @ a))] - W      # the thumb points forward (up here)
    c = thumb - (thumb @ a) * a
    c /= np.linalg.norm(c)
    n = np.cross(c, a)
    if n[0] < 0:
        n = -n                                                           # back of the hand faces outward

    ids = sorted(arm_v | hand_v)
    p = v[ids]
    # Target pose: the old arm line (sockets, wound, colliders).
    S2, E2, W2 = np.array([0.222, 0.088, 0.40]), np.array([0.250, 0.083, 0.125]), np.array([0.249, 0.074, -0.128])
    a2, n2, c2 = np.array([0.0, -0.05, -1.0]), None, np.array([-1.0, 0, 0])
    a2 /= np.linalg.norm(a2)
    n2 = np.array([0, 1.0, 0]) - a2[1] * a2
    n2 /= np.linalg.norm(n2)

    def bone(q, j0, j1, t0, t1, twist=0.0):
        d, dt = j1 - j0, t1 - t0
        s = np.linalg.norm(dt) / np.linalg.norm(d)
        R = rotation_between(d, dt)
        r = q - j0
        u = d / np.linalg.norm(d)
        t = r @ u
        r = r + np.outer(t * (s - 1), u)
        r = r @ R.T
        if twist:
            ang = twist * smooth(0.0, 1.0, t / np.linalg.norm(d))
            ax = dt / np.linalg.norm(dt)
            cr = np.cross(ax, r)
            r = r * np.cos(ang)[:, None] + cr * np.sin(ang)[:, None] + np.outer(r @ ax, ax) * (1 - np.cos(ang))[:, None]
        return r + t0

    # Twist the forearm so that its wrist end meets the turned hand.
    Rf = rotation_between(W - E, W2 - E2)
    ax = (W2 - E2) / np.linalg.norm(W2 - E2)
    h0 = Rf @ n
    h0 = h0 - (h0 @ ax) * ax
    h1 = n2 - (n2 @ ax) * ax
    twist = math.atan2(np.cross(h0, h1) @ ax, h0 @ h1)

    P1 = bone(p, S, E, S2, E2)
    P2 = bone(p, E, W, E2, W2, twist)
    # Hand: straighten the relaxed curl (shift along the palm normal, thickness kept), then lay it flat.
    r = p - W
    ra, rn, rc = r @ a, r @ n, r @ c
    ln = np.linalg.norm(far)
    is_thumb = (rc > 0.035) & (ra < 0.8 * ln)
    fingers = (ra > 0.45 * ln) & ~is_thumb
    bins = np.linspace(0, ra.max(), 14)
    mid = [np.median(rn[~is_thumb & (np.abs(ra - b) < 0.015)]) if (~is_thumb & (np.abs(ra - b) < 0.015)).sum() > 5 else 0 for b in bins]
    curl = np.interp(ra, bins, mid)
    rn = rn - curl * 0.8 * smooth(0.15 * ln, 0.6 * ln, ra)
    ra = ra * 0.182 / ln * 1.0
    # Bring the spread fingers and the thumb together.
    mid_c = np.median(rc[fingers])
    close = smooth(0.40 * ln, 0.95 * ln, ra)
    rc = np.where(is_thumb, rc * (1 - 0.24 * smooth(0.03, 0.07, rc)), mid_c + (rc - mid_c) * (1 - 0.45 * close)) - mid_c * 0.6
    P3 = W2 + np.outer(ra, a2) + np.outer(rn, n2) + np.outer(rc, c2)

    tE = (p - E) @ ((W - E) / np.linalg.norm(W - E))
    tW = (p - W) @ a
    wE, wW = smooth(-0.045, 0.045, tE)[:, None], smooth(-0.03, 0.02, tW)[:, None]
    q = (P1 * (1 - wE) + P2 * wE) * (1 - wW) + P3 * wW
    remap = {old: i for i, old in enumerate(ids)}
    faces = [tuple(remap[i] for i in g) for g, k in zip(f, tile) if k in (ARM, HAND)]
    return q, faces


def build_arms(bodies):
    m, w = bodies["M"], bodies["F"]
    qm, faces = pose_arm(m["v"], m["f"], m["tile"])
    qf, _ = pose_arm(w["v"], w["f"], w["tile"])
    q = 0.55 * qm + 0.45 * qf           # one pair of arms for every patient: between the two builds
    # Seat the forearm exactly under the wound (x 0.25, top 0.1155 at z -0.01).
    for _ in range(3):
        near = np.abs(q[:, 2] + 0.01) < 0.02
        along = smooth(0.25, 0.10, q[:, 2])
        q[:, 1] += (0.1155 - q[near][:, 1].max()) * along * (1 - 0.55 * smooth(-0.10, -0.32, q[:, 2]))
        q[:, 0] += (0.25 - (q[near][:, 0].max() + q[near][:, 0].min()) / 2) * along
    q[:, 1] = np.maximum(q[:, 1], 0.004 + 0.12 * np.minimum(q[:, 1], 0) + 0.004)     # rest on the mattress
    # The wound dressing area is flat: nothing of the forearm rises above it within 4 cm.
    off = np.maximum(np.abs(q[:, 2] + 0.01) - 0.042, 0)
    q[:, 1] = np.minimum(q[:, 1], 0.1148 + 0.35 * off)
    hand = q[q[:, 2] < -0.15]
    tip = q[np.argmin(q[:, 2] + 9 * (q[:, 0] > 0.243))]
    print("ARM hand x %.3f..%.3f y %.3f..%.3f, index tip" % (hand[:, 0].min(), hand[:, 0].max(), hand[:, 1].min(), hand[:, 1].max()), tip.round(3))
    sleeve = [(q, faces)]
    keep = [g for g in faces if q[list(g)][:, 2].mean() < 0.285]
    n = len(q)
    pts = np.concatenate([q, q * [-1, 1, 1]])
    fcs = keep + [tuple(i + n for i in reversed(g)) for g in keep]
    ob = new_object("Arms", pts, fcs)
    tidy(ob)
    decimate(ob, 2650)
    shade_smooth(ob)
    return ob, sleeve


def tidy(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


# ------------------------------------------------------------------ heads and hair

def hairline(depth, female):
    """Lowest z that has hair, by depth behind the eyes (m)."""
    d = [-0.03, 0.000, 0.020, 0.045, 0.060, 0.072, 0.080, 0.118, 0.128, 0.150, 0.20]
    z = [0.715, 0.712, 0.704, 0.688, 0.655, 0.622, 0.655, 0.655, 0.600, 0.575, 0.565]
    if female:
        z = [0.708, 0.704, 0.697, 0.680, 0.650, 0.625, 0.652, 0.652, 0.590, 0.560, 0.545]
    return np.interp(depth, d, z)


def hair_amount(p, female):
    """0 outside the hair, rising to 1 well inside it."""
    d = EYE_Y - p[:, 1]
    h = p[:, 2] - hairline(d, female)
    ear = (np.abs(p[:, 0]) > 0.078) & (p[:, 2] < 0.655) & (d > 0.066) & (d < 0.135)
    return np.where(ear, 0, smooth(0.0, 0.022, h))


def build_head(key, body):
    female = key == "F"
    v, f = body["v"], body["f"]
    fc = np.array([v[list(q)].mean(0) for q in f])
    ok = ~np.isin(body["tile"], (ARM, HAND, ARM - 2, HAND - 2)) & (np.abs(fc[:, 0]) < 0.120) \
        & (fc[:, 2] > np.where(fc[:, 1] > 0.085, 0.322 + 1.25 * np.abs(fc[:, 0]), 0.415))
    ids = sorted(set(i for q, k in zip(f, ok) if k for i in q))
    remap = {o: i for i, o in enumerate(ids)}
    ob = new_object("Head_" + key, v[ids], [tuple(remap[i] for i in q) for q, k in zip(f, ok) if k])
    shade_smooth(ob)

    # Faces that can never be seen (inside of the mouth, nose and eye sockets) only cost triangles.
    op = openness(ob, 0.30)
    hidden = np.array([op[list(q.vertices)].max() < 0.02 for q in ob.data.polygons])
    drop_faces(ob, hidden)
    tidy(ob)
    close_holes(ob, LIPS[key]["line"])
    full = ob.copy()                     # complete surface: hair grows from it, shading is sampled from it
    full.data = ob.data.copy()
    full.name = "full_" + key
    bpy.context.scene.collection.objects.link(full)

    # The scalp under the hair is never visible either.
    fcs = face_centres(ob)
    amount = hair_amount(fcs, female)
    under = fcs[:, 2] - hairline(EYE_Y - fcs[:, 1], female)
    drop_faces(ob, (under > 0.036) & (amount > 0.99))
    tidy(ob)
    p = points(ob)
    eyes = np.minimum(np.linalg.norm(p - [EYE_X, 0.2, EYE_Z], axis=1), np.linalg.norm(p - [-EYE_X, 0.2, EYE_Z], axis=1))
    mouth = np.linalg.norm((p - [0, 0.215, LIPS[key]["line"]]) * [0.7, 1, 1.2], axis=1)
    nose = np.linalg.norm(p - [0, 0.225, 0.605], axis=1)
    keep = np.maximum.reduce([smooth(0.030, 0.014, eyes), 0.8 * smooth(0.035, 0.015, mouth), 0.8 * smooth(0.035, 0.018, nose),
                              0.35 * smooth(0.07, 0.085, np.abs(p[:, 0]))])
    keep = np.maximum(keep, 0.9 * (boundary(ob) & (p[:, 2] < 0.62) & (p[:, 2] > 0.55)))
    decimate(ob, 2200, 0.10 + 0.88 * keep)
    shade_smooth(ob)
    return ob, full


def close_holes(ob, mouth_z):
    """Fills the openings left at the lips and nostrils (not the eyes, neck or cut edge)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    left = set(e for e in bm.edges if e.is_boundary)
    while left:
        loop, stack = [], [left.pop()]
        while stack:
            e = stack.pop()
            loop.append(e)
            for v in e.verts:
                for k in v.link_edges:
                    if k in left:
                        left.remove(k)
                        stack.append(k)
        c = from_blender(np.array([v.co for e in loop for v in e.verts])).mean(0)
        if (abs(c[2] - mouth_z) < 0.012 or abs(c[2] - 0.60) < 0.014) and abs(c[0]) < 0.022 and c[1] > 0.17:
            bmesh.ops.holes_fill(bm, edges=loop, sides=0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


def build_hair(key, full):
    """Short hair: the scalp, lifted. Thin at the hairline, with uneven strands on top."""
    female = key == "F"
    ob = full.copy()
    ob.data = full.data.copy()
    ob.name = "Hair_" + key
    bpy.context.scene.collection.objects.link(ob)
    def line(p):
        d = EYE_Y - p[:, 1]
        # Signed distance above the hairline, with a slightly uneven edge, and a hole for the ear.
        h = p[:, 2] - hairline(d, female) + 0.0022 * np.sin(p[:, 0] * 300 + 2) + 0.0016 * np.sin(p[:, 1] * 370)
        ear = np.hypot((d - 0.096) / 0.036, (p[:, 2] - 0.618) / 0.038) - 1
        return np.where(np.abs(p[:, 0]) > 0.055, np.minimum(h, ear * 0.036), h)

    modifier(ob, "SUBSURF", levels=1, render_levels=1)
    trim(ob, line)
    p = points(ob)
    n = from_blender(np.array([w.normal for w in ob.data.vertices]))
    deep = smooth(0.0, 0.030, line(p))
    top = smooth(0.68, 0.75, p[:, 2]) * smooth(0.02, 0.12, p[:, 1])
    clump = noise(p * [1, 0.55, 1], 120, 2) + 0.6 * np.sin(p[:, 0] * 330 + 4 * noise(p, 40, 1))
    thick = 0.0075 + (0.0095 if not female else 0.006) * top + 0.0024 * clump
    q = p + n * (0.0002 + deep * thick)[:, None]
    q[:, 2] += (0.007 if not female else 0.003) * deep * top
    set_points(ob, q)
    decimate(ob, 720 if not female else 640, 0.85 * boundary(ob))
    shade_smooth(ob)
    return ob


def build_long_hair():
    """Loose hair on the pillow: tapered locks that leave the scalp round the head and fall to the sides."""
    r = np.random.default_rng(4)
    pts, faces = [], []
    m, n_locks = 7, 8
    for side in (1, -1):
        for k in range(n_locks):
            u = k / (n_locks - 1)
            a = math.radians(-52 + 112 * u)                       # from beside the crown to the nape
            root = np.array([side * 0.070 * math.cos(a), 0.088 - 0.020 * u, 0.668 - 0.080 * math.sin(a)])
            length = (0.215 - 0.075 * u) * r.uniform(0.94, 1.06)
            goal = math.radians(82 + 5 * r.uniform(-1, 1) - 16 * (1 - u))  # every lock ends up pointing at the shoulder
            wide = 0.031 * r.uniform(0.9, 1.1)
            pos, n0 = root.copy(), len(pts)
            for i in range(m):
                t = i / (m - 1)
                ang = a + (goal - a) * smooth(0.0, 0.75, t) + 0.10 * math.sin(5 * t + k)
                d = np.array([side * math.cos(ang), 0, -math.sin(ang)])
                across = np.array([-d[2], 0, d[0]])
                w = wide * (1 - 0.86 * t ** 2.4)
                y = 0.043 + (root[1] - 0.043) * (1 - smooth(0, 0.45, t)) + 0.003 * ((k * 5) % 3 - 1) * (1 - t)
                for o, h in ((-1, 0), (-0.4, 1), (0.4, 1), (1, 0)):
                    pts.append((pos[0] + across[0] * w * o, y + 0.0055 * (1 - 0.6 * t) * h, pos[2] + across[2] * w * o))
                pos = pos + d * length / (m - 1)
            for i in range(m - 1):
                for j in range(3):
                    b = n0 + i * 4 + j
                    faces.append((b, b + 1, b + 5, b + 4))
    ob = new_object("LongHair", np.array(pts), faces)
    for q in ob.data.polygons:
        if q.normal.z < 0:
            q.flip()
    ob.data.update()
    shade_smooth(ob)
    return ob


def build_beard(full):
    """A short full beard: jaw, chin and upper lip."""
    lip = LIPS["M"]
    ob = full.copy()
    ob.data = full.data.copy()
    ob.name = "Beard"
    bpy.context.scene.collection.objects.link(ob)

    def shape(p):
        """Signed distance inside the beard: a jaw band up to the ears, plus the moustache, minus the lips."""
        d = EYE_Y - p[:, 1]
        ax = np.abs(p[:, 0])
        top = np.interp(ax, [0, 0.030, 0.036, 0.046, 0.058, 0.066, 0.074, 0.09], [0.5865, 0.5835, 0.5815, 0.580, 0.590, 0.604, 0.632, 0.640])
        low = 0.512 + 0.30 * np.clip(d - 0.030, 0, 0.09)
        s_ = np.minimum.reduce([top - p[:, 2], p[:, 2] - low, 0.074 - d])
        lips = (np.hypot(ax / (lip["half"] + 0.0045), (p[:, 2] - lip["line"] + 0.001) / 0.0150) - 1) * 0.015
        lips = np.where(d < 0.01, lips, 1.0)
        return np.minimum(s_, lips)

    modifier(ob, "SUBSURF", levels=1, render_levels=1)
    trim(ob, shape)
    p = points(ob)
    n = from_blender(np.array([w.normal for w in ob.data.vertices]))
    grow = smooth(0, 0.010, shape(p))
    set_points(ob, p + n * (0.0016 + grow * (0.0042 + 0.0011 * noise(p, 260, 4)))[:, None])
    decimate(ob, 480, 0.85 * boundary(ob))
    shade_smooth(ob)
    return ob


def fix_normals_up(ob):
    ob.data.update()
    if np.mean([p.normal.z for p in ob.data.polygons]) < 0:
        ob.data.flip_normals()


# ------------------------------------------------------------------ gown and blanket

def build_gown(body, sleeve):
    """Hospital gown: a cloth-like shell round the torso and upper arms, V neck, short sleeves."""
    v, f = body["v"], body["f"]
    fc = np.array([v[list(q)].mean(0) for q in f])
    trunk = np.isin(body["tile"], TRUNK) & (fc[:, 2] > -0.30)
    ob = new_object("trunk", v, [q for q, k in zip(f, trunk) if k])
    q, faces = sleeve
    n = len(q)
    arm = [g for g in faces if q[list(g)][:, 2].mean() > 0.16]
    limbs = new_object("limbs", np.concatenate([q, q * [-1, 1, 1]]), arm + [tuple(i + n for i in reversed(g)) for g in arm])
    def shell(o):
        """A loose cloth-like surface round the given body part."""
        tidy(o)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(o.data)
        bm.free()
        o.data.update()
        p = points(o)
        set_points(o, p + from_blender(np.array([w.normal for w in o.data.vertices])) * 0.011)
        modifier(o, "REMESH", mode="VOXEL", voxel_size=0.0075)
        modifier(o, "SMOOTH", factor=0.6, iterations=26)          # cloth bridges the hollows of the body
        p = points(o)
        o.data.update()
        nrm = from_blender(np.array([w.normal for w in o.data.vertices]))
        # Soft folds: across the belly, radiating from the armpits, along the sleeves.
        fold = 0.0035 * np.sin(p[:, 2] * 95 + 3.0 * noise(p, 14, 7) + 18 * np.abs(p[:, 0])) * smooth(0.40, 0.25, p[:, 2])
        fold = (fold + 0.004 * noise(p * [1, 1, 0.45], 38, 8)) * smooth(0.0, 0.05, p[:, 1])
        p = p + nrm * (0.005 + fold)[:, None]
        p[:, 1] = np.maximum(p[:, 1], 0.003)
        set_points(o, p)

    def body_cloth(p):
        ax = np.abs(p[:, 0])
        neck = (np.hypot(p[:, 0] / 0.082, (p[:, 2] - 0.492) / 0.082) - 1) * 0.082
        vee = np.where(p[:, 1] > 0.085, (0.352 + 1.25 * ax - p[:, 2]) / 1.6, 1.0)
        return np.minimum.reduce([vee, neck, p[:, 2] - 0.005])

    def sleeve_cloth(p):
        ax = np.abs(p[:, 0])
        return np.minimum(p[:, 2] - 0.238 - 0.25 * (ax - 0.25), ax - 0.150)      # the inner end is hidden in the body

    shell(ob)
    shell(limbs)
    trim(ob, body_cloth)
    keep_largest(ob)
    trim(limbs, sleeve_cloth)
    decimate(ob, 900, 0.6 * boundary(ob))
    decimate(limbs, 440, 0.6 * boundary(limbs))
    hem(ob, 0.004, lambda q: q[2] > 0.05)
    hem(limbs, 0.004, lambda q: abs(q[0]) > 0.19 and q[2] < 0.30)
    activate(ob)
    limbs.select_set(True)
    bpy.ops.object.join()
    shade_smooth(ob)
    ob.name = ob.data.name = "Gown"
    return ob


def keep_largest(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    seen, groups = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        stack, g = [v], []
        seen.add(v)
        while stack:
            a = stack.pop()
            g.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b not in seen:
                    seen.add(b)
                    stack.append(b)
        groups.append(g)
    groups.sort(key=len, reverse=True)
    bmesh.ops.delete(bm, geom=[v for g in groups[1:] for v in g], context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


def blanket_height(x, z):
    """Top of the blanket over the hips, legs and feet; the arms rest on its flat sides."""
    ax = np.abs(x)

    def tube(cx, cy, r, squash=1.0):
        d = np.clip(1 - ((ax - cx) / r) ** 2, 0, None)
        return cy + r * squash * np.sqrt(d) * (d > 0)

    hip = np.interp(z, [-0.95, -0.35, -0.12, 0.10], [0, 0.0, 1.0, 1.0])
    belly = np.where(ax < 0.185, 0.085 + 0.125 * np.sqrt(np.clip(1 - (ax / 0.188) ** 2, 0, None)), 0) * hip
    cx = np.interp(z, [-0.95, -0.55, -0.15], [0.075, 0.085, 0.092])
    r = np.interp(z, [-0.95, -0.86, -0.60, -0.50, -0.15], [0.040, 0.046, 0.058, 0.062, 0.088])
    cy = np.interp(z, [-0.95, -0.55, -0.50, -0.15], [0.045, 0.062, 0.075, 0.085])
    legs = np.where(ax < 0.2, tube(cx, cy, r), 0)
    feet = 0.215 * np.exp(-((ax - 0.085) / 0.052) ** 2) * np.exp(-((z + 0.925) / 0.040) ** 2)
    return np.maximum.reduce([belly, legs, feet])


def build_blanket(gown):
    nx, nz = 32, 27
    xs = np.linspace(-1, 1, nx + 1)
    xs = 0.405 * np.sign(xs) * np.abs(xs) ** 0.92
    zs = np.concatenate([[-0.992], np.linspace(-0.978, 0.045, nz - 2), [0.062, 0.066]])
    X, Z = np.meshgrid(xs, zs)
    H = np.zeros_like(X)
    fine = 5
    for dx in np.linspace(-0.030, 0.030, fine):
        for dz in np.linspace(-0.035, 0.035, fine):
            H += blanket_height(X + dx, Z + dz)
    H /= fine * fine
    H = H + 0.016
    # Never below the gown it covers.
    gown.data.update()
    bvh = BVHTree.FromPolygons([v.co for v in gown.data.vertices], [tuple(q.vertices) for q in gown.data.polygons])
    G = np.zeros_like(H)
    for dx in (-0.02, 0, 0.02):
        for dz in (-0.02, 0, 0.02):
            for i in np.ndindex(H.shape):
                x, z = X[i] + dx, Z[i] + dz
                if abs(x) < 0.21 and z > -0.17:
                    hit = bvh.ray_cast(Vector(to_blender([x, 0.5, z])), Vector((0, 0, -1)))[0]
                    if hit is not None:
                        G[i] = max(G[i], hit.z + 0.012)
    H = np.maximum(H, G)
    for _ in range(3):                  # soften steps, never going below the gown
        E = np.pad(H, 1, mode="edge")
        H = np.maximum((E[1:-1, 1:-1] * 2 + E[:-2, 1:-1] + E[2:, 1:-1] + E[1:-1, :-2] + E[1:-1, 2:]) / 6, G)
    P = np.stack([X, H, Z], -1).reshape(-1, 3)
    H = np.maximum(P[:, 1], 0.030)
    fold = 0.0055 * np.sin(P[:, 0] * 46 + 2.2 * noise(P * [1, 0, 1], 9, 11)) * smooth(0.02, -0.15, P[:, 2])
    fold += 0.004 * noise(P * [1, 0, 1], 30, 12)
    arm_rest = smooth(0.17, 0.20, np.abs(P[:, 0])) * smooth(0.33, 0.30, np.abs(P[:, 0])) * smooth(-0.36, -0.33, P[:, 2])
    H = np.maximum(H + fold * (1 - 0.85 * arm_rest), np.where(G.ravel() > 0, G.ravel(), 0))
    H = np.where(arm_rest > 0.5, np.minimum(H, 0.040), H)
    edge = smooth(0.405, 0.375, np.abs(P[:, 0])) * smooth(-0.992, -0.972, P[:, 2])
    H = 0.002 + (H - 0.002) * edge
    # Folded-back top edge: a rounded cuff.
    cuff = smooth(-0.055, -0.045, P[:, 2]) * smooth(0.066, 0.055, P[:, 2])
    H = H + 0.007 * cuff * edge
    last = P[:, 2] > 0.064
    H[last] -= 0.018
    P[:, 1] = np.maximum(H, 0.002)
    w = nx + 1
    faces = [(j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i) for j in range(len(zs) - 1) for i in range(nx)]
    ob = new_object("Blanket", P, faces)
    fix_normals_up(ob)
    decimate(ob, 1400)
    shade_smooth(ob)
    return ob


# ------------------------------------------------------------------ UVs and textures

def planar_uv(ob, fu, name="UVMap"):
    """fu(points, normals) -> uv per loop."""
    me = ob.data
    uv = me.uv_layers.new(name=name) if not me.uv_layers else me.uv_layers[0]
    p = points(ob)
    me.update()
    for poly in me.polygons:
        n = from_blender(np.array(poly.normal))
        for li in poly.loop_indices:
            uv.data[li].uv = fu(p[me.loops[li].vertex_index], n)


def atlas_uv(obs_boxes):
    """Unwraps each object into its own box (u0, v0, u1, v1) of the shared skin texture."""
    for ob, (u0, v0, u1, v1) in obs_boxes:
        activate(ob)
        if not ob.data.uv_layers:
            ob.data.uv_layers.new(name="UVMap")
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.012, area_weight=0.3)
        bpy.ops.object.mode_set(mode="OBJECT")
        uv = ob.data.uv_layers[0].data
        a = np.array([tuple(d.uv) for d in uv])
        lo, hi = a.min(0), a.max(0)
        a = (a - lo) / (hi - lo)
        a = a * [u1 - u0 - 0.008, v1 - v0 - 0.008] + [u0 + 0.004, v0 + 0.004]
        for d, q in zip(uv, a):
            d.uv = q


HEAD_AXIS_Y = 0.105
FOLDS = {}                              # texels where two layers of skin share the texture (lips, ears)


def head_uv(ob, box):
    """Wraps the head like a label round a bottle, with the seam at the back. The face gets most of the area."""
    u0, v0, u1, v1 = box
    me = ob.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    p = points(ob)
    ang = np.degrees(np.arctan2(p[:, 0], p[:, 1] - HEAD_AXIS_Y))
    u = np.interp(ang, [-180, -100, -62, 62, 100, 180], [0, 0.08, 0.17, 0.83, 0.92, 1])
    v = np.interp(p[:, 2], [0.28, 0.42, 0.505, 0.70, 0.78], [0, 0.08, 0.17, 0.93, 1])
    m = 0.004
    for q in me.polygons:
        a = u[list(q.vertices)]
        if a.max() - a.min() > 0.5:
            a = np.where(a < 0.5, 1.0, a)           # crosses the seam (hidden by the hair and pillow)
        for li, uu in zip(q.loop_indices, a):
            uv[li].uv = (u0 + m + uu * (u1 - u0 - 2 * m), v0 + m + v[me.loops[li].vertex_index] * (v1 - v0 - 2 * m))


def rasterize(ob, size, head=False):
    """For every texel covered by the object: its patient-space position. Returns (rows, cols, points)."""
    me = ob.data
    me.calc_loop_triangles()
    uv = me.uv_layers[0].data
    p = points(ob)
    R, C, Q, I = [], [], [], []
    for t in me.loop_triangles:
        a = np.array([tuple(uv[i].uv) for i in t.loops]) * size - 0.5
        q = p[list(t.vertices)]
        lo, hi = np.floor(a.min(0)).astype(int) - 1, np.ceil(a.max(0)).astype(int) + 1
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        g = np.stack([gx.ravel(), gy.ravel()], -1)
        d = (a[1, 0] - a[0, 0]) * (a[2, 1] - a[0, 1]) - (a[2, 0] - a[0, 0]) * (a[1, 1] - a[0, 1])
        if abs(d) < 1e-9:
            continue
        r = g - a[0]
        w1 = (r[:, 0] * (a[2, 1] - a[0, 1]) - r[:, 1] * (a[2, 0] - a[0, 0])) / d
        w2 = (r[:, 1] * (a[1, 0] - a[0, 0]) - r[:, 0] * (a[1, 1] - a[0, 1])) / d
        w0 = 1 - w1 - w2
        inside = np.minimum(np.minimum(w0, w1), w2)
        ok = inside * math.sqrt(abs(d)) > -2.5      # about two texels past the edge, so seams do not show
        I.append(inside[ok])
        R.append(g[ok][:, 1]); C.append(g[ok][:, 0])
        Q.append(w0[ok, None] * q[0] + w1[ok, None] * q[1] + w2[ok, None] * q[2])
    R, C, Q, I = np.concatenate(R), np.concatenate(C), np.concatenate(Q), np.concatenate(I)
    ok = (R >= 0) & (R < size) & (C >= 0) & (C < size)
    R, C, Q, I = R[ok], C[ok], Q[ok], I[ok]
    # The triangle a texel really lies in comes first; on a head, folds (lips, ears) show the outermost one.
    rank = np.minimum(I, 0) + (0.01 * np.hypot(Q[:, 0], Q[:, 1] - HEAD_AXIS_Y) if head else 0)
    first = np.argsort(-rank, kind="stable")
    R, C, Q, I = R[first], C[first], Q[first], I[first]
    cell, one, back = np.unique(R * size + C, return_index=True, return_inverse=True)
    gap = np.linalg.norm(Q - Q[one][back.ravel()], axis=1) * (I >= 0)
    fold = np.zeros(len(one))
    np.maximum.at(fold, back.ravel(), gap)
    FOLDS[ob.name] = (R[one], C[one], fold > 0.002)
    return R[one], C[one], Q[one]


def skin_colour(p, key, occ):
    """Light, neutral skin that PatientAppearance tints: lips, brows, lash lines, warm cheeks, soft shadows."""
    col = np.ones((len(p), 3)) * 0.93
    col *= (1 + 0.008 * noise(p, 900, 21) + 0.012 * noise(p, 60, 22))[:, None]

    def tint(mask, rgb):
        nonlocal col
        col = col * (1 - mask[:, None] * (1 - np.array(rgb)))

    if key in LIPS:
        near = np.hypot(p[:, 0] / 0.036, (p[:, 2] - LIPS[key]["line"]) / 0.016) < 1
        occ = np.where(near & (p[:, 1] > 0.15), np.maximum(occ, 0.88), occ)
        ax, front = np.abs(p[:, 0]), p[:, 1] > 0.150
        warm = np.exp(-(((ax - 0.045) / 0.020) ** 2 + ((p[:, 2] - 0.600) / 0.022) ** 2)) * front
        warm = np.maximum(warm, np.exp(-((ax / 0.014) ** 2 + ((p[:, 2] - 0.602) / 0.012) ** 2)) * front * 0.8)
        warm = np.maximum(warm, smooth(0.080, 0.088, ax) * 0.8)
        tint(warm * 0.6, (1.0, 0.87, 0.85))
        L = LIPS[key]
        t = np.clip(ax / L["half"], 0, 1.3)
        bow = 0.0014 * np.exp(-(ax / 0.004) ** 2)
        up = L["line"] + (L["top"] - L["line"] - bow) * np.sqrt(np.clip(1 - t ** 2.2, 0, 1)) + 0.0002
        dn = L["line"] - (L["line"] - L["bottom"]) * np.sqrt(np.clip(1 - t ** 2.0, 0, 1)) - 0.0002
        lips = smooth(0.0014, -0.0006, p[:, 2] - up) * smooth(0.0014, -0.0006, dn - p[:, 2]) * (t < 1.02) * front
        tint(lips, (0.86, 0.56, 0.55) if key == "F" else (0.86, 0.64, 0.61))
        tint(np.exp(-((p[:, 2] - L["line"]) / 0.0011) ** 2) * (t < 0.99) * front, (0.45, 0.30, 0.30))
        # Eyebrows: short strokes in an arched band.
        bx = np.clip((ax - 0.0135) / 0.044, 0, 1)
        mid = 0.6555 + 0.0055 * np.sin(bx * 2.4) - 0.003 * bx ** 3
        half = (0.0046 if key == "M" else 0.0032) * (1 - 0.72 * bx ** 1.6)
        brow = smooth(half + 0.0014, half - 0.0010, np.abs(p[:, 2] - mid)) * smooth(0.0115, 0.0165, ax) * smooth(0.0585, 0.0535, ax) * front
        strokes = 0.82 + 0.18 * np.sin(p[:, 0] * 1900 + np.sign(p[:, 0]) * p[:, 2] * 2300)
        tint(brow * strokes * (0.95 if key == "M" else 0.85), (0.20, 0.16, 0.14))
        # Lash lines: skin that touches the eyeball.
        for s in (1, -1):
            e = p - [s * EYE_X, EYE_Y, EYE_Z]
            r = np.linalg.norm(e, axis=1)
            rim = smooth(0.0142, 0.0128, r) * (e[:, 1] > 0.002)
            tint(rim * (0.75 + 0.25 * (e[:, 2] > 0)), (0.42, 0.33, 0.31))
            tint(np.exp(-((np.hypot(e[:, 0], e[:, 2] * 1.3) - 0.017) / 0.006) ** 2) * (e[:, 1] > 0) * 0.35, (0.86, 0.76, 0.76))
        # Roots showing through just below and inside the hairline, so the hair does not start with a hard step.
        d = EYE_Y - p[:, 1]
        h = p[:, 2] - hairline(d, key == "F")
        roots = smooth(-0.007, 0.004, h + 0.0018 * np.sin(p[:, 0] * 1500)) * (np.hypot((d - 0.096) / 0.036, (p[:, 2] - 0.618) / 0.038) > 1.02)
        tint(roots * 0.85, (0.30, 0.26, 0.24))
        if key == "M":
            shadow = smooth(0.592, 0.575, p[:, 2] - 0.5 * np.clip(d, 0, 0.1)) * smooth(0.500, 0.520, p[:, 2]) * smooth(0.080, 0.055, d) * (1 - lips)
            tint(shadow * 0.55, (0.80, 0.80, 0.84))
    else:
        tip = smooth(-0.255, -0.300, p[:, 2])
        tint(tip * 0.6, (1.0, 0.86, 0.84))
        tint(0.5 * np.exp(-((p[:, 2] + 0.215) / 0.012) ** 2) * (p[:, 1] > 0.07), (0.98, 0.86, 0.84))
    shade = 0.42 + 0.58 * np.clip(occ, 0, 1) ** 0.8
    return np.clip(col * np.stack([shade ** 0.75, shade, shade], -1), 0, 1)


def occlusion_lookup(ob, dist):
    shade_smooth(ob)
    occ = openness(ob, dist)
    p = points(ob)
    kd = KDTree(len(p))
    for i, q in enumerate(p):
        kd.insert(q, i)
    kd.balance()

    def look(q):
        out = np.empty(len(q))
        for i, a in enumerate(q):
            near = kd.find_n(a, 4)
            w = np.array([1 / (n[2] + 1e-4) for n in near])
            out[i] = (occ[[n[1] for n in near]] * w).sum() / w.sum()
        return out
    return look


def save_png(name, rgb):
    h, w = rgb.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=False)
    im.colorspace_settings.name = "sRGB"
    px = np.ones((h, w, 4), "f")
    px[..., :3] = rgb
    im.pixels.foreach_set(px.ravel())
    im.filepath_raw = os.path.join(TEX_DIR, name + ".png")
    im.file_format = "PNG"
    im.save()
    return im


def paint_skin(parts, size):
    img = np.ones((size, size, 3)) * np.array([0.86, 0.80, 0.78])
    for ob, key, look in parts:
        r, c, q = rasterize(ob, size, key in LIPS)
        # The soft shadows change slowly: look them up at every third texel and spread them.
        k = 3
        cell3 = (r // k) * size + (c // k)
        first, back = np.unique(cell3, return_index=True, return_inverse=True)[1:]
        img[r, c] = skin_colour(q, key, look(q[first])[back.ravel()])
    return save_png("PatientSkin", img)


def bake_normals(pairs, size):
    """Sculpted detail of the source heads (level 2) into one tangent-space normal map."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 1
    sc.cycles.device = "CPU"
    im = bpy.data.images.new("PatientSkin_Normal", size, size, alpha=False)
    im.colorspace_settings.name = "Non-Color"
    im.generated_color = (0.5, 0.5, 1, 1)
    mat = bpy.data.materials.new("bake")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = im
    mat.node_tree.nodes.active = node
    for low, high in pairs:
        low.data.materials.clear()
        low.data.materials.append(mat)
        bpy.ops.object.select_all(action="DESELECT")
        high.select_set(True)
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True, cage_extrusion=0.004, max_ray_distance=0.012,
                            margin=6, use_clear=False, normal_space="TANGENT")
        low.data.materials.clear()
    # Where skin is folded over itself the bake mixes both layers: leave those texels smooth.
    px = np.empty(size * size * 4, "f")
    im.pixels.foreach_get(px)
    px = px.reshape(size, size, 4)
    flat = np.zeros((size, size), bool)
    for r, c, fold in FOLDS.values():
        flat[r[fold], c[fold]] = True
    for _ in range(2):
        flat[1:-1, 1:-1] |= flat[:-2, 1:-1] | flat[2:, 1:-1] | flat[1:-1, :-2] | flat[1:-1, 2:]
    px[flat | (px[..., 2] < 0.7)] = (0.5, 0.5, 1, 1)      # nor any normal that points sideways
    im.pixels.foreach_set(px.ravel())
    im.filepath_raw = os.path.join(TEX_DIR, "PatientSkin_Normal.png")
    im.file_format = "PNG"
    im.save()
    return im


def hair_texture(n=256):
    """Fine strands running along v, lighter than the tint so it only adds depth."""
    r = np.random.default_rng(9)
    x = np.arange(n) / n
    y = np.arange(n) / n
    X, Y = np.meshgrid(x, y)
    img = np.zeros((n, n))
    for k, amp in ((23, 0.30), (47, 0.30), (89, 0.25), (121, 0.15)):
        ph = r.uniform(0, 6.28)
        img += amp * np.sin(2 * np.pi * (k * X + 0.8 * np.sin(2 * np.pi * (Y * (1 + k % 3) + r.uniform())) + ph))
    img = 0.80 + 0.20 * img
    return save_png("PatientHair", np.repeat(np.clip(img, 0.35, 1)[..., None], 3, 2))


def blanket_texture(n=256):
    """Woven hospital blanket: a fine waffle weave."""
    X, Y = np.meshgrid(np.arange(n), np.arange(n))
    w = 0.5 + 0.25 * (np.cos(2 * np.pi * X / 16) + np.cos(2 * np.pi * Y / 16))
    thread = 0.03 * np.sin(2 * np.pi * X / 4) * np.sin(2 * np.pi * Y / 4)
    g = 0.86 + 0.14 * w + thread
    return save_png("BlanketWeave", np.clip(np.repeat(g[..., None], 3, 2), 0, 1))


# ------------------------------------------------------------------ build

def preview(objs, images):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 12
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.render.resolution_x, sc.render.resolution_y = 720, 544
    sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.78, 0.8, 1)
    sc.world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 2.4
    sun.rotation_euler = (0.5, 0.35, 0)
    sc.collection.objects.link(sun)

    def material(name, rgb, tex=None, nrm=None, rough=0.6, tile=1):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        b.inputs["Roughness"].default_value = rough
        b.inputs["Base Color"].default_value = (*rgb, 1)
        if tex:
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = tex
            mx = nt.nodes.new("ShaderNodeMix")
            mx.data_type, mx.blend_type = "RGBA", "MULTIPLY"
            mx.inputs[0].default_value = 1
            mx.inputs[7].default_value = (*rgb, 1)
            nt.links.new(t.outputs[0], mx.inputs[6])
            nt.links.new(mx.outputs[2], b.inputs["Base Color"])
        if nrm:
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = nrm
            k = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(t.outputs[0], k.inputs["Color"])
            nt.links.new(k.outputs[0], b.inputs["Normal"])
        m.use_backface_culling = True
        return m

    skin = material("s", (0.56, 0.27, 0.15), images["skin"], images["normal"], 0.5)
    hair = material("h", (0.03, 0.022, 0.018), images["hair"], None, 0.55)
    mats = {"Head_M": skin, "Head_F": skin, "Arms": skin, "Hair_M": hair, "Hair_F": hair, "LongHair": hair, "Beard": hair,
            "Gown": material("g", (0.34, 0.55, 0.73)), "Blanket": material("b", (0.80, 0.83, 0.86), images["blanket"], None, 0.9)}
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mats[o.name])
    white, dark, brown = material("w", (0.85, 0.83, 0.81), rough=0.15), material("d", (0.004, 0.003, 0.003), rough=0.1), material("ib", (0.09, 0.04, 0.02), rough=0.2)
    for s in (1, -1):
        for r, y, m in ((0.012, 0.191, white), (0.0094, 0.1943, brown), (0.0052, 0.1985, dark)):
            bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=to_blender([s * EYE_X, y, EYE_Z]), segments=24, ring_count=16)
            bpy.context.object.data.materials.append(m)
            bpy.ops.object.shade_smooth()
    bpy.ops.mesh.primitive_cube_add(size=1, location=to_blender([0, -0.08, -0.03]), scale=(0.9, 2.0, 0.16))
    bpy.context.object.data.materials.append(material("m", (0.8, 0.8, 0.8)))
    bpy.ops.mesh.primitive_cube_add(size=1, location=to_blender([0, 0.02, 0.78]), scale=(0.5, 0.3, 0.04))
    bpy.context.object.data.materials.append(material("p", (0.9, 0.9, 0.92)))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.clip_start = 0.01

    sc.render.threads_mode, sc.render.threads = "FIXED", 4
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PREVIEW, "preview.blend"))


def main():
    os.makedirs(MODEL_DIR, exist_ok=True)
    os.makedirs(TEX_DIR, exist_ok=True)
    bodies = load_bodies()
    step("loaded")
    arms, sleeve = build_arms(bodies)
    step("arms")
    head_m, full_m = build_head("M", bodies["M"])
    head_f, full_f = build_head("F", bodies["F"])
    step("heads")
    hair_m, hair_f, long_hair, beard = build_hair("M", full_m), build_hair("F", full_f), build_long_hair(), build_beard(full_m)
    step("hair")
    gown, blanket = build_gown(bodies["M"], sleeve[0]), None
    step("gown")
    blanket = build_blanket(gown)
    step("blanket")
    objs = [head_m, head_f, arms, hair_m, hair_f, long_hair, beard, gown, blanket]

    head_uv(head_m, (0, 0.5, 0.5, 1))
    head_uv(head_f, (0.5, 0.5, 1, 1))
    atlas_uv([(arms, (0, 0, 1, 0.5))])
    planar_uv(gown, lambda p, n: (p[0] * 4 + 0.5, p[2] * 4) if abs(n[1]) >= abs(n[0]) * 0.8 else (p[1] * 4 + 0.13, p[2] * 4))
    planar_uv(blanket, lambda p, n: (p[0] * 5, p[2] * 5))
    for h in (hair_m, hair_f, beard, long_hair):
        planar_uv(h, lambda p, n: (math.atan2(p[0], p[2] - 0.60) * 0.9, (p[1] + abs(p[0])) * 3))

    step("uvs")
    look_arms = occlusion_lookup(arms, 0.05)
    size = 1024
    images = dict(skin=paint_skin([(head_m, "M", occlusion_lookup(full_m, 0.05)), (head_f, "F", occlusion_lookup(full_f, 0.05)),
                                   (arms, "A", look_arms)], size),
                  hair=hair_texture(), blanket=blanket_texture())
    step("skin paint")
    pairs = []
    for key, low in (("M", head_m), ("F", head_f)):
        b = bodies[key]
        c = b["hv"][b["hf"]].mean(1)
        high = new_object("high_" + key, b["hv"], b["hf"][(c[:, 2] > 0.42) & (np.abs(c[:, 0]) < 0.14)])
        tidy(high)
        shade_smooth(high)
        pairs.append((low, high))
    images["normal"] = bake_normals(pairs, size)
    step("normal map")
    for o in [full_m, full_f] + [h for _, h in pairs]:
        bpy.data.objects.remove(o)

    total = 0
    for o in (arms, gown):              # simplifying can push a corner a little below the mattress
        q = points(o)
        q[:, 1] = np.maximum(q[:, 1], 0.004)
        set_points(o, q)
    for o in objs:
        o.data.name = o.name
        p = points(o)
        total += tris(o)
        print("PART %-9s %5d tris  x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f" % (
            o.name, tris(o), p[:, 0].min(), p[:, 0].max(), p[:, 1].min(), p[:, 1].max(), p[:, 2].min(), p[:, 2].max()))
    print("TOTAL", total)

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.data.materials.clear()
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(MODEL_DIR, "Patient.fbx"), use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL",
                             mesh_smooth_type="OFF", use_tspace=True, bake_anim=False, add_leaf_bones=False)
    step("exported")
    if PREVIEW:
        os.makedirs(PREVIEW, exist_ok=True)
        preview(objs, images)
    print("DONE")


main()
