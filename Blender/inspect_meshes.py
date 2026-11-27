# -*- coding: utf-8 -*-
"""检查菠菜警官的网格构成，找出头部/身体，用于替换头部"""
import bpy
import os
from mathutils import Vector

FBX = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2\Assets\Models\Characters\BokChoyOfficer_Game.fbx"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
bpy.context.view_layer.update()

for o in bpy.context.scene.objects:
    print("OBJ %s type=%s parent=%s" % (o.name, o.type, o.parent.name if o.parent else "-"))
    if o.type != 'MESH':
        continue
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        for i in range(3):
            mins[i] = min(mins[i], w[i])
            maxs[i] = max(maxs[i], w[i])
    print("  MESH %s verts=%d min=(%.3f,%.3f,%.3f) max=(%.3f,%.3f,%.3f)" %
          (o.name, len(o.data.vertices), mins.x, mins.y, mins.z, maxs.x, maxs.y, maxs.z))
    for i, m in enumerate(o.data.materials):
        if m:
            print("    slot%d %s" % (i, m.name))
        else:
            print("    slot%d None" % i)
    print("  modifier=", [mm.type for mm in o.modifiers])
    print("  smooth_faces=", sum(1 for p in o.data.polygons if p.use_smooth), "/", len(o.data.polygons))
print("DONE")
