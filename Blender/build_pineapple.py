# -*- coding: utf-8 -*-
"""
生成"菠萝主持人"——复用菠菜警官的身体，只替换头部
风格严格对齐原角色：低多边形、哑光、无五官、写实人身比例
"""
import bpy
import os
import math
import numpy as np
from mathutils import Vector

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
SRC_FBX = os.path.join(PROJECT, "Assets", "Models", "Characters", "BokChoyOfficer_Game.fbx")
OUT_FBX = os.path.join(PROJECT, "Assets", "素材文件夹", "菠萝主持人", "PineappleHost.fbx")
TEX_PNG = os.path.join(PROJECT, "Assets", "素材文件夹", "菠萝主持人", "textures", "Pineapple_Diffuse.png")
PREVIEW = os.path.join(PROJECT, "Blender", "pineapple_preview.png")
PREVIEW2 = os.path.join(PROJECT, "Blender", "pineapple_preview_side.png")
BLEND = os.path.join(PROJECT, "Blender", "PineappleHost.blend")

os.makedirs(os.path.dirname(TEX_PNG), exist_ok=True)

# ---------- 导入原角色 ----------
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC_FBX)
bpy.context.view_layer.update()

body = bpy.data.objects.get("Body")
head_old = bpy.data.objects.get("Head")
rig = bpy.data.objects.get("Rig")
assert body is not None, "找不到 Body"

# 移除骨骼修改器（不 apply，避免绑定变换被重复计算导致网格炸开），保留原始站立姿态
# 注意：解绑父级时会丢失父级变换，必须先记录世界矩阵再还原
body_mw = body.matrix_world.copy()
for m in list(body.modifiers):
    if m.type == 'ARMATURE':
        body.modifiers.remove(m)
body.parent = None
body.matrix_world = body_mw

# ---------- 深色西装配色（按几何分布识别出的槽位）----------
def set_color(mat, rgb):
    if mat is None:
        return
    mat.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
    if mat.use_nodes:
        b = mat.node_tree.nodes.get("Principled BSDF")
        if b:
            b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)


PALETTE = {
    0: (0.020, 0.020, 0.022),   # 手套 + 鞋 -> 近黑
    1: (0.020, 0.022, 0.030),   # 内层 -> 深色
    2: (0.020, 0.024, 0.042),   # 外套 -> 深藏青西装
    3: (0.900, 0.900, 0.900),   # 衬衫领 -> 白
    4: (0.026, 0.028, 0.040),   # 马甲 -> 略浅藏青
    5: (0.020, 0.022, 0.032),   # 裤子 -> 深藏青
}
for i, rgb in PALETTE.items():
    if i < len(body.data.materials):
        set_color(body.data.materials[i], rgb)

if head_old:
    bpy.data.objects.remove(head_old, do_unlink=True)
if rig:
    bpy.data.objects.remove(rig, do_unlink=True)

# ---------- 菠萝皮贴图 ----------
W = H = 1024
u = np.linspace(0.0, 1.0, W, endpoint=False)
v = np.linspace(0.0, 1.0, H, endpoint=False)
U, V = np.meshgrid(u, v)

freq = 6.0
d1 = np.abs(((U + V) * freq) % 1.0 - 0.5)
d2 = np.abs(((U - V) * freq) % 1.0 - 0.5)
line = np.maximum(d1, d2)                          # 取最大值才是"离最近网格线"的距离
edge = np.clip((line - 0.44) / 0.05, 0.0, 1.0)

# 每个菱形格中心稍微提亮，模拟果眼
cell = np.clip(1.0 - np.minimum(d1, d2) * 6.0, 0.0, 1.0)
grad = 0.95 + 0.06 * (1.0 - V)

base = np.stack([0.86 * grad, 0.60 * grad, 0.15 * grad], axis=-1)
dark = np.array([0.30, 0.18, 0.05])
col = base * (1.0 - edge[..., None] * 0.9) + dark * edge[..., None] * 0.9
col = col * (1.0 - cell[..., None] * 0.10) + base * cell[..., None] * 0.10

rng = np.random.default_rng(11)
spots = rng.random((H, W))
spot = (spots > 0.995).astype(np.float32)
col = col * (1.0 - spot[..., None] * 0.35)

rgba = np.concatenate([col, np.ones((H, W, 1))], axis=-1).astype(np.float32)[::-1, :, :]
img = bpy.data.images.new("Pineapple_Diffuse", width=W, height=H, alpha=True)
img.pixels.foreach_set(rgba.ravel())
img.filepath_raw = TEX_PNG
img.file_format = 'PNG'
img.save()
img.pack()

mat_body = bpy.data.materials.new("M_PineappleBody")
mat_body.use_nodes = True
nt = mat_body.node_tree
bsdf = nt.nodes.get("Principled BSDF")
tex = nt.nodes.new("ShaderNodeTexImage")
tex.image = img
tex.location = (-340, 180)
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.72
bsdf.inputs["Specular IOR Level"].default_value = 0.25 if "Specular IOR Level" in bsdf.inputs else 0.25
mat_body.diffuse_color = (0.86, 0.60, 0.15, 1.0)

mat_leaf = bpy.data.materials.new("M_PineappleLeaf")
mat_leaf.use_nodes = True
lb = mat_leaf.node_tree.nodes.get("Principled BSDF")
lb.inputs["Base Color"].default_value = (0.20, 0.36, 0.10, 1.0)
lb.inputs["Roughness"].default_value = 0.75
mat_leaf.diffuse_color = (0.20, 0.36, 0.10, 1.0)

# ---------- 菠萝头（椭圆 + 顶部收窄）----------
HEAD_CENTER = Vector((-0.010, 0.020, 1.645))
RX, RY, RZ = 0.174, 0.144, 0.215
bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=24, radius=1.0,
                                     location=HEAD_CENTER)
pine = bpy.context.object
pine.name = "PineappleHead"
mesh = pine.data
for v in mesh.vertices:
    x = v.co.x * RX
    y = v.co.y * RY
    z = v.co.z * RZ
    t = z / RZ                      # -1..1
    s = 1.0 - 0.42 * t * t if t > 0 else 1.0 - 0.10 * t * t
    v.co = Vector((x * s, y * s, z))
bpy.ops.object.shade_smooth()
pine.data.materials.append(mat_body)

# 手动球面 UV，保证菱形纹密度可控
uvl = mesh.uv_layers[0] if len(mesh.uv_layers) else mesh.uv_layers.new(name="UVMap")
for poly in mesh.polygons:
    for li in poly.loop_indices:
        co = mesh.vertices[mesh.loops[li].vertex_index].co
        nx, ny, nz = co.x / RX, co.y / RY, co.z / RZ
        u = 0.5 + math.atan2(ny, nx) / (2 * math.pi)
        vv = 0.5 + math.asin(max(-1.0, min(1.0, nz))) / math.pi
        uvl.data[li].uv = (u * 3.0, vv * 1.3)

# ---------- 冠叶 ----------
leaves = []
top_z = HEAD_CENTER.z + 0.175
for i in range(9):
    ang = (2 * math.pi / 9) * i
    rad = 0.055 if i % 2 == 0 else 0.020
    tilt = math.radians(26 if i % 2 == 0 else 12)
    bpy.ops.mesh.primitive_cone_add(
        vertices=6, radius1=0.040, radius2=0.0, depth=0.26,
        location=(HEAD_CENTER.x + math.cos(ang) * rad,
                  HEAD_CENTER.y + math.sin(ang) * rad,
                  top_z + 0.09),
        rotation=(math.cos(ang + math.pi / 2) * tilt,
                  math.sin(ang) * tilt,
                  ang),
    )
    lf = bpy.context.object
    lf.name = "Crown_%d" % i
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    lf.data.materials.append(mat_leaf)
    leaves.append(lf)

# 合并叶子到头部
bpy.ops.object.select_all(action='DESELECT')
for lf in leaves:
    lf.select_set(True)
pine.select_set(True)
bpy.context.view_layer.objects.active = pine
bpy.ops.object.join()
pine.name = "Head"

# ---------- 层级 ----------
root = bpy.data.objects.new("PineappleHost", None)
bpy.context.collection.objects.link(root)
body.parent = root
pine.parent = root

# ---------- 诊断输出 ----------
for o in bpy.context.scene.objects:
    if o.type != 'MESH':
        print("DBG %s type=%s" % (o.name, o.type))
        continue
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        for i in range(3):
            mins[i] = min(mins[i], w[i])
            maxs[i] = max(maxs[i], w[i])
    print("DBG MESH %s verts=%d min=(%.2f,%.2f,%.2f) max=(%.2f,%.2f,%.2f) scale=(%.2f,%.2f,%.2f) mats=%s" % (
        o.name, len(o.data.vertices), mins.x, mins.y, mins.z, maxs.x, maxs.y, maxs.z,
        o.scale.x, o.scale.y, o.scale.z,
        [m.name if m else "None" for m in o.data.materials]))

# ---------- 灯光 / 相机 / 预览 ----------
bpy.ops.object.light_add(type='AREA', location=(3.0, -3.5, 2.6))
key = bpy.context.object
key.data.energy = 500
key.data.size = 4.0
key.rotation_euler = (math.radians(58), 0, math.radians(40))

bpy.ops.object.light_add(type='AREA', location=(-3.2, -2.4, 1.8))
fill = bpy.context.object
fill.data.energy = 180
fill.data.size = 5.0
fill.rotation_euler = (math.radians(75), 0, math.radians(-52))

bpy.ops.object.light_add(type='AREA', location=(0, 3.2, 2.8))
rim = bpy.context.object
rim.data.energy = 220
rim.data.size = 4.0
rim.rotation_euler = (math.radians(-60), 0, 0)

scene = bpy.context.scene
scene.render.resolution_x = 720
scene.render.resolution_y = 900
scene.world = bpy.data.worlds.new("W")
scene.world.use_nodes = True
scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.34, 0.38, 1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.9

try:
    scene.render.engine = 'BLENDER_EEVEE_NEXT'
except Exception:
    scene.render.engine = 'BLENDER_EEVEE'

cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
cam.data.lens = 60
scene.camera = cam
TARGET = Vector((0, 0, 0.95))


def shoot(pos, path):
    cam.location = pos
    d = TARGET - Vector(pos)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


shoot((0, -4.3, 1.55), PREVIEW)
shoot((3.2, -3.0, 1.7), PREVIEW2)

# 头部特写，检查菠萝纹理
TARGET = Vector((0, 0, 1.62))
shoot((0, -1.35, 1.66), os.path.join(PROJECT, "Blender", "pineapple_head.png"))

# ---------- 保存 + 导出 ----------
bpy.ops.wm.save_as_mainfile(filepath=BLEND)
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=False,
    apply_scale_options='FBX_SCALE_ALL',
    object_types={'MESH', 'EMPTY'},
    use_mesh_modifiers=True,
    mesh_smooth_type='FACE',
    path_mode='COPY',
    embed_textures=True,
    bake_anim=False,
)
print("DONE_FBX=" + OUT_FBX)
print("DONE_PREVIEW=" + PREVIEW)
