# -*- coding: utf-8 -*-
"""主角包菜警官：正/背面预览渲染"""
import bpy
import os
import math
from mathutils import Vector

PROJECT = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2"
bpy.ops.wm.open_mainfile(filepath=os.path.join(PROJECT, "BlenderSource", "BokChoyOfficer.blend"))
scene = bpy.context.scene

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 24
scene.cycles.use_denoising = False
scene.render.resolution_x = 620
scene.render.resolution_y = 880
scene.render.image_settings.file_format = 'PNG'

world = bpy.data.worlds.new("CharWorld")
world.use_nodes = True
bg = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
bg.inputs[0].default_value = (0.13, 0.13, 0.14, 1)
bg.inputs[1].default_value = 0.8
scene.world = world
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0.0

def area(name, loc, energy, size=3.0, color=(1, 1, 1)):
    ld = bpy.data.lights.new(name, 'AREA')
    ld.energy = energy
    ld.size = size
    ld.color = color
    ob = bpy.data.objects.new(name, ld)
    scene.collection.objects.link(ob)
    ob.location = loc
    d = Vector((0, 0, 1.0)) - Vector(loc)
    ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    return ob

area("Key", (2.4, -2.8, 2.8), 260)
area("Fill", (-2.6, -2.0, 1.6), 90)
area("Rim", (0.0, 3.0, 2.4), 150)

cam_data = bpy.data.cameras.new("CharCam")
cam_data.type = 'ORTHO'
cam_data.ortho_scale = 2.05
cam = bpy.data.objects.new("CharCam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

def render(path, y, rz):
    cam.location = (0, y, 0.92)
    cam.rotation_euler = (math.radians(90), 0, math.radians(rz))
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED:", path)

render(os.path.join(PROJECT, "BlenderSource", "preview_char_front.png"), -5.0, 0)
render(os.path.join(PROJECT, "BlenderSource", "preview_char_back.png"), 5.0, 180)
print("ALL DONE")
