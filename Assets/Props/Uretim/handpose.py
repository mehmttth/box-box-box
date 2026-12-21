from pathlib import Path
import bpy,math
from mathutils import Vector
p=Path(__file__).parent/'Models'/'10-FPS'
for path in p.glob('*/*.blend'):
 bpy.ops.wm.open_mainfile(filepath=str(path))
 sc=bpy.context.scene
 bpy.context.preferences.filepaths.save_version=0
 get=bpy.data.objects.get
 bpy.ops.object.select_all(action='DESELECT')
 controls=[]
 for o in sc.objects:
  if o.type=='EMPTY':o.hide_render=True;o.empty_display_size=.003
 for t in ('R','L'):
  root=get('Forearm_'+t)
  if not root:continue
  s=1 if t=='R' else -1
  controls.append(root)
  root.empty_display_type='CIRCLE';root.empty_display_size=.052
  for key,desc in [('Kavrama','Avuç ve dört parmak'),('Tetik','İşaret parmağı')]:
   root[key]=0.
   root.id_properties_ui(key).update(min=0.,max=1.,description=desc)
  def drive(obj,axis,start,delta,key):
   driver=obj.driver_add('rotation_euler',axis).driver
   var=driver.variables.new();var.name='value';var.type='SINGLE_PROP'
   var.targets[0].id=root;var.targets[0].data_path='["'+key+'"]'
   driver.expression=f'{start:.6f}+({delta:.6f})*value'
  for i,n in enumerate(['Index','Middle','Ring','Little','Thumb']):
   thumb=i==4
   key='Tetik' if not i else 'Kavrama'
   obj=get(n+'Base_'+t)
   drive(obj,2,obj.rotation_euler.z,-s*.77 if thumb else -obj.rotation_euler.z,key)
   for j in range(3):
    part=get(n+str(j+1)+'_'+t)
    drive(part,0,0,-([.32,.47,.57] if thumb else [.92,1.29,.92])[j],key)
    if thumb:drive(part,2,0,-s*.36,key)
 def update(k,t):
  for o in controls:
   o['Kavrama']=k;o['Tetik']=t;o.update_tag()
  bpy.context.view_layer.update()
 for k,t in [(1.,0.),(0.,1.),(.5,.5),(0.,0.)]:
  update(k,t)
  for o in controls:
   side=o.name[-1]
   assert abs(get('Index2_'+side).rotation_euler.x+1.29*t)<.0001
   assert abs(get('Middle2_'+side).rotation_euler.x+1.29*k)<.0001
 root=controls[0];root.select_set(True);bpy.context.view_layer.objects.active=root
 for screen in bpy.data.screens:
  for a in screen.areas:
   if a.type=='VIEW_3D':
    v=a.spaces.active;v.clip_start=.001
    v.shading.type='SOLID';v.shading.color_type='MATERIAL';v.shading.show_cavity=True;v.shading.cavity_type='WORLD'
    v.overlay.show_overlays=False
    rv=v.region_3d;rv.view_distance=.87;rv.view_location=(0,0,.06) if len(controls)>1 else (0,-.05,0)
    rv.view_rotation=Vector((0,.60,-1)).to_track_quat('-Z','Y');rv.view_perspective='ORTHO'
   if a.type=='PROPERTIES':
    try:a.spaces.active.context='OBJECT'
    except:pass
 txt=bpy.data.texts.new('El kontrolleri')
 txt.write('Forearm_R veya Forearm_L nesnesini Outliner üzerinden seçin. Object Properties > Custom Properties altında Kavrama ve Tetik değerlerini 0 ile 1 arasında değiştirin. Yumruk için ikisini birlikte artırın. Her iki değere de anahtar kare ekleyebilirsiniz. Grip_R ve Grip_L avuç içi bağlantı noktalarıdır. Blender sürücüleri FBX ile taşınmaz.')
 bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True)
 print('POSE OK',path.name)

