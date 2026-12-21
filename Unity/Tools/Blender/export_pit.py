"""
BOX BOX BOX! - Pit-AGY.blend -> Unity export.

Reads the source .blend without saving it. Writes FBX files and a material
table into the Unity project:

  Garage.fbx    static garage, pit wall, props (one mesh per prop group) + Marker_* empties
  Car.fbx       car body (one mesh) + Wheel_LF/RF/LR/RR pivot empties
  Wheel.fbx     one complete wheel: Tire, Rim, CenterLock
  Jack.fbx      Frame, Handle, LiftArm/Saddle, Roller_L, Roller_R
  WheelGun.fbx  Body, Trigger, Socket, Socket_Tip
  materials.json

Run:
  blender -b Assets/AGY-Pit/Pit-AGY.blend --python export_pit.py -- <out_dir>
"""
import bpy, sys, json, os, re
from mathutils import Matrix

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "out")
os.makedirs(OUT, exist_ok=True)

# ---------------------------------------------------------------- materials
def mat_params(m):
    p = {"color": [0.5, 0.5, 0.5], "roughness": 0.6, "metallic": 0.0,
         "emission": [0, 0, 0], "emissionStrength": 0.0, "alpha": 1.0}
    if m is None:
        return p
    if not m.use_nodes:
        p["color"] = list(m.diffuse_color[:3]); return p
    b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if b is None:
        return p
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
    if "trans" in m.name.lower() or "glass" in m.name.lower():
        p["alpha"] = min(p["alpha"], 0.35) if p["alpha"] < 1 else p["alpha"]
    return {k: (round(v, 4) if isinstance(v, float) else [round(x, 4) for x in v] if isinstance(v, list) else v) for k, v in p.items()}

canon_by_key = {}
canon_of = {}
table = {}
def canon(m):
    if m is None:
        return None
    if m.name in canon_of:
        return canon_of[m.name]
    p = mat_params(m)
    key = json.dumps(p, sort_keys=True)
    if key not in canon_by_key:
        base = re.sub(r"\.\d{3}$", "", m.name)
        name = base
        i = 2
        while name in table:
            name = f"{base}_{i}"; i += 1
        cm = bpy.data.materials.new("M_" + name) if ("M_" + name) not in bpy.data.materials else bpy.data.materials["M_" + name]
        canon_by_key[key] = cm
        table[cm.name] = p
    canon_of[m.name] = canon_by_key[key]
    return canon_by_key[key]

# ---------------------------------------------------------------- helpers
def descendants(o):
    out = []
    for c in o.children:
        out.append(c); out += descendants(c)
    return out

def merge(objs, pivot_world, name, parent=None):
    """Join mesh objects into one new object whose origin is pivot_world."""
    meshes = [o for o in objs if o.type == 'MESH' and len(o.data.polygons) > 0]
    if not meshes:
        return None
    dg = bpy.context.evaluated_depsgraph_get()
    import bmesh
    bm = bmesh.new()
    mats = []
    inv = pivot_world.inverted()
    for o in meshes:
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        tmp = bmesh.new(); tmp.from_mesh(me)
        m = inv @ o.matrix_world
        bmesh.ops.transform(tmp, matrix=m, verts=tmp.verts)
        if m.determinant() < 0:
            bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
        slots = [canon(s.material) for s in o.material_slots]
        for f in tmp.faces:
            cm = slots[f.material_index] if slots and f.material_index < len(slots) else None
            if cm not in mats:
                mats.append(cm)
            f.material_index = mats.index(cm)
        tmpme = bpy.data.meshes.new("tmp")
        tmp.to_mesh(tmpme); tmp.free()
        bm.from_mesh(tmpme)
        bpy.data.meshes.remove(tmpme)
        ev.to_mesh_clear()
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for cm in mats:
        me.materials.append(cm)
    ob = bpy.data.objects.new(name, me)
    out_col.objects.link(ob)
    ob.matrix_world = pivot_world
    if parent is not None:
        ob.parent = parent
        ob.matrix_world = pivot_world
    return ob

def empty(name, world, parent=None, size=0.1):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = size
    out_col.objects.link(e)
    if parent is not None:
        e.parent = parent
    e.matrix_world = world
    return e

def export(root, filename, anim=False):
    bpy.ops.object.select_all(action='DESELECT')
    for o in [root] + descendants(root):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, filename), use_selection=True,
        object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=anim, use_custom_props=False, path_mode='STRIP')
    print("EXPORTED", filename, len([root] + descendants(root)), "objects")

def at_origin(world):
    """Same orientation, origin at world zero (for standalone prefabs)."""
    return Matrix.Identity(4)

# ---------------------------------------------------------------- setup
out_col = bpy.data.collections.new("UnityExport")
bpy.context.scene.collection.children.link(out_col)
src = {o.name: o for o in bpy.data.objects}
# Rename the source objects so the exported ones get clean names (no ".001").
for o in list(bpy.data.objects):
    o.name = "_src_" + o.name
for m in list(bpy.data.meshes):
    m.name = "_src_" + m.name

def nm(o):
    return o.name[5:] if o.name.startswith("_src_") else o.name

def stretch_handle(obj, extra):
    """Lengthen the jack handle shaft: vertices past 25% of the handle length
    move `extra` metres further along the handle axis (grip shape is kept)."""
    import bmesh
    me = obj.data.copy(); obj.data = me
    bm = bmesh.new(); bm.from_mesh(me)
    far = max(bm.verts, key=lambda v: v.co.length)
    axis = far.co.normalized(); length = far.co.length
    for v in bm.verts:
        if v.co.dot(axis) > length * 0.25:
            v.co += axis * extra
    bm.to_mesh(me); bm.free()
I = Matrix.Identity(4)

# ---------------------------------------------------------------- Wheel.fbx
wlf = src["Wheel_LF"]
wparts = {nm(c).split(".")[0]: c for c in wlf.children}
# Every part pivots at the hub centre in the wheel's own frame, so the
# CenterLock can spin around the axle and the whole wheel can be re-parented.
wroot = empty("Wheel", wlf.matrix_world)
merge([wparts["Tire"]], wlf.matrix_world, "Tire", wroot)
merge([wparts["Rim_Barrel"], wparts["Rim_Spokes"]], wlf.matrix_world, "Rim", wroot)
merge([wparts["CenterLock"]], wlf.matrix_world, "CenterLock", wroot)
wroot.matrix_world = I  # move whole wheel to origin, children follow
export(wroot, "Wheel.fbx")

# ---------------------------------------------------------------- Car.fbx
v2 = src["V2_Group"]
croot = empty("Car", v2.matrix_world)
wheel_roots = [src[n] for n in ("Wheel_LF", "Wheel_RF", "Wheel_LR", "Wheel_RR")]
wheel_parts = set()
for w in wheel_roots:
    wheel_parts.update(descendants(w)); wheel_parts.add(w)
body = [o for o in descendants(v2) if o not in wheel_parts]
merge(body, v2.matrix_world, "Body", croot)
for w in wheel_roots:
    empty(nm(w), w.matrix_world, croot)
croot.matrix_world = I
export(croot, "Car.fbx")

# ---------------------------------------------------------------- Jack.fbx
jk = src["Jack"]
jroot = empty("Jack", jk.matrix_world)
def part(name):
    o = src[name]; return o, [o] + descendants(o)
side, side_all = part("SidePlate_L")
frame_objs = [o for o in descendants(jk) if o.type == 'MESH']
handle, handle_all = part("Handle")
lift, lift_all = part("LiftArm")
saddle, saddle_all = part("Saddle")
rl, rl_all = part("Roller_L")
rr, rr_all = part("Roller_R")
moving = set(handle_all + lift_all + rl_all + rr_all)
stretch_handle(handle, 0.58)  # 0.37 m prop handle -> ~0.95 m usable floor-jack handle
merge([o for o in frame_objs if o not in moving], jk.matrix_world, "Frame", jroot)
merge(handle_all, handle.matrix_world, "Handle", jroot)
la = merge([o for o in lift_all if o not in saddle_all], lift.matrix_world, "LiftArm", jroot)
merge(saddle_all, saddle.matrix_world, "Saddle", la)
merge(rl_all, rl.matrix_world, "Roller_L", jroot)
merge(rr_all, rr.matrix_world, "Roller_R", jroot)
jroot.matrix_world = I
export(jroot, "Jack.fbx")

# ---------------------------------------------------------------- WheelGun.fbx
wg = src["BBB_WheelGun"]
groot = empty("WheelGun", wg.matrix_world)
trig = src["Trigger"]; sock = src["Socket.006"]; tip = src["Socket_Tip"]
merge([o for o in descendants(wg) if o not in (trig, sock)], wg.matrix_world, "GunBody", groot)
merge([trig], trig.matrix_world, "Trigger", groot)
s = merge([sock], sock.matrix_world, "Socket", groot)
empty("Socket_Tip", tip.matrix_world, groot, 0.03)
groot.matrix_world = I
export(groot, "WheelGun.fbx")

# ---------------------------------------------------------------- gantry hoses
# The air lines on the two gantry booms used to drop straight down from the
# boom end and stop in mid-air at chest height (orange quick-coupler hanging
# free). With no wheel gun attached that reads as a cut cable. Rest them the
# way a parked gantry line hangs: a slack loop below the boom end whose coupler
# is clipped back up under the boom. Lowest point ~2.05 m, so it stays above
# head height and clear of the player's capsule.
def hose_loop(drop_name, tip_name):
    drop, tip = src.get(drop_name), src.get(tip_name)
    if drop is None or tip is None:
        print("WARN hose pieces missing", drop_name, tip_name); return
    dmn, dmx = world_bounds(drop)
    x = (dmn.x + dmx.x) / 2
    y0 = (dmn.y + dmx.y) / 2
    top = dmx.z                       # just under the boom end
    radius = max(0.012, min(dmx.x - dmn.x, dmx.y - dmn.y) / 2)
    tmn, tmx = world_bounds(tip)
    tip_len = tmx.z - tmn.z
    inward = 1.0 if y0 < 0 else -1.0  # back along the boom towards the column
    y_end = y0 + inward * 0.78
    end_z = top - tip_len - 0.01      # hose enters the coupler from below
    cu = bpy.data.curves.new("HoseLoopCurve", 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = radius
    cu.bevel_resolution = 1
    cu.resolution_u = 10
    cu.use_fill_caps = True
    sp = cu.splines.new('BEZIER')
    sp.bezier_points.add(2)
    pts = [(Vector((x, y0, top)), Vector((x, y0, top + 0.25)), Vector((x, y0, top - 0.35))),
           (Vector((x, (y0 + y_end) / 2, 2.05)), Vector((x, y0 + inward * 0.12, 2.05)), Vector((x, y_end - inward * 0.12, 2.05))),
           (Vector((x, y_end, end_z)), Vector((x, y_end, end_z - 0.35)), Vector((x, y_end, end_z + 0.1)))]
    for bp, (co, hl, hr) in zip(sp.bezier_points, pts):
        bp.co, bp.handle_left, bp.handle_right = co, hl, hr
        bp.handle_left_type = bp.handle_right_type = 'FREE'
    cob = bpy.data.objects.new("HoseLoopTmp", cu)
    bpy.context.scene.collection.objects.link(cob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(cob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.materials.clear()
    me.materials.append(drop.material_slots[0].material if drop.material_slots else None)
    hose = bpy.data.objects.new("GantryHose_" + drop_name.replace(".", "_"), me)
    bpy.context.scene.collection.objects.link(hose)
    bpy.data.objects.remove(cob, do_unlink=True)
    # coupler clipped under the boom at the loop end
    tip.matrix_world = Matrix.Translation(Vector((x, y_end, top - tip_len)) - Vector(((tmn.x + tmx.x) / 2, (tmn.y + tmx.y) / 2, tmn.z))) @ tip.matrix_world
    bpy.data.objects.remove(drop, do_unlink=True)

def world_bounds(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return (Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)]))

from mathutils import Vector
hose_loop("Line.010", "Line.011")
hose_loop("Line.022", "Line.023")

# ---------------------------------------------------------------- Garage.fbx
gar = empty("Garage", I)
dynamic_tops = {"V2_Group", "Jack_Group", "WheelGun_Group"}
shell = []
for o in bpy.data.objects:
    if o.parent is not None or o.users_collection and o.users_collection[0] == out_col:
        continue
    if nm(o) in dynamic_tops or o.type in ('LIGHT', 'CAMERA'):
        continue
    if nm(o) == "Rack_Group":
        rack_wheels = set()
        for i in range(1, 11):
            slot = src[f"Slot_{i:02d}"]
            for c in descendants(slot):
                if nm(c).startswith("Tyre_Slot"):
                    continue
                if c.type == 'EMPTY' and nm(c).startswith("Wheel"):
                    # marker = the wheel pivot itself, so a Wheel prefab drops in exactly
                    empty(f"Marker_TyreSlot_{i:02d}", c.matrix_world, gar, 0.2)
                rack_wheels.add(c)
        merge([x for x in descendants(o) if x not in rack_wheels], o.matrix_world, "Rack", gar)
        continue
    if o.type == 'EMPTY':
        merge(descendants(o), o.matrix_world, nm(o).replace("_Group", "").replace(".", "_"), gar)
    elif o.type == 'MESH':
        shell.append(o)
merge(shell, I, "Shell", gar)

# markers for dynamic objects, lights and cameras
empty("Marker_Car", v2.matrix_world, gar, 0.5)
empty("Marker_Jack", jk.matrix_world, gar, 0.3)
empty("Marker_WheelGun", wg.matrix_world, gar, 0.2)
lights = []
for o in bpy.data.objects:
    if o.type == 'LIGHT' and o.parent is None:
        empty("Marker_Light_" + nm(o).replace(".", "_"), o.matrix_world, gar, 0.2)
        lights.append({"name": nm(o), "type": o.data.type, "energy": o.data.energy,
                       "color": list(o.data.color),
                       "size": getattr(o.data, "size", 0), "sizeY": getattr(o.data, "size_y", 0),
                       "angle": getattr(o.data, "angle", 0)})
    if o.type == 'CAMERA':
        empty("Marker_Cam_" + nm(o).replace(" ", "_"), o.matrix_world, gar, 0.2)
export(gar, "Garage.fbx")

with open(os.path.join(OUT, "materials.json"), "w") as f:
    json.dump({"materials": [{"name": k, **v} for k, v in table.items()], "lights": lights}, f, indent=1)
print("MATERIALS", len(table))
