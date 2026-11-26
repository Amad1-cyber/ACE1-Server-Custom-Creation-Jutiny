# Blender (headless) step of `JutinyExport models`: turns the source meshes in "3D IO" into
# AC-sized OBJs the C# side can import.
#   blender -b --factory-startup -P normalize_meshes.py -- <srcDir> <outDir> [name ...]
# Each output is Z-up, triangulated, decimated to an AC-friendly triangle count, centred on
# X/Y with its base at z=0, and scaled so its largest side is 1 (the C# side sizes it per
# replaced model). A preview PNG is rendered next to each OBJ for an orientation check.
import bpy, bmesh, math, os, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
only = set(argv[2:])
os.makedirs(out, exist_ok=True)

# Triangle budgets: the retail renderer is happiest with a few thousand per model.
BUDGET = {"tree": 2500, "stylized tree": 2500, "berry bush": 2000, "rose bush": 2000,
          "calendula plant": 1500, "bok choy": 1500}
DEFAULT_BUDGET = 1500
# Fixes for meshes authored lying down: (axis, degrees) applied after import.
ROTATE = {}


def stem(name):
    return os.path.splitext(name)[0]


def tri_count(objs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)


for name in sorted(os.listdir(src)):
    ext = os.path.splitext(name)[1].lower()
    if ext not in (".obj", ".fbx") or (only and stem(name) not in only):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    path = os.path.join(src, name)
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.wm.obj_import(filepath=path)   # Y-up file -> Blender Z-up
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        print(f"!! {name}: no mesh")
        continue
    # One object, transforms applied.
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if stem(name) in ROTATE:
        axis, deg = ROTATE[stem(name)]
        obj.rotation_euler[" XYZ".index(axis) - 1] = math.radians(deg)
        bpy.ops.object.transform_apply(rotation=True)

    # Triangulate, weld, decimate to budget.
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    before = tri_count([obj])
    budget = BUDGET.get(stem(name), DEFAULT_BUDGET)
    if before > budget:
        mod = obj.modifiers.new("decimate", "DECIMATE")
        mod.ratio = budget / before
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    after = tri_count([obj])

    # Centre X/Y, base at z=0, largest side = 1.
    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    size = hi - lo
    s = 1.0 / max(size)
    for v in obj.data.vertices:
        p = v.co
        v.co = Vector(((p.x - (lo.x + hi.x) / 2) * s, (p.y - (lo.y + hi.y) / 2) * s, (p.z - lo.z) * s))
    obj.data.update()
    dims = tuple(round(d * s, 3) for d in size)

    # Z-up OBJ (forward +Y), UVs and normals kept, no materials (colours come from AC surfaces).
    target = os.path.join(out, stem(name) + ".obj")
    bpy.ops.wm.obj_export(filepath=target, export_selected_objects=False, forward_axis="Y", up_axis="Z",
                          export_materials=False, export_uv=True, export_normals=True, export_triangulated_mesh=True)

    # Preview: camera at 3/4 front-left-above, looking at the mesh centre (front = -Y).
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = scene.render.resolution_y = 384
    scene.render.filepath = os.path.join(out, stem(name) + ".png")
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    centre = Vector((0, 0, dims[2] / 2))
    cam.location = centre + Vector((-1.6, -2.2, 1.2))
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    bpy.ops.render.render(write_still=True)
    print(f"== {name}: {before} -> {after} tris, dims x{dims[0]} y{dims[1]} z{dims[2]} -> {target}")
