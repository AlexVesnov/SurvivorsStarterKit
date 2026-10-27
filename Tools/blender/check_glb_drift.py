"""Verify hips XZ drift of clips in an exported GLB."""
import bpy
import sys

argv = sys.argv[sys.argv.index("--") + 1:]
GLB = argv[0]
CLIPS = argv[1:]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GLB)
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
pb = "mixamorig_Hips" if "mixamorig_Hips" in arm.pose.bones else "mixamorig:Hips"
scene = bpy.context.scene
for cname in CLIPS:
    act = bpy.data.actions.get(cname)
    if act is None:
        print("MISSING %s" % cname)
        continue
    arm.animation_data_create()
    arm.animation_data.action = act
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    scene.frame_start, scene.frame_end = f0, f1
    lo = [1e9]*3; hi = [-1e9]*3
    for f in range(f0, f1+1):
        scene.frame_set(f)
        dg = bpy.context.evaluated_depsgraph_get()
        ae = arm.evaluated_get(dg)
        w = (ae.matrix_world @ ae.pose.bones[pb].matrix).translation
        for i in range(3):
            lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
    print("DRIFT %s dx=%.3f dz=%.3f dy=%.3f" % (cname, hi[0]-lo[0], hi[2]-lo[2], hi[1]-lo[1]))
print("CHECK DONE")
