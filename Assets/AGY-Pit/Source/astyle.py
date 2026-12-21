import sys,bpy,math,json,os
from pathlib import Path
here=Path(__file__).parent
sys.path.insert(0,str(here))
from kit import *
base=Path.home()/'Desktop'/'BOX BOX BOX'/'Assets'
dst=here/'AGY-Pit'
dst.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version=0
def start():
 bpy.ops.wm.open_mainfile(filepath=str(base/'PitGarage'/'PitGarage.blend'))
start()
sc=bpy.context.scene
get=bpy.data.objects.get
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
palette({'2444c6':blue,'122373':'162847','ff8609':accent,'d0302d':'bfc1bb','eee4d6':'d4d3cc','bfb6ad':'8d9292','514f57':'64696d','212e4c':'414c57','ff9925':'ed7028','fc6815':'304969','dd302b':navy,'ff6023':'e47127','78348f':navy,'95939b':'91969d','36333c':'303745','a6da25':accent})
def link(o,coll):
 for c in list(o.users_collection):c.objects.unlink(o)
 coll.objects.link(o)
 return o
fac=bpy.data.collections.new('10 | Pit building')
sc.collection.children.link(fac)
def panel(p,dim,c,n='Cladding',b=.004,rot=(0,0,0)):
 o=link(box(n,p,dim,c,b,rot),fac)
 coat(o,c);return o
def tube(a,b,r,c):
 o=link(rod('Line',a,b,r,c),fac);coat(o,c);return o
def kill(o):bpy.data.objects.remove(o,do_unlink=True)
car=get('V2_Group')
carcol=car.users_collection[0]
for o in list(carcol.objects):
 if o.type!='MESH':continue
 n=o.name
 if n[:3] in ['RF_','LF_','RR_','LR_']:
  if n[3:].startswith(('Spoke','Slick','Nut')) or (n[3:].startswith('Sleeve') and (o.dimensions.y>.34 or o.dimensions.x>.14)):
   kill(o)
  continue
 if n.startswith('FrontWing_Foil'):
  k=int(n.split('.')[-1]) if '.' in n else 0
  coat(o,[accent,pearl,pearl][k%3],.32)
 if n.startswith('RearWing_Stripe'):coat(o,accent if o.location.x>0 else pearl)
 if n.startswith(('Nose','FrontWing_Nose')):
  coat(o,blue,.31,.14)
  o.data.materials.append(finish(accent))
  for f in o.data.polygons:
   if n.startswith('Front') and f.center.y<-.09 and f.center.z>.074 and abs(f.center.x)<.075:f.material_index=1
 if n.startswith('Sidepod'):
  o.data.materials.append(finish(accent,.33))
  for f in o.data.polygons:
   if f.index//10==5:f.material_index=len(o.data.materials)-1
 if n.startswith('Driver_') and 'Helmet' in n:
  for m in o.data.materials:paint(m,accent if 'FFF' in m.name else blue)
 if 'Mirror' in n:coat(o,navy)
def clone(obj,parent,coll):
 cp=obj.copy();coll.objects.link(cp);cp.parent=parent
 for child in obj.children:clone(child,cp,coll)
 return cp
for s in (-1,1):
 for axle,y in [('F',-1.13075),('R',1.39025)]:
  w=clone(get('Wheel'),car,carcol)
  w.name='Wheel_'+('L' if s<0 else 'R')+axle
  w.location=(s*.835,y,.36);w.rotation_euler=(0,0,pi if s<0 else 0)
for o in list(sc.objects):
 if o.name.startswith(('Livery','Sign','Guard','Warning')):kill(o);continue
 if o.type!='MESH':continue
 if o.name in ('Panel','Panel.001','Panel.002'):coat(o,'72787c')
 if o.name in ('Beam','Roof'):coat(o,'c8c9c3')
 if o.name.startswith('Shutter'):coat(o,'606974')
 if o.name.startswith('Post'):coat(o,'a9aca9')
 if o.name.startswith('Panel') and abs(o.location.y+.07)<.001:coat(o,'e96032')
 if o.name.startswith('JACK_'):pass
 if o.name.startswith('Foil'):coat(o,blue)
 if o.name.startswith('Jack'):continue
for m in list(bpy.data.materials):
 if m.name.startswith('JACK_Vermilion'):paint(m,'e96e20',.36,.16)
 if m.name.startswith('WARMER_') and 'Strap' in m.name:paint(m,accent)
for z,h,c in [(1.64,.095,accent),(1.775,.175,navy)]:
 panel((0,5.988,z),(9.94,.02,h),c)
 for s in [-1,1]:panel((s*4.984,3,z),(.024,6,h),c)
for s in [-1,1]:
 panel((s*5.09,-.211,1.46),(.68,.15,2.92),'c8c9c3')
 panel((s*4.757,-.05,1.47),(.087,.44,2.94),coal)
 panel((s*5.09,-.298,.16),(.68,.038,.32),'525860')
 for i in range(3):
  panel((s*5.22,-.3,.45+i*.088),(.23,.02,.04),accent if i!=1 else navy)
# Gallery glazing and architectural seams
panel((0,.035,4.51),(10.88,.28,1.72),'363e48')
for i in range(12):
 o=panel(((i-5.5)*.904,-.126,4.53),(.866,.052,1.438),['465e73','405a70','394c60','455a70'][i%4],'Glass')
 paint(o.data.materials[0],o.data.materials[0].name[4:],.21,.53)
panel((0,-.147,5.394),(10.94,.43,.144),'ccd1cf')
panel((0,-.162,3.712),(10.94,.39,.129),'a6a69e')
for s in [-1,1]:
 x=s*9.35
 panel((x,3,3.39),(7.8,6.6,.66),'c4c4bd')
 panel((x,0,4.55),(7.8,.28,1.72),'333f4d')
 for i in range(9):panel((x+.856*(i-4),-.156,4.54),(.811,.04,1.426),'405a70','Glass')
 panel((x,-.14,5.394),(7.8,.43,.144),'ccd1cf')
 panel((x,3,-.082),(7.8,6,.16),'898e92')
 panel((x,6,1.54),(7.8,.15,3.1),'b4b4ad')
 panel((x,5.903,1.72),(7.8,.04,.135),navy)
 panel((x,5.903,1.616),(7.8,.04,.072),accent)
 panel((s*12.94,3,1.53),(.38,6,3.08),'bcbebc')
 for y in [1.0,3.8]:
  panel((x,y,2.99),(7.8,.135,.17),coal)
  for l in [-2.5,0,2.5]:
   light=panel((x+l,y,2.886),(1.65,.124,.057),'ffefcf')
   light.data.materials[0]=bpy.data.materials['ffefcf']
 for n,p in [('Takim-Dolabi_Group',(x-1.4,3.83,0)),('Kontrol-Masasi_Group',(x+.6,4.89,0)),('Warmer_Group',(x+2.74,4.6,0))]:
  cp=clone(get(n),None,fac);cp.location=p;cp.rotation_euler.z=0
 # overhanging air supply and reel
 xx=s*4.51
 panel((xx,-.27,1.46),(.152,.169,2.92),navy,'Gantry')
 panel((xx,-1.844,2.85),(.146,3.32,.158),navy,'Gantry')
 panel((xx,-3.43,2.85),(.158,.22,.169),accent)
 tube((xx,-.25,2.14),(xx,-1.21,2.83),.048,navy)
 panel((xx,-.3,.08),(.42,.47,.16),'333a45')
 for i in [-1,1]:
  a=(xx+i*.13,-.475,.125);b=(a[0],a[1],1.31)
  tube(a,b,.112,'293f63');tube(b,(a[0],a[1],1.42),.066,'7f8995')
  tube((a[0],a[1],.96),(a[0],a[1],1.015),.114,accent)
 pts=[(xx,-.31,1.1),(xx,-.29,2.68),(xx,-1.45,2.531),(xx,-3.42,2.8),(xx,-3.42,1.75)]
 for a,b in zip(pts,pts[1:]):tube(a,b,.019,coal)
 tube(pts[-1],(xx,-3.42,1.6),.04,accent)
for o in sc.objects:
 if o.type=='LIGHT':
  o.data.energy*=.48 if 'Ceiling' in o.name else .65
  o.data.color=(1,.946,.835) if 'Ceiling' in o.name else (.88,.93,1)
sun=bpy.data.lights.new('Late morning','SUN');sun.energy=2.5;sun.angle=.075;sun.color=(1,.923,.809)
so=bpy.data.objects.new('Daylight',sun);fac.objects.link(so);so.rotation_euler=(.45,-.51,-.35)
sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.43
sc.view_settings.exposure=-.54
sc.view_settings.look='AgX - Medium High Contrast'
def camera(n,p,t,l):
 d=bpy.data.cameras.new(n);d.lens=l;cam=bpy.data.objects.new(n,d);sc.collection.objects.link(cam);cam.location=p;cam.rotation_euler=(Vector(t)-Vector(p)).to_track_quat('-Z','Y').to_euler();return cam
hero=camera('Pit approach',(4.72,-5.94,1.71),(.12,-1.62,.86),30)
wide=camera('Garage exterior',(-3.57,-10.8,2.05),(.71,.55,1.72),29)
sc.camera=hero
sc.cycles.samples=12;sc.render.resolution_x=1440;sc.render.resolution_y=810
def render(cam,file):
 sc.camera=cam;sc.render.filepath=str(dst/(file+'.png'));bpy.ops.render.render(write_still=True)
bpy.context.view_layer.update()
for o in sc.objects:
 if o.name.startswith('FrontWing_Fastener'):coat(o,coal)
 if o.name.startswith('RF_Stud'):pass
 if o.name.startswith('Jack') and o.type=='MESH':pass
for o in get('Muhendis-Koltugu_Group').children_recursive:
 if o.type=='MESH':
  for m in o.data.materials:
   r,g,b,_=m.diffuse_color
   if b>g*1.7 and r>g*1.3:paint(m,'273754')
sc.render.filepath='//Pit.png'
bpy.ops.wm.save_as_mainfile(filepath=str(dst/'Pit-AGY.blend'),compress=True)
render(hero,'Pit');render(wide,'Garage')

