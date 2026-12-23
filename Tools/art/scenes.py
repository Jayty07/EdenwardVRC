"""Edenward - whole places put together in Blender from the exported kits, to look at before Unity does.

    python3 Tools/art/scenes.py OUTPUT_FOLDER [granary bay camp vortex store]

The numbers here repeat EwStartBuilder, EwEnemyBuilder and EwPatternStoreBuilder; it is a check, not a source. Back
faces are hidden, as Unity hides them, so a wall that was wound the wrong way shows as a hole.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector  # noqa: E402

from forge import ROOT  # noqa: E402
from inkbound import to_blender  # noqa: E402

ART = os.path.join(ROOT, 'Assets', 'Edenward', 'Art')
FOLDER = {'Outlaw': 'Battlefield', 'Ashcloak': 'Battlefield', 'OldEden': 'Battlefield', 'BayYard': 'Bay', 'Bay': 'Bay', 'Landing': 'Bay', 'Door': 'Bay', 'Shapes': 'Bay'}
FLIP = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))          # Unity's axes to Blender's
read, paints = {}, {}


def paint(name, path, tile=1.0, tint=None):
    if name in paints:
        return paints[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    N, K = m.node_tree.nodes, m.node_tree.links
    N.clear()
    tex, vc, mul, geo, em, clear, mix, out = (N.new(t) for t in ('ShaderNodeTexImage', 'ShaderNodeVertexColor', 'ShaderNodeMix', 'ShaderNodeNewGeometry', 'ShaderNodeEmission', 'ShaderNodeBsdfTransparent', 'ShaderNodeMixShader', 'ShaderNodeOutputMaterial'))
    tex.image = bpy.data.images.load(path)
    tex.image.alpha_mode = 'CHANNEL_PACKED'
    tex.interpolation = 'Closest'
    vc.layer_name = 'Shade'
    mul.data_type, mul.blend_type = 'RGBA', 'MULTIPLY'
    inv = N.new('ShaderNodeMath')
    inv.operation = 'SUBTRACT'
    inv.inputs[0].default_value = 1.0
    K.new(tex.outputs['Alpha'], inv.inputs[1])
    K.new(inv.outputs[0], mul.inputs['Factor'])
    K.new(tex.outputs['Color'], mul.inputs['A'])
    K.new(vc.outputs['Color'], mul.inputs['B'])
    last = mul.outputs['Result']
    if tint:
        t = N.new('ShaderNodeMix')
        t.data_type, t.blend_type = 'RGBA', 'MULTIPLY'
        t.inputs['Factor'].default_value = 1.0
        t.inputs['B'].default_value = (*tint, 1)
        K.new(last, t.inputs['A'])
        last = t.outputs['Result']
    K.new(last, em.inputs['Color'])
    K.new(geo.outputs['Backfacing'], mix.inputs[0])
    K.new(em.outputs[0], mix.inputs[1])
    K.new(clear.outputs[0], mix.inputs[2])
    K.new(mix.outputs[0], out.inputs['Surface'])
    paints[name] = m
    return m


def load(folder, prefix, name):
    if name in read:
        return read[name]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ART, folder, prefix + name + '.fbx'))
    m = paint(name, os.path.join(ART, folder, prefix + name + '.png'))
    parts = {}
    for o in set(bpy.data.objects) - before:
        if o.type == 'MESH':
            o.data.transform(o.matrix_world)
            o.data.materials.clear()
            o.data.materials.append(m)
            parts[o.name.split('.')[0][len(name) + 1:]] = o.data
        bpy.data.objects.remove(o)
    read[name] = parts
    return parts


def show(mesh, at, turn=(0, 0, 0), size=(1, 1, 1), under=None):
    if not isinstance(size, tuple):
        size = (size,) * 3
    # Unity's Euler angles, about z, then x, then y, in its own left-handed axes
    a, b, c = (math.radians(t) for t in turn)
    rz = Matrix(((math.cos(c), -math.sin(c), 0), (math.sin(c), math.cos(c), 0), (0, 0, 1)))
    rx = Matrix(((1, 0, 0), (0, math.cos(a), -math.sin(a)), (0, math.sin(a), math.cos(a))))
    ry = Matrix(((math.cos(b), 0, math.sin(b)), (0, 1, 0), (-math.sin(b), 0, math.cos(b))))
    u = Matrix.Translation(at) @ (ry @ rx @ rz).to_4x4() @ Matrix.Diagonal((*size, 1))
    if under is not None:
        u = under @ u
    o = bpy.data.objects.new('p', mesh)
    o.matrix_world = FLIP @ u @ FLIP.inverted()
    bpy.context.scene.collection.objects.link(o)
    return u


def put(kit, piece, at, turn=(0, 0, 0), size=1, under=None):
    if not isinstance(turn, tuple):
        turn = (0, turn, 0)
    return show(load(FOLDER.get(kit, 'Arenas'), 'EwKit_', kit)[piece], at, turn, size, under)


def prop(kit, piece, angle, radius, y=0.0, size=1):
    a = math.radians(angle)
    return put(kit, piece, (math.sin(a) * radius, y, math.cos(a) * radius), angle, size)


def enemy(name, at, yaw=0, size=1, folder='Wardens', prefix='EwWarden_'):
    for part in load(folder, prefix, name).values():
        show(part, at, (0, yaw, 0), size)


def ground(tile, x0, z0, x1, z1, y=0.0, repeat=8.0):
    me = bpy.data.meshes.new(tile)
    me.from_pydata([to_blender(p) for p in ((x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1))], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name='UVMap')
    for i, p in enumerate(((x0, z0), (x1, z0), (x1, z1), (x0, z1))):
        uv.data[i].uv = (p[0] / repeat, p[1] / repeat)
    col = me.color_attributes.new('Shade', 'FLOAT_COLOR', 'CORNER')
    for d in col.data:
        d.color = (1, 1, 1, 1)
    if me.polygons[0].normal.z < 0:
        me.flip_normals()
        for i, p in enumerate(me.loops):
            v = me.vertices[p.vertex_index].co
            uv.data[i].uv = (-v.x / repeat, -v.y / repeat)
    me.materials.append(paint('Tile_' + tile, os.path.join(ART, 'Tiles', 'EwTile_%s.png' % tile)))
    o = bpy.data.objects.new('g', me)
    bpy.context.scene.collection.objects.link(o)


def floor(radius, a, b, striped=False):
    n = math.ceil(radius / 8)
    for iz in range(-n, n + 1):
        for ix in range(-n, n + 1):
            near = math.hypot(max(abs(ix * 8) - 4, 0), max(abs(iz * 8) - 4, 0))
            if near < radius + 0.6:
                ground(a if ((ix & 1) == 0 if striped else ((ix + iz) & 1) == 0) else b, ix * 8 - 4, iz * 8 - 4, ix * 8 + 4, iz * 8 + 4)


def round_wall(kit, *pieces):
    for k in range(16):
        for p in pieces:
            put(kit, p, (0, 0, 0), k * 22.5 + 11.25)


def shoot(path, eye, look, lens=24, sky=(0.42, 0.62, 0.78), size=(1500, 850)):
    s = bpy.context.scene
    s.render.engine, s.cycles.device, s.cycles.samples, s.cycles.max_bounces = 'CYCLES', 'CPU', 12, 0
    s.cycles.transparent_max_bounces, s.cycles.use_denoising = 24, False
    s.render.resolution_x, s.render.resolution_y = size
    s.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (*sky, 1)
    s.world = w
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens, cam.data.clip_end = lens, 2000
    e, l = Vector(to_blender(eye)), Vector(to_blender(look))
    cam.location, cam.rotation_euler = e, (l - e).to_track_quat('-Z', 'Y').to_euler()
    s.collection.objects.link(cam)
    s.camera = cam
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)


def granary():
    floor(64, 'EarthA', 'EarthB', True)
    round_wall('Granary', 'Wall', 'Roof')
    put('Granary', 'Hub', (0, 0, 0)), put('Granary', 'Edge', (0, 0, 0))
    bays = [67.5, 112.5, 157.5, 202.5, 247.5, 292.5]
    for a in bays:
        prop('Granary', 'Bay', a, 63.4), prop('Granary', 'Ramp', a, 61.1)
    for a in (33.75, 101.25, 123.75, 146.25, 213.75, 236.25, 258.75, 326.25):
        prop('Granary', 'Vent', a, 61.4)
    for a in (22.5, 90, 270, 337.5):
        prop('Granary', 'Bales', a, 61)
    for k in range(4):
        prop('Granary', 'Hopper', k * 90 + 45, 61.8), prop('Granary', 'Heap', k * 90 + 45, 57.4)
    prop('Granary', 'Gantry', 180, 62.6)
    put('Granary', 'Reel', (0, 31, 0), 7, 2.0)
    for k in range(96):
        a = k * 3.75 + 1.875
        if 6 < a < 354 and abs(a - 180) > 6 and all(abs(a - b) >= 5 for b in bays):
            prop('Granary', 'WheatB' if k % 3 == 0 else 'WheatA', a, 62.5 - 0.3 * (k % 2), 0, (1.05, 0.8 + 0.25 * abs(math.sin(k * 1.7)), 1.05))
    prop('Granary', 'Landing', 0, 61), prop('Granary', 'Arch', 0, 63.3)
    enemy('Harvester', (0, 0, 0), 0, 2.8)
    return ((6, 2.2, 52), (0, 9, 0), 20)


def bay():
    put('BayYard', 'Deck', (0, 0, 0)), put('BayYard', 'PrintPad', (0, 0, -6))
    r = random.Random(46)
    last = 0
    for k in range(34):
        kind = (last + 1 + r.randrange(4)) % 5
        last = kind
        a = k * 360 / 34
        put('BayYard', 'Fence' + 'ABCDE'[kind], (math.sin(math.radians(a)) * 25.4, 0, math.cos(math.radians(a)) * 25.4), (r.uniform(-2.5, 2.5), a, r.uniform(-3, 3)), (r.uniform(0.92, 1.12), r.uniform(0.66, 1.61), 1))
    p = put('Bay', 'Printer', (-13, 0, 11))
    for name, n, at, turn, s, t in (('GearBig', 10, (-0.8, 2.6, -3.95), (0, 8, 0), 1.5, 0.3), ('GearMid', 8, (1.55, 1.55, -3.9), (0, -6, 0), 0.95, 0.28), ('GearSmall', 6, (-2.75, 4.1, -3.5), (0, 24, 0), 0.6, 0.24)):
        put('Bay', 'Gear%d' % n, at, turn, (s, s, t / 0.3), p)
    for k, (x, tall, l) in enumerate(((-1.8, 5.5, -6), (0.6, 7.5, 3), (2.4, 4.0, 9))):
        top = (x + l * 0.03 * tall + l * 0.01, 9.4 + tall + 1.6, 0.8 - k * 0.9)
        for at, s in (((0.3, 0, 0), 1.5), ((-0.5, 0.8, 0.3), 1.15), ((0.2, 1.5, -0.4), 0.8)):
            put('Shapes', 'Puff', tuple(top[i] + at[i] for i in range(3)), 0, s, p)
    put('Bay', 'FuelPod', (17, 6.2, 13), (0, 38, 12)), put('Bay', 'Pipework', (0, 0, 0))
    b = put('Bay', 'TitleBoard', (0, 0, 6))
    for n, at, s in ((9, (-2.2, 7.6, 0.45), 1.15), (7, (-0.35, 7.95, 0.5), 0.75), (9, (1.4, 7.5, 0.45), 1.05), (6, (3.05, 7.9, 0.5), 0.6)):
        put('Bay', 'Gear%d' % n, at, 0, (s, s, 0.85), b)
    put('Bay', 'Needle', (-4.3, 5.2, 0.02), 0, 1, b), put('Bay', 'Fan', (4.35, 5.3, 0.02), 0, 1, b)
    put('Bay', 'ButtonGold', (0, 2.35, 0.12), 0, (1.2, 1.17, 1), b)
    k = put('Bay', 'Kiosk', (15.5, 0, -4), 90)
    for c, x in zip('ABC', (-2.7, 0, 2.7)):
        put('Bay', 'Card' + c, (x, 2.55, 0.12), 0, 1, k)
    c = put('Bay', 'Crane', (-16, 0, -9))
    put('Bay', 'Gear8', (0.1, 2.4, -0.7), 20, (1.1, 1.1, 1), c)
    put('Bay', 'Bench', (-10, 0, -15), 35), put('Bay', 'WaterTank', (15, 0, -17))
    for at, n, y in (((14, 0, -16), 'A', 0), ((-18, 0, 4), 'B', 110), ((8, 0, 18), 'C', 220), ((19, 0, 3), 'A', 330)):
        put('Bay', 'Scrap' + n, at, y)
    for at, y, l, n in (((-6.5, 3.3, -19.5), 195, 5, 'Board'), ((-8.4, 2.4, 6.9), 150, -4, 'Canvas'), ((8.5, 2.2, -9.5), 240, 3, 'Board')):
        s = put('Bay', 'Sign' + n, at, (0, y, l))
        put('Bay', 'SignPost', (0.4, 0, 0), (0, 0, -l), (1, at[1] / 3.1, 1), s)
    return ((3.4, 2.1, -17), (-2.2, 4.0, 6), 20)


def camp():
    ground('OutlawGround', -60, -60, 60, 60, 0, 12)
    ground('OutlawPath', -4, -60, 4, 60, 0.02, 12)
    for n, x, z, y, s in (('TentB', 9, 6, 20, 1.5), ('Tent', 11, -6, -25, 1.3), ('TentB', -2, 13, 80, 1.7), ('Tent', -12, 3, 140, 1.2), ('Barricade', -14, -8, 60, 1), ('Barricade', -10, -14, 30, 1), ('Crates', 3, 7, 12, 1), ('Crates', -6, 8, 100, 1),
                          ('Table', -1, 1, 15, 1), ('Watch', 14, 14, 0, 1), ('Banner', -8, -10, 10, 7 / 6), ('Banner', 6, -12, -15, 1), ('Banner', 2, 17, 170, 6.5 / 6), ('Gun', -22, 22, 60, 1), ('Rack', -7, -2, 40, 1)):
        put('Outlaw', n, (x, 0, z), y, s)
    for k, (x, z) in enumerate(((24, 26), (-26, 10), (30, 6), (-18, 30), (8, 34), (-34, 24), (20, -14))):
        put('OldEden', 'Tree%d' % (k % 3), (x, 0, z), k * 57, 0.95 + (k * 3 % 7) * 0.09)
    put('OldEden', 'Ruin0', (-14, 0, 24), 30, 1.3), put('OldEden', 'Ruin1', (26, 0, 18), -30, 1.1), put('OldEden', 'Rock0', (4, 0, -10), 30, 0.7)
    enemy('Rook', (0.6, 0, -1.6), 180, 1, 'People', 'EwPerson_'), enemy('OutlawDrill', (3.4, 0, -3.4), 200, 1, 'People', 'EwPerson_')
    enemy('DamagedMower', (-5.4, 0, -7), 160)
    return ((3.0, 2.0, -15), (-1.5, 2.4, 4), 22)


def vortex():
    floor(64, 'BasaltA', 'BasaltB')
    round_wall('Ember', 'Wall', 'Roof')
    put('Ember', 'Tracks', (0, 0, 0)), put('Ember', 'Hearth', (0, 0, -24)), put('Ember', 'Cairn', (0, 0, 24))
    for k in range(9):
        if k != 4:
            prop('Ember', 'Menhir', -70 + k * 17.5, 55 - (k % 2) * 4, 0, (1, 0.8 + (k % 3) * 0.25, 1)), prop('Ember', 'Brazier', 110 + k * 17.5, 56)
    for a in (0, 180):
        prop('Exam', 'Portal', a, 63.3)
    enemy('StewardStone', (0, 0, 24), 200), enemy('StewardEmber', (3, 0, -24), 170)
    return ((10, 2.0, -46), (0, 8, 10), 20)


def store():
    floor(64, 'SlateA', 'SlateB')
    round_wall('Store', 'Wall', 'Roof')
    for n, z in (('Tracks', 0), ('Well', 0), ('DaisLedger', 32), ('DaisLapse', -32), ('Core', 0), ('Spire', 0)):
        put('Store', n, (0, 0, z))
    for k, a in enumerate((20, 50, 310, 340, 130, 160, 200, 230)):
        prop('Store', 'SocketLedger' if k < 4 else 'SocketLapse', a, 51.8)
    prop('Store', 'Gauge', 270, 63.6), prop('Store', 'Landing', 90, 61), prop('Store', 'Arch', 90, 63.3)
    put('Store', 'GaugeBar', (-63.38, 10, 0), 270, (1, 0.45, 1))
    for a in (262, 278):
        prop('Store', 'Lift', a, 63.3)
    enemy('Ledger', (0, 0, 32), 90), enemy('Lapse', (0, 0, -32), 90)
    return ((55, 2.2, 5), (-20, 11, 0), 18)


SCENES = dict(granary=granary, bay=bay, camp=camp, vortex=vortex, store=store)

if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for name in sys.argv[2:] or SCENES:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        read.clear(), paints.clear()
        eye, look, lens = SCENES[name]()
        shoot(os.path.join(out, 'scene_%s.png' % name), eye, look, lens)
