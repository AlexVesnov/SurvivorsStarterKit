"""Inspect FBX v2: rig, mesh, textures, root motion via pose sampling."""
import bpy
import sys

argv = sys.argv[sys.argv.index("--") + 1:]

for path in argv:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        bpy.ops.import_scene.fbx(filepath=path)
    except Exception as e:
        print("IMPORT FAIL %s: %s" % (path, e))
        continue
    print("\n===== FILE: %s =====" % path)
    scn = bpy.context.scene
    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
            dim = obj.dimensions
            mats = [m.name if m else "none" for m in obj.data.materials]
            print("MESH: %s tris=%d dims=(%.3f,%.3f,%.3f) mats=%s" % (obj.name, tris, dim.x, dim.y, dim.z, mats))
        elif obj.type == 'ARMATURE':
            names = [b.name for b in obj.data.bones]
            print("ARMATURE: %s bones=%d root=%s" % (obj.name, len(names), names[0] if names else "-"))
    print("IMAGES: %s" % [im.name for im in bpy.data.images])
    # root motion: sample hips pose location
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    if arm and arm.animation_data and arm.animation_data.action:
        act = arm.animation_data.action
        f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
        hips = next((b.name for b in arm.data.bones if 'Hips' in b.name), None)
        if hips:
            dg = bpy.context.evaluated_depsgraph_get()
            vals = []
            for f in range(f0, f1 + 1, max(1, (f1 - f0) // 10)):
                scn.frame_set(f)
                pb = arm.evaluated_get(dg).pose.bones[hips]
                vals.append(tuple(round(v, 3) for v in pb.location))
            xs = [v[0] for v in vals]; ys = [v[1] for v in vals]; zs = [v[2] for v in vals]
            print("ROOT MOTION (%s): range x=%.3f y=%.3f z=%.3f frames %d-%d" %
                  (hips, max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs), f0, f1))
