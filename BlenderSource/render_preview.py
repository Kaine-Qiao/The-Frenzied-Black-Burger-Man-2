# -*- coding: utf-8 -*-
"""渲染菠菜警官的家预览图：外观 / 俯视平面 / 室内"""
import bpy
import math
import os
from mathutils import Vector

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
BLEND = os.path.join(PROJECT, "BlenderSource", "PolicemanHome.blend")
bpy.ops.wm.open_mainfile(filepath=BLEND)
scene = bpy.context.scene

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 16
scene.cycles.use_denoising = False
scene.render.resolution_x = 900
scene.render.resolution_y = 560
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'

world = bpy.data.worlds.new("PreviewWorld")
world.use_nodes = True
bg = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
if bg is None:
    bg = world.node_tree.nodes.new("ShaderNodeBackground")
    out = next((n for n in world.node_tree.nodes if n.type == 'OUTPUT_WORLD'), None)
    if out is not None:
        world.node_tree.links.new(bg.outputs[0], out.inputs[0])
bg.inputs[0].default_value = (0.05, 0.07, 0.12, 1)
bg.inputs[1].default_value = 1.2
scene.world = world
scene.view_settings.exposure = 0.8

# 月光
sun_data = bpy.data.lights.new("PreviewSun", 'SUN')
sun_data.energy = 2.0
sun_data.color = (0.65, 0.75, 1.0)
sun = bpy.data.objects.new("PreviewSun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(55), 0, math.radians(-35))

# 室内补光
for name, power in (("LGT_Living", 120), ("LGT_Kitchen", 100), ("LGT_Corridor", 80),
                    ("LGT_Master", 90), ("LGT_Kid", 90), ("LGT_Garage", 80), ("LGT_Porch", 70)):
    src = bpy.data.objects.get(name)
    ld = bpy.data.lights.new(name + "_Preview", 'POINT')
    ld.energy = power
    ld.color = (1.0, 0.82, 0.6)
    ld.shadow_soft_size = 0.25
    ob = bpy.data.objects.new(name + "_Preview", ld)
    scene.collection.objects.link(ob)
    ob.location = src.location if src else (0, 0, 2.5)

def look_at(cam, target):
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

cam_data = bpy.data.cameras.new("PreviewCam")
cam = bpy.data.objects.new("PreviewCam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED:", path)

# 外观
cam_data.lens = 28
cam.location = (17, -20, 9.5)
look_at(cam, (0, -0.5, 2.0))
render(os.path.join(PROJECT, "BlenderSource", "preview_exterior.png"))

# 室内：客厅看向厨房
cam_data.lens = 20
cam.location = (6.6, -4.2, 1.65)
look_at(cam, (-6.0, -1.0, 1.3))
render(os.path.join(PROJECT, "BlenderSource", "preview_interior.png"))

# 俯视平面（直接删除屋顶/吊顶对象，仅用于本次预览，不保存）
for o in list(scene.objects):
    if o.name.startswith(("EXT_Roof", "INT_Ceiling", "EXT_Gable", "EXT_PorchRoof", "EXT_Chimney")):
        bpy.data.objects.remove(o, do_unlink=True)
top_sun_data = bpy.data.lights.new("TopSun", 'SUN')
top_sun_data.energy = 3.5
top_sun_data.color = (1.0, 0.97, 0.9)
top_sun = bpy.data.objects.new("TopSun", top_sun_data)
scene.collection.objects.link(top_sun)
top_sun.rotation_euler = (0, 0, 0)
cam_data.type = 'ORTHO'
cam_data.ortho_scale = 26
cam.location = (0, 0, 30)
cam.rotation_euler = (0, 0, 0)
render(os.path.join(PROJECT, "BlenderSource", "preview_plan.png"))
print("ALL DONE")
