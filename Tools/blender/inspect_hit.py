"""Инспекция хит-клипов: пик скорости Hips по кадрам (ищем окно удара).
Usage: blender.exe -b -P inspect_hit.py -- <fbx1> <fbx2> ...
"""
import bpy, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]

for fbx in argv:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    act = arm.animation_data.action
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    fps = bpy.context.scene.render.fps
    hips = "mixamorig:Hips" if "mixamorig:Hips" in arm.pose.bones else "mixamorig_Hips"
    pb = arm.pose.bones[hips]
    print("=== %s frames %d..%d fps=%d len=%.2fs" % (fbx.split("\\")[-1], f0, f1, fps, (f1-f0)/fps))
    prev = None
    max_v = 0.0
    max_f = f0
    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        p = (arm.matrix_world @ pb.matrix).translation.copy()
        if prev is not None:
            v = (p - prev).length * fps
            if v > max_v:
                max_v = v
                max_f = f
        prev = p
    # угловая скорость бёдер тоже важна — берём кватернион
    print("  peak hips linear velocity %.2f m/s at frame %d (%.2f s)" % (max_v, max_f, (max_f-f0)/fps))
