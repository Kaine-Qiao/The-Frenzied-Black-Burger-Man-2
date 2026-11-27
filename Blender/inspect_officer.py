# -*- coding: utf-8 -*-
"""导入菠菜警官模型，渲染正/侧视图并打印材质颜色，用于对齐画风"""
import bpy
import os
import math
from mathutils import Vector

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
FBX = os.path.join(PROJECT, "Assets", "Models", "Characters", "BokChoyOfficer_Game.fbx")
OUT_FRONT = os.path.join(PROJECT, "Blender", "officer_front.png")
OUT_SIDE = os.path.join(PROJECT, "Blender", "officer_side.png")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
bpy.context.view_layer.update()

meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
print("MESH_COUNT", len(meshes))

mins = Vector((1e9, 1e9, 1e9))
maxs = Vector((-1e9, -1e9, -1e9))
for o in meshes:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        for i in range(3):
            mins[i] = min(mins[i], w[i])
            maxs[i] = max(maxs[i], w[i])
center = (mins + maxs) * 0.5
size = maxs - mins
print("BOUNDS_MIN", mins)
print("BOUNDS_MAX", maxs)
print("SIZE", size)

# 材质信息
for m in bpy.data.materials:
    if not m.use_nodes:
        continue
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf is None:
        continue
    c = bsdf.inputs["Base Color"].default_value
    print("MAT %s rgb=%.3f,%.3f,%.3f" % (m.name, c[0], c[1], c[2]))
    img = None
    for n in m.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image:
            img = n.image
            break
    if img:
        print("  TEX %s size=%s" % (img.name, img.size[:]))

# 灯光
bpy.ops.object.light_add(type='AREA', location=(3.0, -3.5, size.z * 1.1))
key = bpy.context.object
key.data.energy = 500
key.data.size = 4.0
key.rotation_euler = (math.radians(58), 0, math.radians(40))

bpy.ops.object.light_add(type='AREA', location=(-3.2, -2.4, size.z * 0.7))
fill = bpy.context.object
fill.data.energy = 180
fill.data.size = 5.0
fill.rotation_euler = (math.radians(75), 0, math.radians(-52))

bpy.ops.object.light_add(type='AREA', location=(0, 3.2, size.z * 1.2))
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


def shoot(pos, path):
    cam.location = pos
    d = Vector((center.x, center.y, center.z)) - Vector(pos)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


h = max(size.z, 0.5)
shoot((center.x, center.y - h * 1.55, center.z + h * 0.05), OUT_FRONT)
shoot((center.x + h * 1.15, center.y - h * 1.15, center.z + h * 0.12), OUT_SIDE)

print("DONE")
