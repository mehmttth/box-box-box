"""Build the editable Formula wheel and Unity exports in Blender 4.5.
Run blender -b --factory-startup --python-exit-code 1 -P build_wheel.py
Optional flags following -- are --draft, --no-render, --hero-only.
Model dimensions are in millimetres. World coordinates are metres.
"""

import bpy
import bmesh
import json
import sys
from pathlib import Path
from math import pi, sin, cos, radians, atan2, hypot
from mathutils import Vector

OUT = Path(__file__).resolve().parent
NAME = "Wheel"
DRAFT = "--draft" in sys.argv
SPOKES = 12
SEGMENTS = 16
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = "BOX BOX BOX!   |   Formula wheel"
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
    m = bpy.data.materials.new('WH_'+name)
    m.use_nodes = True
    m.diffuse_color = linear(code)
    m.metallic = metal
    m.roughness = rough
    bsdf = m.node_tree.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = m.diffuse_color
    bsdf.inputs['Metallic'].default_value = m.metallic
    bsdf.inputs['Roughness'].default_value = m.roughness
    return m


asset = collection('Wheel')
tire_col = collection('01  Slick', asset)
rim_col = collection('02  Rim', asset)
nut_col = collection('03  Centre lock', asset)
studio = collection('Preview only')
root = bpy.data.objects.new(NAME, None)
asset.objects.link(root)
root.empty_display_type = 'PLAIN_AXES'
root.empty_display_size = .06
root['pivot'] = 'Axle centre'
root['spin_axis'] = 'X'
root['outboard_blender'] = '+X'
root['units'] = 'metres'
root['diameter_m'] = .72
root['width_m'] = .32

rubber = material('Slick', '1F2227', .015, .71)
sidewall = material('Sidewall', '212325', .015, .74)
orange = material('SafetyOrange', 'F56B23', .04, .54)
oxide = material('BlackOxide', '242933', .40, .51)
charcoal = material('CastGraphite', '505355', .55, .46)
cut = material('MachinedEdge', '82868A', .62, .44)
steel = material('ToolSteel', 'B9BFC6', .67, .40)
parts = []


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
        geo.from_pydata(self.vertices, [], self.faces)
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
        col.objects.link(obj)
        obj.parent = root
        parts.append(obj)
        return obj


def lathe(name, col, profile, count=SEGMENTS, offset=0.0):
    # A closed meridian. Each row colours the span starting at that row.
    mesh = Mesh()
    loops = [mesh.loop(polar(x, radius, offset+j*2*pi/count) for j in range(count))
             for x, radius, mat in profile]
    for i, (x, radius, material) in enumerate(profile):
        mesh.bridge(loops[i], loops[(i+1) % len(loops)], material)
    return mesh.finish(name, col)


def stripe(j):
    # Integrate both painted arcs in the casing without any decal planes.
    angle = (j+.5)*2*pi/SEGMENTS
    return orange if abs(cos(angle)) > cos(pi/4) else sidewall


def build_slick():
    return lathe('Tire', tire_col, [
        (-135, 239, rubber), (-154, 242, rubber), (-157, 249, sidewall),
        (-160, 290, stripe), (-159, 307, sidewall), (-151, 325, rubber),
        (-128, 348, rubber), (-88, 357, rubber), (0, 360, rubber),
        (88, 357, rubber), (128, 348, rubber), (151, 325, sidewall),
        (159, 307, stripe), (160, 290, sidewall), (157, 249, rubber),
        (154, 242, rubber), (135, 239, rubber), (115, 222, rubber),
        (89, 217, rubber), (-89, 217, rubber), (-115, 222, rubber),
    ])


def build_barrel():
    # A deep drop centre, stepped flanges and a bright machined lip on each face.
    return lathe('Rim_Barrel', rim_col, [
        (-157, 243, charcoal), (-157, 227, cut), (-153, 222, charcoal),
        (-144, 218, charcoal), (-110, 218, charcoal), (-98, 202, oxide),
        (66, 202, oxide), (79, 198, oxide), (112, 198, charcoal),
        (123, 204, charcoal), (125, 214, cut), (128, 217, charcoal),
        (144, 217, charcoal), (153, 222, cut), (157, 227, charcoal),
        (157, 243, cut), (153, 247, charcoal), (140, 247, charcoal),
        (136, 240, oxide), (118, 239, charcoal), (107, 225, oxide),
        (92, 220, oxide), (-92, 220, oxide), (-107, 225, charcoal),
        (-118, 239, oxide), (-136, 240, charcoal), (-140, 247, charcoal),
        (-153, 247, cut),
    ])


def build_spider():
    # Each arm shares its root vertices with the annular hub. The four
    # angular samples span the left bevel, the crown and the right bevel.
    mesh = Mesh()
    pitch = 2*pi/SPOKES

    def contour(x, radius, border=0):
        return mesh.loop(polar(x+edge, radius, pitch*j+radians(a))
                         for j in range(SPOKES)
                         for edge, a in [(border, -11), (0, -8), (0, 8), (border, 11)])

    rows = [
        (122, 94, -3, charcoal), (122, 83, 0, charcoal), (119, 77, 0, charcoal),
        (107, 65, 0, oxide), (107, 49, 0, oxide), (92, 49, 0, oxide),
        (82, 60, 0, charcoal), (80, 84, 0, charcoal), (80, 94, 3, oxide),
    ]
    loops = [contour(x, r, bevel) for x, r, bevel, mat in rows]
    for i, (x, r, bevel, mat) in enumerate(rows[:-1]):
        mesh.bridge(loops[i], loops[i+1], mat)
    mesh.bridge(loops[-1], loops[0], oxide, skip=lambda i: i % 4 != 3)
    for j in range(SPOKES):
        base = 4*j
        last = loops[0][base:base+4]+loops[-1][base:base+4][::-1]
        # Radial distance, swept front surface, depth, half-width, edge break.
        for r, front, back, width, bevel in [
                (101, 122, 81, 13.5, 3.0), (143, 117, 84, 11.5, 2.7),
                (185, 115, 81, 9.4, 2.6), (196, 116, 80, 10.7, 2.8),
                (205, 117, 79, 14.0, 3.0)]:
            a = pitch*j
            corner = width-bevel
            outline = [(front-bevel, -width), (front, -corner), (front, corner),
                       (front-bevel, width), (back+bevel, width), (back, corner),
                       (back, -corner), (back+bevel, -width)]
            ring = mesh.loop((x, r*cos(a)-d*sin(a), r*sin(a)+d*cos(a))
                             for x, d in outline)
            mesh.bridge(last, ring, [cut, charcoal, cut, oxide, charcoal, charcoal,
                                     charcoal, oxide].__getitem__)
            last = ring
        mesh.face(last, oxide)
    return mesh.finish('Rim_Spokes', rim_col)


def build_lock():
    # Concentric stepped bore, faceted steel flats and an open back.
    return lathe('CenterLock', nut_col, [
        (91, 47, oxide), (94, 51, charcoal), (107, 51, charcoal),
        (109, 56, cut), (113, 56, cut), (116, 52, steel),
        (134, 52, steel), (138, 47, steel), (138, 36, cut),
        (134, 33, charcoal), (112, 33, oxide), (104, 36, oxide),
        (91, 41, oxide),
    ], count=8, offset=pi/8)


def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


tire = build_slick()
barrel = build_barrel()
spider = build_spider()
lock = build_lock()
select(parts)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=radians(59), island_margin=.002, correct_aspect=True)
bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.view_layer.update()
for ob in parts:
    ob.data.uv_layers.active.name = 'UV0'
    ob.data.calc_loop_triangles()
    assert all(abs(v) < .00001 for v in ob.location)
assert max(abs(f-t) for f, t in zip(tire.dimensions, (.32, .72, .72))) < 1e-5


def camera(name, direction, lens=68., distance=1.95, scale=None):
    d = bpy.data.cameras.new(name)
    ob = bpy.data.objects.new(name, d)
    studio.objects.link(ob)
    ob.location = Vector(direction).normalized()*distance
    ob.rotation_euler = (-ob.location).to_track_quat('-Z', 'Y').to_euler()
    d.lens, d.clip_start, d.clip_end = lens, .005, 100
    if scale is not None:
        d.type = 'ORTHO'
        d.ortho_scale = scale
    return ob


def light(name, pos, power, size, color):
    d = bpy.data.lights.new(name, 'AREA')
    d.shape = 'DISK'
    d.size, d.energy, d.color = size, power, color
    ob = bpy.data.objects.new(name, d)
    studio.objects.link(ob)
    ob.location = Vector(pos)
    ob.rotation_euler = (-ob.location).to_track_quat('-Z', 'Y').to_euler()


hero = camera('Hero', (1, -.92, .38), 78, 2.08)
front = camera('Front', (1, 0, 0), scale=.878)
side = camera('Side', (0, -1, 0), scale=.878)
light('Pit daylight', (1.4, .80, 1.45), 56, 1.60, (1, .92, .81))
light('Sky', (-.9, -1.2, 1.18), 28, 1.6, (.69, .80, 1))
light('Overhead strip', (-.52, .8, 1.7), 36, 1.48, (.94, .97, 1.))
light('Fill', (1.1, -.68, -.43), 7, 1.2, (.85, .91, 1))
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
scene.render.resolution_x = scene.render.resolution_y = 1280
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
        view.region_3d.view_distance = 1.54
        view.region_3d.view_location = (0, 0, 0)
        view.region_3d.view_rotation = hero.rotation_euler.to_quaternion()
        view.region_3d.view_perspective = 'PERSP'
        view.lens = 54
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (NAME+'.blend')))
select([barrel, spider])
bpy.ops.object.join()
barrel.name = barrel.data.name = 'Rim'
export_parts = [tire, barrel, lock]
select(export_parts+[root])
bpy.context.view_layer.update()
report = {}
for ob in export_parts:
    geo = ob.data
    geo.calc_loop_triangles()
    report[ob.name] = dict(vertices=len(geo.vertices), triangles=len(geo.loop_triangles),
                           dimensions_mm=[round(v*1000, 3) for v in ob.dimensions],
                           materials=[m.name for m in geo.materials],
                           pivot_mm=[round(v*1000, 3) for v in ob.location])
(OUT/'Wheel_stats.json').write_text(json.dumps(report, indent=2), encoding='utf8')
print('Stats', report, flush=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'Wheel.glb'), export_format='GLB',
    use_selection=True, export_extras=True, export_yup=True, export_animations=False,
    export_texcoords=True, export_normals=True, export_materials='EXPORT')
bpy.ops.export_scene.fbx(filepath=str(OUT/'Wheel.fbx'), use_selection=True,
    object_types={'EMPTY','MESH'}, axis_forward='-Z', axis_up='Y',
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_anim=False,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=True,
    use_triangles=True, add_leaf_bones=False)
print('EXPORTED', OUT, flush=True)
if '--no-render' not in sys.argv:
    for cam in ([hero] if '--hero-only' in sys.argv else [hero, front, side]):
        setup(cam)
        bpy.ops.render.render(write_still=True)

