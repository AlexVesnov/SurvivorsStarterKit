"""Дамп rest-осей костей рук Crime King (object space, после transform_apply)."""
import bpy
import sys

argv = sys.argv[sys.argv.index("--") + 1:]
carrier = argv[0]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=carrier)

arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

BONES = ["mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm",
         "mixamorig:RightHand", "mixamorig:RightHandIndex1",
         "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm",
         "mixamorig:LeftHand"]
for b in BONES:
    bn = b if b in arm.data.bones else b.replace(":", "_")
    if bn not in arm.data.bones:
        print("DUMP missing:", b)
        continue
    m = arm.data.bones[bn].matrix_local
    x = tuple(round(v, 3) for v in m.col[0].xyz)
    y = tuple(round(v, 3) for v in m.col[1].xyz)
    z = tuple(round(v, 3) for v in m.col[2].xyz)
    head = tuple(round(v, 3) for v in m.translation)
    print("DUMP %s head=%s X=%s Y=%s Z=%s" % (bn, head, x, y, z))
