"""Reorient rifle GLB: barrel +X -> Godot -Z (blender +Y), up +Z, pivot at grip."""
import bpy
import math
from mathutils import Matrix, Vector

SRC = "C:/Users/Alex Vesnov/Documents/kimi/Workspaces/Superhero survivors/SurvivorsStarterKit/Objects/Models/Enemies/Bandits/assault+rifle+3d+model.glb"
OUT = "C:/Users/Alex Vesnov/Documents/kimi/Workspaces/Superhero survivors/SurvivorsStarterKit/Objects/Models/Enemies/Props/wpn_bandit_rifle.glb"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
rifle = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
for o in list(bpy.context.scene.objects):
    if o != rifle:
        bpy.data.objects.remove(o)

S = 0.5
R2 = Matrix.Rotation(math.radians(90), 4, 'Z')   # barrel +X -> +Y (godot -Z), up stays +Z
grip_orig = Vector((-0.20, 0.0, 0.08))           # pistol grip center, текущая ориентация
t = -(R2.to_3x3() @ (S * grip_orig))
M = Matrix.Translation(t) @ R2
M = M @ Matrix.Diagonal((S, S, S, 1.0))
rifle.data.transform(M)
rifle.matrix_world = Matrix.Identity(4)
rifle.name = "Rifle"

bpy.ops.object.select_all(action='DESELECT')
rifle.select_set(True)
bpy.ops.export_scene.gltf(filepath=OUT, use_selection=True, export_animations=False)
print("RIFLE exported tris=%d" % sum(len(p.vertices)-2 for p in rifle.data.polygons))

# verify: bbox в новой ориентации
ws = rifle.matrix_world
xs, ys, zs = [], [], []
for v in rifle.data.vertices:
    w = ws @ v.co
    xs.append(w.x); ys.append(w.y); zs.append(w.z)
print("NEW BBOX x[%.3f..%.3f] y[%.3f..%.3f] z[%.3f..%.3f]" %
      (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
print("DONE")
