"""Профиль скорости Hips (линейная + угловая) по кадрам хит-клипа.
Usage: blender.exe -b -P inspect_hit_profile.py -- <fbx>
"""
import bpy, sys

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
    print("=== %s frames %d..%d fps=%d" % (fbx.split("\\")[-1], f0, f1, fps))
    prev_p = None
    prev_q = None
    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        m = arm.matrix_world @ pb.matrix
        p = m.translation.copy()
        q = m.to_quaternion()
        if prev_p is not None:
            vl = (p - prev_p).length * fps
            va = prev_q.rotation_difference(q).angle * fps
            bar = "#" * int(min(vl + va * 0.15, 20))
            print("  f%3d t=%.2fs lin=%.2f ang=%.1f %s" % (f, (f-f0)/fps, vl, va, bar))
        prev_p = p
        prev_q = q
