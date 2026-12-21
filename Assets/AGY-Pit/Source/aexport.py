import sys,bpy,math,json,os
from pathlib import Path
here=Path(__file__).parent
sys.path.insert(0,str(here))
from kit import *
base=Path.home()/'Desktop'/'BOX BOX BOX'/'Assets'
dst=here/'AGY-Pit'
dst.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version=0
from mathutils import Matrix
from collections import defaultdict
def get(n):return bpy.data.objects.get(n)
def pack():
 sc=bpy.context.scene
 bpy.context.view_layer.update()
 dg=bpy.context.evaluated_depsgraph_get()
 meshes=[o for o in sc.objects if o.type=='MESH']
 groups=defaultdict(list)
 for o in meshes:
  p=o.parent
  if p and p.type=='MESH':continue
  n=o.users_collection[0].name[:2]
  if p and p.name=='V2_Group':n='Body' if not o.name.startswith(('FrontWing','RearWing','Driver_')) else o.name.split('_')[0]
  elif not p:n='Roof' if (n=='02' or (n in ['01','06','10'] and o.location.z>3.1)) else 'Static_'+n
  else:n='Part'
  if o.name.split('.')[0] in ('Socket','Trigger','CenterLock','Saddle','LiftArm','Wheel','Handle') or o.children:continue
  groups[p,n].append(o)
 remove=[]
 for (parent,n),objects in groups.items():
  if len(objects)<2:continue
  verts=[];faces=[];uv=[];slot=[];mats=[];keys={}
  inv=parent.matrix_world.inverted() if parent else Matrix.Identity(4)
  for o in objects:
   ev=o.evaluated_get(dg)
   tmp=ev.to_mesh()
   M=inv@o.matrix_world;start=len(verts);verts.extend([M@v.co for v in tmp.vertices])
   idx=[]
   for mat in o.data.materials:
    key=tuple(round(x,4) for x in mat.diffuse_color)+(mat.name.split('.')[0],)
    if key not in keys:keys[key]=len(mats);mats.append(mat)
    idx.append(keys[key])
   uvl=tmp.uv_layers.active
   if uvl:uv.extend(tuple(u.uv) for u in uvl.data)
   else:uv.extend((0.,0.) for i in tmp.loops)
   for poly in tmp.polygons:
    faces.append(tuple(v+start for v in poly.vertices));slot.append(idx[poly.material_index])
   ev.to_mesh_clear()
  objname=(parent.name+'_' if parent else '')+n
  m=bpy.data.meshes.new(objname)
  for mat in mats:m.materials.append(mat)
  m.from_pydata(verts,[],faces)
  m.uv_layers.new().data.foreach_set('uv',[f for p in uv for f in p])
  m.polygons.foreach_set('material_index',slot);m.update()
  ob=bpy.data.objects.new(objname,m);sc.collection.objects.link(ob);ob.parent=parent
  remove.extend(objects)
 print('pack',len(remove),flush=True)
 for o in remove:bpy.data.objects.remove(o,do_unlink=True)
 bpy.context.view_layer.update()
 print('MERGED',len(meshes),len([o for o in sc.objects if o.type=='MESH']))
def emit(n,anim=False,glb=False):
 f=str(dst/n)
 bpy.ops.export_scene.fbx(filepath=f+'.fbx',object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=anim,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,add_leaf_bones=False)
 if glb:bpy.ops.export_scene.gltf(filepath=f+'.glb',export_format='GLB',export_cameras=False,export_lights=False,export_animations=anim)
if __name__=='__main__':
 bpy.ops.wm.open_mainfile(filepath=str(dst/'Pit-AGY.blend'))
 pack()
 emit('Pit-AGY',False,True)
 bpy.ops.object.select_all(action='DESELECT')
 for o in [get('V2_Group')]+list(get('V2_Group').children_recursive):o.select_set(True)
 v=get('V2_Group');v.location=(0,0,0);v.rotation_euler=(0,0,0)
 bpy.ops.export_scene.fbx(filepath=str(dst/'V2-AGY.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,add_leaf_bones=False)

