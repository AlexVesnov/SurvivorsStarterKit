"""Пробник позы рук Crime King: применить повороты костей к носителю,
отрендерить два ракурса и напечатать итоговые pose-кватернионы (для pin_bones).

Запуск:
  blender.exe -b -P Tools/blender/pose_ck_arms.py -- pose_ck_spec.json

Формат spec JSON:
{
  "carrier_fbx": "абсолютный путь к Dwarf Walk.fbx",
  "out_prefix": "C:\\...\\pose_ck",
  "rotations": {
    "mixamorig:RightArm":       [["Z", -20]],
    "mixamorig:RightForeArm":   [["Z", -90]],
    ...
  },
  "bones_out": ["список костей для печати кватернионов"]
}
Поворот: [ось X|Y|Z локальной pose-оси кости, градусы].
"""
import bpy
import json
import math
import os
import sys

from mathutils import Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
spec = json.load(open(argv[0], "r", encoding="utf-8"))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=spec["carrier_fbx"])

arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")

# нормализуем трансформы (как apply_transform в рецепте)
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
mesh.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# снимаем анимацию — смотрим чистую позу
if arm.animation_data:
    arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.matrix_basis = __import__("mathutils").Matrix.Identity(4)

AXES = {"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}
applied = {}
for bone, rots in spec.get("rotations", {}).items():
    bn = bone if bone in arm.pose.bones else bone.replace(":", "_")
    if bn not in arm.pose.bones:
        print("POSE missing bone:", bone)
        continue
    pb = arm.pose.bones[bn]
    pb.rotation_mode = "QUATERNION"
    q = Quaternion()
    for axis, deg in rots:
        q = q @ Quaternion(AXES[axis], math.radians(deg))
    pb.rotation_quaternion = q
    applied[bn] = q

bpy.context.view_layer.update()

# aims: направить Y-колонку кости (вдоль кости) в целевой object-space вектор.
# Применяются по порядку сверху вниз; каждый следующий видит новую позу.
from mathutils import Matrix, Vector as MUVector
for bone, target in spec.get("aims", []):
    bn = bone if bone in arm.pose.bones else bone.replace(":", "_")
    if bn not in arm.pose.bones:
        print("AIM missing bone:", bone)
        continue
    pb = arm.pose.bones[bn]
    pb.rotation_mode = "QUATERNION"
    M = pb.matrix.copy()
    cur = M.col[1].xyz.normalized()
    tgt = MUVector(tuple(target)).normalized()
    R = cur.rotation_difference(tgt).to_matrix()
    head = M.translation.copy()
    pb.matrix = Matrix.Translation(head) @ R.to_4x4() @ Matrix.Translation(-head) @ M
    bpy.context.view_layer.update()
    q = pb.rotation_quaternion.copy()
    applied[bn] = q

print("==== QUATS ====")
for bn in spec.get("bones_out", []):
    n = bn if bn in arm.pose.bones else bn.replace(":", "_")
    if n not in arm.pose.bones:
        print("OUT missing bone:", bn)
        continue
    q = arm.pose.bones[n].rotation_quaternion
    print("QUAT %s = [%.5f, %.5f, %.5f, %.5f]" % (n, q.w, q.x, q.y, q.z))

# сцена для рендера
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = 640
scene.render.resolution_y = 640
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.9, 0.9, 0.9, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
scene.world = world

light = bpy.data.objects.new("L", bpy.data.lights.new("L", "SUN"))
light.rotation_euler = (math.radians(50), 0, math.radians(30))
light.data.energy = 3.0
scene.collection.objects.link(light)

cam = bpy.data.objects.new("C", bpy.data.cameras.new("C"))
scene.collection.objects.link(cam)
scene.camera = cam

# центр и размеры персонажа по bbox меша (мировые оси)
V = __import__("mathutils").Vector
bb = [mesh.matrix_world @ V(c) for c in mesh.bound_box]
lo = V((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
hi = V((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
ext = hi - lo
center = (lo + hi) * 0.5
size = max(ext.x, ext.y, ext.z)
dist = size * 2.2
cam.data.clip_end = dist * 10

# "вверх" персонажа — ось с максимальным размахом (рост)
ax = sorted(range(3), key=lambda i: -ext[i])
up = V((0.0, 0.0, 0.0))
up[ax[0]] = 1.0
if spec.get("flip_up"):
    up = -up
horiz = [V((1.0, 0.0, 0.0)), V((0.0, 1.0, 0.0)), V((0.0, 0.0, 1.0))]
horiz = [h for h in horiz if h[ax[0]] == 0.0]

def aim(cam_loc, up_vec):
    cam.location = cam_loc
    direction = center - cam.location
    q = direction.to_track_quat("-Z", "Y")
    # поворот квертниона камеры так, чтобы локальный Y смотрел на up_vec
    cur = q @ V((0.0, 1.0, 0.0))
    fix = cur.rotation_difference(up_vec)
    cam.rotation_euler = (fix @ q).to_euler()

views = {"front": center + horiz[0] * dist,
         "side": center + horiz[1] * dist,
         "face": center - horiz[1] * dist,
         "three4": center + (horiz[0] * 0.7 + horiz[1] * 0.7) * dist,
         "face34": center + (horiz[0] * 0.7 - horiz[1] * 0.7) * dist}
for name, loc in views.items():
    aim(loc, up)
    scene.render.filepath = spec["out_prefix"] + "_" + name + ".png"
    bpy.ops.render.render(write_still=True)
    print("RENDERED", scene.render.filepath)
