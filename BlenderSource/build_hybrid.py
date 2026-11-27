# -*- coding: utf-8 -*-
"""
混合方案：保留 AI 生成的身体/服装，替换成手工多层包菜头
输出：FBX（带贴图）+ 正/背/侧预览
"""
import bpy
import bmesh
import math
import os
import random
import numpy as np
from mathutils import Vector, Matrix

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
GLB = os.path.join(PROJECT, "BlenderSource", "AI", "trellis_bokchoy.glb")
OUT_FBX = os.path.join(PROJECT, "Assets", "Models", "Characters", "BokChoyOfficer_Hybrid.fbx")
OUT_BLEND = os.path.join(PROJECT, "BlenderSource", "BokChoyOfficer_Hybrid.blend")
COAT_TEX = os.path.join(PROJECT, "BlenderSource", "AI", "bokchoy_coat_olive.png")

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ---------------------------------------------------------------- 导入 AI 模型
bpy.ops.import_scene.gltf(filepath=GLB)
body = next(o for o in bpy.data.objects if o.type == 'MESH')

bpy.context.view_layer.objects.active = body
body.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

bb = [body.matrix_world @ Vector(c) for c in body.bound_box]
mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
size = mx - mn
s = 1.78 / size.z
body.scale = (s, s, s)
bpy.ops.object.transform_apply(scale=True)

bb = [body.matrix_world @ Vector(c) for c in body.bound_box]
mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
center_xy = ((mn.x + mx.x) / 2, (mn.y + mx.y) / 2)
body.location.x -= center_xy[0]
body.location.y -= center_xy[1]
body.location.z -= mn.z
bpy.ops.object.transform_apply(location=True)

# ---------------------------------------------------------------- 删除原来头部（保留脖子以下）
CUT_Z = 1.40
me = body.data
bm = bmesh.new()
bm.from_mesh(me)
doomed = [v for v in bm.verts if v.co.z > CUT_Z]
bmesh.ops.delete(bm, geom=doomed, context='VERTS')
bm.to_mesh(me)
bm.free()
print("BODY KEPT: %d verts %d faces" % (len(me.vertices), len(me.polygons)))

# ---------------------------------------------------------------- 材质
def mat(name, color, rough=0.85):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*color, 1.0)
    b.inputs["Roughness"].default_value = rough
    return m

M_LEAF      = mat("M_Hybrid_Leaf",      (0.028, 0.072, 0.014))
M_LEAF_LIGHT = mat("M_Hybrid_LeafLight", (0.075, 0.165, 0.040))
M_LEAF_DARK = mat("M_Hybrid_LeafDark",  (0.016, 0.042, 0.008))
M_SKIN      = mat("M_Hybrid_Skin",      (0.100, 0.060, 0.030))
M_COAT_DARK = mat("M_Hybrid_CoatDark",  (0.100, 0.055, 0.014))
M_VEST      = mat("M_Hybrid_Vest",      (0.012, 0.010, 0.008))
M_TIE       = mat("M_Hybrid_Tie",       (0.075, 0.085, 0.068))

def panel(name, pts_xz, y, thickness, m):
    me2 = bpy.data.meshes.new(name)
    me2.from_pydata([(x, y, z) for (x, z) in pts_xz], [], [(0, 1, 2, 3)])
    me2.validate()
    bm2 = bmesh.new()
    bm2.from_mesh(me2)
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
    bm2.to_mesh(me2)
    bm2.free()
    ob = bpy.data.objects.new(name, me2)
    scene.collection.objects.link(ob)
    ob.data.materials.append(m)
    md = ob.modifiers.new("Solidify", 'SOLIDIFY')
    md.thickness = thickness
    md.offset = 0.0
    return ob

def ico(name, center, radius, scale, m, subdiv=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=center)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.data.materials.append(m)
    return o

def cone_between(name, p0, p1, r0, r1, m, verts=8):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r0, radius2=r1,
                                    depth=d.length, location=(p0 + p1) / 2)
    o = bpy.context.active_object
    o.name = name
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    o.data.materials.append(m)
    return o

def shell_leaf(name, center, radius, lon_deg, half_w_deg, phi0_deg, phi1_deg,
               bump0, bump1, thickness, m, sx, sy, sz, nu=5, nv=4):
    """球面包菜叶：沿椭球面从顶部向下包裹，末端外翻。"""
    rows = []
    for j in range(nv + 1):
        t = j / nv
        phi = math.radians(phi0_deg + (phi1_deg - phi0_deg) * t)
        hw = math.radians(half_w_deg) * (0.92 + 0.08 * t)
        base_rr = radius + bump0 + (bump1 - bump0) * (t ** 1.3)
        row = []
        for i in range(nu + 1):
            u = i / nu
            edge = abs(2.0 * u - 1.0)
            rr = base_rr + 0.003 * (1.0 - edge) + 0.006 * (edge ** 2)
            th = math.radians(lon_deg) + hw * (2.0 * u - 1.0)
            row.append((
                center.x + rr * sx * math.sin(phi) * math.cos(th),
                center.y + rr * sy * math.sin(phi) * math.sin(th),
                center.z + rr * sz * math.cos(phi),
            ))
        rows.append(row)

    verts = [v for row in rows for v in row]
    faces = []
    for j in range(nv):
        for i in range(nu):
            a = j * (nu + 1) + i
            faces.append((a, a + 1, a + nu + 2, a + nu + 1))

    me2 = bpy.data.meshes.new(name)
    me2.from_pydata(verts, [], faces)
    me2.validate()
    bm2 = bmesh.new()
    bm2.from_mesh(me2)
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
    bm2.to_mesh(me2)
    bm2.free()
    ob = bpy.data.objects.new(name, me2)
    scene.collection.objects.link(ob)
    ob.data.materials.append(m)
    ob.data.materials.append(M_LEAF_DARK)
    md = ob.modifiers.new("Solidify", 'SOLIDIFY')
    md.thickness = thickness
    md.offset = 0.0
    md.material_offset = 1
    return ob

head_parts = []
head_parts.append(cone_between("CHR_H_Neck", (0, 0, 1.42), (0, 0, 1.52), 0.055, 0.055, M_SKIN))
collar = cone_between("CHR_H_Collar", (0, 0, 1.35), (0, 0, 1.545), 0.155, 0.112, M_COAT_DARK)
collar.scale = (1.0, 1.28, 1.0)
head_parts.append(collar)

HEAD_C = Vector((0.0, 0.0, 1.660))
HEAD_R = 0.145
HS = (1.00, 0.96, 0.88)
core = ico("CHR_H_Core", HEAD_C, HEAD_R, HS, M_LEAF, subdiv=2)
core.data.materials.append(M_LEAF_LIGHT)
core.data.materials.append(M_LEAF_DARK)
rng = random.Random(11)
for f in core.data.polygons:
    f.material_index = rng.choices((0, 1, 2), weights=(6, 3, 2))[0]
head_parts.append(core)

head_parts.append(ico("CHR_H_Tip", (0.0, 0.0, 1.788), 0.038, (1.0, 0.95, 0.85), M_LEAF_LIGHT))

# (片数, 经度偏移, 半宽, phi0, phi1, 内鼓, 外鼓, 厚度, 材质)
leaf_layers = ()
for li, (cnt, off, hw, p0, p1, b0, b1, thk, m) in enumerate(leaf_layers):
    for i in range(cnt):
        lon = off + 360.0 / cnt * i
        head_parts.append(shell_leaf("CHR_H_LF_%d_%d" % (li, i), HEAD_C, HEAD_R,
                                     lon, hw, p0, p1, b0, b1, thk, m, *HS,
                                     nu=8, nv=5))

# 胸口覆盖：干净的 V 形马甲 + 领带（盖住 AI 原来的灰色领口）
head_parts.append(panel("CHR_H_Vest", [(-0.128, 1.44), (0.128, 1.44), (0.052, 1.05), (-0.052, 1.05)],
                        -0.135, 0.022, M_VEST))
head_parts.append(panel("CHR_H_Tie", [(-0.022, 1.40), (0.022, 1.40), (0.020, 1.13), (-0.020, 1.13)],
                        -0.152, 0.014, M_TIE))
head_parts.append(panel("CHR_H_TieKnot", [(-0.042, 1.52), (0.042, 1.52), (0.030, 1.36), (-0.030, 1.36)],
                        -0.178, 0.020, M_TIE))

# 平直着色
for o in head_parts:
    for f in o.data.polygons:
        f.use_smooth = False

# ---------------------------------------------------------------- 合并成单一对象
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True)
for o in head_parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
body.name = "CHR_BokChoy_Hybrid"
print("MERGED: %d verts %d faces, materials=%d" %
      (len(body.data.vertices), len(body.data.polygons), len(body.data.materials)))

# ---------------------------------------------------------------- 风衣重上色（红棕 -> 橄榄棕）
def recolor_coat():
    img = bpy.data.images.get("Image_0")
    if img is None:
        print("COAT: Image_0 not found")
        return
    w, h = img.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    px = buf.reshape(-1, 4).copy()
    r, g, b = px[:, 0], px[:, 1], px[:, 2]
    # 贴图是 sRGB 直存的烘焙图：红棕色满足 R>G>B 且比例明显
    mask = (r > g * 1.45) & (g > b * 1.45) & (r > 0.10) & (r < 0.90)
    lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
    t = np.clip((lum - 0.02) / 0.30, 0.0, 1.0) ** 0.9
    px[mask, 0] = 0.085 + (0.400 - 0.085) * t[mask]
    px[mask, 1] = 0.068 + (0.330 - 0.068) * t[mask]
    px[mask, 2] = 0.038 + (0.190 - 0.038) * t[mask]

    new = bpy.data.images.new("BokChoyCoat", w, h, alpha=True)
    new.colorspace_settings.name = 'sRGB'
    new.pixels.foreach_set(px.reshape(-1))
    new.filepath_raw = COAT_TEX
    new.file_format = 'PNG'
    new.save()
    new.pack()

    for m in bpy.data.materials:
        if not m.node_tree:
            continue
        for nd in m.node_tree.nodes:
            if nd.type == 'TEX_IMAGE' and nd.image == img:
                nd.image = new
    print("COAT RECOLOR: %d px (%.1f%%) -> %s" % (int(mask.sum()), 100.0 * mask.sum() / (w * h), COAT_TEX))

recolor_coat()

# ---------------------------------------------------------------- 预览渲染
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 24
scene.cycles.use_denoising = False
scene.render.resolution_x = 620
scene.render.resolution_y = 880
scene.render.image_settings.file_format = 'PNG'

world = bpy.data.worlds.new("HW")
world.use_nodes = True
bgn = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
bgn.inputs[0].default_value = (0.13, 0.13, 0.14, 1)
bgn.inputs[1].default_value = 0.8
scene.world = world
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0.0

def area(name, loc, energy, light_size=3.0):
    ld = bpy.data.lights.new(name, 'AREA')
    ld.energy = energy
    ld.size = light_size
    ob = bpy.data.objects.new(name, ld)
    scene.collection.objects.link(ob)
    ob.location = loc
    d = Vector((0, 0, 1.1)) - Vector(loc)
    ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

area("Key", (2.4, -2.8, 2.8), 300)
area("Fill", (-2.6, -2.0, 1.6), 100)
area("Rim", (0.0, 3.0, 2.4), 160)

cam_data = bpy.data.cameras.new("HC")
cam_data.type = 'ORTHO'
cam_data.ortho_scale = 2.05
cam = bpy.data.objects.new("HC", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

def render(path, loc, rot):
    cam.location = loc
    cam.rotation_euler = (math.radians(90), 0, math.radians(rot))
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED:", path)

render(os.path.join(PROJECT, "BlenderSource", "preview_hybrid_front.png"), (0, -5, 0.92), 0)
render(os.path.join(PROJECT, "BlenderSource", "preview_hybrid_back.png"), (0, 5, 0.92), 180)
render(os.path.join(PROJECT, "BlenderSource", "preview_hybrid_side.png"), (5, 0, 0.92), 90)

bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=False,
    object_types={'MESH', 'EMPTY'},
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_NONE',
    axis_forward='-Z',
    axis_up='Y',
    use_mesh_modifiers=True,
    mesh_smooth_type='FACE',
    bake_anim=False,
    add_leaf_bones=False,
    path_mode='COPY',
    embed_textures=True,
)
print("EXPORTED:", OUT_FBX, os.path.getsize(OUT_FBX))
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
print("SAVED:", OUT_BLEND)
print("ALL DONE")
