"""Render ortho views of the rifle GLB to determine barrel direction/up."""
import bpy
import math
import mathutils
import os

bpy.ops.wm.read_factory_settings(use_empty=True)
src = "C:/Users/Alex Vesnov/Documents/kimi/Workspaces/Superhero survivors/SurvivorsStarterKit/Objects/Models/Enemies/Bandits/assault+rifle+3d+model.glb"
bpy.ops.import_scene.gltf(filepath=src)
mesh = next(o for o in bpy.context.scene.objects if o.type == 'MESH')

ws = mesh.matrix_world
xs, ys, zs = [], [], []
for v in mesh.data.vertices:
    w = ws @ v.co
    xs.append(w.x); ys.append(w.y); zs.append(w.z)
print("VERT BBOX x[%.3f..%.3f] y[%.3f..%.3f] z[%.3f..%.3f]" %
      (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))

out = "C:/tmp/rifle_views"
os.makedirs(out, exist_ok=True)
cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
bpy.context.scene.collection.objects.link(cam)
cam_data.type = 'ORTHO'
cam_data.ortho_scale = max(mesh.dimensions) * 1.3
scn = bpy.context.scene
scn.camera = cam
scn.render.resolution_x = 700
scn.render.resolution_y = 700
scn.render.engine = 'BLENDER_WORKBENCH'
scn.display.shading.light = 'STUDIO'
scn.display.shading.color_type = 'RANDOM'

views = {"front_y": (mathutils.Vector((0, -6, 0)), (math.radians(90), 0, 0)),
         "side_x": (mathutils.Vector((6, 0, 0)), (math.radians(90), 0, math.radians(90))),
         "top_z": (mathutils.Vector((0, 0, 6)), (0, 0, 0)),
         "back_y": (mathutils.Vector((0, 6, 0)), (math.radians(90), 0, math.radians(180)))}
for name, (loc, rot) in views.items():
    cam.location = loc
    cam.rotation_euler = rot
    scn.render.filepath = out + "/rifle_%s.png" % name
    bpy.ops.render.render(write_still=True)
print("DONE")
