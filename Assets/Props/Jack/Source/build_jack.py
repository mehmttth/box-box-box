"""Build the editable Jack and Unity exports in Blender 4.5.
Run blender -b --factory-startup --python-exit-code 1 -P build_jack.py
Optional flags following -- are --draft, --no-render, --hero-only.
Model dimensions are in millimetres. World coordinates are metres.
"""

import bpy
import bmesh
import json
import sys
from pathlib import Path
from math import pi, sin, cos, radians, atan2, hypot
from mathutils import Vector, Matrix

OUT = Path(__file__).resolve().parent
NAME = "Jack"
DRAFT = "--draft" in sys.argv
SEGMENTS = 16
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = "BOX BOX BOX!   |   Jack"
scene.unit_settings.system = 'METRIC'
scene.unit_settings.length_unit = 'MILLIMETERS'
scene.unit_settings.scale_length = 1


def collection(name, parent=None):
    col = bpy.data.collections.new(name)
    (parent or scene.collection).children.link(col)
    return col


def linear(rgb):
    channels = (int(rgb[i:i+2], 16)/255 for i in (0, 2, 4))
    return tuple(c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in channels)+(1.,)


def material(name, code, metal, rough):
    m = bpy.data.materials.new('JACK_'+name)
    m.use_nodes = True
    m.diffuse_color = linear(code)
    m.metallic = metal
    m.roughness = rough
    bsdf = m.node_tree.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = m.diffuse_color
    bsdf.inputs['Metallic'].default_value = m.metallic
    bsdf.inputs['Roughness'].default_value = m.roughness
    return m



asset = collection(NAME)
studio = collection('Preview only')
root = bpy.data.objects.new(NAME, None)
asset.objects.link(root)
root.empty_display_type = 'PLAIN_AXES'
root.empty_display_size = .045
root['units'] = 'metres'
root['up_blender'] = '+Z'
root['pivot'] = 'Ground centre'
parts, groups, markers = [], [], []


def mm(v):
    return Vector(v)*.001


def marker(name, pos, parent=None):
    ob = bpy.data.objects.new(name, None)
    asset.objects.link(ob)
    ob.parent = parent or root
    ob.location = mm(pos)
    ob.empty_display_type = 'PLAIN_AXES'
    ob.empty_display_size = .075
    markers.append(ob)
    return ob


class Group:
    """First part carries the pivot. Other parts are editable children."""

    def __init__(self, name, pos=(0, 0, 0), parent=None):
        self.name, self.pos, self.parent = name, Vector(pos), parent
        self.col = collection('%02d  %s'%(len(groups)+1, name), asset)
        self.parts = []
        groups.append(self)

    @property
    def main(self):
        return self.parts[0]

    def add(self, obj):
        self.col.objects.link(obj)
        if self.parts:
            obj.parent = self.main
        else:
            obj.parent = self.parent.main if self.parent else root
            obj.location = mm(self.pos-(self.parent.pos if self.parent else Vector()))
        self.parts.append(obj)
        parts.append(obj)
        return obj


def polar(x, radius, angle):
    return x, radius*cos(angle), radius*sin(angle)


class Mesh:
    def __init__(self):
        self.vertices, self.faces, self.materials = [], [], []

    def loop(self, points):
        start = len(self.vertices)
        self.vertices.extend(tuple(v*.001 for v in p) for p in points)
        return list(range(start, len(self.vertices)))

    def face(self, loop, mat):
        self.faces.append(tuple(loop))
        self.materials.append(mat)

    def bridge(self, a, b, mat, skip=None):
        n = len(a)
        assert n == len(b)
        for j in range(n):
            if skip and skip(j):
                continue
            k = (j+1) % n
            self.face([a[j], a[k], b[k], b[j]], mat(j) if callable(mat) else mat)

    def finish(self, name, col):
        geo = bpy.data.meshes.new(name)
        geo.from_pydata([Vector(v)-mm(col.pos) for v in self.vertices], [], self.faces)
        for mat in dict.fromkeys(self.materials):
            geo.materials.append(mat)
        for p, m in zip(geo.polygons, self.materials):
            p.material_index = geo.materials.find(m.name)
            p.use_smooth = False
        geo.update()
        assert not geo.validate(), name
        bm = bmesh.new()
        bm.from_mesh(geo)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(e.is_manifold and e.is_contiguous for e in bm.edges), name
        assert all(f.calc_area() > 1e-10 for f in bm.faces), name
        assert bm.calc_volume(signed=True) > 0, name
        bm.to_mesh(geo)
        bm.free()
        geo.update()
        obj = bpy.data.objects.new(name, geo)
        return col.add(obj)



def loft(g, name, rows, fn=lambda t, u, v: (t, u, v), cap=None, closed=False):
    """Loft equal-length transverse rings, assigning the surface after each row."""
    m = Mesh()
    rings = [m.loop(fn(t, u, v) for u, v in shape) for t, shape, mat in rows]
    for i in range(len(rows)-1):
        m.bridge(rings[i], rings[i+1], rows[i][2])
    if closed:
        m.bridge(rings[-1], rings[0], rows[-1][2])
    else:
        m.face(rings[0], cap or rows[0][2])
        m.face(rings[-1], rows[-1][2])
    return m.finish(name, g)


def ring(r, n=12, offset=0):
    return [(r*cos(2*pi*i/n+offset), r*sin(2*pi*i/n+offset)) for i in range(n)]


def rect(w, h, c):
    return [(w, h-c), (w-c, h), (c-w, h), (-w, h-c),
            (-w, c-h), (c-w, -h), (w-c, -h), (w, c-h)]


def profile(g, name, origin, axis, rows, n=12, turn=0, closed=False):
    base = Vector(origin)
    to_axis = Vector((1, 0, 0)).rotation_difference(Vector(axis).normalized())
    return loft(g, name, [(t, ring(r, n, turn), mat) for t, r, mat in rows],
                lambda t, u, v: base + to_axis @ Vector((t, u, v)), closed=closed)


def tube(g, name, a, b, r, mat, n=12, bevel=1.5, turn=0):
    axis = Vector(b)-Vector(a)
    length = axis.length
    e = min(bevel, r*.4, length*.35)
    rows = [(0, r-e, mat), (e, r, mat), (length-e, r, mat), (length, r-e, mat)]
    return profile(g, name, a, axis, rows, n, turn)


def shrink(points, delta):
    """Inset a planar closed ring by the normals of its adjacent edges."""
    pts = [Vector(p) for p in points]
    out = []
    for i, v in enumerate(pts):
        a = (v-pts[i-1]).normalized()
        b = (pts[(i+1) % len(pts)]-v).normalized()
        s = (a+b)*delta/(1+a.dot(b))
        out.append((v.x-s.y, v.y+s.x))
    return out


def plate(g, name, centre, shape, thickness, mat, bevel=1.5, axis='X'):
    h = thickness/2
    r = min(bevel, h*.6)
    inset = shrink(shape, r)
    orient = {'X':lambda t,u,v:(t,u,v), 'Y':lambda t,u,v:(u,t,v),
              'Z':lambda t,u,v:(u,v,t)}[axis]
    return loft(g, name, [(-h, inset, mat), (-h+r, shape, mat), (h-r, shape, mat),
                          (h, inset, mat)],
                lambda t,u,v: Vector(centre)+Vector(orient(t,u,v)))


def block(g, name, centre, size, mat, bevel=1.5, corner=None):
    w, d, h = size
    c = corner or min(bevel*1.8, w*.23, d*.23)
    return plate(g, name, centre, rect(w*.5, d*.5, c), h, mat,
                 min(bevel, c*.64, w*.16, d*.16), 'Z')


def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]



def unwrap():
    select(parts)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=radians(28), island_margin=.0017, correct_aspect=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()
    for ob in parts:
        ob.data.uv_layers.active.name = 'UV0'
        ob.data.calc_loop_triangles()


def camera(name, direction, target, scale, perspective=False):
    data = bpy.data.cameras.new(name)
    ob = bpy.data.objects.new(name, data)
    studio.objects.link(ob)
    offset = Vector(direction).normalized()*scale*2.68
    ob.location = mm(target)+offset
    ob.rotation_euler = (-offset).to_track_quat('-Z', 'Y').to_euler()
    data.lens, data.clip_start, data.clip_end = 96, .005, 100
    if not perspective:
        data.type = 'ORTHO'
        data.ortho_scale = scale
    return ob


def light(name, pos, power, size, color):
    d = bpy.data.lights.new(name, 'AREA')
    d.shape = 'DISK'
    d.size, d.energy, d.color = size*LIGHT_SCALE, power*LIGHT_SCALE**2, color
    ob = bpy.data.objects.new(name, d)
    studio.objects.link(ob)
    ob.location = Vector(pos)*LIGHT_SCALE+mm(LIGHT_TARGET)
    ob.rotation_euler = (-Vector(pos)).to_track_quat('-Z', 'Y').to_euler()



paint = material('Vermilion', 'DA460E', .29, .50)
shade = material('Inset', 'BF3B0E', .24, .54)
rubber = material('Rubber', '29282B', .01, .73)
black = material('BlackOxide', '39383B', .41, .50)
steel = material('ToolSteel', 'AFB2B5', .65, .38)
graph = material('Graphite', '5C6067', .54, .46)
body = Group('Chassis')
axle = (0, 186, 54)
hinge = (0, -126, 80)
seat = (0, 105, 60)
grip = (0, -222, 114)
root['front_blender'] = '+Y'
root['saddle_rest_mm'] = 102
root['saddle_raised_mm'] = 277.3
root['lift_axis'] = 'LiftArm local X, 0 to 47 degrees'
root['saddle_level'] = 'Counter rotate Saddle on local X by the same angle'

# The side plates are pierced, then painted backplates sit inside the pockets.
outline = [(262, 17), (270, 25), (270, 52), (250, 72), (188, 78),
           (-116, 127), (-132, 124), (-207, 91), (-207, 24), (-200, 17)]
window = [(-4, 34), (4, 47), (-1, 55), (-13, 68), (-25, 72),
          (-113, 90), (-128, 93), (-184, 72), (-184, 41), (-177, 34)]
for s, tag in [(-1,'L'), (1,'R')]:
    loft(body, 'SidePlate_'+tag, [
        (70, shrink(outline, 3), paint), (73, outline, paint), (93, outline, paint),
        (96, shrink(outline, 3), paint), (97, shrink(window, -3), paint),
        (94, window, shade), (73, window, shade), (70, shrink(window, -3), paint)],
        lambda t, u, v: (s*t, u, v), closed=True)
    plate(body, 'Pocket_'+tag, (s*90.5, 0, 0), shrink(window, -4), 5, shade, 1)
    plate(body, 'HandleYoke_'+tag, (s*77, 0, 0),
          [(-134,19), (-134,122), (-147,139), (-200,150), (-240,147),
           (-262,128), (-262,25), (-254,17), (-141,17)], 29, paint, 3)
    profile(body, 'HingeBolt_'+tag, grip, (s,0,0),
            [(90, 18, graph), (94, 19, steel), (101, 19, steel), (105, 16, steel)], 6)
    profile(body, 'LiftPin_'+tag, hinge, (s,0,0),
            [(41, 12, graph), (69, 12, graph), (72, 10, graph)], 10)
    plate(body, 'Skid_'+tag, (s*58, 0, 0),
          [(-191,0),(-180,14),(-180,25),(-245,25),(-245,13),(-234,0)], 39, shade, 2)

plate(body, 'Nose', (0,0,0), [(260,20),(267,27),(267,53),(247,70),(198,74),
                             (192,68),(192,24),(196,20)], 146, paint, 3)
block(body, 'BasePan', (0, 11, 22), (150, 403, 10), paint, 2)
block(body, 'RamBlock', (0, -171, 59), (132, 67, 69), shade, 4, 10)
tube(body, 'HandlePivot', (-76,-222,114), (76,-222,114), 33, paint, 12, 3)
tube(body, 'Axle', (-121,186,54), (121,186,54), 13, graph)
for s, tag in [(-1,'L'),(1,'R')]:
    pos = (s*128, 186, 54)
    wheel = Group('Wheel_'+tag, pos)
    profile(wheel, 'Roller_'+tag, pos, (s,0,0), [
        (-29, 23, rubber), (-29, 44, rubber), (-21, 54, rubber),
        (19, 54, rubber), (29, 44, rubber), (29, 30, rubber),
        (25, 26, black), (22, 26, black), (22, 20, black), (-25,20, black)],
        12, closed=True)
    profile(wheel, 'Hub_'+tag, pos, (s,0,0), [
        (-30, 20.5, black), (20, 21, graph), (23, 23, steel),
        (26, 23, steel), (29,19, steel)], 12)
    profile(wheel, 'AxleNut_'+tag, pos, (s,0,0), [
        (28, 17, steel), (34, 17, steel), (37,14,steel)], 6, pi/6)
    wheel.main['spin_axis'] = 'X'

arm = Group('LiftArm', hinge)
link = [(117,44), (126,52), (126,63), (116,69), (-119,107),
        (-138,103), (-151,89), (-151,69), (-138,55), (65,36), (109,38)]
plate(arm, 'LiftArm', (0, 0, 0), link, 60, paint, 3)
for s, tag in [(-1,'L'),(1,'R')]:
    plate(arm, 'LiftCheek_'+tag, (s*43,0,0), link, 23, paint, 3.5)
    profile(arm, 'CheekPin_'+tag, seat, (s,0,0),
            [(52, 9, shade), (56, 10, shade), (58, 8, paint)], 10)
tube(arm, 'Sleeve', (-59,-126,80), (59,-126,80), 25, paint, 12, 2)
saddle = Group('Saddle', seat, arm)
block(saddle, 'Saddle', (0,105,70), (132,132,22), paint, 3, 17)
block(saddle, 'ContactPad', (0,105,91.5), (134,134,21), rubber, 4, 17)
tube(saddle, 'SeatHinge', (-53,105,60), (53,105,60), 15, shade, 12, 1)
# In Blender the saddle remains level as the lift arm turns. In the game
# mirror LiftArm.localEulerAngles.x on Saddle using a negative sign.
driver = saddle.main.driver_add('rotation_euler', 0).driver
variable = driver.variables.new()
variable.name = 'arm_angle'
variable.type = 'SINGLE_PROP'
variable.targets[0].id = arm.main
variable.targets[0].data_path = 'rotation_euler[0]'
driver.expression = '-arm_angle'
arm.main.lock_rotation = (False, True, True)
arm.main['max_degrees'] = 47.0
handle = Group('Handle', grip)
slope = (0, -.5, .8660254038)
profile(handle, 'Handle', grip, slope, [
    (5, 25, paint), (49, 25, paint), (53, 23, paint),
    (53, 19, black), (61, 19, black), (289, 19, black),
    (294, 17, black)], 12)
profile(handle, 'Grip', grip, slope, [
    (285, 18, rubber), (291, 27, rubber), (398, 27, rubber),
    (406, 18, rubber)], 8, pi/8)
handle.main.lock_rotation = (False, True, True)

LIGHT_TARGET = (0, -50, 115)
LIGHT_SCALE = .81
VIEW_SCALE = 1.38
VIEW_TARGET = (0, -55, 240)
hero = camera('Hero', (-1, .88, .31), VIEW_TARGET, .747)
front = camera('Front', (0, 1, 0), (0, 0, 240), .57)
side = camera('Side', (-1, 0, 0), (0,-83,240), .813)
raised = camera('Raised', (-1, .12, .16), (0,-83,230), .828)


unwrap()
light('Pit daylight', (-1.35, .62, 1.55), 52, 1.60, (1, .92, .81))
light('Sky', (.8, 1.2, 1.18), 29, 1.6, (.69, .80, 1))
light('Overhead strip', (.42, -.9, 1.7), 40, 1.48, (.94, .97, 1.))
light('Fill', (-1.1, -.68, -.12), 9, 1.2, (.85, .91, 1))
world = scene.world = bpy.data.worlds.new('Concrete studio')
world.use_nodes = True
nt = world.node_tree
bg = nt.nodes['Background']
bg.inputs['Color'].default_value = linear('979794')
bg.inputs['Strength'].default_value = .76
backdrop = nt.nodes.new('ShaderNodeBackground')
backdrop.inputs['Color'].default_value = linear('C8C8C6')
mix = nt.nodes.new('ShaderNodeMixShader')
path = nt.nodes.new('ShaderNodeLightPath')
nt.links.new(path.outputs['Is Camera Ray'], mix.inputs[0])
nt.links.new(bg.outputs[0], mix.inputs[1])
nt.links.new(backdrop.outputs[0], mix.inputs[2])
nt.links.new(mix.outputs[0], nt.nodes['World Output'].inputs[0])
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 2 if DRAFT else 12
scene.cycles.max_bounces = 3
scene.cycles.use_denoising = True
scene.cycles.use_adaptive_sampling = True
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGB'
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x = scene.render.resolution_y = 1120
scene.render.resolution_percentage = 50 if DRAFT else 100
scene.render.film_transparent = False


def setup(cam):
    scene.camera = cam
    scene.render.filepath = '//'+cam.name+'.png'


setup(hero)
for ob in studio.objects:
    ob.hide_set(True)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type != 'VIEW_3D':
            continue
        view = area.spaces.active
        view.clip_start, view.clip_end = .001, 100
        view.overlay.show_overlays = False
        view.shading.type = 'SOLID'
        view.shading.color_type = 'MATERIAL'
        view.shading.light = 'STUDIO'
        view.shading.show_cavity = True
        view.shading.cavity_type = 'WORLD'
        view.region_3d.view_distance = VIEW_SCALE
        view.region_3d.view_location = mm(VIEW_TARGET)
        view.region_3d.view_rotation = hero.rotation_euler.to_quaternion()
        view.region_3d.view_perspective = 'PERSP'
        view.lens = 54
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (NAME+'.blend')))

export_parts = []
for g in groups:
    if len(g.parts) > 1:
        select(g.parts)
        bpy.ops.object.join()
    g.main.name = g.main.data.name = g.name
    export_parts.append(g.main)
select(export_parts+[root]+markers)
bpy.context.view_layer.update()
report = {}
for ob in export_parts:
    geo = ob.data
    geo.calc_loop_triangles()
    report[ob.name] = dict(vertices=len(geo.vertices), triangles=len(geo.loop_triangles),
                           dimensions_mm=[round(v*1000, 3) for v in ob.dimensions],
                           materials=[m.name for m in geo.materials],
                           pivot_local_mm=[round(v*1000, 3) for v in ob.location])
(OUT/'Jack_stats.json').write_text(json.dumps(report, indent=2), encoding='utf8')
print('Triangles', sum(r['triangles'] for r in report.values()), flush=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'Jack.glb'), export_format='GLB',
    use_selection=True, export_extras=True, export_yup=True, export_animations=False,
    export_texcoords=True, export_normals=True, export_materials='EXPORT')
bpy.ops.export_scene.fbx(filepath=str(OUT/'Jack.fbx'), use_selection=True,
    object_types={'EMPTY','MESH'}, axis_forward='-Z', axis_up='Y',
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_anim=False,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=True,
    use_triangles=True, add_leaf_bones=False)
print('EXPORTED', OUT, flush=True)

if '--no-render' not in sys.argv:
    views = [(hero, 33), (front, 0), (side, 0), (raised, 47)]
    for cam, degrees in (views[:1] if '--hero-only' in sys.argv else views):
        setup(cam)
        arm.main.rotation_euler.x = radians(degrees)
        bpy.context.view_layer.update()
        assert abs(saddle.main.matrix_world.to_euler().x) < 1e-5
        bpy.ops.render.render(write_still=True)
