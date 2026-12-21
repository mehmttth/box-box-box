"""
BOX BOX BOX! - track-side props (Assets/Props/Models/08-Pist) -> Unity.

Appends the source props from their .blend files (never saves them), strips
the green diorama base plates and flat ground/asphalt tiles, merges every prop
into ONE mesh (one material slot per colour), puts its origin on the ground at
the footprint centre and writes:

  Assets/_Project/Art/Models/Env/EnvProps.fbx       root "EnvProps" + one child per prop
  Assets/_Project/Art/Models/Env/env_materials.json materials that are NOT already
                                                    in Art/Models/materials.json

Materials whose parameters match an existing entry of materials.json reuse that
name, so the scene shares the pit's generated URP materials.

Run (from anywhere):
  blender -b --factory-startup --python export_env.py -- <props_models_dir> <unity_models_dir>
"""
import bpy, bmesh, sys, os, json, re
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
UNITY_DIR = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PROPS = argv[0] if len(argv) > 0 else os.path.join(os.path.dirname(UNITY_DIR), "Assets", "Props", "Models")
MODELS = argv[1] if len(argv) > 1 else os.path.join(UNITY_DIR, "BoxBoxBox", "Assets", "_Project", "Art", "Models")
OUT = os.path.join(MODELS, "Env")
os.makedirs(OUT, exist_ok=True)

# prop name -> (group folder, blend name, options)
#   drop_flat: drop meshes that are flat ground tiles (base plates, asphalt, painted lines)
PROPS_LIST = [
    ("Beton-Bariyer",   "08-Pist", {}),
    ("Metal-Bariyer",   "08-Pist", {}),
    ("Lastik-Bariyeri", "08-Pist", {}),
    ("Tel-Orgu",        "08-Pist", {}),
    ("Kerb",            "08-Pist", {}),
    ("Korkuluk",        "08-Pist", {}),
    ("Tribun",          "08-Pist", {"drop_flat": True}),
    ("Reklam-Panosu",   "08-Pist", {"drop_flat": True}),
    ("Projektor",       "08-Pist", {"drop_flat": True}),
    ("Bayraklar",       "08-Pist", {"drop_flat": True}),
    ("Agaclar",         "08-Pist", {"drop_flat": True}),
    ("Kontrol-Kulesi",  "08-Pist", {"drop_flat": True}),
    ("Vinc",            "08-Pist", {"drop_flat": True}),
    ("Garaj-Binasi",    "08-Pist", {"drop_flat": True}),
]

# ---------------------------------------------------------------- materials
def mat_params(m):
    p = {"color": [0.5, 0.5, 0.5], "roughness": 0.6, "metallic": 0.0,
         "emission": [0, 0, 0], "emissionStrength": 0.0, "alpha": 1.0}
    if m is None:
        return p
    nt = m.node_tree
    b = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None) if nt else None
    if b is None:
        p["color"] = list(m.diffuse_color[:3])
    else:
        bc = b.inputs["Base Color"]
        if bc.is_linked:
            src = bc.links[0].from_node
            if src.type == 'RGB':
                p["color"] = list(src.outputs[0].default_value[:3])
        else:
            p["color"] = list(bc.default_value[:3])
        p["roughness"] = b.inputs["Roughness"].default_value
        p["metallic"] = b.inputs["Metallic"].default_value
        p["alpha"] = b.inputs["Alpha"].default_value
        em = b.inputs.get("Emission Color"); es = b.inputs.get("Emission Strength")
        if em is not None and es is not None and es.default_value > 0:
            p["emission"] = list(em.default_value[:3]); p["emissionStrength"] = es.default_value
    return {k: (round(v, 4) if isinstance(v, float) else [round(x, 4) for x in v] if isinstance(v, list) else v)
            for k, v in p.items()}

existing = {}
try:
    with open(os.path.join(MODELS, "materials.json")) as f:
        for e in json.load(f)["materials"]:
            d = dict(e); name = d.pop("name")
            existing.setdefault(json.dumps(d, sort_keys=True), name)
except Exception as ex:
    print("WARN no materials.json:", ex)

canon_by_key, canon_of, new_table = {}, {}, {}
def canon(m):
    if m is None:
        return None
    if m.name in canon_of:
        return canon_of[m.name]
    p = mat_params(m)
    key = json.dumps(p, sort_keys=True)
    if key not in canon_by_key:
        if key in existing:
            name = existing[key]
        else:
            base = "M_Env_" + re.sub(r"\.\d{3}$", "", m.name).replace(" ", "_")
            name, i = base, 2
            while name in new_table:
                name = f"{base}_{i}"; i += 1
            new_table[name] = p
        cm = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        canon_by_key[key] = cm
    canon_of[m.name] = canon_by_key[key]
    return canon_by_key[key]

# ---------------------------------------------------------------- helpers
def world_bounds(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return (Vector([min(p[i] for p in pts) for i in range(3)]),
            Vector([max(p[i] for p in pts) for i in range(3)]))

def is_flat_ground(o):
    a, b = world_bounds(o)
    size = b - a
    # ground plates / asphalt / painted lines: thin, low and wider than 0.5 m in plan
    return b.z < 0.45 and size.z < 0.35 and size.x * size.y > 0.3 and max(size.x, size.y) > 0.9

out_col = bpy.data.collections.new("EnvExport")
bpy.context.scene.collection.children.link(out_col)
root = bpy.data.objects.new("EnvProps", None)
out_col.objects.link(root)

def merge(objs, name):
    dg = bpy.context.evaluated_depsgraph_get()
    bm = bmesh.new(); mats = []
    for o in objs:
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        tmp = bmesh.new(); tmp.from_mesh(me)
        bmesh.ops.transform(tmp, matrix=o.matrix_world, verts=tmp.verts)
        if o.matrix_world.determinant() < 0:
            bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
        slots = [canon(s.material) for s in o.material_slots]
        for f in tmp.faces:
            cm = slots[f.material_index] if slots and f.material_index < len(slots) else None
            if cm not in mats:
                mats.append(cm)
            f.material_index = mats.index(cm)
        tm = bpy.data.meshes.new("tmp"); tmp.to_mesh(tm); tmp.free()
        bm.from_mesh(tm); bpy.data.meshes.remove(tm)
        ev.to_mesh_clear()
    # origin: footprint centre on the ground
    if not bm.verts:
        return None
    xs = [v.co.x for v in bm.verts]; ys = [v.co.y for v in bm.verts]; zs = [v.co.z for v in bm.verts]
    off = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)))
    bmesh.ops.translate(bm, vec=-off, verts=bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for cm in mats:
        me.materials.append(cm)
    ob = bpy.data.objects.new(name, me)
    out_col.objects.link(ob)
    ob.parent = root
    return ob, off, len(me.polygons)

report = []
for prop, group, opt in PROPS_LIST:
    path = os.path.join(PROPS, group, prop, prop + ".blend")
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.objects = list(src.objects)
    objs = [o for o in dst.objects if o is not None]
    tmp_col = bpy.data.collections.new("src_" + prop)
    bpy.context.scene.collection.children.link(tmp_col)
    for o in objs:
        tmp_col.objects.link(o)
    bpy.context.view_layer.update()
    meshes = [o for o in objs if o.type == 'MESH' and len(o.data.polygons) > 0]
    keep = [o for o in meshes if not (opt.get("drop_flat") and is_flat_ground(o))]
    dropped = [o.name for o in meshes if o not in keep]
    if dropped:
        print("ENV", prop, "dropped", dropped)
    name = prop.replace("-", "")
    res = merge(keep, name)
    report.append(f"{name}: kept {len(keep)}/{len(meshes)} parts, {res[2] if res else 0} faces, ground offset {tuple(round(x, 2) for x in res[1]) if res else None}")
    # free the appended source data
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.collections.remove(tmp_col)

for m in list(bpy.data.meshes):
    if m.users == 0:
        bpy.data.meshes.remove(m)

bpy.ops.object.select_all(action='DESELECT')
root.select_set(True)
for c in root.children:
    c.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT, "EnvProps.fbx"), use_selection=True,
    object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=True,
    add_leaf_bones=False, bake_anim=False, use_custom_props=False, path_mode='STRIP')

with open(os.path.join(OUT, "env_materials.json"), "w") as f:
    json.dump({"materials": [{"name": k, **v} for k, v in new_table.items()]}, f, indent=1)
for r in report:
    print("ENV", r)
print("ENV new materials", len(new_table), "reused", len([k for k in canon_by_key if k in existing]))
