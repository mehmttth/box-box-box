import sys,pathlib,os,json,traceback,importlib
from pathlib import Path
here=Path(__file__).parent
sys.path.insert(0,str(here))
from kit import *
root=Path.home()/'Desktop'/'BOX BOX BOX'
dirs=sorted(x for x in (root/'Gorseller'/'Low-Poly'/'Tekil-Proplar').glob('0*-*') if x.is_dir())
out=here/'Models'
args=sys.argv[sys.argv.index('--')+1:]
key=args[0]
mod=importlib.import_module(key)
def export(name,group):
 folder=out/group/name
 folder.mkdir(exist_ok=True,parents=True)
 bpy.ops.wm.read_factory_settings(use_empty=True)
 mod.build(name)
 sc=bpy.context.scene
 bpy.context.view_layer.update()
 objs=[o for o in sc.objects if o.type=='MESH']
 assert objs,name
 dg=bpy.context.evaluated_depsgraph_get()
 data=[(o,bpy.data.meshes.new_from_object(o.evaluated_get(dg))) for o in objs if o.modifiers]
 for o,m in data:
  o.modifiers.clear();o.data=m
 for o in objs:
  m=o.data
  if m.users>1:m=o.data=m.copy()
  bm=bmesh.new();bm.from_mesh(m)
  bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
  bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000001)
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
  bm.to_mesh(m);bm.free();m.update()
  assert len(m.polygons)>0,(name,o.name)
 bpy.context.view_layer.update()
 points=[o.matrix_world@v.co for o in objs for v in o.data.vertices]
 lo=Vector([min(p[i] for p in points) for i in range(3)])
 hi=Vector([max(p[i] for p in points) for i in range(3)])
 shift=(lo+hi)*.5;shift.z=lo.z
 for o in sc.objects:
  if not o.parent:o.location-=shift
 bpy.context.view_layer.update()
 bpy.ops.object.select_all(action='SELECT')
 bpy.context.view_layer.objects.active=objs[0]
 bpy.ops.object.mode_set(mode='EDIT')
 bpy.ops.mesh.select_all(action='SELECT')
 bpy.ops.uv.smart_project(angle_limit=.89,island_margin=.001,scale_to_bounds=True)
 bpy.ops.object.mode_set(mode='OBJECT')
 bpy.ops.object.select_all(action='DESELECT')
 bpy.context.view_layer.objects.active=None
 for _ in range(3):bpy.data.orphans_purge(do_recursive=True)
 base=str(folder/name)
 bpy.ops.wm.save_as_mainfile(filepath=base+'.blend',compress=True)
 bpy.ops.export_scene.fbx(filepath=base+'.fbx',axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,add_leaf_bones=False)
 bpy.ops.export_scene.gltf(filepath=base+'.glb',export_format='GLB',export_yup=True,export_animations=False)
 meta=dict(name=name,group=group,size=[round(x*1000,1) for x in hi-lo],parts=len(objs))
 (folder/'info.json').write_text(json.dumps(meta))
 print('DONE',name,meta['size'],flush=True)
items=[(p.name,d.name) for i in dict(pit=[0,1],vehicle=[2,5],garage=[3,4],track=[6,7])[key] for d in [dirs[i]] for p in sorted(d.iterdir()) if p.is_dir() and p.name not in ['Bijon-Tabancasi','Kriko','Lastik-Rafi','Lastik-Isitici']]
if key=='vehicle':items.extend((n,'00-Takim') for n in ('V2','Pilot','Mekaniker','Muhendis'))
for name,group in items:
 if len(args)>1 and name not in args[1:]:continue
 try:export(name,group)
 except Exception:traceback.print_exc();print('FAILED',name,flush=True)

