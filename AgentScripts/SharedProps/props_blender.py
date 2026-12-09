"""Builds the shared low-poly props and exports them as FBX for Unity (metres, Y up, scale 1).
Run with the bpy module: python props_blender.py <outdir>"""
import bpy, bmesh, math, sys, os, random
from mathutils import Vector, Matrix

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    return m

def box(name, size, loc, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    o.data.materials.append(mat); return o

def cyl(name, r, h, loc, mat, verts=8, r2=None, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r if r2 is None else r2, depth=h, location=loc, rotation=rot)
    o = bpy.context.object; o.name = name; o.data.materials.append(mat); return o

def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.object; o.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.shade_flat()
    return o

def export(name):
    path = os.path.join(OUT, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=False, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                             add_leaf_bones=False, bake_anim=False)
    print('exported', path)

# ---------------------------------------------------------------- lantern post (2.4 m)
reset()
iron = material('Lantern Iron', (0.12, 0.11, 0.1)); wood = material('Lantern Wood', (0.35, 0.22, 0.12)); glass = material('Lantern Glass', (1, 0.75, 0.35))
parts = [
    box('post', (0.16, 0.16, 2.2), (0, 0, 1.1), wood),
    box('foot', (0.34, 0.34, 0.12), (0, 0, 0.06), wood),
    box('arm', (0.62, 0.08, 0.08), (0.27, 0, 2.1), wood),
    box('brace', (0.36, 0.06, 0.06), (0.14, 0, 1.92), wood, rot=(0, math.radians(-40), 0)),
    cyl('hook', 0.015, 0.14, (0.5, 0, 2.0), iron, verts=6),
]
# hanging lantern centred at (0.5, 0, 1.68)
cx, cz = 0.5, 1.68
parts.append(box('base', (0.26, 0.26, 0.04), (cx, 0, cz - 0.17), iron))
parts.append(box('glass', (0.2, 0.2, 0.28), (cx, 0, cz), glass))
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(box('bar', (0.025, 0.025, 0.32), (cx + sx * 0.11, sy * 0.11, cz), iron))
parts.append(cyl('cap', 0.19, 0.12, (cx, 0, cz + 0.2), iron, verts=4, r2=0.03, rot=(0, 0, math.radians(45))))
parts.append(cyl('ring', 0.03, 0.05, (cx, 0, cz + 0.28), iron, verts=6))
join(parts, 'SharedLanternPost')
export('SharedLanternPost')

# ---------------------------------------------------------------- hanging lantern only (for beams, docks)
reset()
iron = material('Lantern Iron', (0.12, 0.11, 0.1)); glass = material('Lantern Glass', (1, 0.75, 0.35))
parts = [box('base', (0.26, 0.26, 0.04), (0, 0, 0.0), iron), box('glass', (0.2, 0.2, 0.28), (0, 0, 0.17), glass)]
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(box('bar', (0.025, 0.025, 0.32), (sx * 0.11, sy * 0.11, 0.17), iron))
parts.append(cyl('cap', 0.19, 0.12, (0, 0, 0.37), iron, verts=4, r2=0.03, rot=(0, 0, math.radians(45))))
parts.append(cyl('ring', 0.03, 0.05, (0, 0, 0.45), iron, verts=6))
join(parts, 'SharedLantern')
export('SharedLantern')

# ---------------------------------------------------------------- reeds clump (about 1.3 m)
reset()
green = material('Reed Green', (0.32, 0.45, 0.18)); brown = material('Cattail Brown', (0.33, 0.2, 0.1))
random.seed(3)
parts = []
for k in range(11):
    a = random.uniform(0, math.tau); r = random.uniform(0, 0.28)
    x, y = r * math.cos(a), r * math.sin(a)
    h = random.uniform(0.8, 1.4)
    lean = (random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15))
    bm = bmesh.new()
    w = 0.035
    v0 = bm.verts.new((x - w, y, 0)); v1 = bm.verts.new((x + w, y, 0))
    v2 = bm.verts.new((x + lean[0] + w * 0.4, y + lean[1], h * 0.6)); v3 = bm.verts.new((x + lean[0] - w * 0.4, y + lean[1], h * 0.6))
    v4 = bm.verts.new((x + lean[0] * 1.8, y + lean[1] * 1.8, h))
    bm.faces.new((v0, v1, v2, v3)); bm.faces.new((v3, v2, v4))
    me = bpy.data.meshes.new('blade'); bm.to_mesh(me)
    # double sided: duplicate faces flipped
    bm2 = bmesh.new(); bm2.from_mesh(me)
    flipped = bmesh.ops.duplicate(bm2, geom=list(bm2.faces))['geom']
    bmesh.ops.reverse_faces(bm2, faces=[f for f in flipped if isinstance(f, bmesh.types.BMFace)])
    bm2.to_mesh(me)
    o = bpy.data.objects.new('blade', me); bpy.context.collection.objects.link(o)
    o.rotation_euler = (0, 0, random.uniform(0, math.pi)); o.data.materials.append(green)
    parts.append(o)
    if k % 3 == 0:
        sh = h * 1.05
        parts.append(cyl('stem', 0.008, sh, (x * 0.6, y * 0.6, sh / 2), green, verts=5))
        parts.append(cyl('cattail', 0.03, 0.16, (x * 0.6, y * 0.6, sh * 0.88), brown, verts=6))
join(parts, 'SharedReeds')
export('SharedReeds')

# ---------------------------------------------------------------- lily pads (three pads, one flower)
reset()
pad = material('Lily Pad Green', (0.25, 0.42, 0.16)); petal = material('Lily Petal', (0.95, 0.85, 0.9)); core = material('Lily Core', (0.95, 0.8, 0.2))
parts = []
for (x, y, r, rot) in [(0, 0, 0.34, 0.3), (0.55, 0.25, 0.26, 2.0), (0.2, -0.5, 0.22, 4.1)]:
    bm = bmesh.new(); n = 16; notch = 0.5
    c = bm.verts.new((x, y, 0.01))
    ring = []
    for i in range(n + 1):
        a = rot + notch / 2 + (math.tau - notch) * i / n
        ring.append(bm.verts.new((x + r * math.cos(a), y + r * math.sin(a), 0.0)))
    for i in range(n):
        bm.faces.new((c, ring[i], ring[i + 1]))
    me = bpy.data.meshes.new('pad'); bm.to_mesh(me)
    o = bpy.data.objects.new('pad', me); bpy.context.collection.objects.link(o); o.data.materials.append(pad); parts.append(o)
for i in range(6):
    a = i * math.tau / 6
    parts.append(box('petal', (0.12, 0.05, 0.03), (0.06 * math.cos(a), 0.06 * math.sin(a), 0.05), petal, rot=(0, math.radians(-30), a)))
parts.append(cyl('core', 0.03, 0.05, (0, 0, 0.07), core, verts=6))
join(parts, 'SharedLilyPads')
export('SharedLilyPads')

# ---------------------------------------------------------------- rowboat (3.2 m)
reset()
plank = material('Boat Wood', (0.45, 0.28, 0.15)); dark = material('Boat Trim', (0.25, 0.15, 0.08))
L, W, D = 3.2, 1.1, 0.45
bm = bmesh.new()
sections = 9
rings = []
for i in range(sections):
    t = i / (sections - 1)
    y = (t - 0.5) * L
    width = W / 2 * math.sin(math.pi * (0.08 + 0.84 * t)) ** 0.7
    depth = D * (0.55 + 0.45 * math.sin(math.pi * t))
    rise = 0.12 * (abs(t - 0.5) * 2) ** 2
    ring = [bm.verts.new((-width, y, D + rise)), bm.verts.new((-width * 0.75, y, D * 0.35 + rise * 0.5)),
            bm.verts.new((0, y, D - depth)), bm.verts.new((width * 0.75, y, D * 0.35 + rise * 0.5)),
            bm.verts.new((width, y, D + rise))]
    rings.append(ring)
for i in range(sections - 1):
    for k in range(4):
        bm.faces.new((rings[i][k], rings[i][k + 1], rings[i + 1][k + 1], rings[i + 1][k]))
# make the hull double sided (inside visible)
geom = bmesh.ops.duplicate(bm, geom=list(bm.faces))['geom']
bmesh.ops.reverse_faces(bm, faces=[f for f in geom if isinstance(f, bmesh.types.BMFace)])
bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces][:len(bm.faces) // 2])
me = bpy.data.meshes.new('hull'); bm.to_mesh(me)
hull = bpy.data.objects.new('hull', me); bpy.context.collection.objects.link(hull); hull.data.materials.append(plank)
parts = [hull,
         box('seat', (W * 0.8, 0.22, 0.05), (0, -0.55, D * 0.75), dark),
         box('seat', (W * 0.85, 0.22, 0.05), (0, 0.45, D * 0.75), dark)]
for side in (-1, 1):
    oar = box('oar', (0.05, 2.2, 0.05), (side * 0.55, 0.05, D * 0.95), plank, rot=(0, 0, side * math.radians(12)))
    blade = box('blade', (0.18, 0.45, 0.02), (side * 0.55 + side * math.sin(math.radians(12)) * -1.1, 0.05 - 1.15, D * 0.95), plank, rot=(0, 0, side * math.radians(12)))
    parts += [oar, blade]
join(parts, 'SharedRowboat')
export('SharedRowboat')
