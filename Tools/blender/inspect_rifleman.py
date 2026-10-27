"""Inspect rifleman with-skin FBX and rifle GLB."""
import bpy
import math
import sys
from mathutils import Vector

BASE = "C:/Users/Alex Vesnov/Documents/kimi/Workspaces/Superhero survivors/SurvivorsStarterKit/Objects/Models/Enemies/Bandits"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=BASE + "/Bandit-rifleman with skin run forward 5m.fbx")
arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
print("ARMS %d, MESHES %d" % (len(arms), len(meshes)))
for a in arms:
    print("bones=%d scale=%s names_sample=%s" % (
        len(a.data.bones), tuple(round(v, 3) for v in a.scale),
        sorted(b.name for b in a.data.bones)[:5]))
    act = a.animation_data.action if a.animation_data else None
    if act:
        print("action=%s frames=%s" % (act.name, tuple(act.frame_range)))
for m in meshes:
    m.data.calc_loop_triangles()
    print("mesh=%s tris=%d verts=%d mats=%s" % (
        m.name, len(m.data.loop_triangles), len(m.data.vertices),
        [ms.name if ms else None for ms in m.data.materials]))
    print("  dims=%s" % (tuple(round(v, 3) for v in m.dimensions),))
    imgs = []
    for slot in m.material_slots:
        nt = slot.material.node_tree if slot.material else None
        if nt:
            imgs += [n.image.name for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image]
    print("  textures=%s" % imgs)

# hips drift of the carrier clip
scene = bpy.context.scene
arm = arms[0]
pb = arm.pose.bones.get("mixamorig:Hips") or arm.pose.bones.get("mixamorig_Hips")
lo = [1e9]*3; hi = [-1e9]*3
for f in range(scene.frame_start, scene.frame_end + 1):
    scene.frame_set(f)
    w = arm.matrix_world @ pb.matrix.translation
    for i in range(3):
        lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
print("carrier hips dx=%.3f dy=%.3f dz=%.3f" % (hi[0]-lo[0], hi[1]-lo[1], hi[2]-lo[2]))

# rifle GLB
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=BASE + "/assault+rifle+3d+model.glb")
for o in bpy.context.scene.objects:
    if o.type == 'MESH':
        o.data.calc_loop_triangles()
        print("RIFLE mesh=%s tris=%d verts=%d dims=%s loc=%s rot=%s scale=%s" % (
            o.name, len(o.data.loop_triangles), len(o.data.vertices),
            tuple(round(v, 3) for v in o.dimensions),
            tuple(round(v, 3) for v in o.location),
            tuple(round(v, 1) for v in o.rotation_euler),
            tuple(round(v, 3) for v in o.scale)))
print("DONE")
