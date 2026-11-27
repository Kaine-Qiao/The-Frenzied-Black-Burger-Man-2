# -*- coding: utf-8 -*-
"""导入 AI 生成的 GLB，输出四向预览并打印尺寸统计"""
import bpy
import math
import os
from mathutils import Vector

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
GLB = os.path.join(PROJECT, "BlenderSource", "AI", "trellis_bokchoy.glb")

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=GLB)

meshes = [o for o in bpy.data.objects if o.type == 'MESH']
tris = sum(len(o.data.polygons) for o in meshes)
mn = Vector((1e9, 1e9, 1e9))
mx = Vector((-1e9, -1e9, -1e9))
for o in meshes:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        mn = Vector((min(mn.x, w.x), min(mn.y, w.y), min(mn.z, w.z)))
        mx = Vector((max(mx.x, w.x), max(mx.y, w.y), max(mx.z, w.z)))
size = mx - mn
center = (mn + mx) / 2
print("MESHES:", len(meshes), "POLYS:", tris)
print("BBOX MIN:", tuple(round(v, 3) for v in mn))
print("BBOX MAX:", tuple(round(v, 3) for v in mx))
print("SIZE:", tuple(round(v, 3) for v in size))
print("MATERIALS:", [m.name for m in bpy.data.materials])

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 24
scene.cycles.use_denoising = False
scene.render.resolution_x = 620
scene.render.resolution_y = 880
scene.render.image_settings.file_format = 'PNG'

world = bpy.data.worlds.new("AIWorld")
world.use_nodes = True
bg = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
bg.inputs[0].default_value = (0.13, 0.13, 0.14, 1)
bg.inputs[1].default_value = 0.8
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
    d = Vector((center.x, center.y, center.z + size.z * 0.15)) - Vector(loc)
    ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

area("Key", (center.x + 2.4, center.y - 2.8, center.z + 2.0), 300)
area("Fill", (center.x - 2.6, center.y - 2.0, center.z + 0.6), 100)
area("Rim", (center.x, center.y + 3.0, center.z + 1.6), 160)

cam_data = bpy.data.cameras.new("AICam")
cam_data.type = 'ORTHO'
cam_data.ortho_scale = max(size.x, size.z) * 1.18
cam = bpy.data.objects.new("AICam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

def render(path, loc, rot):
    cam.location = loc
    cam.rotation_euler = (math.radians(90), 0, math.radians(rot))
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED:", path)

d = 5.0
render(os.path.join(PROJECT, "BlenderSource", "preview_ai_front.png"), (center.x, center.y - d, center.z), 0)
render(os.path.join(PROJECT, "BlenderSource", "preview_ai_back.png"), (center.x, center.y + d, center.z), 180)
render(os.path.join(PROJECT, "BlenderSource", "preview_ai_side.png"), (center.x + d, center.y, center.z), 90)
print("ALL DONE")
