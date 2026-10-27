"""Калибровка хвата + рендер-проверка. Реплика godot-цепочки:
Visual(2.2) -> Armature(rotX90, 0.01) -> скелет -> BoneFollower3D(=глобус кости)
-> оружие(L). Считает L в блендер-мире, конвертирует в Godot (C), печатает
Transform3D для префаба и рендерит 2 ракурса для глазной проверки.
Usage: blender.exe -b -P calibrate_grip_render.py -- <enemy_glb> <weapon_glb> <clip> <frame> <out_prefix>
"""
import bpy, sys, math
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
ENEMY_GLB, WEAPON_GLB, CLIP, FRAME, OUT = argv[0], argv[1], argv[2], int(argv[3]), argv[4]

bpy.ops.wm.read_factory_settings(use_empty=True)

# --- враг
bpy.ops.import_scene.gltf(filepath=ENEMY_GLB)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
arm.animation_data.action = bpy.data.actions[CLIP]
bpy.context.scene.frame_set(FRAME)
dg = bpy.context.evaluated_depsgraph_get()
ae = arm.evaluated_get(dg)

def bone_global(name):
    return ae.matrix_world @ ae.pose.bones[name].matrix

Hr = bone_global("mixamorig:RightHand")
Hl = bone_global("mixamorig:LeftHand")

# ладони: 8 см по направлению пальцев (ось Y кости) от запястья
def palm(H):
    d = (H.to_3x3() @ Vector((0, 1, 0))).normalized()
    return H.translation + d * 0.08, d

pr, dr = palm(Hr)
pl, dl = palm(Hl)
f = (pl - pr).normalized()
print("HANDS dist=%.3f m f=%s" % ((pl - pr).length, tuple(round(v, 3) for v in f)))

# --- оружие
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=WEAPON_GLB)
wpn = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
# локальная осеваь: самая длинная ось баунд-бокса = ствол
import numpy as np
bb = [Vector(c) for c in wpn[0].bound_box]
ext = [max(c[i] for c in bb) - min(c[i] for c in bb) for i in range(3)]
ax = ext.index(max(ext))
m_local = Vector((0, 0, 0)); m_local[ax] = 1.0
print("WEAPON long axis idx=%d extents=%s" % (ax, [round(e, 3) for e in ext]))

# запускаем ось ствола вдоль f: y оружия = ствол (для Blender +Y), up мира
up = Vector((0, 0, 1))
x_w = up.cross(f).normalized()
if x_w.length < 0.01:
    x_w = Vector((1, 0, 0))
# строим так: сначала повернём m_local -> f
q0 = m_local.rotation_difference(f)
y_w = q0 @ Vector((0, 1, 0))
x_w = up.cross(y_w).normalized()
z_w = x_w.cross(y_w)
R = Matrix(((x_w.x, y_w.x, z_w.x),
            (x_w.y, y_w.y, z_w.y),
            (x_w.z, y_w.z, z_w.z)))
W = R.to_4x4()
W.translation = pr

FollowerG = Hr
L = FollowerG.inverted() @ W   # блендер-мире, единые оси

# конвертация блендер->godot
C = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))
loc = C @ L.translation
Rg = (C @ L.to_quaternion().to_matrix() @ C.inverted()).to_quaternion()

def godot_transform(basis3, origin):
    b = basis3
    return "Transform3D(%.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f)" % (
        b[0][0], b[1][0], b[2][0], b[0][1], b[1][1], b[2][1], b[0][2], b[1][2], b[2][2],
        origin.x, origin.y, origin.z)

print("ATTACH origin=(%.4f, %.4f, %.4f)" % (loc.x, loc.y, loc.z))
print("ATTACH basis_x100=%s" % godot_transform(Rg.to_matrix() * 100, loc))

# --- ставим оружие в мир для рендера
wpn[0].matrix_world = W
for o in wpn[1:]:
    o.matrix_world = W @ o.matrix_world

# --- свет + камера, 2 ракурса
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
bpy.context.scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), 0, math.radians(30))

mid = (pr + pl) / 2
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
bpy.context.scene.collection.objects.link(cam)
bpy.context.scene.camera = cam

for tag, off in [("a", Vector((-1.6, -1.2, 0.7))), ("b", Vector((1.6, -0.6, 0.9)))]:
    cam.location = mid + off
    d = mid - cam.location
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.render.engine = 'BLENDER_WORKBENCH'
    bpy.context.scene.display.shading.light = 'STUDIO'
    bpy.context.scene.render.resolution_x = 640
    bpy.context.scene.render.resolution_y = 640
    bpy.context.scene.render.filepath = "%s_%s.png" % (OUT, tag)
    bpy.ops.render.render(write_still=True)
    print("RENDERED %s_%s.png" % (OUT, tag))
