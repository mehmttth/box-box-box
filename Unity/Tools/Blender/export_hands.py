"""
BOX BOX BOX! - FPS-AGY.blend -> Unity export.

Keeps the joint empties (Forearm/Wrist/finger joints) and their animation,
merges the small mesh pieces under each joint into one "<joint>_Geo" mesh.
Reads the source without saving it.

  blender -b Assets/AGY-Pit/FPS-AGY.blend --python export_hands.py -- <out_dir>
"""
import bpy, sys, os, bmesh

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
dg = bpy.context.evaluated_depsgraph_get()
bpy.context.scene.frame_set(1)

def canon_mat(m):
    import re
    if m is None:
        return None
    base = re.sub(r"\.\d{3}$", "", m.name)
    return bpy.data.materials.get(base, m)

joints = [o for o in bpy.data.objects if o.type == 'EMPTY']
removed = []
for j in joints:
    meshes = [c for c in j.children if c.type == 'MESH']
    if not meshes:
        continue
    bm = bmesh.new(); mats = []
    inv = j.matrix_world.inverted()
    for o in meshes:
        me = o.evaluated_get(dg).to_mesh()
        tmp = bmesh.new(); tmp.from_mesh(me)
        m = inv @ o.matrix_world
        bmesh.ops.transform(tmp, matrix=m, verts=tmp.verts)
        if m.determinant() < 0:
            bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
        slots = [canon_mat(s.material) for s in o.material_slots]
        for f in tmp.faces:
            cm = slots[f.material_index] if slots else None
            if cm not in mats:
                mats.append(cm)
            f.material_index = mats.index(cm)
        t = bpy.data.meshes.new("t"); tmp.to_mesh(t); tmp.free(); bm.from_mesh(t); bpy.data.meshes.remove(t)
        o.evaluated_get(dg).to_mesh_clear()
    me = bpy.data.meshes.new(j.name + "_Geo"); bm.to_mesh(me); bm.free()
    for cm in mats:
        me.materials.append(cm)
    ob = bpy.data.objects.new(j.name + "_Geo", me)
    j.users_collection[0].objects.link(ob)
    ob.parent = j
    ob.matrix_parent_inverse.identity()
    ob.matrix_basis.identity()
    removed += meshes
for o in removed:
    bpy.data.objects.remove(o, do_unlink=True)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT, "Hands.fbx"), use_selection=True,
    object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    bake_space_transform=False, mesh_smooth_type='FACE', add_leaf_bones=False,
    bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode='STRIP')
print("EXPORTED Hands.fbx", len(bpy.data.objects), "objects",
      "frames", bpy.context.scene.frame_start, bpy.context.scene.frame_end,
      "fps", bpy.context.scene.render.fps)
