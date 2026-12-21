"""Build the editable Rack and Unity exports in Blender 4.5.
Run blender -b --factory-startup --python-exit-code 1 -P build_rack.py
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
NAME = "Rack"
DRAFT = "--draft" in sys.argv
SEGMENTS = 16
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = "BOX BOX BOX!   |   Rack"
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
    m = bpy.data.materials.new('RACK_'+name)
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



navy = material('Navy', '273963', .30, .48)
shadow = material('DarkNavy', '19263D', .34, .55)
graph = material('Graphite', '383F48', .46, .47)
steel = material('ToolSteel', 'ABB5BE', .61, .43)
orange = material('SafetyOrange', 'F26517', .14, .46)
frame = Group('Frame')
root['wheel_axis'] = 'X'
root['wheel_size_mm'] = '320 x 720 x 720'
root['slot_pitch_mm'] = 348
root['level_pitch_mm'] = 740
post_x, post_y = 949, 295
levels = (535, 1275)
slots = []
portal = [(364, 68), (364, 1384), (208, 1540), (-208, 1540), (-364, 1384),
          (-364, 68), (-226, 68), (-226, 1328), (-150, 1404), (150, 1404),
          (226, 1328), (226, 68)]


def cap(name, origin, normal, r):
    profile(frame, name+'_Washer', origin, normal,
            [(-1, r+6, graph), (4, r+6, graph), (8, r+2, graph)], 10)
    profile(frame, name+'_Head', origin, normal,
            [(6, r, steel), (17, r, steel), (25, .76*r, steel)], 6, pi/6)


# One continuous U-shaped, chamfered end frame at either side.
for sx, tag in ((-1, 'L'), (1, 'R')):
    x = sx*post_x
    plate(frame, 'End_'+tag, (x, 0, 0), portal, 142, navy, 6)
    for i, y in enumerate((-97, 0, 97)):
        cap('Crown_'+tag+str(i), (sx*1020,y,1471), (sx,0,0), 26)
    for sy in [-1, 1]:
        y = sy*post_y
        label = tag+('_A' if sy > 0 else '_B')
        loft(frame, 'Foot_'+label, [
            (0, rect(78,76,9), shadow), (5, rect(84,82,12), shadow),
            (63, rect(84,82,12), orange), (78, rect(84,82,12), shadow),
            (86, rect(77,75,10), shadow)],
            lambda t,u,v: (x+u, y+v, t))
        for level, z in enumerate(levels):
            cap('End_'+label+str(level), (sx*1020,y,z-331), (sx,0,0), 34)
            cap('Rail_'+label+str(level), (x,sy*364,z-331), (0,sy,0), 36)
    for i, z in enumerate(levels):
        block(frame, 'Tie_'+tag+str(i), (x,0,z-331), (128,465,112), navy, 5)


# The top of each cradle is tangent to the Wheel's sixteen-sided tread.
# Sidewalls are 28 mm apart. The two rows have 20 mm vertical clearance.
def contact(y):
    return (y*sin(3*pi/16)-360*cos(pi/16))/cos(3*pi/16)


for level, height in enumerate(levels):
    for sy, tag in ((1,'Front'), (-1,'Back')):
        beam_z = height-331
        block(frame, tag+'_'+str(level), (0, sy*295, beam_z), (1766, 136, 112), navy, 6)
        pad = [(217,-295), (253,-295), (253,contact(253)), (217,contact(217))]
        if sy == -1:
            pad = [(-u, v) for u, v in reversed(pad)]
        plate(frame, tag+'_Cradle_'+str(level), (0,0,height), pad, 1752, graph, 3)
    for index in range(5):
        x = 348*(index-2)
        slot = marker('Slot_%02d'%(len(slots)+1), (x,0,height))
        slot['row'] = level+1
        slot['column'] = index+1
        slots.append(slot)
        for s in (-1, 1):
            block(frame, 'Index_%02d'%len(slots), (x,s*364,height-310),
                  (80, 6, 13), orange, 1.5, 2.5)

LIGHT_TARGET = (0, 0, 790)
LIGHT_SCALE = 2.64
VIEW_SCALE = 4.26
VIEW_TARGET = (0, 0, 759)
hero = camera('Hero', (.72, 1, .325), VIEW_TARGET, 2460*.001)
front = camera('Front', (0, 1, 0), (0,0,770), 2.455)
side = camera('Side', (1, 0, 0), (0,0,770), 1.842)
loaded = camera('Loaded', (0, 1, .093), (0,0,803), 2.455)


unwrap()
light('Pit daylight', (1.35, .62, 1.55), 66, 1.60, (1, .92, .81))
light('Sky', (-.8, 1.2, 1.18), 34, 1.6, (.69, .80, 1))
light('Overhead strip', (-.42, -.9, 1.7), 46, 1.48, (.94, .97, 1.))
light('Fill', (1.1, -.68, -.12), 9, 1.2, (.85, .91, 1))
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
(OUT/'Rack_stats.json').write_text(json.dumps(report, indent=2), encoding='utf8')
print('Triangles', sum(r['triangles'] for r in report.values()), flush=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'Rack.glb'), export_format='GLB',
    use_selection=True, export_extras=True, export_yup=True, export_animations=False,
    export_texcoords=True, export_normals=True, export_materials='EXPORT')
bpy.ops.export_scene.fbx(filepath=str(OUT/'Rack.fbx'), use_selection=True,
    object_types={'EMPTY','MESH'}, axis_forward='-Z', axis_up='Y',
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_anim=False,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=True,
    use_triangles=True, add_leaf_bones=False)
print('EXPORTED', OUT, flush=True)

# Only the additional preview links the sibling Wheel asset. All deliverables
# above remain empty. The mesh and its materials are shared across ten slots.
if '--no-render' not in sys.argv:
    for cam in ([hero] if '--hero-only' in sys.argv else [hero, front, side]):
        setup(cam)
        bpy.ops.render.render(write_still=True)
    path = OUT.parent / 'Wheel' / 'Wheel.blend'
    if '--wheel' in sys.argv:
        path = Path(sys.argv[sys.argv.index('--wheel')+1]).resolve()
    if '--hero-only' not in sys.argv and path.exists():
        with bpy.data.libraries.load(str(path), link=True) as (src, dst):
            assert 'Wheel' in src.collections
            dst.collections = ['Wheel']
        wheel = dst.collections[0]
        for slot in slots:
            ob = bpy.data.objects.new('Preview_'+slot.name, None)
            studio.objects.link(ob)
            ob.instance_type = 'COLLECTION'
            ob.instance_collection = wheel
            ob.parent = slot
        bpy.context.view_layer.update()
        setup(loaded)
        bpy.ops.render.render(write_still=True)
