"""Стартовый .blend для ручной доводки хвата (v2: компенсация скейла).
Импортирует врага (GLB), включает клип бега на кадре, создаёт пустышку
GripRef, привязанную к кости RightHand с мировым масштабом 1 (компенсация
0.01 скелета локальным скейлом 100), и родит оружие к ней в текущей
калиброванной позе. Пустышка следует за рукой на всех кадрах.
Usage: blender.exe -b -P make_grip_blend.py -- <enemy_glb> <weapon_glb> <clip> <frame> <out.blend>
"""
import bpy, sys
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
ENEMY_GLB, WEAPON_GLB, CLIP, FRAME, OUT = argv[0], argv[1], argv[2], int(argv[3]), argv[4]

bpy.ops.wm.read_factory_settings(use_empty=True)

bpy.ops.import_scene.gltf(filepath=ENEMY_GLB)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
arm.animation_data.action = bpy.data.actions[CLIP]
bpy.context.scene.frame_set(FRAME)
dg = bpy.context.evaluated_depsgraph_get()
ae = arm.evaluated_get(dg)
Hr = ae.matrix_world @ ae.pose.bones["mixamorig:RightHand"].matrix
Hl = ae.matrix_world @ ae.pose.bones["mixamorig:LeftHand"].matrix

def palm(H):
    d = (H.to_3x3() @ Vector((0, 1, 0))).normalized()
    return H.translation + d * 0.08

pr, pl = palm(Hr), palm(Hl)
f = (pl - pr).normalized()

before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=WEAPON_GLB)
wpn = [o for o in bpy.data.objects if o not in before]
bb = wpn[0].bound_box
ext = [max(c[i] for c in bb) - min(c[i] for c in bb) for i in range(3)]
ax = ext.index(max(ext))
m_local = Vector((0, 0, 0)); m_local[ax] = 1.0

up = Vector((0, 0, 1))
q0 = m_local.rotation_difference(f)
y_w = q0 @ Vector((0, 1, 0))
x_w = up.cross(y_w).normalized()
z_w = x_w.cross(y_w)
R = Matrix(((x_w.x, y_w.x, z_w.x), (x_w.y, y_w.y, z_w.y), (x_w.z, y_w.z, z_w.z)))
W = R.to_4x4(); W.translation = pr

# GripRef: bone-parent с мировым масштабом 1 (базис возьмёт 0.01^-1 на себя)
grip = bpy.data.objects.new("GripRef", None)
bpy.context.scene.collection.objects.link(grip)
grip.parent = arm
grip.parent_type = 'BONE'
grip.parent_bone = "mixamorig:RightHand"
Hr_ns = Hr.to_3x3().normalized().to_4x4()
Hr_ns.translation = Hr.translation
grip.matrix_world = Hr_ns

wpn[0].parent = grip
wpn[0].matrix_world = W
for o in wpn[1:]:
    o.parent = wpn[0]

bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("SAVED %s (GripRef bone-parent, weapon world scale %.3f)" % (OUT, wpn[0].matrix_world.to_scale().x))
