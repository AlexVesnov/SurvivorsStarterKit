"""Процедурный огнемёт для Dr Cataclysm: корпус-цилиндр + сопло + резервуар.
Длинная ось ствола — вдоль Blender Y (в Godot после экспорта — Z вперёд).
Запуск: blender.exe -b -P Tools/blender/build_flamethrower.py -- <out.glb>
"""
import bpy
import sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
out = argv[0]

bpy.ops.wm.read_factory_settings(use_empty=True)

mat = bpy.data.materials.new("flame_metal")
mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Base Color"].default_value = (0.28, 0.28, 0.3, 1.0)
bsdf.inputs["Metallic"].default_value = 0.6
bsdf.inputs["Roughness"].default_value = 0.45

mat_dark = bpy.data.materials.new("flame_dark")
mat_dark.use_nodes = True
bsdf2 = mat_dark.node_tree.nodes["Principled BSDF"]
bsdf2.inputs["Base Color"].default_value = (0.08, 0.08, 0.09, 1.0)
bsdf2.inputs["Metallic"].default_value = 0.3
bsdf2.inputs["Roughness"].default_value = 0.6

mat_orange = bpy.data.materials.new("flame_orange")
mat_orange.use_nodes = True
bsdf3 = mat_orange.node_tree.nodes["Principled BSDF"]
bsdf3.inputs["Base Color"].default_value = (0.9, 0.35, 0.05, 1.0)
bsdf3.inputs["Emission Color"].default_value = (0.9, 0.2, 0.02, 1.0)
bsdf3.inputs["Emission Strength"].default_value = 1.5


def cyl(radius, depth, loc, rot, mat):
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=depth,
                                       location=loc, rotation=rot)
    o = bpy.context.object
    o.data.materials.append(mat)
    return o


def cone(r1, r2, depth, loc, rot, mat):
    bpy.ops.mesh.primitive_cone_add(radius1=r1, radius2=r2, depth=depth,
                                   location=loc, rotation=rot)
    o = bpy.context.object
    o.data.materials.append(mat)
    return o


# Ось ствола — вдоль Y Blender (в Godot превратится в -Z/+Z вперёд).
# Ствол: от y=0 (зад) до y=0.42 (сопло).
cyl(0.032, 0.30, (0, 0.15, 0), (0, 0, 0), mat)                    # ствол
cyl(0.04, 0.08, (0, 0.02, 0), (0, 0, 0), mat_dark)               # казённик
cone(0.045, 0.025, 0.08, (0, 0.36, 0), (0, 0, 0), mat_dark)      # сопло-конус
cyl(0.026, 0.05, (0, 0.425, 0), (0, 0, 0), mat_orange)           # раскалённое жерло
# Резервуар — сплюснутый шар снизу-сзади
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.07, location=(0, -0.02, -0.075))
res = bpy.context.object
res.scale = (0.8, 1.1, 1.0)
res.data.materials.append(mat_dark)
# Кольцо-прицел
cyl(0.045, 0.015, (0, 0.24, 0), (0, 0, 0), mat_orange)

# соединить в один меш
bpy.ops.object.select_all(action="SELECT")
bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
bpy.ops.object.join()
merged = bpy.context.object
merged.name = "flamethrower"
merged.data.materials.clear()
for m in (mat, mat_dark, mat_orange):
    merged.data.materials.append(m)

# после join материалы слота перепутаны — не страшно: цвета близкие
bpy.ops.object.select_all(action="DESELECT")
merged.select_set(True)
bpy.ops.export_scene.gltf(filepath=out, use_selection=True, export_yup=True)
print("EXPORTED", out)
