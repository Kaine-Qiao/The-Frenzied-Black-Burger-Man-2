# -*- coding: utf-8 -*-
"""
主角：包菜警官（外号"菠菜"）低多边形建模
参考：low-poly，包菜头 + 橄榄棕长风衣 + 深色 V 形马甲/灰领带 + 灰绿长裤 + 米白鞋
单位：米，Z 向上，角色面朝 -Y（导出后在 Unity 中面朝 +Z）
"""
import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
OUT_FBX = os.path.join(PROJECT, "Assets", "Models", "Characters", "BokChoyOfficer.fbx")
OUT_BLEND = os.path.join(PROJECT, "BlenderSource", "BokChoyOfficer.blend")
os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ---------------------------------------------------------------- 材质（线性色值，渲染按 sRGB 输出）
def mat(name, color, rough=0.85):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*color, 1.0)
    b.inputs["Roughness"].default_value = rough
    return m

M_LEAF       = mat("M_Bok_Leaf",       (0.045, 0.120, 0.012))
M_LEAF_DARK  = mat("M_Bok_LeafDark",   (0.020, 0.058, 0.006))
M_LEAF_LIGHT = mat("M_Bok_LeafLight",  (0.110, 0.220, 0.030))
M_SKIN       = mat("M_Bok_Skin",       (0.600, 0.670, 0.500))
M_COAT       = mat("M_Bok_Coat",       (0.180, 0.100, 0.022))
M_COAT_DARK  = mat("M_Bok_CoatDark",   (0.100, 0.055, 0.014))
M_VEST       = mat("M_Bok_Vest",       (0.012, 0.010, 0.008))
M_TIE        = mat("M_Bok_Tie",        (0.170, 0.180, 0.160))
M_TROUSER    = mat("M_Bok_Trouser",    (0.190, 0.210, 0.155))
M_SHOE       = mat("M_Bok_Shoe",       (0.660, 0.640, 0.520))

# ---------------------------------------------------------------- 基础几何
def boxc(name, center, size, m, rot=None, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    if rot is not None:
        o.rotation_euler = rot
    o.data.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new("Bevel", 'BEVEL')
        md.width = bevel
        md.segments = 1
        md.limit_method = 'ANGLE'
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

def ico(name, center, radius, scale, m, subdiv=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=center)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.data.materials.append(m)
    return o

def panel(name, pts_xz, y, thickness, m):
    """在固定 y 平面上由 4 个 (x,z) 点构成薄板"""
    me = bpy.data.meshes.new(name)
    me.from_pydata([(x, y, z) for (x, z) in pts_xz], [], [(0, 1, 2, 3)])
    me.validate()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(m)
    md = ob.modifiers.new("Solidify", 'SOLIDIFY')
    md.thickness = thickness
    md.offset = 0.0
    return ob

def apply_all_scale():
    for o in list(bpy.data.objects):
        if o.type == 'MESH':
            s = o.scale
            if abs(s.x - 1) > 1e-6 or abs(s.y - 1) > 1e-6 or abs(s.z - 1) > 1e-6:
                o.data.transform(Matrix.Diagonal(Vector((s.x, s.y, s.z, 1.0))))
                o.scale = (1.0, 1.0, 1.0)

# ---------------------------------------------------------------- 头部（包菜）
ico("CHR_Head_Cabbage", (0, 0, 1.630), 0.158, (1.0, 0.95, 0.92), M_LEAF, subdiv=1)

def leaf(name, center, direction, scale, m):
    """叶子：正面（薄法线）朝外，长轴沿 direction"""
    d = Vector(direction).normalized()
    radial = Vector((center[0], center[1], 0.0))
    if radial.length < 1e-5:
        radial = Vector((0.0, -1.0, 0.0))
    radial.normalize()
    y = radial - d * radial.dot(d)
    if y.length < 1e-5:
        y = Vector((0.0, 1.0, 0.0))
    y.normalize()
    x = y.cross(d).normalized()
    y = d.cross(x).normalized()
    R = Matrix((x, y, d)).transposed()
    o = ico(name, center, 0.10, scale, m, subdiv=1)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = R.to_quaternion()

# 下层菜叶：贴着头部下缘向外下垂
leaf_colors = (M_LEAF_DARK, M_LEAF, M_LEAF_DARK, M_LEAF)
leaf_scales = ((0.55, 0.24, 0.90), (0.50, 0.22, 0.85), (0.53, 0.23, 0.88), (0.48, 0.21, 0.82))
for i in range(8):
    a = math.radians(i * 45.0)
    out = Vector((math.cos(a), math.sin(a), 0.0))
    d = (out * 0.42 + Vector((0, 0, -0.95))).normalized()
    base = Vector((out.x * 0.135, out.y * 0.135, 1.575))
    center = base + d * 0.085
    leaf("CHR_Leaf_%d" % i, center, d, leaf_scales[i % 4], leaf_colors[i % 4])

# 上层三片叶子，只放在侧后方，略微外翻
for i, ang in enumerate((40, 140, 250)):
    a = math.radians(ang)
    out = Vector((math.cos(a), math.sin(a), 0.0))
    d = (out * 0.55 + Vector((0, 0, 0.55))).normalized()
    base = Vector((out.x * 0.110, out.y * 0.110, 1.705))
    center = base + d * 0.050
    leaf("CHR_LeafTop_%d" % i, center, d, (0.40, 0.17, 0.68),
         M_LEAF if i % 2 == 0 else M_LEAF_DARK)

# ---------------------------------------------------------------- 脖子 / 衣领
cone_between("CHR_Neck", (0, 0, 1.42), (0, 0, 1.56), 0.048, 0.052, M_SKIN, verts=8)
cone_between("CHR_Collar", (0, 0, 1.39), (0, 0, 1.50), 0.118, 0.096, M_COAT_DARK, verts=8)

# ---------------------------------------------------------------- 躯干（风衣 + 马甲 + 领带）
o = cone_between("CHR_CoatBody", (0, 0, 0.95), (0, 0, 1.44), 0.182, 0.205, M_COAT, verts=8)
o.scale = (1.0, 0.80, 1.0)

o = cone_between("CHR_CoatSkirt", (0, 0, 0.62), (0, 0, 0.98), 0.226, 0.190, M_COAT, verts=8)
o.scale = (1.0, 0.82, 1.0)

# V 形马甲（放在最前层，保证深色胸口可见）
panel("CHR_Vest", [(-0.130, 1.43), (0.130, 1.43), (0.052, 1.02), (-0.052, 1.02)],
      -0.198, 0.022, M_VEST)
# 领带
boxc("CHR_Tie", (0, -0.216, 1.255), (0.042, 0.018, 0.20), M_TIE)
boxc("CHR_TieKnot", (0, -0.218, 1.378), (0.058, 0.024, 0.050), M_TIE)
# 风衣前襟（左右两片，位于马甲后方，只露出边缘）
panel("CHR_LapelL", [(-0.190, 1.415), (-0.100, 1.425), (-0.088, 1.10), (-0.170, 1.10)],
      -0.184, 0.024, M_COAT_DARK)
panel("CHR_LapelR", [(0.100, 1.425), (0.190, 1.415), (0.170, 1.10), (0.088, 1.10)],
      -0.184, 0.024, M_COAT_DARK)

# 肩部圆滑
ico("CHR_ShoulderL", (-0.192, 0, 1.390), 0.075, (1.0, 0.92, 0.85), M_COAT, subdiv=1)
ico("CHR_ShoulderR", (0.192, 0, 1.390), 0.075, (1.0, 0.92, 0.85), M_COAT, subdiv=1)

# ---------------------------------------------------------------- 手臂 + 手
def arm(side, sx):
    sh = (sx * 0.200, 0.0, 1.400)
    el = (sx * 0.230, 0.005, 1.115)
    wr = (sx * 0.245, 0.010, 0.870)
    cone_between("CHR_Arm_Upper_%s" % side, sh, el, 0.062, 0.050, M_COAT, verts=8)
    cone_between("CHR_Arm_Lower_%s" % side, el, wr, 0.050, 0.042, M_COAT, verts=8)
    boxc("CHR_Hand_%s" % side, (sx * 0.250, 0.012, 0.808), (0.060, 0.048, 0.105), M_SKIN, bevel=0.012)

arm("L", -1)
arm("R", 1)

# ---------------------------------------------------------------- 腿 + 鞋
def leg(side, sx):
    hip = (sx * 0.102, 0.0, 0.98)
    knee = (sx * 0.108, 0.005, 0.52)
    ankle = (sx * 0.110, 0.0, 0.10)
    cone_between("CHR_Leg_Upper_%s" % side, hip, knee, 0.088, 0.062, M_TROUSER, verts=8)
    cone_between("CHR_Leg_Lower_%s" % side, knee, ankle, 0.062, 0.050, M_TROUSER, verts=8)
    boxc("CHR_Shoe_%s" % side, (sx * 0.110, -0.035, 0.048), (0.105, 0.255, 0.085), M_SHOE, bevel=0.022)
    boxc("CHR_Sole_%s" % side, (sx * 0.110, -0.035, 0.012), (0.112, 0.262, 0.024), M_SHOE)

leg("L", -1)
leg("R", 1)

# ---------------------------------------------------------------- 收尾
apply_all_scale()

root = bpy.data.objects.new("CHR_BokChoy", None)
scene.collection.objects.link(root)
root.empty_display_size = 0.2
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.parent is None:
        o.parent = root
        o.matrix_parent_inverse = Matrix.Identity(4)

print("BUILD OK: %d meshes" % len([o for o in bpy.data.objects if o.type == 'MESH']))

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
    path_mode='AUTO',
)
print("EXPORTED:", OUT_FBX, os.path.getsize(OUT_FBX))
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
print("SAVED:", OUT_BLEND)
