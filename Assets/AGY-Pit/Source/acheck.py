import sys,bpy,math,json,os
from pathlib import Path
here=Path(__file__).parent
sys.path.insert(0,str(here))
from kit import *
base=Path.home()/'Desktop'/'BOX BOX BOX'/'Assets'
dst=here/'AGY-Pit'
dst.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version=0
import struct
def count():
 orig=base/'Props'
 glbs=list((orig/'Models').rglob('*.glb'))+list(orig.glob('*/Exchange/*.glb'))
 for f in glbs:
  with f.open('rb') as r:
   magic,ver,size,l,kind=struct.unpack('<5I',r.read(20))
   data=json.loads(r.read(l))
   assert size==f.stat().st_size and len(data['meshes'])>0
   stem=f.stem
   for fmt,folder in [('fbx','Unity'),('blend','Source')]:
    p=(f.parent.parent/folder if f.parent.name=='Exchange' else f.parent)/(stem+'.'+fmt)
    assert p.stat().st_size>1000,p
 print('BASE',len(glbs))
count()
for f in sorted(dst.glob('*.fbx')):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(f),anim_offset=0)
 sc=bpy.context.scene
 objs=[o for o in sc.objects if o.type=='MESH']
 assert len(objs)>0
 assert all(len(o.data.materials) for o in objs)
 print('FBX',f.name,len(objs),sum(len(o.data.loop_triangles) for o in objs))
 if f.name=='Pit-AGY.fbx':
  for n in ['Wheel_LF','Wheel_RF','Wheel_LR','Wheel_RR','LiftArm','Saddle','Grip_R','Grip_L','Trigger','Socket','V2_Group','Tyre_Slot_10']:
   assert bpy.data.objects.get(n),n
  print('WHEELS',[tuple(round(v,3) for v in bpy.data.objects.get('Wheel_'+s).matrix_world.translation) for s in ['LF','RF','LR','RR']])
 if f.name=='FPS-AGY.fbx':
  for node in ('Index2_R','Middle2_R','Forearm_L'):
   o=bpy.data.objects.get(node)
   pts=[]
   for t in (1,21,29,66,72,84,96):
    sc.frame_set(t);pts.append(tuple(round(x,3) for x in list(o.location)+list(o.rotation_euler)))
   print('MOTION',node,len(set(pts)))
   assert len(set(pts))>=3

