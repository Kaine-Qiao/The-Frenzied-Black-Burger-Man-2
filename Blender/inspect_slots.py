# -*- coding: utf-8 -*-
"""统计身体各材质槽的几何分布，用于区分外套/马甲/衬衫/裤子/手套/鞋"""
import bpy
from mathutils import Vector

FBX = r"D:\Psionic Dawn\The Frenzied Black Burger Man 2\Assets\Models\Characters\BokChoyOfficer_Game.fbx"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
bpy.context.view_layer.update()

body = bpy.data.objects["Body"]
mesh = body.data
stats = {}
for p in mesh.polygons:
    s = p.material_index
    z = sum((mesh.vertices[i].co.z for i in p.vertices)) / len(p.vertices)
    x = sum(abs(mesh.vertices[i].co.x) for i in p.vertices) / len(p.vertices)
    d = stats.setdefault(s, {"n": 0, "zsum": 0.0, "zmin": 9, "zmax": -9, "xsum": 0.0})
    d["n"] += 1
    d["zsum"] += z
    d["zmin"] = min(d["zmin"], z)
    d["zmax"] = max(d["zmax"], z)
    d["xsum"] += x

for s in sorted(stats):
    d = stats[s]
    m = mesh.materials[s] if s < len(mesh.materials) else None
    print("SLOT %d name=%s faces=%d zavg=%.3f zmin=%.3f zmax=%.3f xavg=%.3f" % (
        s, m.name if m else "None", d["n"], d["zsum"] / d["n"], d["zmin"], d["zmax"], d["xsum"] / d["n"]))
print("DONE")
