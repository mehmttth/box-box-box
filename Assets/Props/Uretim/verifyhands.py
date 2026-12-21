from pathlib import Path
import bpy,json,traceback
from mathutils import Vector
root=Path(__file__).parent/'Models'/'10-FPS'
errors=[]
count=0
for file in root.rglob('info.json'):
 meta=json.loads(file.read_text())
 for ext in ['fbx','glb']:
  try:
   bpy.ops.wm.read_factory_settings(use_empty=True)
   path=str(file.parent/(meta['name']+'.'+ext))
   if ext=='fbx':bpy.ops.import_scene.fbx(filepath=path)
   else:bpy.ops.import_scene.gltf(filepath=path)
   bpy.context.view_layer.update()
   objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
   pts=[o.matrix_world@v.co for o in objs for v in o.data.vertices]
   dims=[round(1000*(max(p[i] for p in pts)-min(p[i] for p in pts)),2) for i in range(3)]
   if max(abs(a-b) for a,b in zip(dims,meta['size']))>.6:errors.append((meta['name'],ext,dims,meta['size']))
   if any(not o.data.materials or not o.data.uv_layers for o in objs):errors.append((meta['name'],ext,'material or UV'))
   for t in (['L','R'] if meta['name']=='FPS-Cift' else ['R' if meta['name']=='FPS-Sag' else 'L']):
    for tag in ('Wrist','Grip','Index1','Index2','Index3','Thumb3','Little3'):assert bpy.data.objects.get(tag+'_'+t),tag
   count+=1
  except Exception as err:errors.append((meta['name'],ext,str(err)))
print('VERIFIED',count,'ERRORS',errors,flush=True)

