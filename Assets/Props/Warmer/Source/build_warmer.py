"""Build the editable Warmer and Unity exports in Blender 4.5.
Run blender -b --factory-startup --python-exit-code 1 -P build_warmer.py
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
NAME = "Warmer"
DRAFT = "--draft" in sys.argv
SEGMENTS = 16
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = "BOX BOX BOX!   |   Warmer"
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
    m = bpy.data.materials.new('WARMER_'+name)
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
    bpy.ops.uv.smart_project(angle_limit=radians(59), island_margin=.0017, correct_aspect=True)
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



navy = material('QuiltedNavy', '242444', .045, .79)
lining = material('InnerLining', '17182D', .025, .82)
webbing = material('Webbing', 'CB2918', .04, .64)
graphite = material('Housing', '353337', .24, .54)
rubber = material('Rubber', '22232A', .01, .74)
steel = material('ToolSteel', '98999D', .48, .46)
amber = material('HeaterLamp', 'FF900C', .04, .39)
lamp = amber.node_tree.nodes['Principled BSDF']
lamp.inputs['Emission Color'].default_value = linear('FF7403')
lamp.inputs['Emission Strength'].default_value = .55

root['front_blender'] = '-Y'
root['wheel_diameter_mm'] = 720
root['wheel_width_mm'] = 320
root['wheel_count'] = 3
root['interior_apothem_mm'] = round(379*cos(pi/12), 2)
root['wheel_mount'] = 'Attach Wheel with identity local transform to Slot_01 to Slot_03'
for n, z in enumerate([194, 514, 834]):
    slot = marker('Slot_%02d'%(n+1), (0,0,z))
    slot.rotation_euler.y = -pi/2
    slot['wheel_centre_mm'] = z
    slot['axle_world_blender'] = '+Z'
assert 379*cos(pi/12) > 360 and 834+160 < 998
bag = Group('Blanket')
straps = Group('Straps')
box = Group('ControlBox', (0,-445,423))
cable = Group('Cable', (0,-450,251))


def quilt():
    # Inner lining, turned hem, four padded bays and a closed top. Small
    # angular offsets generate crisp facets across the tensioned fabric.
    stations = [
        (1008, 351, 0, lining), (998, 379, 0, lining), (34, 379, 0, lining),
        (28, 387, 0, navy), (81, 412, 1, navy), (226, 414, -1, navy),
        (254, 391, 0, navy), (285, 413, 1, navy), (441, 412, -1, navy),
        (467, 391, 0, navy), (504, 414, 1, navy), (670, 411, -1, navy),
        (702, 391, 0, navy), (737, 414, 1, navy), (927, 412, -1, navy),
        (969, 393, 0, navy), (1005, 386, .25, navy), (1035, 346, -.5, navy),
        (1055, 252, .55, navy), (1063, 93, 0, navy)]
    mesh = Mesh()
    loops = []
    for i, (z, r, wave, mat) in enumerate(stations):
        coords = []
        for j in range(12):
            a = (j+.5)*pi/6+wave*.043
            rr = r+3.2*wave*sin(1.85*j+i*2.7)
            zz = z+4.5*wave*cos(3.03*j+.42*i)
            coords.append((rr*cos(a), rr*sin(a), zz))
        loops.append(mesh.loop(coords))
    mesh.face(loops[0], lining)
    for i, (a,b) in enumerate(zip(loops, loops[1:])):
        mat = stations[i][3]
        if i not in (4,7,10,13,16,17,18):
            mesh.bridge(a,b,mat)
            continue
        for j in range(12):
            k = (j+1) % 12
            if (j+i) % 2 == 0:
                mesh.face((a[j],a[k],b[k]),mat)
                mesh.face((a[j],b[k],b[j]),mat)
            else:
                mesh.face((a[j],a[k],b[j]),mat)
                mesh.face((a[k],b[k],b[j]),mat)
    mesh.face(loops[-1], navy)
    mesh.finish('Blanket', bag)


quilt()
profile(bag, 'FloorInsert', (0,0,0), (0,0,1),
        [(0,345,lining), (6,360,navy), (29,387,navy), (34,382,lining)],
        12, pi/12)


def tangent(pts, i):
    a = (pts[i]-pts[i-1]).normalized() if i > 0 else Vector(pts[1]-pts[0]).normalized()
    b = (pts[i+1]-pts[i]).normalized() if i < len(pts)-1 else a
    return (a+b).normalized()


def band(name, angle, short=False):
    path = [
        (347, 10), (381, 35), (406, 87), (407, 211), (388, 254),
        (407, 294), (406, 428), (388, 467), (407, 499), (406, 663),
        (388, 702), (407, 749), (406, 918), (388, 971), (374, 1003),
        (339, 1039), (249, 1062), (82, 1070)]
    pts = [Vector(p) for p in (path[14:] if short else path)]
    along = Vector((sin(angle), -cos(angle), 0))
    across = Vector((cos(angle), sin(angle), 0))
    up = Vector((0,0,1))
    mesh = Mesh()
    rings = []
    for i, (r,z) in enumerate(pts):
        dr, dz = tangent(pts, i)
        v = along*r+up*z
        normal = along*dz-up*dr
        rings.append(mesh.loop(v+u*across+w*normal for u,w in rect(42,10,3)))
    mesh.face(rings[0], webbing)
    for a,b in zip(rings, rings[1:]):
        mesh.bridge(a,b,webbing)
    mesh.face(rings[-1], webbing)
    mesh.finish(name, straps)


band('Straps', 0)
band('BackBand', pi)
band('TopBand_L', -pi/2, True)
band('TopBand_R', pi/2, True)
profile(straps, 'CrownPatch', (0,0,0), (0,0,1), [
    (1055, 94, rubber), (1063, 100, rubber), (1078, 100, graphite),
    (1086, 87, graphite)], 12, pi/12)

# Two-part die-cast case with a raised button, amber window and four screws.
plate(box, 'ControlBox', (0,-431,423), rect(118,147,25), 65, graphite, 9, 'Y')
plate(box, 'FaceSeal', (0,-463,423), rect(115,144,24), 7, rubber, 2, 'Y')
plate(box, 'Faceplate', (0,-479,423), rect(118,147,25), 29, graphite, 10, 'Y')
plate(box, 'Bezel', (0,-494,465), rect(62,40,5), 10, rubber, 3, 'Y')
plate(box, 'Indicator', (0,-499,465), rect(54,32,3), 7, amber, 2, 'Y')
plate(box, 'SwitchBoot', (0,-494,370), rect(35,33,5), 8, rubber, 2, 'Y')
plate(box, 'Switch', (0,-502,370), rect(32,30,5), 15, steel, 3, 'Y')
for side in (-1, 1):
    for end in (-1,1):
        p = (72*side,-492,423+end*105)
        profile(box, 'CaseBolt', p, (0,-1,0), [
            (0,16,rubber), (4,16,rubber), (6,13,steel),
            (13,13,steel), (16,10,steel)], 6, pi/6)

# A swept octagonal profile with parallel transport along the cable bends.
def lead():
    pts = [Vector(p) for p in [
        (0,-450,226),(0,-450,170),(0,-456,125),(2,-480,82),
        (25,-514,46),(71,-528,24),(142,-517,24),(230,-478,24),
        (318,-409,24),(393,-316,24),(451,-198,24),(476,-90,24),
        (475,-10,24),(464,47,43),(442,79,82),(416,93,102),(386,93,102)]]
    mesh = Mesh()
    normal = Vector((1,0,0))
    loops = []
    for i, centre in enumerate(pts):
        axis = tangent(pts, i)
        if i:
            normal = last_axis.rotation_difference(axis) @ normal
        across = axis.cross(normal).normalized()
        loops.append(mesh.loop(centre+u*normal+v*across for u,v in ring(24,8)))
        last_axis = axis
    mesh.face(loops[0], rubber)
    for a,b in zip(loops, loops[1:]):
        mesh.bridge(a,b,rubber)
    mesh.face(loops[-1], rubber)
    mesh.finish('Cable', cable)


lead()
profile(cable, 'Gland', (0,-450,285), (0,0,-1),
        [(0,34,graphite),(56,34,graphite),(62,29,rubber),(72,28,rubber)], 8, pi/8)
profile(cable, 'Inlet', (375,93,102), (1,0,0),
        [(0,35,graphite),(29,35,graphite),(35,30,rubber),(44,27,rubber)], 8, pi/8)

LIGHT_TARGET = (0, -55, 555)
LIGHT_SCALE = 1.37
VIEW_SCALE = 2.35
VIEW_TARGET = (45,-32,507)
hero = camera('Hero', (.46, -1, .32), VIEW_TARGET, 1.51)
front = camera('Front', (0,-1,0), (36,0,543), 1.32)
side = camera('Side', (-1,0,0), (0,-65,543), 1.32)


unwrap()
light('Pit daylight', (-1.35, -.82, 1.55), 55, 1.60, (1, .92, .81))
light('Sky', (1.05, -.8, 1.18), 27, 1.6, (.69, .80, 1))
light('Overhead strip', (.42, .9, 1.7), 35, 1.48, (.94, .97, 1.))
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
(OUT/'Warmer_stats.json').write_text(json.dumps(report, indent=2), encoding='utf8')
print('Triangles', sum(r['triangles'] for r in report.values()), flush=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'Warmer.glb'), export_format='GLB',
    use_selection=True, export_extras=True, export_yup=True, export_animations=False,
    export_texcoords=True, export_normals=True, export_materials='EXPORT')
bpy.ops.export_scene.fbx(filepath=str(OUT/'Warmer.fbx'), use_selection=True,
    object_types={'EMPTY','MESH'}, axis_forward='-Z', axis_up='Y',
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_anim=False,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=True,
    use_triangles=True, add_leaf_bones=False)
print('EXPORTED', OUT, flush=True)

if '--no-render' not in sys.argv:
    for cam in ([hero] if '--hero-only' in sys.argv else [hero, front, side]):
        setup(cam)
        bpy.ops.render.render(write_still=True)
