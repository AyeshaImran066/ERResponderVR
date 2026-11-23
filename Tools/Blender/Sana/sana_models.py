"""
ER Responder VR - Trauma Bay models (owner: Sana Amin)

Builds the low-poly Trauma Bay models procedurally and exports them as FBX for Unity.
Every model is built in metres (1 Blender unit = 1 m = 1 Unity unit) at real size.

    Forceps      thumb (dressing) forceps, two arms hinged at the back so the jaws can be
                 animated later; empties Grip / Tip / Hinge mark the hold point, clamp point and pivot
    CottonBall   2.5 cm cotton wool ball
    Gloves       a pair of nitrile examination gloves lying flat, one on top of the other
    Bandage      adhesive wound dressing (backing + absorbent pad); empty Contact marks the skin side
    PyodineBowl  small steel gallipot with a povidone-iodine surface; empty DipPoint
    WasteBin     open clinical-waste pedal bin; empty DisposalPoint

Outputs
    Assets/Models/TraumaBay/<Name>.fbx           (imported by Unity; tracked by Git LFS)
    Tools/Blender/Sana/Source/<Name>.blend       (editable source; tracked by Git LFS)
    Tools/Blender/Sana/Source/model_report.json  (triangle counts, sizes, empties)

Run from the repository root (Blender 4.2+; written and tested with Blender 5.2.3 LTS):

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --factory-startup \
        --python-exit-code 1 --python Tools/Blender/Sana/sana_models.py

Optional: append  -- --only Forceps Bandage   to rebuild only some models.
The script exits with code 1 if any model breaks its triangle budget or misses a required empty.
"""

import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

# ---------------------------------------------------------------- paths and budgets

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
FBX_DIR = os.path.join(REPO_ROOT, "Assets", "Models", "TraumaBay")
BLEND_DIR = os.path.join(SCRIPT_DIR, "Source")
REPORT_PATH = os.path.join(BLEND_DIR, "model_report.json")

INSTRUMENT_BUDGET = 2000   # README: small instruments < 2,000 tris
FURNITURE_BUDGET = 5000    # README: beds and trolleys < 5,000 tris

SHARP_ANGLE = math.radians(40.0)


# ---------------------------------------------------------------- mesh helpers

def mat_trs(location=(0, 0, 0), rotation=None, scale=(1, 1, 1)):
    """Translation @ rotation @ scale. rotation is a 4x4 Matrix or None."""
    t = Matrix.Translation(Vector(location))
    r = rotation if rotation is not None else Matrix.Identity(4)
    s = Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    return t @ r @ s


def add_box(bm, center, size, rotation=None):
    m = mat_trs(center, rotation, size)
    return bmesh.ops.create_cube(bm, size=1.0, matrix=m)["verts"]


def add_cylinder(bm, center, radius, depth, segments, rotation=None, scale=(1, 1, 1)):
    """Capped cylinder. Its axis is local Z before rotation."""
    m = mat_trs(center, rotation, scale)
    return bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                                 radius1=radius, radius2=radius, depth=depth, matrix=m)["verts"]


def add_lathe(bm, profile, segments):
    """Revolve a (radius, z) profile around Z. Points with radius 0 close the surface with a fan."""
    rings = []
    for r, z in profile:
        if r <= 1e-9:
            rings.append([bm.verts.new((0.0, 0.0, z))])
        else:
            ring = []
            for i in range(segments):
                a = 2.0 * math.pi * i / segments
                ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
            rings.append(ring)
    for lower, upper in zip(rings, rings[1:]):
        if len(lower) == 1 and len(upper) == 1:
            continue
        for i in range(segments):
            j = (i + 1) % segments
            if len(lower) == 1:
                bm.faces.new((lower[0], upper[j], upper[i]))
            elif len(upper) == 1:
                bm.faces.new((lower[i], lower[j], upper[0]))
            else:
                bm.faces.new((lower[i], lower[j], upper[j], upper[i]))


def rounded_rect_outline(width, depth, radius, corner_segments):
    """Counter-clockwise outline of a rounded rectangle centred on the origin (XY plane)."""
    hx, hy = width / 2.0 - radius, depth / 2.0 - radius
    corners = [(hx, hy, 0.0), (-hx, hy, 90.0), (-hx, -hy, 180.0), (hx, -hy, 270.0)]
    pts = []
    for cx, cy, start in corners:
        for k in range(corner_segments + 1):
            a = math.radians(start + 90.0 * k / corner_segments)
            pts.append((cx + radius * math.cos(a), cy + radius * math.sin(a)))
    return pts


def add_prism(bm, outline, z0, z1):
    """Extrude a closed counter-clockwise XY outline from z0 to z1 (n-gon caps)."""
    bottom = [bm.verts.new((x, y, z0)) for x, y in outline]
    top = [bm.verts.new((x, y, z1)) for x, y in outline]
    n = len(outline)
    bm.faces.new(list(reversed(bottom)))
    bm.faces.new(top)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bottom[i], bottom[j], top[j], top[i]))


def add_sweep(bm, sections, mirror_x=False):
    """
    Rectangular tube along +Y. sections = [(y, x_centre, thickness_x, width_z), ...].
    Used for the forceps arms.
    """
    sign = -1.0 if mirror_x else 1.0
    rings = []
    for y, xc, tx, wz in sections:
        x0, x1 = sign * (xc - tx / 2.0), sign * (xc + tx / 2.0)
        rings.append([bm.verts.new(p) for p in
                      ((x0, y, -wz / 2.0), (x1, y, -wz / 2.0), (x1, y, wz / 2.0), (x0, y, wz / 2.0))])
    for a, b in zip(rings, rings[1:]):
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])


def finish_mesh(bm, smooth, face_up=False):
    """
    Clean up, fix normals, set shading and give every face a simple box-projected UV.
    face_up forces open surfaces (the pyodine liquid disc) to face +Z, because recalculating the
    normals of a single open face has no inside or outside to go by.
    """
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if face_up:
        bm.normal_update()
        for f in bm.faces:
            if f.normal.z < 0.0:
                f.normal_flip()
        bm.normal_update()
    for f in bm.faces:
        f.smooth = smooth
    for e in bm.edges:
        if len(e.link_faces) == 2:
            e.smooth = e.calc_face_angle(0.0) < SHARP_ANGLE
        else:
            e.smooth = False
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        u_axis, v_axis = [(1, 2), (0, 2), (0, 1)][ax]
        for loop in f.loops:
            co = loop.vert.co
            loop[uv].uv = (co[u_axis] * 10.0, co[v_axis] * 10.0)


def tri_count(bm):
    return sum(len(f.verts) - 2 for f in bm.faces)


class ModelBuilder:
    """Collects the objects of one model, then exports them."""

    def __init__(self, name, budget, required_empties):
        self.name = name
        self.budget = budget
        self.required_empties = required_empties
        self.meshes = {}
        self.empties = {}
        self.tris = 0

    def mesh(self, obj_name, bm, smooth=False, face_up=False):
        finish_mesh(bm, smooth, face_up)
        self.tris += tri_count(bm)
        me = bpy.data.meshes.new(obj_name)
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(obj_name, me)
        bpy.context.scene.collection.objects.link(ob)
        self.meshes[obj_name] = ob
        return ob

    def empty(self, obj_name, location):
        ob = bpy.data.objects.new(obj_name, None)
        ob.empty_display_type = "PLAIN_AXES"
        ob.empty_display_size = 0.01
        ob.location = location
        bpy.context.scene.collection.objects.link(ob)
        self.empties[obj_name] = ob
        return ob

    def bounds(self):
        lo = Vector((1e9, 1e9, 1e9))
        hi = Vector((-1e9, -1e9, -1e9))
        for ob in self.meshes.values():
            for v in ob.data.vertices:
                w = ob.matrix_world @ v.co
                lo = Vector(map(min, lo, w))
                hi = Vector(map(max, hi, w))
        return lo, hi

    def validate(self):
        problems = []
        if self.tris >= self.budget:
            problems.append(f"{self.tris} triangles, budget is under {self.budget}")
        for e in self.required_empties:
            if e not in self.empties:
                problems.append(f"missing empty '{e}'")
        if not self.meshes:
            problems.append("no meshes")
        for ob in self.meshes.values():
            if len(ob.data.polygons) == 0:
                problems.append(f"mesh '{ob.name}' is empty")
        return problems


# ---------------------------------------------------------------- models

def build_forceps():
    mb = ModelBuilder("Forceps", INSTRUMENT_BUDGET, ["Grip", "Tip", "Hinge"])
    # (y along the length, arm centre offset in X, blade thickness X, blade width Z)
    sections = [
        (0.000, 0.0016, 0.0012, 0.0070),
        (0.015, 0.0032, 0.0012, 0.0080),
        (0.040, 0.0054, 0.0012, 0.0085),
        (0.070, 0.0060, 0.0012, 0.0080),
        (0.100, 0.0052, 0.0012, 0.0065),
        (0.125, 0.0032, 0.0012, 0.0042),
        (0.140, 0.0021, 0.0012, 0.0024),
    ]
    for side, mirror in (("L", True), ("R", False)):
        bm = bmesh.new()
        add_sweep(bm, sections, mirror_x=mirror)
        # Knurled grip pad on the outside of each arm, where the fingers press.
        x = (0.0060 + 0.0009) * (-1.0 if mirror else 1.0)
        add_box(bm, (x, 0.062, 0.0), (0.0008, 0.030, 0.0060))
        mb.mesh(f"Forceps_Arm{side}", bm)

    bm = bmesh.new()
    add_box(bm, (0.0, 0.006, 0.0), (0.0046, 0.012, 0.0072))
    mb.mesh("Forceps_Joint", bm)

    mb.empty("Hinge", (0.0, 0.0, 0.0))      # pivot for the jaws (Week 2)
    mb.empty("Grip", (0.0, 0.062, 0.0))     # where the hand holds it
    mb.empty("Tip", (0.0, 0.138, 0.0))      # where the cotton ball is clamped (Week 2)
    return mb


def build_cotton_ball():
    mb = ModelBuilder("CottonBall", INSTRUMENT_BUDGET, [])
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.0125)
    rng = random.Random(7)
    for v in bm.verts:
        n = v.co.normalized()
        v.co = n * (0.0125 * (1.0 + rng.uniform(-0.07, 0.07)))
        v.co.z *= 0.85
    for v in bm.verts:
        v.co.z += 0.0125 * 0.85   # sit on the ground plane
    mb.mesh("CottonBall", bm, smooth=True)
    return mb


def glove_bmesh(bm, mirror):
    """One examination glove lying palm down, fingers along +Y, thumb towards +X (left hand)."""
    s = -1.0 if mirror else 1.0
    t = 0.018                                     # palm thickness
    add_box(bm, (0.0, 0.0, t / 2.0), (0.085, 0.095, t))
    add_box(bm, (0.0, -0.0825, 0.008), (0.078, 0.070, 0.016))          # cuff
    to_y = Matrix.Rotation(math.radians(-90.0), 4, "X")                # cylinder axis Z -> +Y
    fingers = [(0.030, 0.070, 0.0090), (0.010, 0.078, 0.0095),
               (-0.010, 0.072, 0.0090), (-0.030, 0.056, 0.0080)]       # index, middle, ring, little
    for x, length, r in fingers:
        base = 0.0475 - 0.006
        add_cylinder(bm, (s * x, base + length / 2.0, t / 2.0), r, length, 8,
                     rotation=to_y, scale=(1.0, 1.0, 0.70))
    # Thumb, angled 45 degrees outwards
    ang = math.radians(-45.0 * s)
    d = Vector((math.sin(-ang), math.cos(ang), 0.0))
    length = 0.056
    base = Vector((s * 0.038, -0.012, t / 2.0))
    centre = base + d * (length / 2.0)
    add_cylinder(bm, tuple(centre), 0.0105, length, 8,
                 rotation=Matrix.Rotation(ang, 4, "Z") @ to_y, scale=(1.0, 1.0, 0.70))


def build_gloves():
    mb = ModelBuilder("Gloves", INSTRUMENT_BUDGET, [])
    bm = bmesh.new()
    glove_bmesh(bm, mirror=False)
    mb.mesh("Glove_L", bm)

    bm = bmesh.new()
    glove_bmesh(bm, mirror=True)
    bmesh.ops.transform(bm, verts=bm.verts,
                        matrix=mat_trs((0.012, 0.015, 0.019), Matrix.Rotation(math.radians(8.0), 4, "Z")))
    mb.mesh("Glove_R", bm)
    return mb


def build_bandage():
    mb = ModelBuilder("Bandage", INSTRUMENT_BUDGET, ["Contact"])
    bm = bmesh.new()
    add_prism(bm, rounded_rect_outline(0.100, 0.075, 0.012, 4), 0.0, 0.0015)
    mb.mesh("Bandage_Backing", bm)
    bm = bmesh.new()
    add_prism(bm, rounded_rect_outline(0.055, 0.042, 0.004, 2), 0.0015, 0.0035)
    mb.mesh("Bandage_Pad", bm)
    mb.empty("Contact", (0.0, 0.0, 0.0035))   # centre of the pad face (goes on the wound)
    return mb


def build_pyodine_bowl():
    mb = ModelBuilder("PyodineBowl", INSTRUMENT_BUDGET, ["DipPoint"])
    profile = [(0.0, 0.0), (0.034, 0.0), (0.040, 0.003), (0.052, 0.016), (0.060, 0.040),
               (0.064, 0.050), (0.0605, 0.0515), (0.057, 0.042), (0.049, 0.018),
               (0.038, 0.007), (0.030, 0.004), (0.0, 0.004)]
    bm = bmesh.new()
    add_lathe(bm, profile, 24)
    mb.mesh("Bowl_Body", bm, smooth=True)

    bm = bmesh.new()
    ring = [bm.verts.new((0.0525 * math.cos(2 * math.pi * i / 24),
                          0.0525 * math.sin(2 * math.pi * i / 24), 0.030)) for i in range(24)]
    bm.faces.new(ring)
    mb.mesh("Bowl_Liquid", bm, smooth=False, face_up=True)   # single face; must face up to be visible
    mb.empty("DipPoint", (0.0, 0.0, 0.030))
    return mb


def build_waste_bin():
    mb = ModelBuilder("WasteBin", FURNITURE_BUDGET, ["DisposalPoint"])
    profile = [(0.0, 0.0), (0.130, 0.0), (0.135, 0.010), (0.155, 0.400), (0.165, 0.410),
               (0.165, 0.425), (0.150, 0.425), (0.147, 0.410), (0.127, 0.030), (0.0, 0.030)]
    bm = bmesh.new()
    add_lathe(bm, profile, 20)
    mb.mesh("Bin_Body", bm, smooth=True)

    bm = bmesh.new()
    add_box(bm, (0.0, -0.165, 0.020), (0.110, 0.060, 0.018))
    mb.mesh("Bin_Pedal", bm)
    mb.empty("DisposalPoint", (0.0, 0.0, 0.300))
    return mb


MODELS = {
    "Forceps": build_forceps,
    "CottonBall": build_cotton_ball,
    "Gloves": build_gloves,
    "Bandage": build_bandage,
    "PyodineBowl": build_pyodine_bowl,
    "WasteBin": build_waste_bin,
}


# ---------------------------------------------------------------- export

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def export(mb):
    os.makedirs(FBX_DIR, exist_ok=True)
    os.makedirs(BLEND_DIR, exist_ok=True)
    fbx_path = os.path.join(FBX_DIR, mb.name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        object_types={"MESH", "EMPTY"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=False,
        use_custom_props=False,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        use_metadata=False,
    )
    blend_path = os.path.join(BLEND_DIR, mb.name + ".blend")
    bpy.context.preferences.filepaths.save_version = 0   # no .blend1 backup files when regenerating
    bpy.ops.wm.save_as_mainfile(filepath=blend_path, compress=True)
    return fbx_path, blend_path


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = argv[argv.index("--only") + 1:] if "--only" in argv else list(MODELS)
    unknown = [n for n in only if n not in MODELS]
    if unknown:
        print(f"[SanaModels] Unknown model(s): {unknown}. Known: {list(MODELS)}")
        sys.exit(1)

    report = {}
    if os.path.exists(REPORT_PATH):
        with open(REPORT_PATH, "r", encoding="utf-8") as f:
            report = json.load(f).get("models", {})

    failures = 0
    for name in only:
        reset_scene()
        mb = MODELS[name]()
        problems = mb.validate()
        lo, hi = mb.bounds()
        size = hi - lo
        if problems:
            failures += 1
            print(f"[SanaModels] FAIL {name}: " + "; ".join(problems))
            continue
        fbx_path, blend_path = export(mb)
        report[name] = {
            "triangles": mb.tris,
            "budget": mb.budget,
            "size_blender_xyz_m": [round(size.x, 4), round(size.y, 4), round(size.z, 4)],
            "min_blender_xyz_m": [round(lo.x, 4), round(lo.y, 4), round(lo.z, 4)],
            "meshes": sorted(mb.meshes),
            "empties": {k: [round(c, 4) for c in v.location] for k, v in sorted(mb.empties.items())},
            "fbx": os.path.relpath(fbx_path, REPO_ROOT).replace("\\", "/"),
            "blend": os.path.relpath(blend_path, REPO_ROOT).replace("\\", "/"),
        }
        print(f"[SanaModels] OK   {name}: {mb.tris} tris (< {mb.budget}), "
              f"size {size.x:.4f} x {size.y:.4f} x {size.z:.4f} m (Blender X x Y x Z)")

    with open(REPORT_PATH, "w", encoding="utf-8") as f:
        json.dump({
            "note": "Generated by Tools/Blender/Sana/sana_models.py. Blender axes: Z up. "
                    "FBX export bakes the axis change, so Blender Z becomes Unity Y.",
            "blender_version": bpy.app.version_string,
            "models": report,
        }, f, indent=2, sort_keys=True)
        f.write("\n")

    print(f"[SanaModels] Done: {len(only) - failures} exported, {failures} failed. Report: {REPORT_PATH}")
    if failures:
        sys.exit(1)


if __name__ == "__main__":
    main()
