"""Пробник FBX-босса: скелет, меш, текстуры, клипы, размер.
Usage: blender.exe -b -P probe_boss_fbx.py -- <file.fbx>
"""
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=argv[0])

for o in bpy.data.objects:
    if o.type == 'ARMATURE':
        bones = o.data.bones
        names = [b.name for b in bones]
        print("ARMATURE %s bones=%d" % (o.name, len(names)))
        print("  first bones: %s" % names[:8])
        arms = [n for n in names if 'Arm' in n or 'Hand' in n or 'Shoulder' in n]
        print("  arm bones: %s" % arms)
        act = o.animation_data.action if o.animation_data else None
        if act:
            print("  action=%s frames=%s" % (act.name, tuple(act.frame_range)))
        print("  obj scale=%s rot=%s" % (tuple(round(v, 3) for v in o.scale),
                                         tuple(round(v, 3) for v in o.rotation_euler)))
    elif o.type == 'MESH':
        print("MESH %s verts=%d mats=%s" % (o.name, len(o.data.vertices),
                                            [m.name if m else None for m in o.data.materials]))
for img in bpy.data.images:
    print("IMG %s %s" % (img.name, tuple(img.size)))
print("PROBE DONE")
