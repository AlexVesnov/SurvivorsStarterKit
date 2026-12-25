"""IK-поза рук Crime King по сферам из Tools/ck_calib.tscn.

Сферы (Godot, мир, босс scale=3):
  HandR ( 0.027685255, 1.7160424, 0.3978482)
  HandL ( 0.05739847,  1.7951894, 0.85884297)
Перевод в Blender object space: (gx/3, -gy/3, -gz/3)  [up=-Y, лицо=-Z]

Скрипт: импортирует носитель FBX, чистит позу, решает двухзвенный IK
(плечо -> локоть -> кисть) с полюсом «локти вниз», направляет кости,
рендерит 4 ракурса и печатает pose-кватернионы для pin_bones.

Запуск:
  blender.exe -b -P Tools/blender/pose_ck_ik.py
"""
import bpy
import json
import math
import os
import sys

from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CARRIER = os.path.join(ROOT, "Objects/Models/Bosses/crime_king/Dwarf Walk.fbx")
OUT_PREFIX = os.path.join(HERE, "pose_ck_ik")

# цели-кисти в Blender object space (рест-геометрия носителя).
# Файл pose_ck_targets.json перезаписывает значения (итеративная подгонка
# по замерам костей в Godot; см. Tools/blender/README ниже):
#   {"R": [x,y,z], "L": [x,y,z]}
_TARGETS_JSON = os.path.join(HERE, "pose_ck_targets.json")
TARGETS = {
    "R": Vector((0.00923, -0.57201, -0.13262)),
    "L": Vector((0.01913, -0.59840, -0.28628)),
}
if os.path.exists(_TARGETS_JSON):
    _tj = json.load(open(_TARGETS_JSON, "r", encoding="utf-8"))
    for _s in ("R", "L"):
        if _s in _tj:
            TARGETS[_s] = Vector(tuple(_tj[_s]))
    print("TARGETS loaded:", dict(TARGETS))
# полюс локтя: вниз (+Y), назад (+Z), в сторону руки
POLES = {
    "R": Vector((-0.55, 0.75, 0.35)),
    "L": Vector((0.55, 0.75, 0.35)),
}
SIDES = {"R": "Right", "L": "Left"}

BONES_OUT = [
    "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=CARRIER)

arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")

bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
mesh.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

if arm.animation_data:
    arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.matrix_basis = Matrix.Identity(4)
bpy.context.view_layer.update()


def bname(n):
    return n if n in arm.pose.bones else n.replace(":", "_")


def aim_bone(bn: str, target_dir: Vector) -> None:
    """Направить Y-колонку кости (вдоль кости) по target_dir, сохранив head."""
    pb = arm.pose.bones[bn]
    pb.rotation_mode = "QUATERNION"
    M = pb.matrix.copy()
    cur = M.col[1].xyz.normalized()
    tgt = target_dir.normalized()
    R = cur.rotation_difference(tgt).to_matrix()
    head = M.translation.copy()
    pb.matrix = Matrix.Translation(head) @ R.to_4x4() @ Matrix.Translation(-head) @ M
    bpy.context.view_layer.update()


for side, sname in SIDES.items():
    arm_b = bname("mixamorig:%sArm" % sname)
    fore_b = bname("mixamorig:%sForeArm" % sname)
    hand_b = bname("mixamorig:%sHand" % sname)
    S = arm.pose.bones[arm_b].matrix.translation.copy()
    l1 = (arm.pose.bones[fore_b].matrix.translation - S).length
    l2 = (arm.pose.bones[hand_b].matrix.translation
          - arm.pose.bones[fore_b].matrix.translation).length
    T = TARGETS[side]
    d = min((T - S).length, (l1 + l2) * 0.999)
    a1 = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(l1 * l1 - a1 * a1, 1e-8))
    axis = (T - S).normalized()
    pole = POLES[side].normalized()
    pole = (pole - axis * pole.dot(axis)).normalized()
    E = S + axis * a1 + pole * h
    print("IK %s: S=%s T=%s E=%s l1=%.4f l2=%.4f" % (side, S, T, E, l1, l2))
    # один проход: после наведения плеча локоть ровно в E,
    # после наведения предплечья кисть ровно в T (аналитический IK)
    aim_bone(arm_b, E - S)
    aim_bone(fore_b, T - E)
    wrist = arm.pose.bones[hand_b].matrix.translation
    elbow = arm.pose.bones[fore_b].matrix.translation
    print("IK %s: wrist_err=%.5f elbow_err=%.5f" %
          (side, (wrist - T).length, (elbow - E).length))

print("==== QUATS ====")
quats = {}
for bn in BONES_OUT:
    n = bname(bn)
    q = arm.pose.bones[n].rotation_quaternion
    quats[bn] = [q.w, q.x, q.y, q.z]
    print("QUAT %s = [%.5f, %.5f, %.5f, %.5f]" % (n, q.w, q.x, q.y, q.z))

# рендер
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

V = Vector
bb = [mesh.matrix_world @ V(c) for c in mesh.bound_box]
lo = V((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
hi = V((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
ext = hi - lo
center = (lo + hi) * 0.5
size = max(ext.x, ext.y, ext.z)
dist = size * 2.2
cam.data.clip_end = dist * 10

# up = ось с минимальной координатой "верха"; известно up=-Y
up = V((0.0, -1.0, 0.0))
horiz = [V((1.0, 0.0, 0.0)), V((0.0, 0.0, 1.0))]


def aim(cam_loc, up_vec):
    cam.location = cam_loc
    direction = center - cam.location
    q = direction.to_track_quat("-Z", "Y")
    cur = q @ V((0.0, 1.0, 0.0))
    fix = cur.rotation_difference(up_vec)
    cam.rotation_euler = (fix @ q).to_euler()


views = {"front34": center + (horiz[0] * 0.25 - horiz[1]) * dist,
         "back34": center + (horiz[0] * 0.25 + horiz[1]) * dist,
         "right_mX": center - horiz[0] * dist,
         "left_pX": center + horiz[0] * dist}
for name, loc in views.items():
    aim(loc, up)
    scene.render.filepath = OUT_PREFIX + "_" + name + ".png"
    bpy.ops.render.render(write_still=True)
    print("RENDERED", scene.render.filepath)
