"""Калибровка хвата оружия по двуручной стойке анимации.
Usage: blender.exe -b -P calibrate_grip.py -- <carrier_fbx> <anim_fbx> <frame>
Печатает Transform3D (basis x100 + origin, метры) для ноды оружия
под BoneFollower3D: дуло оружия (-Z в GLB) направлено от правой руки
к левой, пивот (рукоять) — в правом кулаке.
"""
import bpy, sys
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
carrier_fbx, anim_fbx, frame = argv[0], argv[1], int(argv[2])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=carrier_fbx)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')

before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=anim_fbx)
new_objs = [o for o in bpy.data.objects if o not in before]
anim_arm = next(o for o in new_objs if o.type == 'ARMATURE')
act = anim_arm.animation_data.action
for o in new_objs:
    bpy.data.objects.remove(o)

if arm.animation_data is None:
    arm.animation_data_create()
arm.animation_data.action = act
bpy.context.scene.frame_set(frame)
dg = bpy.context.evaluated_depsgraph_get()
ae = arm.evaluated_get(dg)

R = ae.pose.bones["mixamorig:RightHand"]
L = ae.pose.bones["mixamorig:LeftHand"]
Hr = ae.matrix_world @ R.matrix   # wrist world
Hl = ae.matrix_world @ L.matrix

palm_off = Vector((0, 0.07, 0))   # 7 см по пальцам от запястья — центр кулака
pr = Hr @ palm_off
pl = Hl @ palm_off

f = (pl - pr).normalized()        # линия ствола: правый кулак -> левый
print("HANDS dist=%.3f m dir=%s" % ((pl - pr).length, tuple(round(v, 3) for v in f)))

up_ref = Vector((0, 0, 1))
zw = -f                            # оружие: -Z = дуло
xw = (up_ref.cross(zw)).normalized()
if xw.length < 0.01:
    xw = Vector((1, 0, 0))
yw = zw.cross(xw)

W = Matrix.Identity(4)
for i in range(3):
    W[i][0], W[i][1], W[i][2] = xw[i], yw[i], zw[i]
W.translation = pr

M = Hr.inverted() @ W              # локально к кости (Blender-пространство)

C = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))  # blender -> godot axes
loc = C @ M.translation
Rq = (C @ M.to_quaternion().to_matrix() @ C.inverted()).to_quaternion()

def godot_transform(basis3, origin):
    b = basis3
    return "Transform3D(%.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f)" % (
        b[0][0], b[1][0], b[2][0], b[0][1], b[1][1], b[2][1], b[0][2], b[1][2], b[2][2],
        origin.x, origin.y, origin.z)

print("ATTACH origin=(%.4f, %.4f, %.4f)" % (loc.x, loc.y, loc.z))
print("ATTACH basis_x100=%s" % godot_transform(Rq.to_matrix() * 100, loc))
print("ATTACH quat=(%.5f, %.5f, %.5f, %.5f)" % (Rq.x, Rq.y, Rq.z, Rq.w))
