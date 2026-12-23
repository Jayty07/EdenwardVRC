"""Edenward - from a Model to the game: Blender meshes, an FBX, its texture, a working .blend and preview pictures.

Every make_*.py script in this folder ends here. A model's parts become objects called <Model>_<Part>, with
empties called <Model>_Mark_<name> for its markers and its own axes, which EwArtBuilder reads back in Unity.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
from inkbound import painted_light, to_blender  # noqa: E402


def save(pixels, path):
    from PIL import Image
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(pixels, 'RGBA').save(path)


def material(bpy, name, image_path):
    """The texture times the painted vertex light; texels that glow ignore the light."""
    image = bpy.data.images.load(image_path, check_existing=False)
    image.name = name
    image.alpha_mode = 'CHANNEL_PACKED'                   # alpha is what glows, not what shows
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    tex = nodes.new('ShaderNodeTexImage')
    tex.image, tex.interpolation = image, 'Closest'
    colour = nodes.new('ShaderNodeVertexColor')
    colour.layer_name = 'Shade'
    mix = nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    lift = nodes.new('ShaderNodeMath')
    lift.operation = 'SUBTRACT'
    lift.inputs[0].default_value = 1.0
    emit = nodes.new('ShaderNodeEmission')
    out = nodes.new('ShaderNodeOutputMaterial')
    links.new(tex.outputs['Alpha'], lift.inputs[1])
    links.new(lift.outputs[0], mix.inputs['Factor'])
    links.new(tex.outputs['Color'], mix.inputs['A'])
    links.new(colour.outputs['Color'], mix.inputs['B'])
    links.new(mix.outputs['Result'], emit.inputs['Color'])
    links.new(emit.outputs[0], out.inputs['Surface'])
    return mat


def build(bpy, model, prefix, image_path, size=128, skins=None):
    """Paints the model, once for each skin, and makes its Blender objects in a collection of their own."""
    import bmesh
    # two texels round each drawing on the big textures, because a place is seen from further off and its mipmaps show
    pad = 1 if size < 256 else 2
    save(model.paint(size, pad=pad), image_path)
    for skin, swap in (skins or {}).items():
        save(model.paint(size, pad=pad, skin=swap), image_path.replace('.png', '_%s.png' % skin))
    mat = material(bpy, prefix + model.name, image_path)
    collection = bpy.data.collections.new(model.name)
    bpy.context.scene.collection.children.link(collection)
    made = []
    for name in model.order:
        o = model.objects[name]
        if not o['faces']:
            continue
        pivot = o['pivot']
        bm = bmesh.new()
        verts = [bm.verts.new(to_blender([v[i] - pivot[i] for i in range(3)])) for v in o['verts']]
        uv_layer = bm.loops.layers.uv.new('UVMap')
        closed = []
        for f in o['faces']:
            idx, uv = f['idx'], f['uv']
            if f.get('raw'):
                # wound for Unity, where the front runs clockwise. to_blender() only turns the model about, so in
                # Blender, where the front runs anticlockwise, the same face has to be wound the other way
                idx, uv = idx[::-1], uv[::-1]
            try:
                face = bm.faces.new([verts[i] for i in idx])
            except ValueError:
                # the back of a sheet: the same corners the other way round need corners of their own
                face = bm.faces.new([bm.verts.new(verts[i].co) for i in idx])
            for loop, p in zip(face.loops, uv):
                loop[uv_layer].uv = model.uv(f['key'], p)
            if not f.get('raw'):
                closed.append(face)
        bm.normal_update()
        bmesh.ops.recalc_face_normals(bm, faces=closed)
        bmesh.ops.triangulate(bm, faces=bm.faces, ngon_method='EAR_CLIP')
        flat = [f for f in bm.faces if f.calc_area() < 1e-9]
        if flat:
            bmesh.ops.delete(bm, geom=flat, context='FACES_ONLY')
        loose = [v for v in bm.verts if not v.link_faces]        # the corners of faces a block left out
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bm.normal_update()
        shade = bm.loops.layers.float_color.new('Shade')
        for face in bm.faces:
            n = face.normal
            c = painted_light((-n.x, n.z, -n.y))
            for loop in face.loops:
                loop[shade] = (c[0], c[1], c[2], 1.0)
            face.smooth = False
        mesh = bpy.data.meshes.new('%s_%s' % (model.name, name))
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(mat)
        ob = bpy.data.objects.new('%s_%s' % (model.name, name), mesh)
        ob.location = to_blender(pivot)
        collection.objects.link(ob)
        made.append(ob)
    marks = dict(model.markers)
    marks.update(AxisO=(0, 0, 0), AxisX=(1, 0, 0), AxisY=(0, 1, 0), AxisZ=(0, 0, 1))
    for name, p in marks.items():
        e = bpy.data.objects.new('%s_Mark_%s' % (model.name, name), None)
        e.location = to_blender(p)
        e.empty_display_size = 0.02 * model.unit
        collection.objects.link(e)
        made.append(e)
    return collection, made


def export(bpy, made, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in made:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', colors_type='LINEAR',
                             use_mesh_modifiers=False, bake_anim=False, add_leaf_bones=False, path_mode='STRIP')


def ink(bpy):
    m = bpy.data.materials.get('InkHull')
    if m is None:
        m = bpy.data.materials.new('InkHull')
        m.use_nodes = True
        nodes, links = m.node_tree.nodes, m.node_tree.links
        nodes.clear()
        geo, em = nodes.new('ShaderNodeNewGeometry'), nodes.new('ShaderNodeEmission')
        em.inputs['Color'].default_value = (0.0103, 0.006, 0.0144, 1)
        clear, mix, out = nodes.new('ShaderNodeBsdfTransparent'), nodes.new('ShaderNodeMixShader'), nodes.new('ShaderNodeOutputMaterial')
        links.new(geo.outputs['Backfacing'], mix.inputs[0])
        links.new(clear.outputs[0], mix.inputs[1])
        links.new(em.outputs[0], mix.inputs[2])
        links.new(mix.outputs[0], out.inputs['Surface'])
    return m


def hull(bpy, mesh, wide):
    """The silhouette ink: the mesh again, a little fatter, seen from the inside."""
    import bmesh
    from mathutils import Vector
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    push = {}
    for v in bm.verts:
        n = Vector()
        for f in v.link_faces:
            n += f.normal * f.calc_area()
        push[v] = n.normalized() if n.length > 0 else v.normal
    for v, n in push.items():
        v.co += n * wide
    me = bpy.data.meshes.new(mesh.name + '_hull')
    bm.to_mesh(me)
    bm.free()
    me.materials.clear()
    me.materials.append(ink(bpy))
    return me


def contact(bpy, groups, path, columns=6, cell=300, view=(-0.62, -1.0, 0.42), inked=True, samples=10, true_size=False):
    """One picture of many things, each in its own cell and sized to fill it. groups: (label, [objects])."""
    from mathutils import Matrix, Vector
    from PIL import Image, ImageDraw
    scene = bpy.data.scenes.new('Contact')
    rows = (len(groups) + columns - 1) // columns
    scene.render.engine = 'CYCLES'
    scene.cycles.device, scene.cycles.samples, scene.cycles.max_bounces = 'CPU', samples, 0
    scene.cycles.transparent_max_bounces, scene.cycles.use_denoising = 12, False
    scene.render.resolution_x, scene.render.resolution_y = columns * cell, rows * cell
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('Contact')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.36, 0.42, 0.46, 1)
    scene.world = world
    d = Vector(view).normalized()
    turn = d.to_track_quat('Z', 'Y').to_matrix()
    right, up = turn.col[0], turn.col[1]
    camera = bpy.data.objects.new('ContactCam', bpy.data.cameras.new('ContactCam'))
    camera.data.type, camera.data.ortho_scale, camera.data.clip_end = 'ORTHO', max(columns, rows), 200
    camera.rotation_euler = turn.to_euler()
    camera.location = d * 60
    scene.collection.objects.link(camera)
    scene.camera = camera
    reach = []
    for label, objects in groups:
        pts = np.array([ob.matrix_basis @ v.co for ob in objects for v in ob.data.vertices])
        a, b = pts @ np.array(right), pts @ np.array(up)
        reach.append((a.min(), a.max(), b.min(), b.max(), pts.mean(axis=0) @ np.array(d)))
    widest = max(max(r[1] - r[0], r[3] - r[2]) for r in reach)
    for i, (label, objects) in enumerate(groups):
        a0, a1, b0, b1, c = reach[i]
        s = 0.86 / (widest if true_size else max(a1 - a0, b1 - b0, 1e-6))
        x = (i % columns) - (columns - 1) / 2
        y = (rows - 1) / 2 - (i // columns)
        middle = right * ((a0 + a1) / 2) + up * ((b0 + b1) / 2) + d * c
        place = Matrix.Translation(right * x + up * (y + 0.03)) @ Matrix.Scale(s, 4) @ Matrix.Translation(-middle)
        for ob in objects:
            for mesh in ([ob.data] + ([hull(bpy, ob.data, 0.009 / s)] if inked else [])):
                copy = bpy.data.objects.new('c', mesh)
                copy.matrix_world = place @ ob.matrix_basis
                scene.collection.objects.link(copy)
    scene.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True, scene=scene.name)
    picture = Image.open(path).convert('RGB')
    pen = ImageDraw.Draw(picture)
    for i, (label, _) in enumerate(groups):
        pen.text(((i % columns) * cell + 8, (i // columns) * cell + cell - 16), label, fill=(26, 18, 32))
    picture.save(path)
    bpy.data.scenes.remove(scene)


def run(models, folder, prefix, blend, sizes=None, skins=None, apart=True, columns=6, inked=True):
    """The whole job for one set of assets. Options: --only A,B  --sheet FILE  --draft (no FBX, no .blend)."""
    import bpy
    only = sys.argv[sys.argv.index('--only') + 1].split(',') if '--only' in sys.argv else None
    sheet = sys.argv[sys.argv.index('--sheet') + 1] if '--sheet' in sys.argv else None
    draft = '--draft' in sys.argv
    out = os.path.join(ROOT, 'Assets', 'Edenward', 'Art', folder) if not draft else '/tmp/draft/' + folder
    bpy.ops.wm.read_factory_settings(use_empty=True)
    built = []
    for make in models:
        model = make()
        if only and model.name not in only:
            continue
        size = (sizes or {}).get(model.name, 128)
        collection, made = build(bpy, model, prefix, os.path.join(out, prefix + model.name + '.png'), size, (skins or {}).get(model.name))
        if not draft:
            export(bpy, made, os.path.join(out, prefix + model.name + '.fbx'))
        built.append((model, collection))
        print('%-16s %5d triangles in %2d parts, %4.0f texels a metre, %3.0f%% of %d px used' % (
            model.name, model.triangles(), sum(1 for n in model.order if model.objects[n]['faces']), model.density, model.fill * 100, size))
        if len(model.order) > 4:
            print('    ' + ', '.join('%s %d' % (n, model.triangles(n)) for n in model.order if model.objects[n]['faces']))
    if sheet:
        if apart:
            groups = [(o.name, [o]) for m, c in built for o in c.objects if o.type == 'MESH']
        else:
            groups = [(m.name, [o for o in c.objects if o.type == 'MESH']) for m, c in built]
        contact(bpy, groups, sheet, columns=min(columns, len(groups)), inked=inked)
        if '--back' in sys.argv:
            contact(bpy, groups, sheet.replace('.png', '_back.png'), columns=min(columns, len(groups)), inked=inked, view=(0.7, 1.0, 0.5))
    if draft or only:
        return built
    # the working file: every model in its own collection, its parts laid out in a row, textures packed in
    z = 0.0
    for model, collection in built:
        x, deep = 0.0, 0.0
        for ob in collection.objects:
            if ob.type != 'MESH':
                continue
            wide = ob.dimensions
            ob.location.x += x + (wide.x / 2 if apart else 0)
            ob.location.y += z
            deep = max(deep, wide.y)
            x += (wide.x * 1.15 + 0.3 * model.unit * 0.1) if apart else 0
        z += deep * 1.2 + 0.5
    for image in bpy.data.images:
        if image.filepath:
            image.pack()
    path = os.path.join(ROOT, 'ArtSource', folder, blend)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    return built
