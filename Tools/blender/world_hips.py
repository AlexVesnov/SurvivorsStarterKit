"""World-space hips travel check."""
import bpy
import sys

argv = sys.argv[sys.argv.index("--") + 1:]
for path in argv:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    scn = bpy.context.scene
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    act = arm.animation_data.action
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    hips = next((b.name for b in arm.data.bones if 'Hips' in b.name), None)
    dg = bpy.context.evaluated_depsgraph_get()
    vals = []
    for f in range(f0, f1 + 1, max(1, (f1 - f0) // 16)):
        scn.frame_set(f)
        w = arm.evaluated_get(dg).pose.bones[hips].matrix.translation
        vals.append(w.copy())
    xs = [v.x for v in vals]; ys = [v.y for v in vals]; zs = [v.z for v in vals]
    # mesh world height
    mesh = next((o for o in bpy.data.objects if o.type == 'MESH'), None)
    h = mesh.dimensions.z if mesh else 0
    print("%s | world hips travel: x=%.3f y=%.3f z=%.3f | mesh height=%.3f" %
          (path.split('/')[-1], max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs), h))
