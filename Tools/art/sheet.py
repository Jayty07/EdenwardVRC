"""Edenward - preview pictures of the models that the scripts in this folder make, rendered in Cycles.

The look in the game is the Edenward/Inked shader's. This stands in for it: the texture times the painted
vertex light, with a hull pushed out behind the model for the ink outline, and nothing else."""
import math
import os


def hull(bpy, ob, collection, wide):
    """The outline: the mesh again, a little fatter, inside out, in ink."""
    ink = bpy.data.materials.get('InkHull')
    if ink is None:
        ink = bpy.data.materials.new('InkHull')
        ink.use_nodes = True
        nodes, links = ink.node_tree.nodes, ink.node_tree.links
        nodes.clear()
        geo = nodes.new('ShaderNodeNewGeometry')
        em = nodes.new('ShaderNodeEmission')
        em.inputs['Color'].default_value = (0.0103, 0.006, 0.0144, 1)
        clear = nodes.new('ShaderNodeBsdfTransparent')
        mix = nodes.new('ShaderNodeMixShader')
        out = nodes.new('ShaderNodeOutputMaterial')
        links.new(geo.outputs['Backfacing'], mix.inputs[0])
        links.new(clear.outputs[0], mix.inputs[1])
        links.new(em.outputs[0], mix.inputs[2])
        links.new(mix.outputs[0], out.inputs['Surface'])
    import bmesh
    from mathutils import Vector
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bm.normal_update()
    # each corner moves along the average of its faces, as EwWeaponBuilder works it out for the shader
    push = {}
    for v in bm.verts:
        n = Vector()
        for f in v.link_faces:
            n += f.normal * f.calc_area()
        push[v] = n.normalized() if n.length > 0 else v.normal
    for v, n in push.items():
        v.co += n * wide
    me = bpy.data.meshes.new(ob.name + '_hull')
    bm.to_mesh(me)
    bm.free()
    me.materials.clear()
    me.materials.append(ink)
    h = bpy.data.objects.new(ob.name + '_hull', me)
    h.location = ob.location
    h.rotation_euler = ob.rotation_euler
    collection.objects.link(h)
    return h


def render(bpy, built, folder, size=(1100, 700), samples=12):
    from mathutils import Vector
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 0
    scene.cycles.transparent_max_bounces = 16
    scene.cycles.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('Sheet')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.36, 0.42, 0.46, 1)
    scene.world = world
    cam = bpy.data.cameras.new('SheetCam')
    cam.type = 'ORTHO'
    camera = bpy.data.objects.new('SheetCam', cam)
    scene.collection.objects.link(camera)
    scene.camera = camera
    temporary = [camera]

    for model, collection in built:
        for other, c in built:
            c.hide_render = c is not collection
        meshes = [o for o in collection.objects if o.type == 'MESH']
        extra = []
        if model.name == 'Greatsword':
            extra = chain(bpy, meshes, collection)
            meshes = [o for o in meshes if 'Tooth' not in o.name] + extra
            for o in collection.objects:
                if o.type == 'MESH' and 'Tooth' in o.name and o not in extra:
                    o.hide_render = True
        corners = [o.matrix_world @ Vector(b) for o in meshes for b in o.bound_box]
        bpy.context.view_layer.update()
        corners = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
        lo = Vector([min(c[i] for c in corners) for i in range(3)])
        hi = Vector([max(c[i] for c in corners) for i in range(3)])
        middle = (lo + hi) / 2
        reach = (hi - lo).length
        hulls = [hull(bpy, o, collection, max(0.0016, reach * 0.0035)) for o in meshes]
        # Unity's +z is Blender's -y; the outer side (+x) is -x here
        views = {'outer': (-1.0, -0.02, 0.10), 'threequarter': (-0.80, -0.55, 0.42), 'inner': (0.85, 0.35, 0.40), 'held': (0.10, 1.0, 0.42), 'front': (-0.42, -1.0, 0.22)}
        for name, d in views.items():
            d = Vector(d).normalized()
            camera.location = middle + d * 4
            camera.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            bpy.context.view_layer.update()
            inv = camera.matrix_world.inverted()
            pts = [inv @ c for c in corners]
            w = max(p.x for p in pts) - min(p.x for p in pts)
            h = max(p.y for p in pts) - min(p.y for p in pts)
            cx = (max(p.x for p in pts) + min(p.x for p in pts)) / 2
            cy = (max(p.y for p in pts) + min(p.y for p in pts)) / 2
            camera.location = camera.matrix_world @ Vector((cx, cy, 0))
            cam.ortho_scale = max(w, h * size[0] / size[1]) * 1.12
            scene.render.filepath = os.path.join(folder, '%s_%s.png' % (model.name, name))
            bpy.ops.render.render(write_still=True)
        for o in hulls + extra:
            bpy.data.objects.remove(o, do_unlink=True)
        for o in collection.objects:
            o.hide_render = False
    for model, c in built:
        c.hide_render = False
    for o in temporary:
        bpy.data.objects.remove(o, do_unlink=True)


def chain(bpy, meshes, collection, count=40, start=0.16, end=1.16, radius=0.088):
    """The greatsword's teeth in their resting places, as EwChainBlade lays them."""
    from mathutils import Matrix, Vector
    from inkbound import to_blender
    tooth = next(o for o in meshes if o.name.endswith('_Tooth'))
    mark = next(o for o in meshes if o.name.endswith('_ToothMark'))
    straight, arc = end - start, math.pi * radius
    loop = 2 * straight + 2 * arc
    made = []
    for t in range(count):
        d = loop * t / count
        if d < straight:
            p, tan, out = (0, radius, start + d), (0, 0, 1), (0, 1, 0)
        elif d < straight + arc:
            a = (d - straight) / radius
            p, tan, out = (0, radius * math.cos(a), end + radius * math.sin(a)), (0, -math.sin(a), math.cos(a)), (0, math.cos(a), math.sin(a))
        elif d < 2 * straight + arc:
            p, tan, out = (0, -radius, end - (d - straight - arc)), (0, 0, -1), (0, -1, 0)
        else:
            a = math.pi + (d - 2 * straight - arc) / radius
            p, tan, out = (0, radius * math.cos(a), start + radius * math.sin(a)), (0, -math.sin(a), math.cos(a)), (0, math.cos(a), math.sin(a))
        # in the tooth's own axes Unity's z is the tangent and y points out
        right = Vector(out).cross(Vector(tan))
        cols = [Vector(to_blender(v)) for v in (right, out, tan)]
        # a Blender vector b is Unity's (-b.x, b.z, -b.y)
        basis = Matrix((-cols[0], -cols[2], cols[1])).transposed()
        o = bpy.data.objects.new('ChainTooth', (mark if t % 4 == 0 else tooth).data)
        o.matrix_world = Matrix.Translation(to_blender(p)) @ basis.to_4x4()
        collection.objects.link(o)
        made.append(o)
    return made
