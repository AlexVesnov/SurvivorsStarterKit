"""Workbench renders of decimated pistol + detailed bbox report."""
import bpy
import math
import mathutils

bpy.ops.wm.read_factory_settings(use_empty=True)
src = "C:/Users/Alex Vesnov/Documents/kimi/Workspaces/Superhero survivors/SurvivorsStarterKit/Objects/Models/Weapons/Pistol/tripo_convert_77d5339b-ef09-4185-90f3-ba100070e611.fbx"
bpy.ops.import_scene.fbx(filepath=src)
mesh = next(o for o in bpy.data.objects if o.type == 'MESH')
mod = mesh.modifiers.new("dec", 'DECIMATE')
mod.ratio = 0.00035
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.modifier_apply(modifier="dec")
bpy.ops.object.shade_smooth()

ws = mesh.matrix_world
xs, ys, zs = [], [], []
for v in mesh.data.vertices:
    w = ws @ v.co
    xs.append(w.x); ys.append(w.y); zs.append(w.z)
print("VERT BBOX x[%.3f..%.3f] y[%.3f..%.3f] z[%.3f..%.3f]" %
      (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))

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
         "top_z": (mathutils.Vector((0, 0, 6)), (0, 0, 0))}
for name, (loc, rot) in views.items():
    cam.location = loc
    cam.rotation_euler = rot
    scn.render.filepath = "C:/tmp/mixamo_test/pwb_%s.png" % name
    bpy.ops.render.render(write_still=True)
print("DONE")
