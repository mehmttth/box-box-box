import bpy,sys,math,os
from pathlib import Path
here=Path(__file__).parent
sys.path.insert(0,str(here))
from kit import *
props=Path.home()/'Desktop'/'BOX BOX BOX'/'Assets'/'Props'
out=here/'PitGarage'
out.mkdir(exist_ok=True)
paths={p.stem:p for p in (props/'Models').glob('*/*/*.blend')}
paths.update({p.parent.parent.name:p for p in props.glob('*/Source/*.blend')})
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
def load(n):
 with bpy.data.libraries.load(str(paths[n]),link=False) as (a,b):
  b.objects=[x for x in a.objects]
 return [o for o in b.objects if o.type in {'EMPTY','MESH'}]
from mathutils import Matrix
bpy.context.preferences.filepaths.save_version=0
def group(n):
 global layer
 layer=bpy.data.collections.new(n);sc.collection.children.link(layer)
 return layer
def own(o):
 for c in list(o.users_collection):c.objects.unlink(o)
 layer.objects.link(o)
 return o
def B(p,d,c,bev=.0,n='Panel',r=(0,0,0)):return own(box(n,p,d,c,bev,r))
def bar(a,b,r,c):return own(rod('Pipe',a,b,r,c))
def asset(n,x,y,z=0,a=0,label=None,parent=None):
 obs=load(n)
 anchor=bpy.data.objects.new(label or n+'_Group',None)
 layer.objects.link(anchor);anchor.empty_display_size=.095
 for o in obs:
  layer.objects.link(o)
  if not o.parent:o.parent=anchor
 anchor.location=(x,y,z);anchor.rotation_euler.z=radians(a)
 if parent:anchor.parent=parent
 return anchor,obs
nav='212e4c';red='d0302d';cream='eee4d6';floor='bfb6ad';ink='252c3b';amber='ff9925';asphalt='514f57'
group('01 | Bay - 10 x 6 m')
for x in range(5):
 for y in range(3):
  B((2*x-4,1+y*2,-.081),(2,2,.16),floor,.006,'Concrete')
for z,h,c in [(.34,.68,nav),(1.00,.64,red),(2.46,2.28,cream)]:
 B((0,6.13,z),(10.5,.26,h),c,.006)
 for s in (-1,1):B((s*5.13,3,z),(.26,6,h),c,.006)
for x in [-4.9,-2.77,.37,2.74,4.9]:
 B((x,5.922,1.78),(.18,.154,3.56),nav,.012,'Post')
for s in (-1,1):
 for y in [0,3.37]:
  B((s*4.92,y,1.8),(.29,.34,3.6),nav,.018,'Post')
 B((s*5.25,0,1.8),(.39,.38,3.6),cream,.015)
 B((s*5.25,-.01,1.04),(.395,.383,.65),red)
 B((s*5.25,-.01,.36),(.395,.383,.72),nav)
 B((s*4.93,-.218,.49),(.275,.15,.98),amber,.016,'Guard')
 for z in [.22,.58]:B((s*4.93,-.297,z),(.298,.01,.133),ink,.002,'Warning',(0,-s*.48,0))
 B((s*4.78,3,.009),(.042,5.88,.014),WHITE)
 B((s*3.27,2.33,.002),(.065,4.5,.005),WHITE)
 for y in [.15,4.55]:B((s*3.89,y,.003),(1.3,.065,.006),WHITE)
 B((s*4.74,3.0,3.24),(.19,6,.27),nav,.015)
 B((s*4.61,3,3.14),(.052,6,.05),GREY)
for x in (-3,0,3):
 B((x,3,3.42),(.129,6,.18),GREY,.01)
for y in (1.1,3.3,5.34):
 B((0,y,3.446),(9.87,.115,.19),nav,.01)
 B((0,y,3.326),(9.87,.2,.056),GREY,.009)
group('02 | Roof + raised shutter')
B((0,3,3.66),(10.87,6.45,.17),cream,.025,'Roof')
B((0,-.123,3.365),(10.88,.32,.56),nav,.022,'Beam')
for s in [-1,1]:
 def flash(start,end,col):
  pts=[(s*x,y,z) for y in (-.3,-.285) for x,z in [(start,3.11),(end,3.11),(end+.27,3.62),(start+.27,3.62)]]
  own(mesh('Livery',pts,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],col))
 flash(2.68,5.1,red);flash(2.40,2.58,WHITE)
for i in range(4):B((0,-.025,2.842+i*.083),(9.53,.116,.083),'9699a6',.009,'Shutter')
B((0,-.023,2.784),(9.56,.14,.05),ink,.005)
font=bpy.data.curves.new('Team','FONT');font.body='BOX BOX BOX!';font.align_x='CENTER';font.align_y='CENTER';font.size=.41;font.shear=.22;font.extrude=.006
logo=bpy.data.objects.new('Sign',font);layer.objects.link(logo);logo.rotation_euler.x=pi/2;logo.location=(0,-.31,3.36);font.materials.append(bpy.data.materials[WHITE])
bpy.context.view_layer.objects.active=logo;logo.select_set(True);bpy.ops.object.convert(target='MESH');bpy.ops.object.select_all(action='DESELECT')
group('03 | Tyres + air')
rack,parts=asset('Rack',-4.39,1.65,0,90)
for slot in parts:
 if slot.name.startswith('Slot_'):asset('Wheel',0,0,0,label='Tyre_'+slot.name,parent=slot)
asset('Kompresor',-3.96,3.70,0,20)
asset('Warmer',-4.24,5.29,0,30)
asset('Warmer',-3.27,5.32,0,8)
group('04 | Wings + workbench')
asset('Kanat-Rafi',-1.4,5.525)
asset('Katlanir-Masa',1.59,5.53)
asset('Yedek-Parca-Kasasi',1.31,5.53,.756)
asset('Yag-Bidonu',2.067,5.51,.756)
asset('Takim-Cantasi',1.04,5.47,.002)
asset('Alet-Panosu',1.36,5.96,1.4)
asset('Yangin-Tupu',2.50,5.80,1.16)
asset('Jack',2.91,.89,0,180)
asset('Takim-Dolabi',4.32,.97,0,-90)
asset('WheelGun',4.257,1.14,.917,179)
group('05 | Engineer')
asset('Kontrol-Masasi',4.333,3.01,0,-90)
asset('Muhendis-Koltugu',3.48,3.01,0,90)
asset('Mantar-Pano',3.74,5.94,1.27)
asset('Cop-Kutusu',4.53,5.26)
asset('Vantilator',3.58,5.3,0,28)
group('06 | Electrical + lights')
for x in [-2.48,.70,2.02,4.38]:
 bar((x,5.955,1.4),(x,5.955,3.45),.025,GREY)
 asset('Baglanti-Kutusu',x,5.937,1.3)
 for z in [1.86,2.95]:B((x,5.95,z),(.097,.083,.045),GREY,.004)
bar((-4.94,5.91,3.06),(4.94,5.91,3.06),.029,SILVER)
for y in [1.1,3.3,5.34]:
 for x in [-3.06,0,3.06]:
  B((x,y,3.245),(1.75,.39,.14),ink,.024,'Housing')
  B((x,y,3.167),(1.56,.323,.029),'ffefcf',.009,'Diffuser')
mat=bpy.data.materials['ffefcf'];bs=mat.node_tree.nodes.get('Principled BSDF')
bs.inputs['Emission Color'].default_value=(1,.86,.69,1);bs.inputs['Emission Strength'].default_value=4
group('07 | Pit lane')
B((0,-5,-.116),(26,10,.22),asphalt,.003,'Asphalt')
for s in (-1,1):
 B((s*2.73,-2.206,-.002),(.114,3.57,.007),amber)
 B((s*2.49,-2.206,-.002),(.067,3.11,.007),WHITE)
 for y in [-.68,-3.72]:B((s*2.009,y,-.002),(1.016,.078,.007),WHITE)
 for x in (2.87,6.87,10.87):
  concrete,_=asset('Beton-Bariyer',s*x,-5.45,-.006)
  concrete.scale.z=.56
 B((s*6.37,-4.94,-.002),(11.2,.076,.007),WHITE)
for i in range(-7,8):
 B((i*1.6,-7.9,-.002),(.91,.13,.007),WHITE)
for x in [-4.55,-3.7,-2.85,-2,-1.15,-.30,.55,1.4,2.25,3.10,3.95]:
 B((x,-.07,.0),(.85,.107,.009),WHITE if round((x+4.55)/.85)%2 else red)
group('08 | V2 - removable')
asset('V2',0,-2.2,-.005,90)
group('09 | Studio')
def aim(o,to):o.rotation_euler=(Vector(to)-o.location).to_track_quat('-Z','Y').to_euler()
def area(name,p,to,power,w,col):
 data=bpy.data.lights.new(name,'AREA');data.energy=power;data.size=w;data.color=col
 o=bpy.data.objects.new(name,data);layer.objects.link(o);o.location=p;aim(o,to)
for y in [1.1,4.6]:
 for x in [-3,0,3]:area('Ceiling',(x,y,3.12),(x,y,0),94,2.15,(1,.87,.74))
area('Sky',(-4,-6,8),(0,1,0),1800,5,(1,.91,.84))
area('Fill',(5,-4,6),(0,2,1),1050,5,(.77,.86,1))
world=bpy.data.worlds.new('Day');world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.68,.74,.91,1);world.node_tree.nodes['Background'].inputs[1].default_value=.56;sc.world=world
def cam(n,p,to,lens):
 data=bpy.data.cameras.new(n);data.lens=lens
 o=bpy.data.objects.new(n,data);layer.objects.link(o);o.location=p;aim(o,to);return o
hero=cam('Pit view',(-.37,-14.3,3.94),(0,.88,1.32),43)
inside=cam('Garage view',(.01,-2.64,1.61),(0,4.6,1.19),14)
sc.camera=hero
sc.render.engine='CYCLES';sc.cycles.samples=12;sc.cycles.max_bounces=3;sc.cycles.use_denoising=True
sc.render.resolution_percentage=100;sc.render.resolution_x=1440;sc.render.resolution_y=780
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
for screen in bpy.data.screens:
 for a in screen.areas:
  if a.type=='VIEW_3D':
   v=a.spaces.active;v.shading.type='SOLID';v.shading.color_type='MATERIAL';v.shading.show_cavity=True;v.overlay.show_overlays=False
   v.region_3d.view_perspective='CAMERA';v.region_3d.view_camera_zoom=9
def render(camera,n):
 sc.camera=camera;sc.render.filepath=str(out/(n+'.png'));bpy.ops.render.render(write_still=True)

bpy.context.view_layer.update()
sc.render.filepath='//Pit.png'
bpy.ops.wm.save_as_mainfile(filepath=str(out/'PitGarage.blend'),compress=True)
bpy.ops.export_scene.fbx(filepath=str(out/'PitGarage.fbx'),object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,add_leaf_bones=False)
bpy.ops.export_scene.gltf(filepath=str(out/'PitGarage.glb'),export_format='GLB',export_animations=False,export_cameras=False,export_lights=False)
render(hero,'Pit')
render(inside,'Garaj')

