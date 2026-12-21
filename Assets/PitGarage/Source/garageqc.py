from pathlib import Path
import bpy,json
from mathutils import Vector
root=Path(__file__).parent/'PitGarage'
for ext in ('blend','glb','fbx'):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 path=str(root/('PitGarage.'+ext))
 if ext=='blend':
  bpy.ops.wm.open_mainfile(filepath=path)
  hide=[o.name for c in bpy.context.scene.collection.children for o in c.objects if c.name.startswith('02') or (c.name.startswith('01') and o.location.z>3.1) or (c.name.startswith('06') and o.location.z>3.1)]
  (root/'roof.json').write_text(json.dumps(hide))
  assert sum(o.name.startswith('Tyre_Slot') for o in bpy.context.scene.objects)==10
  print("ROOF",len(hide))
 elif ext=='glb':bpy.ops.import_scene.gltf(filepath=path)
 else:bpy.ops.import_scene.fbx(filepath=path)
 bpy.context.view_layer.update()
 obs=[o for o in bpy.context.scene.objects if o.type=='MESH']
 pts=[o.matrix_world@Vector(v) for o in obs for v in o.bound_box]
 print('QC',ext,len(obs),[tuple(round(f(p[i] for p in pts),3) for f in (min,max)) for i in range(3)])
 assert len(obs)>1000

