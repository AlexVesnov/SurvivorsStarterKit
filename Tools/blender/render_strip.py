"""Рендер 6 фаз клипа GLB в один ряд — сравнение циклов.
Usage: blender.exe -b -P render_strip.py -- <glb> <clip> <out_prefix>
"""
import bpy, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
GLB, CLIP, OUT = argv[0], argv[1], argv[2]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GLB)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
act = bpy.data.actions[CLIP]
arm.animation_data.action = act
f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
print("CLIP %s frames %d..%d len=%d" % (CLIP, f0, f1, f1 - f0))

dg = bpy.context.evaluated_depsgraph_get()
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
bpy.context.scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), 0, math.radians(30))
cam = bpy.data.objects.new("Cam", bpy.data.lights.new("Cam", 'CAMERA') if False else bpy.data.cameras.new("Cam"))
bpy.context.scene.collection.objects.link(cam)
bpy.context.scene.camera = cam

frames = [f0, f0 + (f1 - f0) // 5, f0 + 2 * (f1 - f0) // 5, f0 + 3 * (f1 - f0) // 5, f0 + 4 * (f1 - f0) // 5, f1 - 1]
for i, f in enumerate(frames):
    bpy.context.scene.frame_set(f)
    ae = arm.evaluated_get(dg)
    hips = ae.pose.bones.get("mixamorig:Hips") or ae.pose.bones.get("mixamorig_Hips")
    mid = (ae.matrix_world @ hips.matrix).translation
    cam.location = mid + Vector((0, -3.2, 0.9))
    d = mid - cam.location
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.render.engine = 'BLENDER_WORKBENCH'
    bpy.context.scene.display.shading.light = 'STUDIO'
    bpy.context.scene.render.resolution_x = 420
    bpy.context.scene.render.resolution_y = 560
    bpy.context.scene.render.filepath = "%s_p%d.png" % (OUT, i)
    bpy.ops.render.render(write_still=True)
    print("RENDERED", f)
