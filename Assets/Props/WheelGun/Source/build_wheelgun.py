"""Build the BOX BOX BOX! pit pneumatic, in Blender 4.5 from a factory scene.
Usage: blender -b --factory-startup --python-exit-code 1 -P build_wheelgun.py
Use -- --draft for quicker renders, -- --no-render to skip preview files.
All design dimensions below are millimetres. World units are metres.
"""
import bpy, bmesh, sys, math, os, json
from pathlib import Path
from math import pi, radians, cos, sin, sqrt
from mathutils import Vector, Matrix

OUT = Path(__file__).resolve().parent
NAME = "BBB_WheelGun"
DRAFT = "--draft" in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.name = "BOX BOX BOX!   |   Wheel Gun"
sc.unit_settings.system = 'METRIC'
sc.unit_settings.length_unit = 'MILLIMETERS'
sc.unit_settings.scale_length = 1.0
bpy.context.preferences.filepaths.save_version = 0

def collection(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or sc.collection).children.link(c)
    return c

asset = collection("BBB_WheelGun")
motor = collection("01  Motor", asset)
cover = collection("02  Backplate", asset)
housing = collection("03  Front housing", asset)
handle = collection("04  Handle", asset)
drive = collection("05  Controls", asset)
markers = collection("06  Hand and hose locators", asset)
studio = collection("Preview only")

def mm(pos):
    return Vector(pos)*.001

def linear(hexstr):
    f = [int(hexstr[i:i+2], 16)/255.0 for i in (0,2,4)]
    return tuple(c/12.92 if c < .04045 else ((c+.055)/1.055)**2.4 for c in f)+(1.,)

def paint(name, rgb, metal, rough):
    m = bpy.data.materials.new("WG_"+name)
    m.use_nodes = True
    m.diffuse_color = linear(rgb)
    m.metallic = metal
    m.roughness = rough
    node = m.node_tree.nodes.get("Principled BSDF")
    node.inputs["Base Color"].default_value = m.diffuse_color
    node.inputs["Metallic"].default_value = metal
    node.inputs["Roughness"].default_value = rough
    return m
navy = paint("Navy", "273963", .24, .46)
graph = paint("Graphite", "414549", .48, .45)
black = paint("BlackOxide", "292F39", .48, .44)
rubber = paint("Grip", "222731", .04, .71)
dark = paint("Recess", "111720", .12, .68)
cast = paint("Aluminium", "949FAA", .48, .53)
steel = paint("ToolSteel", "ACB3BA", .68, .34)
orange = paint("SafetyOrange", "F56B17", .08, .42)
parts=[]
origin = Vector((0.,0.,-118.))

def empty(col, name, pos, parent=None):
    ob = bpy.data.objects.new(name, None)
    col.objects.link(ob)
    ob.empty_display_type = 'PLAIN_AXES'
    ob.empty_display_size = .018
    ob.location = mm(Vector(pos)-origin)
    ob.parent = parent
    ob.hide_render = True
    ob.hide_set(True)
    return ob

root = empty(asset, NAME, origin)
root["forward_blender"] = "+Y"
root["up_blender"] = "+Z"
root["units"] = "metres"
root["pivot"] = "right palm"
root["drive"] = "Spin Socket on local Y in Blender, local Z in GLB"
root["trigger"] = "Press Trigger on local X toward handle"
locators = []
def locate(name, point):
    locators.append(empty(markers, name, point, root))

# Profiles in the two transverse axes. Recesses are modeled by turning
# the profile back into the part, including the hex and air connector.
def ring(r, n=12, turn=0):
    return [(r*cos(2*pi*i/n+radians(turn)),r*sin(2*pi*i/n+radians(turn))) for i in range(n)]

def hex12(r):
    p = ring(r, 6)
    return [q for i,t in enumerate(p) for q in (t, tuple((a+b)/2 for a,b in zip(t,p[(i+1)%6])))]

def rect(w,h,c, dx=0.,dy=0.):
    return [(x+dx,y+dy) for x,y in ((w,h-c),(w-c,h),(c-w,h),(-w,h-c),
                (-w,c-h),(c-w,-h),(w-c,-h),(w,c-h))]

def flange(r):
    return [(r*x,r*y) for x,y in ((1,0),(.916,.685),(.716,.902),(0,1),(-.716,.902),
            (-.916,.685),(-1,0),(-.916,-.685),(-.716,-.902),(0,-1),(.716,-.902),(.916,-.685))]

def along_y(u,v,t): return u,t,v
def along_z(u,v,t): return u,v,t
def loft(col, name, rows, fn=along_y, pivot=None, cap=None):
    # Each row assigns its material to the segment ending at that station.
    n = len(rows[0][1])
    vs,fs,ms = [],[],[]
    pivot = Vector(pivot or origin)
    for i,(t,shape,mat) in enumerate(rows):
        assert len(shape)==n
        vs.extend(mm(Vector(fn(u,v,t))-pivot) for u,v in shape)
        if i == 0:
            fs.append(tuple(range(n-1,-1,-1)))
            ms.append(mat)
        else:
            for j in range(n):
                a = (i-1)*n+j
                b = (i-1)*n+(j+1)%n
                fs.append((a,b,b+n,a+n))
                ms.append(mat)
    fs.append(tuple(range(len(vs)-n,len(vs))))
    ms.append(cap or rows[-1][2])
    geo = bpy.data.meshes.new(name)
    geo.from_pydata(vs,[],fs)
    for m in dict.fromkeys(ms):
        geo.materials.append(m)
    for p,m in zip(geo.polygons,ms):
        p.material_index = geo.materials.find(m.name)
        p.use_smooth = False
    geo.update()
    assert not geo.validate(), name
    bm=bmesh.new()
    bm.from_mesh(geo)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges),name
    assert bm.calc_volume(signed=True)>0,name
    bm.to_mesh(geo)
    bm.free()
    geo.update()
    ob = bpy.data.objects.new(name,geo)
    col.objects.link(ob)
    ob.location = mm(pivot-origin)
    ob.parent = root
    parts.append(ob)
    return ob

# The rear casting has four shoulders around a dodecagonal recessed cover.
loft(cover,"Endplate",[
    (-65,flange(55.5),graph),(-61,flange(59),graph),(-48,flange(59),graph),
    (-45,flange(57),black),(-43,flange(56),dark)])
loft(cover,"Inspection_Cap",[
    (-69,ring(34),graph),(-70,ring(35),black),(-77.5,ring(35.5),black),
    (-81,ring(38.5),graph),(-81,ring(43),graph),(-77,ring(46.5),graph),
    (-67,ring(47),black),(-64,ring(46),black)])
for side in (-1,1):
    for height in (-1,1):
        x,z=40.0*side,39.0*height
        loft(cover,"Bolt_"+("L" if side<0 else "R")+("_Upper" if height>0 else "_Lower"),[
           (-68.5,hex12(3.8),dark),(-73.5,hex12(3.8),black),(-74,hex12(4.25),steel),
           (-74,ring(7.1),steel),(-73,ring(8.0),steel),(-67,ring(8.0),steel),
           (-67,ring(9.1),black),(-66,ring(9.65),black),(-64,ring(9.65),black)],
           lambda u,v,t:(u+x,t,v+z))

loft(motor,"Motor_Shell",[
    (-44,flange(56),navy),(-42,flange(58.75),navy),(-23,flange(58.75),navy),
    (-12,ring(58.4,12,15),navy),(78,ring(58.4,12,15),navy),
    (89,flange(57.7),navy),(103,flange(57.7),navy),
    (108,flange(54.3),navy),(110,flange(54),black)])
for s in (-1,1):
    tag = "L" if s<0 else "R"
    # A rolled lip surrounding a recessed rectangular casting on either flank.
    loft(motor,"Side_Reveal_"+tag,[
        (53,rect(49,15.5,4),navy),(56.9,rect(49,15.5,4),navy),
        (58.45,rect(47.5,14,2.5),navy),(58.45,rect(45.8,12.4,2.2),navy),
        (56.95,rect(44.5,11.1,1.8),navy)],
        lambda u,v,t:(s*t,33+u,v))
    for h in (-1,1):
        # Long low fins terminate at chunky bosses at each end of the motor.
        def diagonal(u,v,t):
            return s*(u+v)/sqrt(2),t,h*(v-u)/sqrt(2)
        loft(motor,"Casting_Rail_"+tag+("_Top" if h>0 else "_Base"),[
           (-33,rect(14,7,3,0,56),navy),(-24,rect(14,7,3,0,58),navy),
           (-14,rect(12,7,3,0,54),navy),(-7,rect(10,6,2,0,53),navy),
           (74,rect(10,6,2,0,53),navy),(86,rect(14,7,3,0,57.5),navy),
           (96,rect(14,7,3,0,56.5),navy)],diagonal)

loft(housing,"Hammer_Case",[
   (107,flange(54),black),(111,flange(55.5),cast),(124,ring(54.5,12,15),cast),
   (158,ring(51.5,12,15),cast),(181,ring(42,12,15),cast),
   (193,ring(34,12,15),cast),(196,ring(30,12,15),cast)])
# The second palm cups the front housing. The top remains unbroken.
loft(housing,"Palm_Saddle",[
   (-56,rect(27,26,8,0,142),rubber),(-53,rect(34,34,10,0,142),rubber),
   (-45,rect(40,38,12,0,142),rubber),(-26,rect(39,37,10,0,142),rubber)],along_z)
for i,y in enumerate([125,142,159]):
    loft(housing,"Saddle_Tread_%02d"%(i+1),[
        (-58.3,rect(24,5.5,3,0,y),black),(-56.7,rect(26,7,4,0,y),rubber),
        (-52,rect(28,7.5,4,0,y),rubber)],along_z)
loft(housing,"Anvil_Bearing",[
    (190,ring(29),graph),(197,ring(30),black),(202,ring(28),black),
    (202,ring(23),graph),(208,ring(23),graph),(210,ring(21),graph)])
# All sections below spin as one about the shaft. A recessed six-flat
# working face reads correctly from the wheel side.
socket=loft(drive,"Socket",[
    (207,ring(19),graph),(213,ring(20),steel),(226,ring(20),steel),
    (226,ring(22),black),(229,ring(24),graph),(232,ring(26),graph),
    (237,ring(30),black),(241,ring(32),black),(292,ring(32),black),
    (301,ring(30),black),(303,ring(28.5),graph),
    (303,hex12(26.8),graph),(301,hex12(25),steel),
    (270,hex12(25),graph),(265,hex12(22),dark),
    (265,ring(14),black),(261,ring(13),dark)],pivot=(0,208,0),cap=dark)
socket["spin_axis_blender"]="Y"

# Raked handle, rubber overmould and separate trigger.
loft(handle,"Handle_Frame",[(z,rect(w,d,c,0,y),m) for z,y,w,d,c,m in [
    (-182,-14,23,31,9,black),(-172,-13,23,32,9,black),
    (-139,-6,22,31,9,black),(-93,4,21.5,29,8,black),
    (-81,7,22.5,30,8,black),(-71,8,25,36,9,black),(-63,11,28,47,10,black),
    (-57,11,30,52,12,navy),(-44,11,31,56,13,navy),(-33,11,29,54,12,navy)]],along_z)
loft(handle,"Rubber_Grip",[(z,rect(w,d,c,0,y),rubber) for z,y,w,d,c in [
    (-174,-13,24,33,10),(-164,-11,25,34,10),(-146,-7,24.5,33,10),
    (-122,-2,24,32.5,9),(-109,1,23.5,31.2,9),
    (-100,3,23,30.5,9),(-89,5,22.5,30.5,8),(-84,6,21.6,29.5,8)]],along_z)
for side in (-1,1):
    for i,z in enumerate([-115,-134,-153]):
        y=(z+118)*.21
        loft(handle,"Grip_Tread_"+("L" if side<0 else "R")+str(i+1),[
            (22,rect(18,6.8,3.2),rubber),(25.3+i*.4,rect(18,6.8,3.2),rubber),
            (27+i*.4,rect(16,5,2),rubber)],lambda u,v,t:(side*t,y+u+.18*v,z+v))
loft(handle,"Grip_Foot",[
    (-188,rect(23,30,9,0,-14),black),(-184,rect(26.6,36,10,0,-14),black),
    (-174,rect(27,36.5,11,0,-13),black),(-169,rect(25,34,10,0,-12),black)],along_z)
trigger=loft(drive,"Trigger",[(z,rect(w,d,3,0,y),orange) for z,y,w,d in [
    (-103,40,10,9),(-101,41,12,11),(-97,41,12,11),
    (-87,39,11.5,9),(-78,41,11.5,10.5),(-68,44,12,12),
    (-61,44,11,11)]],along_z,pivot=(0,43,-63))
trigger["press_axis_blender"]="X"
loft(handle,"Air_Inlet",[
    (-186,ring(19),black),(-190,ring(19),graph),(-191,hex12(18.5),steel),
    (-202,hex12(18.5),steel),(-204,hex12(16.5),steel),
    (-204,ring(11.5),graph),(-213,ring(11.5),graph),(-215,ring(13),steel),
    (-219,ring(13),steel),(-223,ring(10),steel),(-223,ring(7),graph),
    (-221,ring(6),black),(-201,ring(6),dark)],lambda u,v,t:(u,v-14,t))
locate("Grip_R",(0,0,-118))
locate("Grip_L",(0,144,-32))
locate("Socket_Tip",(0,303,0))
locate("Air_Hose",(0,-14,-223))

def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]

select(parts)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=radians(60),island_margin=.0014,correct_aspect=True)
bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.view_layer.update()
for ob in parts:
    ob.data.uv_layers.active.name = "UV0"
    ob.data.calc_loop_triangles()

def camera(name, direction, target, lens, distance, resolution, orth=None):
    data=bpy.data.cameras.new(name)
    ob=bpy.data.objects.new(name,data)
    studio.objects.link(ob)
    offset=Vector(direction).normalized()*distance
    ob.location=mm(Vector(target)-origin)+offset
    ob.rotation_euler=(-offset).to_track_quat('-Z','Y').to_euler()
    data.clip_start=.003
    data.clip_end=10.
    data.lens=lens
    if orth:
        data.type='ORTHO'
        data.ortho_scale=orth
    ob["resolution"]=resolution
    return ob

def aim(yaw,elev):
    az,el=radians(yaw),radians(elev)
    return (-sin(az)*cos(el),-cos(az)*cos(el),sin(el))

def light(name,loc,power,size,rgb):
    d=bpy.data.lights.new(name,'AREA')
    d.shape='DISK'
    d.size=size
    d.energy=power
    d.color=rgb
    ob=bpy.data.objects.new(name,d)
    studio.objects.link(ob)
    ob.location=Vector(loc)
    ob.rotation_euler=(Vector((0,.08,.11))-ob.location).to_track_quat('-Z','Y').to_euler()

hero=camera("Rear_Three_Quarter",aim(36,21),(0,68,-84),65,.775,(1280,1280))
front=camera("Front_Three_Quarter",(-1,.8,.36),(0,95,-68),63,.935,(1600,1200))
side=camera("Profile",(-1,0,0),(0,111,-81),50,1.,(1600,1200),.469)
light("Pit daylight",(.42,-.27,.93),7.7,.8,(1.,.92,.80))
light("Sky",(-.65,.1,.54),1.55,.9,(.67,.79,1.))
light("Overhead strip",(.05,.41,.69),4.0,.86,(.94,.97,1.))
sc.world=bpy.data.worlds.new("Concrete")
sc.world.use_nodes=True
bg=sc.world.node_tree.nodes.get("Background")
bg.inputs["Color"].default_value=linear("979794")
bg.inputs["Strength"].default_value=.82
sc.render.engine='CYCLES'
sc.cycles.device='CPU'
sc.cycles.samples=2 if DRAFT else 12
sc.cycles.max_bounces=3
sc.cycles.use_denoising=True
sc.cycles.use_adaptive_sampling=True
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGB'
sc.view_settings.view_transform="Standard"
sc.render.resolution_percentage=50 if DRAFT else 100
sc.render.film_transparent=False

def setup(cam):
    sc.camera=cam
    sc.render.resolution_x,sc.render.resolution_y=cam['resolution']
    sc.render.filepath="//"+NAME+"_"+cam.name+".png"
setup(hero)
for ob in studio.objects:
    ob.hide_set(True)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.clip_start=.001
            view.clip_end=100
            view.overlay.show_overlays=False
            view.shading.type='SOLID'
            view.shading.color_type='MATERIAL'
            view.shading.light='STUDIO'
            view.shading.show_cavity=True
            view.shading.cavity_type='WORLD'
            view.region_3d.view_distance=.68
            view.region_3d.view_location=mm(Vector((0,88,-60))-origin)
            view.region_3d.view_rotation=hero.rotation_euler.to_quaternion()
            view.region_3d.view_perspective='PERSP'
            view.lens=54.
select(parts)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(NAME+".blend")))

# Keep the native file in its editable component layout. Batch rigid parts
# for export while retaining the socket and trigger pivots.
objects=[ob for ob in parts if ob not in (socket,trigger)]
select(objects)
body=objects[0]
bpy.ops.object.join()
body.name="Body"
body.data.name="Body"
export_parts=[body,socket,trigger]
for item in [root]+locators:
    item.hide_set(False)
select(export_parts+[root]+locators)
bpy.context.view_layer.update()
report={}
for ob in export_parts:
    g=ob.data
    g.calc_loop_triangles()
    report[ob.name]=dict(vertices=len(g.vertices), triangles=len(g.loop_triangles), faces=len(g.polygons),
                         materials=[m.name for m in g.materials], pivot_mm=[round(f*1000,2) for f in ob.location])
print("Stats",report,flush=True)
(OUT/(NAME+"_stats.json")).write_text(json.dumps(report,indent=2),encoding='utf8')
bpy.ops.export_scene.gltf(filepath=str(OUT/(NAME+".glb")),export_format='GLB',use_selection=True,
                            export_extras=True,export_yup=True,export_animations=False,export_texcoords=True,
                            export_normals=True,export_materials='EXPORT')
bpy.ops.export_scene.fbx(filepath=str(OUT/(NAME+".fbx")),use_selection=True,object_types={'EMPTY','MESH'},
                         axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
                         bake_anim=False,use_mesh_modifiers=True,mesh_smooth_type='FACE',use_custom_props=True,
                         use_triangles=True,add_leaf_bones=False)
print("EXPORTED",OUT,flush=True)
if "--no-render" not in sys.argv:
    for cam in [hero,front,side]:
        setup(cam)
        bpy.ops.render.render(write_still=True)
