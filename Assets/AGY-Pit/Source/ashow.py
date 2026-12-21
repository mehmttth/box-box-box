import sys,bpy,math,json,os
from pathlib import Path
here=Path(__file__).parent
sys.path.insert(0,str(here))
from kit import *
base=Path.home()/'Desktop'/'BOX BOX BOX'/'Assets'
dst=here/'AGY-Pit'
dst.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version=0
def color(c):
 return tuple((v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4) for v in [x/255 for x in bytes.fromhex(c)])+(1,)
def paint(m,c,r=.56,metal=.03):
 m.diffuse_color=color(c);m.use_nodes=True
 s=m.node_tree.nodes.get('Principled BSDF')
 if s:
  s.inputs['Base Color'].default_value=color(c);s.inputs['Roughness'].default_value=r;s.inputs['Metallic'].default_value=metal
 return m
def finish(c,r=.56,m=.03):
 return bpy.data.materials.get('Pit_'+c) or paint(bpy.data.materials.new('Pit_'+c),c,r,m)
def coat(o,c,r=.56,m=.03):
 if o.data.users>1:o.data=o.data.copy()
 o.data.materials.clear();o.data.materials.append(finish(c,r,m))
def palette(mapping):
 for m in list(bpy.data.materials):
  k=m.name.split('.')[0].lower()
  if k in mapping:paint(m,mapping[k])
navy='1b2e50';blue='254784';accent='fa7222';pearl='e5ebf0';coal='282e39'
from aexport import pack,emit
def openmodel(d,n):
 path=next((base/'Props'/'Models'/d).glob(n+'/*.blend'))
 bpy.ops.wm.open_mainfile(filepath=str(path))
 return bpy.context.scene
for n in ('Mekaniker','Pilot','Muhendis'):
 sc=openmodel('00-Takim',n)
 palette({'1955bd':'233658','dd302b':'345688','78348f':'273852','28272f':'171e29','393840':'253047','565560':'3b475d'})
 for o in sc.objects:
  if o.type!='MESH':continue
  if o.name.startswith(('Crown','Epaulette')):coat(o,accent if n!='Muhendis' else pearl)
  if o.name.startswith('Helmet') and len(o.data.materials)>1:o.data.materials[1]=finish(accent)
  if o.name.startswith('Sleeve'):
   o.data.materials.append(finish(accent))
   for f in o.data.polygons:
    if 1.142<f.center.z<1.21:f.material_index=len(o.data.materials)-1
  if o.name.startswith('Chest pocket'):coat(o,navy)
  if n=='Muhendis' and o.name.startswith('Trouser'):coat(o,coal)
 if n=='Mekaniker':
  for z,h,c in [(1.257,.044,accent),(1.228,.009,pearl)]:
   box('Team band',(0,-.155,z),(.29,.018,h),c,.004)
   for s in (-1,1):box('Team band',(s*.163,-.113,z),(.072,.018,h),c,.003,(0,0,s*.89))
 bpy.ops.wm.save_as_mainfile(filepath=str(dst/(n+'-AGY.blend')),compress=True)
 emit(n+'-AGY',False,True)
sc=openmodel('10-FPS','FPS-Cift')
palette({'2347c7':'213452','183285':'142238','365feb':'34476b','f3f5ff':'ec752d','282733':'19263d','393642':'263653','494550':'344769','191920':'101928'})
sc.render.fps=30;sc.frame_start=1;sc.frame_end=96
for t in ['R','L']:
 root=bpy.data.objects.get('Forearm_'+t)
 pos=root.location.copy()
 for frame,f,idx,y,z in [(1,.09,.05,0,0),(12,.08,.05,.007,.005),(21,.12,.06,.086,-.042),(29,.55,.49,.066,-.024),(38,.56,.5,.01,.016),(46,.14,.09,.11,.038),(55,.06,.04,0,0),(66,.79,.17,.044,.011),(72,.8,.78,.041,.009),(74,.8,.78,.022,.018),(78,.8,.79,.04,.01),(84,.78,.15,.04,.01),(96,.09,.05,0,0)]:
  root['Kavrama']=f;root['Tetik']=idx if t=='R' or frame<60 else f
  root.location=pos+Vector((0,y,z))
  for path in ('["Kavrama"]','["Tetik"]','location'):root.keyframe_insert(data_path=path,frame=frame)
for i,name in [(1,'Idle'),(13,'Reach'),(29,'Grip'),(40,'Release'),(56,'Tool grip'),(72,'Trigger'),(84,'Reset')]:sc.timeline_markers.new(name,frame=i)
sc.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(dst/'FPS-AGY.blend'),compress=True)
pack();emit('FPS-AGY',True,False)
bpy.ops.export_scene.gltf(filepath=str(dst/'FPS-AGY.glb'),export_format='GLB',export_animations=True,export_animation_mode='SCENE',export_force_sampling=True)

