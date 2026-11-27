# -*- coding: utf-8 -*-
"""
菠菜警官的家 —— Blender 程序化建模脚本
单层美式独栋：开放式客厅+厨房、主卧、女儿房、车库、门廊、院子
单位：米，Z 向上，室内地面 z=0
运行：blender -b --python build_home.py
"""
import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
OUT_FBX = os.path.join(PROJECT, "Assets", "Models", "Home", "PolicemanHome.fbx")
OUT_BLEND = os.path.join(PROJECT, "BlenderSource", "PolicemanHome.blend")
os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ---------------------------------------------------------------- 材质
def make_mat(name, color, rough=0.7, metal=0.0, alpha=1.0, emit=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf is None:
        return m
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        for attr, val in (("blend_method", "BLEND"), ("surface_render_method", "BLENDED")):
            try:
                setattr(m, attr, val)
            except Exception:
                pass
    if emit:
        try:
            bsdf.inputs["Emission Color"].default_value = (*emit, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 1.6
        except Exception:
            pass
    return m

M_SIDING     = make_mat("M_Siding_White",   (0.86, 0.85, 0.81), 0.85)
M_TRIM       = make_mat("M_Trim_White",     (0.95, 0.94, 0.90), 0.6)
M_ROOF       = make_mat("M_Roof_Dark",      (0.16, 0.16, 0.18), 0.9)
M_FOUNDATION = make_mat("M_Foundation",     (0.42, 0.42, 0.41), 0.95)
M_WALL_IN    = make_mat("M_Wall_Interior",  (0.88, 0.86, 0.81), 0.9)
M_WOOD_FLOOR = make_mat("M_Floor_Wood",     (0.38, 0.25, 0.16), 0.55)
M_TILE       = make_mat("M_Floor_Tile",     (0.74, 0.73, 0.69), 0.4)
M_CARPET_M   = make_mat("M_Carpet_Master",  (0.33, 0.30, 0.27), 1.0)
M_CARPET_K   = make_mat("M_Carpet_Kid",     (0.62, 0.45, 0.50), 1.0)
M_CONCRETE   = make_mat("M_Concrete",       (0.55, 0.55, 0.52), 0.95)
M_ASPHALT    = make_mat("M_Asphalt",        (0.15, 0.15, 0.16), 0.95)
M_LAWN       = make_mat("M_Lawn",           (0.18, 0.30, 0.14), 1.0)
M_DOOR       = make_mat("M_Door_Wood",      (0.28, 0.17, 0.10), 0.55)
M_GLASS      = make_mat("M_Glass",          (0.70, 0.80, 0.85), 0.1, alpha=0.22)
M_METAL      = make_mat("M_Metal_Dark",     (0.22, 0.22, 0.24), 0.35, 0.85)
M_BRASS      = make_mat("M_Brass",          (0.72, 0.55, 0.22), 0.3, 0.9)
M_SOFA       = make_mat("M_Fabric_Sofa",    (0.26, 0.31, 0.37), 1.0)
M_SOFA_L     = make_mat("M_Fabric_Cushion", (0.34, 0.39, 0.45), 1.0)
M_BED        = make_mat("M_Fabric_Bed",     (0.55, 0.52, 0.47), 1.0)
M_BED_K      = make_mat("M_Fabric_BedKid",  (0.78, 0.55, 0.62), 1.0)
M_WOOD_F     = make_mat("M_Wood_Furniture", (0.33, 0.22, 0.13), 0.5)
M_CABINET    = make_mat("M_Cabinet",        (0.30, 0.28, 0.25), 0.5)
M_COUNTER    = make_mat("M_Countertop",     (0.28, 0.28, 0.30), 0.25)
M_APPLIANCE  = make_mat("M_Appliance_White",(0.90, 0.90, 0.90), 0.3)
M_TV         = make_mat("M_TV_Screen",      (0.02, 0.03, 0.05), 0.15, emit=(0.20, 0.45, 0.85))
M_RUG        = make_mat("M_Rug_Red",        (0.42, 0.18, 0.16), 1.0)
M_RUG_K      = make_mat("M_Rug_Kid",        (0.85, 0.62, 0.66), 1.0)
M_GLOW       = make_mat("M_Lamp_Glow",      (1.0, 0.9, 0.7), 0.4, emit=(1.0, 0.80, 0.50))
M_BUSH       = make_mat("M_Bush",           (0.16, 0.28, 0.13), 1.0)
M_TRUNK      = make_mat("M_Trunk",          (0.24, 0.16, 0.10), 0.9)
M_BRICK      = make_mat("M_Brick",          (0.40, 0.22, 0.18), 0.9)
M_DECK       = make_mat("M_Deck_Wood",      (0.45, 0.33, 0.22), 0.7)

# ---------------------------------------------------------------- 基础几何
def apply_scale(o):
    s = o.scale
    if abs(s.x - 1) > 1e-6 or abs(s.y - 1) > 1e-6 or abs(s.z - 1) > 1e-6:
        o.data.transform(Matrix.Diagonal(Vector((s.x, s.y, s.z, 1.0))))
        o.scale = (1.0, 1.0, 1.0)

def box(name, x0, x1, y0, y1, z0, z1, mat):
    sx, sy, sz = max(x1 - x0, 0.002), max(y1 - y0, 0.002), max(z1 - z0, 0.002)
    bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    o = bpy.context.active_object
    o.name = name
    o.scale = (sx, sy, sz)
    o.data.materials.append(mat)
    return o

def cyl(name, x, y, z0, z1, r, mat, verts=16, smooth=True):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=(z1 - z0),
                                        location=(x, y, (z0 + z1) / 2))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    if smooth:
        for p in o.data.polygons:
            p.use_smooth = True
    return o

def sphere(name, x, y, z, r, mat, scale_z=1.0, seg=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(seg // 2, 6),
                                         radius=r, location=(x, y, z))
    o = bpy.context.active_object
    o.name = name
    if scale_z != 1.0:
        o.scale = (1.0, 1.0, scale_z)
        apply_scale(o)
    o.data.materials.append(mat)
    for p in o.data.polygons:
        p.use_smooth = True
    return o

def plane(name, pts, mat, solid=0.15):
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(p) for p in pts], [], [(0, 1, 2, 3)])
    me.validate()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    if solid > 0:
        md = ob.modifiers.new("Solidify", 'SOLIDIFY')
        md.thickness = solid
        md.offset = 0.0
    return ob

def tri_prism(name, x0, x1, pts_yz, mat):
    verts = [(x0, y, z) for (y, z) in pts_yz] + [(x1, y, z) for (y, z) in pts_yz]
    faces = [(0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.validate()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    return ob

def empty(name, x, y, z):
    o = bpy.data.objects.new(name, None)
    o.empty_display_size = 0.3
    o.location = (x, y, z)
    scene.collection.objects.link(o)
    return o

def wall_x(name, x0, x1, y0, y1, z0, z1, mat, openings=()):
    segs, cur = [], x0
    for a, b, za, zb in sorted(openings):
        if a > cur:
            segs.append((cur, a, z0, z1))
        if za > z0:
            segs.append((a, b, z0, za))
        if zb < z1:
            segs.append((a, b, zb, z1))
        cur = b
    if cur < x1:
        segs.append((cur, x1, z0, z1))
    for i, (a, b, za, zb) in enumerate(segs):
        if b - a > 0.005 and zb - za > 0.005:
            box("%s_%d" % (name, i), a, b, y0, y1, za, zb, mat)

def wall_y(name, y0, y1, x0, x1, z0, z1, mat, openings=()):
    segs, cur = [], y0
    for a, b, za, zb in sorted(openings):
        if a > cur:
            segs.append((cur, a, z0, z1))
        if za > z0:
            segs.append((a, b, z0, za))
        if zb < z1:
            segs.append((a, b, zb, z1))
        cur = b
    if cur < y1:
        segs.append((cur, y1, z0, z1))
    for i, (a, b, za, zb) in enumerate(segs):
        if b - a > 0.005 and zb - za > 0.005:
            box("%s_%d" % (name, i), x0, x1, a, b, za, zb, mat)

# ---------------------------------------------------------------- 尺寸常量
H = 2.8
# 主体：x[-8,8] y[-5.5,5.5]；车库：x[-14.2,-8] y[-5.5,1.0]
X0, X1 = -8.0, 8.0
Y0, Y1 = -5.5, 7.0
T = 0.2          # 外墙厚
TI = 0.12        # 内墙厚

# ---------------------------------------------------------------- 地面 / 地基
box("EXT_Lawn", -28, 28, -22, 18, -0.30, -0.08, M_LAWN)
box("EXT_Street", -28, 28, -16.5, -12.5, -0.10, -0.055, M_ASPHALT)
box("EXT_Sidewalk", -28, 28, -12.5, -10.5, -0.09, -0.05, M_CONCRETE)
box("EXT_Path", 2.85, 4.35, -10.5, -7.85, -0.085, -0.045, M_CONCRETE)
box("EXT_Driveway", -14.6, -7.6, -10.5, -5.5, -0.085, -0.04, M_CONCRETE)

box("EXT_Foundation", -8.1, 8.1, -5.6, 7.1, -0.30, 0.0, M_FOUNDATION)
box("EXT_Foundation_Garage", -14.3, -8.0, -5.6, 1.1, -0.30, 0.0, M_FOUNDATION)

# 室内地面覆盖层
box("INT_Floor_Living", -0.5, 8.0, -5.5, 1.5, 0.0, 0.012, M_WOOD_FLOOR)
box("INT_Floor_Corridor", -8.0, 8.0, 1.5, 2.9, 0.0, 0.012, M_WOOD_FLOOR)
box("INT_Floor_Kitchen", -8.0, -0.5, -5.5, 1.5, 0.0, 0.012, M_TILE)
box("INT_Floor_Master", -8.0, -2.5, 2.9, 7.0, 0.0, 0.012, M_CARPET_M)
box("INT_Floor_Bath", -2.5, 0.0, 2.9, 7.0, 0.0, 0.012, M_TILE)
box("INT_Floor_Kid", 0.0, 5.5, 2.9, 7.0, 0.0, 0.012, M_CARPET_K)
box("INT_Floor_Laundry", 5.5, 8.0, 2.9, 7.0, 0.0, 0.012, M_TILE)
box("INT_Floor_Garage", -14.2, -8.0, -5.5, 1.0, 0.0, 0.01, M_CONCRETE)

# 吊顶
box("INT_Ceiling", -8.0, 8.0, -5.5, 7.0, 2.8, 2.9, M_WALL_IN)
box("INT_Ceiling_Garage", -14.2, -8.0, -5.5, 1.0, 2.8, 2.9, M_WALL_IN)

# ---------------------------------------------------------------- 外墙（含门窗洞）
wall_x("EXT_Wall_Front", X0, X1, -5.5, -5.3, 0, H, M_SIDING, [
    (3.10, 4.10, 0.0, 2.10),     # 入户门
    (5.20, 7.30, 0.90, 2.20),    # 客厅窗
    (-6.80, -4.80, 0.90, 2.20),  # 厨房窗
])
wall_x("EXT_Wall_Back", X0, X1, 6.8, 7.0, 0, H, M_SIDING, [
    (-6.50, -4.50, 0.90, 2.20),  # 主卧窗
    (-2.15, -1.05, 1.40, 2.20),  # 卫生间高窗
    (3.30, 5.00, 0.90, 2.20),    # 女儿房窗
])
wall_y("EXT_Wall_Right", Y0, Y1, 7.8, 8.0, 0, H, M_SIDING, [
    (-4.20, -2.20, 0.90, 2.20),  # 客厅侧窗
    (4.40, 5.80, 0.90, 2.20),    # 洗衣间侧窗
])
wall_y("EXT_Wall_Left", Y0, Y1, -8.0, -7.8, 0, H, M_SIDING, [
    (-2.20, -1.30, 0.0, 2.10),   # 车库内门
])

# 车库外墙
wall_x("EXT_Wall_GarageFront", -14.2, -8.0, -5.5, -5.3, 0, H, M_SIDING, [
    (-13.6, -8.6, 0.0, 2.50),    # 车库卷帘门
])
wall_x("EXT_Wall_GarageBack", -14.2, -8.0, 0.8, 1.0, 0, H, M_SIDING)
wall_y("EXT_Wall_GarageLeft", -5.5, 1.0, -14.2, -14.0, 0, H, M_SIDING)

# ---------------------------------------------------------------- 内墙
# 走廊前墙（带拱形开口）
wall_x("INT_Wall_CorridorFront", -8.0, 8.0, 1.38, 1.50, 0, H, M_WALL_IN, [
    (-2.20, 0.80, 0.0, 2.40),
])
# 卧室前墙（四扇门：主卧 / 卫生间 / 女儿房 / 洗衣间）
wall_x("INT_Wall_Bedrooms", -8.0, 8.0, 2.78, 2.90, 0, H, M_WALL_IN, [
    (-4.60, -3.60, 0.0, 2.10),
    (-1.65, -0.75, 0.0, 2.10),
    (2.90, 3.90, 0.0, 2.10),
    (6.30, 7.10, 0.0, 2.10),
])
# 卧室 / 卫生间 / 洗衣间隔墙
wall_y("INT_Wall_MasterBath", 2.90, 7.00, -2.56, -2.44, 0, H, M_WALL_IN)
wall_y("INT_Wall_BathKid", 2.90, 7.00, -0.06, 0.06, 0, H, M_WALL_IN)
wall_y("INT_Wall_KidLaundry", 2.90, 7.00, 5.44, 5.56, 0, H, M_WALL_IN)

# ---------------------------------------------------------------- 屋顶
plane("EXT_Roof_South", [(-8.6, -6.0, 2.72), (8.6, -6.0, 2.72), (8.6, 0.75, 5.45), (-8.6, 0.75, 5.45)],
      M_ROOF, 0.16)
plane("EXT_Roof_North", [(-8.6, 0.75, 5.45), (8.6, 0.75, 5.45), (8.6, 7.5, 2.72), (-8.6, 7.5, 2.72)],
      M_ROOF, 0.16)
tri_prism("EXT_Gable_Left", -8.0, -7.8, [(-6.0, 2.76), (7.5, 2.76), (0.75, 5.42)], M_SIDING)
tri_prism("EXT_Gable_Right", 7.8, 8.0, [(-6.0, 2.76), (7.5, 2.76), (0.75, 5.42)], M_SIDING)
plane("EXT_Roof_Garage", [(-14.7, -6.0, 2.80), (-8.0, -6.0, 2.80), (-8.0, 1.4, 3.55), (-14.7, 1.4, 3.55)],
      M_ROOF, 0.14)
box("EXT_Chimney", -1.5, -0.7, 1.2, 2.0, 2.9, 6.15, M_BRICK)
box("EXT_ChimneyCap", -1.58, -0.62, 1.12, 2.08, 6.15, 6.27, M_CONCRETE)

# ---------------------------------------------------------------- 门廊
box("EXT_PorchDeck", 1.2, 8.3, -7.4, -5.5, -0.06, 0.06, M_DECK)
box("EXT_PorchStep", 1.2, 8.3, -7.85, -7.4, -0.09, -0.02, M_DECK)
for i, cx in enumerate((1.38, 4.75, 8.12)):
    box("EXT_PorchColumn_%d" % i, cx - 0.07, cx + 0.07, -7.22, -7.08, 0.06, 2.38, M_TRIM)
plane("EXT_PorchRoof", [(1.0, -7.4, 2.45), (8.5, -7.4, 2.45), (8.5, -5.5, 2.72), (1.0, -5.5, 2.72)],
      M_ROOF, 0.12)
box("EXT_PorchBeam", 1.0, 8.5, -7.3, -7.1, 2.32, 2.46, M_TRIM)

# ---------------------------------------------------------------- 窗户
def window_x(name, x0, x1, yc, z0, z1, mullions=True):
    d = 0.14
    box(name + "_L", x0 - 0.07, x0, yc - d, yc + d, z0 - 0.07, z1 + 0.07, M_TRIM)
    box(name + "_R", x1, x1 + 0.07, yc - d, yc + d, z0 - 0.07, z1 + 0.07, M_TRIM)
    box(name + "_B", x0 - 0.07, x1 + 0.07, yc - d, yc + d, z0 - 0.07, z0, M_TRIM)
    box(name + "_T", x0 - 0.07, x1 + 0.07, yc - d, yc + d, z1, z1 + 0.07, M_TRIM)
    box(name + "_Glass", x0, x1, yc - 0.02, yc + 0.02, z0, z1, M_GLASS)
    if mullions:
        mx = (x0 + x1) / 2
        box(name + "_MullV", mx - 0.02, mx + 0.02, yc - 0.035, yc + 0.035, z0, z1, M_TRIM)
        mz = (z0 + z1) / 2
        box(name + "_MullH", x0, x1, yc - 0.035, yc + 0.035, mz - 0.02, mz + 0.02, M_TRIM)

def window_y(name, y0, y1, xc, z0, z1, mullions=True):
    d = 0.14
    box(name + "_L", xc - d, xc + d, y0 - 0.07, y0, z0 - 0.07, z1 + 0.07, M_TRIM)
    box(name + "_R", xc - d, xc + d, y1, y1 + 0.07, z0 - 0.07, z1 + 0.07, M_TRIM)
    box(name + "_B", xc - d, xc + d, y0 - 0.07, y1 + 0.07, z0 - 0.07, z0, M_TRIM)
    box(name + "_T", xc - d, xc + d, y0 - 0.07, y1 + 0.07, z1, z1 + 0.07, M_TRIM)
    box(name + "_Glass", xc - 0.02, xc + 0.02, y0, y1, z0, z1, M_GLASS)
    if mullions:
        my = (y0 + y1) / 2
        box(name + "_MullV", xc - 0.035, xc + 0.035, my - 0.02, my + 0.02, z0, z1, M_TRIM)
        mz = (z0 + z1) / 2
        box(name + "_MullH", xc - 0.035, xc + 0.035, y0, y1, mz - 0.02, mz + 0.02, M_TRIM)

window_x("WIN_LivingFront", 5.20, 7.30, -5.40, 0.90, 2.20)
window_x("WIN_KitchenFront", -6.80, -4.80, -5.40, 0.90, 2.20)
window_y("WIN_LivingSide", -4.20, -2.20, 7.90, 0.90, 2.20)
window_y("WIN_LaundrySide", 4.40, 5.80, 7.90, 0.90, 2.20)
window_x("WIN_MasterBack", -6.50, -4.50, 6.90, 0.90, 2.20)
window_x("WIN_BathBack", -2.15, -1.05, 6.90, 1.40, 2.20)
window_x("WIN_KidBack", 3.30, 5.00, 6.90, 0.90, 2.20)

# ---------------------------------------------------------------- 门
def set_origin(o, p):
    delta = o.location - Vector(p)
    o.data.transform(Matrix.Translation(delta))
    o.location = Vector(p)

def door(name, hinge, direction, width=0.96, height=2.05, thick=0.05):
    hx, hy, hz = hinge
    if direction == "+X":
        o = box(name, hx, hx + width, hy - thick / 2, hy + thick / 2, hz, hz + height, M_DOOR)
        knob_pts = [(hx + width - 0.09, hy - thick / 2 - 0.035, hz + 1.02),
                    (hx + width - 0.09, hy + thick / 2 + 0.035, hz + 1.02)]
    else:
        o = box(name, hx - thick / 2, hx + thick / 2, hy, hy + width, hz, hz + height, M_DOOR)
        knob_pts = [(hx - thick / 2 - 0.035, hy + width - 0.09, hz + 1.02),
                    (hx + thick / 2 + 0.035, hy + width - 0.09, hz + 1.02)]
    apply_scale(o)
    set_origin(o, hinge)
    for i, kp in enumerate(knob_pts):
        k = sphere(name + "_Knob%d" % i, kp[0], kp[1], kp[2], 0.035, M_BRASS, seg=10)
        k.parent = o
        k.matrix_parent_inverse = Matrix.Identity(4)
        k.location = Vector(kp) - o.location
    return o

door("DOOR_Front", (3.12, -5.40, 0.02), "+X")
door("DOOR_Master", (-4.58, 2.84, 0.02), "+X")
door("DOOR_Bath", (-1.63, 2.84, 0.02), "+X", width=0.86)
door("DOOR_Kid", (2.92, 2.84, 0.02), "+X")
door("DOOR_Laundry", (6.32, 2.84, 0.02), "+X", width=0.76)
door("DOOR_GarageInterior", (-7.86, -2.18, 0.02), "+Y", width=0.88)

# 车库卷帘门（单独对象，后续做上升动画）
box("DOOR_Garage", -13.58, -8.62, -5.44, -5.38, 0.02, 2.48, M_APPLIANCE)
for i, gz in enumerate((0.62, 1.22, 1.82)):
    box("DOOR_Garage_Groove_%d" % i, -13.52, -8.68, -5.455, -5.44, gz, gz + 0.025, M_METAL)

# 门框线条
def frame_x(name, x0, x1, yc, h, depth=0.24):
    box(name + "_L", x0 - 0.07, x0, yc - depth / 2, yc + depth / 2, 0, h + 0.07, M_TRIM)
    box(name + "_R", x1, x1 + 0.07, yc - depth / 2, yc + depth / 2, 0, h + 0.07, M_TRIM)
    box(name + "_T", x0 - 0.07, x1 + 0.07, yc - depth / 2, yc + depth / 2, h, h + 0.07, M_TRIM)

def frame_y(name, y0, y1, xc, h, depth=0.24):
    box(name + "_L", xc - depth / 2, xc + depth / 2, y0 - 0.07, y0, 0, h + 0.07, M_TRIM)
    box(name + "_R", xc - depth / 2, xc + depth / 2, y1, y1 + 0.07, 0, h + 0.07, M_TRIM)
    box(name + "_T", xc - depth / 2, xc + depth / 2, y0 - 0.07, y1 + 0.07, h, h + 0.07, M_TRIM)

frame_x("FRM_Front", 3.10, 4.10, -5.40, 2.10)
frame_x("FRM_Master", -4.60, -3.60, 2.84, 2.10)
frame_x("FRM_Bath", -1.65, -0.75, 2.84, 2.10)
frame_x("FRM_Kid", 2.90, 3.90, 2.84, 2.10)
frame_x("FRM_Laundry", 6.30, 7.10, 2.84, 2.10)
frame_y("FRM_GarageInterior", -2.20, -1.30, -7.90, 2.10)
# 车库门洞包边
box("FRM_Garage_L", -14.2, -13.6, -5.52, -5.28, 0, 2.56, M_TRIM)
box("FRM_Garage_R", -8.6, -8.0, -5.52, -5.28, 0, 2.56, M_TRIM)
box("FRM_Garage_T", -14.2, -8.0, -5.52, -5.28, 2.50, 2.56, M_TRIM)

# ---------------------------------------------------------------- 客厅家具
box("FURN_Rug_Living", 1.1, 3.9, -3.0, -0.7, 0.012, 0.03, M_RUG)
box("FURN_TVCabinet", 1.0, 3.0, -5.40, -4.95, 0.02, 0.55, M_WOOD_F)
box("FURN_TV", 1.2, 2.8, -5.30, -5.26, 0.62, 1.40, M_TV)
box("FURN_SofaBase", 1.0, 3.4, -1.60, -0.50, 0.02, 0.42, M_SOFA)
box("FURN_SofaBack", 1.0, 3.4, -0.62, -0.40, 0.42, 0.98, M_SOFA)
box("FURN_SofaArmL", 1.0, 1.18, -1.60, -0.40, 0.42, 0.72, M_SOFA)
box("FURN_SofaArmR", 3.22, 3.40, -1.60, -0.40, 0.42, 0.72, M_SOFA)
box("FURN_SofaCushion1", 1.20, 2.20, -1.54, -0.64, 0.42, 0.56, M_SOFA_L)
box("FURN_SofaCushion2", 2.20, 3.20, -1.54, -0.64, 0.42, 0.56, M_SOFA_L)
box("FURN_CoffeeTop", 1.3, 3.1, -2.6, -1.9, 0.38, 0.45, M_WOOD_F)
for i, (lx, ly) in enumerate(((1.4, -2.5), (3.0, -2.5), (1.4, -2.0), (3.0, -2.0))):
    box("FURN_CoffeeLeg_%d" % i, lx - 0.04, lx + 0.04, ly - 0.04, ly + 0.04, 0.02, 0.38, M_WOOD_F)
cyl("FURN_LampPole", 3.72, -1.95, 0.02, 1.52, 0.03, M_METAL)
cyl("FURN_LampShade", 3.72, -1.95, 1.35, 1.62, 0.20, M_GLOW)
box("FURN_ArmchairBase", 5.7, 6.6, -3.4, -2.5, 0.02, 0.42, M_SOFA_L)
box("FURN_ArmchairBack", 6.42, 6.60, -3.4, -2.5, 0.42, 0.92, M_SOFA_L)

# ---------------------------------------------------------------- 厨房
box("FURN_KitchenBase", -7.78, -7.02, -5.20, 0.00, 0.02, 0.90, M_CABINET)
box("FURN_KitchenTop", -7.82, -6.96, -5.25, 0.05, 0.90, 0.96, M_COUNTER)
box("FURN_Fridge", -7.75, -6.98, 0.12, 0.90, 0.02, 1.92, M_APPLIANCE)
box("FURN_FridgeHandle", -7.72, -7.60, 0.10, 0.9, 0.9, 1.15, M_METAL)
box("FURN_UpperCab", -7.95, -7.38, -4.80, -0.60, 1.55, 2.35, M_CABINET)
box("FURN_Sink", -7.66, -7.12, -3.40, -2.75, 0.96, 0.99, M_METAL)
cyl("FURN_Faucet", -7.62, -3.08, 0.99, 1.28, 0.025, M_METAL)
box("FURN_FaucetSpout", -7.64, -7.30, -3.12, -3.04, 1.24, 1.28, M_METAL)
box("FURN_Stove", -7.70, -7.05, -2.00, -1.35, 0.96, 1.00, M_METAL)
for i, (bx, by) in enumerate(((-7.55, -1.85), (-7.20, -1.85), (-7.55, -1.50), (-7.20, -1.50))):
    cyl("FURN_Burner_%d" % i, bx, by, 1.00, 1.012, 0.075, M_METAL, verts=12)
box("FURN_RangeHood", -7.80, -7.10, -2.00, -1.35, 1.90, 2.20, M_METAL)
box("FURN_IslandBase", -4.8, -2.2, -3.5, -2.4, 0.02, 0.90, M_CABINET)
box("FURN_IslandTop", -4.9, -2.1, -3.6, -2.3, 0.90, 0.97, M_COUNTER)
for i, sx in enumerate((-4.35, -2.75)):
    cyl("FURN_Stool_%d" % i, sx, -2.12, 0.02, 0.62, 0.17, M_WOOD_F, verts=12)
box("FURN_DiningTop", -1.8, -0.2, -4.6, -3.2, 0.72, 0.78, M_WOOD_F)
for i, (lx, ly) in enumerate(((-1.7, -4.5), (-0.3, -4.5), (-1.7, -3.3), (-0.3, -3.3))):
    box("FURN_DiningLeg_%d" % i, lx - 0.035, lx + 0.035, ly - 0.035, ly + 0.035, 0.02, 0.72, M_WOOD_F)
for i, (cx, cy, bx) in enumerate(((-1.55, -4.95, -0.42), (-0.45, -4.95, 0.42),
                                   (-1.55, -2.85, -0.42), (-0.45, -2.85, 0.42))):
    box("FURN_ChairSeat_%d" % i, cx - 0.21, cx + 0.21, cy - 0.21, cy + 0.21, 0.44, 0.50, M_WOOD_F)
    box("FURN_ChairBack_%d" % i, cx - 0.21, cx + 0.21, cy + bx - 0.03, cy + bx + 0.03, 0.50, 0.95, M_WOOD_F)
    box("FURN_ChairLeg_%d" % i, cx - 0.18, cx + 0.18, cy - 0.18, cy + 0.18, 0.02, 0.44, M_WOOD_F)

# ---------------------------------------------------------------- 主卧
box("FURN_Bed_Master_Frame", -5.70, -3.90, 4.60, 6.80, 0.02, 0.50, M_WOOD_F)
box("FURN_Bed_Master_Mattress", -5.60, -4.00, 4.70, 6.75, 0.50, 0.72, M_BED)
box("FURN_Bed_Master_Headboard", -5.75, -3.85, 6.70, 6.80, 0.02, 1.15, M_WOOD_F)
box("FURN_Bed_Master_Blanket", -5.60, -4.00, 4.70, 5.90, 0.72, 0.78, M_SOFA)
box("FURN_Bed_Master_Pillow1", -5.45, -4.90, 6.25, 6.60, 0.72, 0.86, M_APPLIANCE)
box("FURN_Bed_Master_Pillow2", -4.70, -4.15, 6.25, 6.60, 0.72, 0.86, M_APPLIANCE)
box("FURN_Rug_Master", -5.90, -3.20, 3.20, 5.10, 0.012, 0.03, M_RUG)
for i, nx in enumerate((-6.35, -3.70)):
    box("FURN_Nightstand_M_%d" % i, nx, nx + 0.55, 6.35, 6.75, 0.02, 0.55, M_WOOD_F)
    cyl("FURN_NightLamp_M_%d" % i, nx + 0.275, 6.55, 0.55, 0.72, 0.03, M_METAL)
    cyl("FURN_NightShade_M_%d" % i, nx + 0.275, 6.55, 0.70, 0.88, 0.12, M_GLOW)
box("FURN_Wardrobe_Master", -7.90, -7.30, 3.00, 5.30, 0.02, 2.15, M_CABINET)
box("FURN_Wardrobe_Master_Handle", -7.32, -7.29, 3.85, 3.90, 0.95, 1.55, M_BRASS)
box("FURN_Dresser", -7.90, -7.35, 5.60, 6.70, 0.02, 0.95, M_WOOD_F)
for i in range(3):
    z = 0.15 + i * 0.26
    box("FURN_Dresser_Drawer_%d" % i, -7.37, -7.34, 5.65, 6.65, z, z + 0.20, M_WOOD_F)

# ---------------------------------------------------------------- 女儿房
box("FURN_Bed_Kid_Frame", 4.00, 5.00, 4.60, 6.80, 0.02, 0.48, M_WOOD_F)
box("FURN_Bed_Kid_Mattress", 4.05, 4.95, 4.70, 6.75, 0.48, 0.68, M_BED_K)
box("FURN_Bed_Kid_Headboard", 3.95, 5.05, 6.70, 6.80, 0.02, 1.05, M_WOOD_F)
box("FURN_Bed_Kid_Blanket", 4.05, 4.95, 4.70, 5.85, 0.68, 0.74, M_CARPET_K)
box("FURN_Bed_Kid_Pillow", 4.15, 4.85, 6.25, 6.55, 0.68, 0.80, M_APPLIANCE)
box("FURN_Rug_Kid", 1.20, 3.60, 3.30, 4.40, 0.012, 0.03, M_RUG_K)
box("FURN_Desk_Kid", 0.30, 1.60, 6.35, 6.75, 0.02, 0.74, M_WOOD_F)
box("FURN_Desk_Kid_Leg", 0.35, 0.42, 6.40, 6.70, 0.02, 0.74, M_WOOD_F)
box("FURN_Chair_Kid", 0.80, 1.15, 5.95, 6.30, 0.44, 0.50, M_CARPET_K)
box("FURN_Chair_Kid_Back", 0.80, 1.15, 6.26, 6.30, 0.50, 0.85, M_CARPET_K)
box("FURN_Wardrobe_Kid", 0.12, 0.72, 3.00, 4.20, 0.02, 2.10, M_CABINET)
box("FURN_ToyBox", 1.90, 2.80, 6.30, 6.72, 0.02, 0.45, M_RUG)

# ---------------------------------------------------------------- 卫生间
box("FURN_Bath_Vanity", -2.45, -1.55, 6.20, 6.72, 0.02, 0.90, M_WOOD_F)
box("FURN_Bath_Counter", -2.47, -1.53, 6.18, 6.74, 0.90, 0.95, M_COUNTER)
box("FURN_Bath_Basin", -2.20, -1.80, 6.35, 6.60, 0.95, 0.98, M_APPLIANCE)
cyl("FURN_Bath_Faucet", -2.00, 6.66, 0.95, 1.20, 0.02, M_METAL, verts=10)
box("FURN_Bath_ToiletBase", -2.30, -1.90, 5.35, 5.90, 0.02, 0.42, M_APPLIANCE)
box("FURN_Bath_ToiletTank", -2.35, -1.85, 5.78, 5.98, 0.42, 0.85, M_APPLIANCE)
box("FURN_Bath_Tub", -1.35, -0.15, 4.00, 6.15, 0.02, 0.55, M_APPLIANCE)
box("FURN_Bath_TubInner", -1.25, -0.25, 4.12, 6.03, 0.56, 0.57, M_TILE)

# ---------------------------------------------------------------- 洗衣/储藏间
box("FURN_Washer", 5.65, 6.25, 6.05, 6.65, 0.02, 0.92, M_APPLIANCE)
box("FURN_Dryer", 6.40, 7.00, 6.05, 6.65, 0.02, 0.92, M_APPLIANCE)
box("FURN_LaundryShelf", 5.62, 5.95, 3.20, 5.60, 1.30, 1.36, M_METAL)
cyl("FURN_WaterHeater", 7.55, 3.55, 0.02, 1.60, 0.28, M_APPLIANCE, verts=14)

# ---------------------------------------------------------------- 车库内部
box("FURN_Workbench", -14.00, -13.35, -3.60, 0.40, 0.02, 0.90, M_WOOD_F)
box("FURN_WorkbenchTop", -14.05, -13.30, -3.65, 0.45, 0.90, 0.95, M_COUNTER)
box("FURN_GarageShelf", -14.00, -13.40, -5.00, -4.20, 0.02, 1.80, M_METAL)

# ---------------------------------------------------------------- 走廊装饰
for i, (px, py, pz) in enumerate(((-6.6, 2.775, 1.65), (-5.6, 2.775, 1.65))):
    box("FURN_Picture_Corridor_%d" % i, px, px + 0.6, 2.77, 2.79, pz, pz + 0.45, M_WOOD_F)

# ---------------------------------------------------------------- 户外小品
cyl("EXT_TreeTrunk", -18.0, -7.5, -0.08, 3.40, 0.20, M_TRUNK, verts=12)
sphere("EXT_TreeCrown1", -18.0, -7.5, 3.55, 1.55, M_BUSH, seg=16)
sphere("EXT_TreeCrown2", -18.9, -7.2, 4.15, 1.10, M_BUSH, seg=14)
sphere("EXT_TreeCrown3", -17.1, -7.8, 4.05, 1.00, M_BUSH, seg=14)
sphere("EXT_Bush1", 0.75, -7.9, -0.28, 0.55, M_BUSH, scale_z=0.8, seg=12)
sphere("EXT_Bush2", 8.85, -7.9, -0.28, 0.55, M_BUSH, scale_z=0.8, seg=12)
sphere("EXT_Bush3", -7.2, -6.3, -0.28, 0.60, M_BUSH, scale_z=0.8, seg=12)

# 门廊壁灯（发光罩）
box("LGT_PorchFixture", 3.48, 3.72, -5.34, -5.26, 2.10, 2.30, M_GLOW)
box("LGT_GarageFixture", -8.55, -8.31, -5.34, -5.26, 2.10, 2.30, M_GLOW)

# ---------------------------------------------------------------- 灯光/出生点标记（Unity 端挂灯）
empty("LGT_Living", 3.6, -3.0, 2.62)
empty("LGT_Kitchen", -4.5, -2.2, 2.62)
empty("LGT_Corridor", 0.0, 2.2, 2.62)
empty("LGT_Master", -5.0, 5.0, 2.62)
empty("LGT_Bath", -1.25, 5.0, 2.62)
empty("LGT_Kid", 2.75, 5.0, 2.62)
empty("LGT_Laundry", 6.75, 5.0, 2.62)
empty("LGT_Garage", -11.2, -2.2, 2.60)
empty("LGT_Porch", 5.0, -6.6, 2.30)
empty("LGT_TV", 2.0, -4.8, 0.95)
empty("SPAWN_Player", 2.7, -8.4, 0.08)

# ---------------------------------------------------------------- 收尾
for o in list(bpy.data.objects):
    if o.type == 'MESH':
        apply_scale(o)

mesh_count = len([o for o in bpy.data.objects if o.type == 'MESH'])
print("BUILD OK: %d mesh objects" % mesh_count)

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
    embed_textures=False,
)
print("EXPORTED:", OUT_FBX, os.path.getsize(OUT_FBX))

bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
print("SAVED:", OUT_BLEND)
