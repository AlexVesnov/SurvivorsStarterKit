"""Рендер проверки blend-файла хвата (глазной контроль перед передачей).
Usage: blender.exe -b <blend> -P render_grip_blend.py -- <out.png>
"""
import bpy, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]

arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
bpy.context.scene.frame_set(12)
dg = bpy.context.evaluated_depsgraph_get()
ae = arm.evaluated_get(dg)
Hr = ae.matrix_world @ ae.pose.bones["mixamorig:RightHand"].matrix
Hl = ae.matrix_world @ ae.pose.bones["mixamorig:LeftHand"].matrix
mid = (Hr.translation + Hl.translation) / 2

sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
bpy.context.scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), 0, math.radians(30))
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
bpy.context.scene.collection.objects.link(cam)
bpy.context.scene.camera = cam
cam.location = mid + Vector((-1.4, -1.2, 0.6))
d = mid - cam.location
cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
bpy.context.scene.render.engine = 'BLENDER_WORKBENCH'
bpy.context.scene.display.shading.light = 'STUDIO'
bpy.context.scene.render.resolution_x = 640
bpy.context.scene.render.resolution_y = 640
bpy.context.scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("RENDERED %s" % OUT)
