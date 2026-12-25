"""
Giant overhanging desert mesa (original procedural formation).
Blender 4.x / 5.x: Scripting workspace > Open > Run Script. 1 unit = 1 metre.
Running it again replaces the previous result.
"""
import math

import bmesh
import bpy
from mathutils import Vector, noise

# ---------------------------------------------------------------- settings
SEED = 7
SCALE = 1.0          # overall size; 1.0 is about 400 m wide
VOXEL = 1.8          # smaller = sharper and slower (try 3.0 for quick tests)
GAME_TRIS = 0        # e.g. 60000 to decimate for a game engine; 0 keeps full detail
ADD_STAGE = True     # camera, sun, sky and ground

COLLECTION = "MesaFormation"
OFFSET = Vector((SEED * 13.7, SEED * 7.3, SEED * 3.1))

# Silhouette along X: (x, bottom, widest rim, top, half depth)
PROFILE = [
    (-205,  34,  37,  40,   4),
    (-170,  16,  40,  72,  42),
    (-120,   6,  40,  98,  78),
    ( -70,  -4,  42, 112, 100),
    ( -25, -12,  42, 122, 112),
    (  15, -16,  42, 152, 116),   # first summit
    (  45, -14,  44, 126, 112),
    (  90,  -6,  46, 158, 100),   # second summit
    ( 130,   6,  48, 128,  82),
    ( 170,  20,  46,  92,  54),
    ( 205,  36,  42,  48,   5),
]


def smooth(a, b, v):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def fbm(p, scale, octaves=4):
    return noise.fractal(p / scale + OFFSET, 1.0, 2.0, octaves)


def profile_at(x):
    for a, b in zip(PROFILE, PROFILE[1:]):
        if a[0] <= x <= b[0]:
            t = (x - a[0]) / (b[0] - a[0])
            return [a[i] + (b[i] - a[i]) * t for i in range(1, 5)]
    return list(PROFILE[-1][1:])


def base_mesh():
    """Loft rounded cross-sections along X to get the silhouette."""
    bm = bmesh.new()
    stations, sides = 120, 64
    x0, x1 = PROFILE[0][0], PROFILE[-1][0]
    rings = []
    for i in range(stations + 1):
        x = x0 + (x1 - x0) * i / stations
        bottom, rim, top, depth = profile_at(x)
        ring = []
        for j in range(sides):
            a = math.tau * j / sides
            c, s = math.cos(a), math.sin(a)
            y = depth * math.copysign(abs(c) ** 0.7, c)
            if s >= 0:      # steep walls, broad crown
                z = rim + (top - rim) * s ** 0.62
            else:           # undercut belly
                z = rim - (rim - bottom) * abs(s) ** 0.75
            ring.append(bm.verts.new((x, y, z)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for j in range(sides):
            k = (j + 1) % sides
            bm.faces.new((a[j], b[j], b[k], a[k]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Mesa")
    bm.to_mesh(mesh)
    bm.free()
    return mesh


def apply_modifier(obj, mod):
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def sculpt(obj):
    """Push vertices along their normals to form cliffs, strata and cracks."""
    mesh = obj.data
    normals = [v.normal.copy() for v in mesh.vertices]
    cracks = []
    for v, n in zip(mesh.vertices, normals):
        p = v.co.copy()
        wall = 1.0 - min(1.0, abs(n.z))
        warp = Vector((fbm(p, 60), fbm(p + Vector((31, 0, 0)), 60), 0)) * 14
        q = p + warp

        d = fbm(p, 85, 5) * 11                                   # large masses

        # Tall buttresses and gullies: noise stretched vertically.
        ridge = 1.0 - abs(noise.noise(Vector((q.x / 27, q.y / 27, q.z / 170)) + OFFSET))
        d += (ridge ** 3 - 0.45) * 13 * wall

        # Deep, narrow vertical joints between blocks.
        cell = noise.voronoi(Vector((q.x / 38, q.y / 38, q.z / 110)) + OFFSET)[0]
        joint = 1.0 - smooth(0.0, 0.09, cell[1] - cell[0])
        d -= joint * 5.5 * (0.35 + 0.65 * wall)

        # Smaller broken blocks.
        small = noise.voronoi(Vector((q.x / 14, q.y / 14, q.z / 9)) + OFFSET)[0]
        chip = 1.0 - smooth(0.0, 0.12, small[1] - small[0])
        d -= chip * 1.0

        # Uneven sedimentary ledges.
        h = (p.z + fbm(p, 90) * 9) / 13.0
        layer = math.floor(h)
        hard = noise.noise(Vector((layer * 3.17, 0.5, 0.5)))
        edge = smooth(0.0, 0.16, h - layer) * (1.0 - smooth(0.7, 1.0, h - layer))
        d += (hard * 3.6 + edge * 2.2 - 1.4) * wall

        d += fbm(p, 9, 3) * 1.0                                   # grain
        v.co = p + n * d
        cracks.append(max(joint, chip * 0.45))
    mesh.update()
    return cracks


def paint(obj, cracks):
    """Vertex colours (linear RGB), so they survive FBX/glTF export."""
    mesh = obj.data
    attr = mesh.attributes.new("Col", "FLOAT_COLOR", "POINT")
    for i, v in enumerate(mesh.vertices):
        p, n = v.co, v.normal
        band = noise.noise(Vector((0.3, 0.7, (p.z + fbm(p, 120) * 8) / 8.0)))
        col = mix((0.20, 0.095, 0.040), (0.46, 0.27, 0.12), smooth(-0.5, 0.5, band))
        col = mix(col, (0.55, 0.36, 0.17), smooth(0.2, 0.6, fbm(p, 55)) * 0.6)

        # Dark streaks running down the cliffs.
        streak = fbm(Vector((p.x, p.y, p.z * 0.08)), 13)
        col = mix(col, (0.085, 0.045, 0.025), smooth(0.15, 0.7, streak) * (1 - abs(n.z)) * 0.7)

        # Red-orange weathered caps on the two summits.
        near = max(1 - abs(p.x - 15) / 75, 1 - abs(p.x - 92) / 70, 0)
        cap = smooth(104, 122, p.z + fbm(p, 28) * 20 + near * 10) * smooth(0.0, 0.25, near)
        col = mix(col, (0.72, 0.13, 0.015), cap)

        # Shadowed, darker belly.
        belly = max(smooth(0.05, -0.55, n.z), smooth(34, 6, p.z))
        col = mix(col, (0.045, 0.028, 0.022), belly * 0.85)
        col = mix(col, (0.035, 0.018, 0.012), cracks[i] * 0.65)
        attr.data[i].color = (*col, 1.0)


def rock_material():
    mat = bpy.data.materials.new("Mesa_Rock")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.92

    colour = nt.nodes.new("ShaderNodeAttribute")
    colour.attribute_name = "Col"
    nt.links.new(colour.outputs["Color"], bsdf.inputs["Base Color"])

    coords = nt.nodes.new("ShaderNodeNewGeometry")
    stretch = nt.nodes.new("ShaderNodeMapping")
    stretch.inputs["Scale"].default_value = (0.12, 0.12, 0.45)   # thin strata
    grain = nt.nodes.new("ShaderNodeTexNoise")
    grain.inputs["Scale"].default_value = 1.0
    grain.inputs["Detail"].default_value = 9.0
    grain.inputs["Roughness"].default_value = 0.65
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.7
    bump.inputs["Distance"].default_value = 2.5
    nt.links.new(coords.outputs["Position"], stretch.inputs["Vector"])
    nt.links.new(stretch.outputs["Vector"], grain.inputs["Vector"])
    nt.links.new(grain.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def fresh_collection():
    old = bpy.data.collections.get(COLLECTION)
    if old:
        for o in list(old.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(old)
    col = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(col)
    return col


def add_stage(col):
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("MesaCamera")
    cam_data.lens = 70
    cam_data.clip_end = 10000
    cam = bpy.data.objects.new("MesaCamera", cam_data)
    cam.location = Vector((60, -1040, 10)) * SCALE
    target = Vector((0, 0, 70)) * SCALE
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    col.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 1600, 600

    sun_data = bpy.data.lights.new("MesaSun", "SUN")
    sun_data.energy = 4.5
    sun_data.color = (1.0, 0.82, 0.62)
    sun_data.angle = math.radians(2)
    sun = bpy.data.objects.new("MesaSun", sun_data)
    sun.rotation_euler = (math.radians(52), 0, math.radians(-42))
    col.objects.link(sun)

    world = bpy.data.worlds.new("MesaSky")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.30, 0.31, 0.31, 1)
    bg.inputs["Strength"].default_value = 0.9
    scene.world = world

    ground = bpy.data.meshes.new("MesaGround")
    s, z = 4000 * SCALE, -110 * SCALE
    ground.from_pydata([(-s, -s, z), (s, -s, z), (s, s, z), (-s, s, z)], [], [(0, 1, 2, 3)])
    sand = bpy.data.materials.new("Mesa_Sand")
    sand.use_nodes = True
    sand.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.10, 0.06, 1)
    ground.materials.append(sand)
    col.objects.link(bpy.data.objects.new("MesaGround", ground))


def build():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    col = fresh_collection()
    obj = bpy.data.objects.new("Mesa", base_mesh())
    col.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)

    remesh = obj.modifiers.new("Remesh", "REMESH")
    remesh.mode = "VOXEL"
    remesh.voxel_size = VOXEL
    apply_modifier(obj, remesh)

    paint(obj, sculpt(obj))
    obj.data.materials.clear()
    obj.data.materials.append(rock_material())

    if GAME_TRIS:
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        dec = obj.modifiers.new("Decimate", "DECIMATE")
        dec.ratio = min(1.0, GAME_TRIS / tris)
        apply_modifier(obj, dec)

    obj.scale = (SCALE,) * 3
    if ADD_STAGE:
        add_stage(col)
    print(f"Mesa built: {len(obj.data.vertices):,} vertices")
    return obj


build()
