"""Batch-inspect Mixamo animation FBX files.
Usage: blender.exe -b -P batch_inspect.py -- <start> <count>
Appends one JSON line per file to batch_inspect_report.jsonl next to this script.
Checks: armature present, bone count, clip duration, hips world XZ drift
(In Place sanity), hips Y bob range."""
import bpy
import json
import math
import os
import sys

TOOLS = os.path.dirname(os.path.abspath(__file__))
ANIM_DIR = os.path.abspath(os.path.join(
    TOOLS, "..", "..", "Objects", "Models", "Enemies", "Bandits", "Animations"))
REPORT = os.path.join(TOOLS, "batch_inspect_report.jsonl")

argv = sys.argv[sys.argv.index("--") + 1:]
start, count = int(argv[0]), int(argv[1])

files = sorted(f for f in os.listdir(ANIM_DIR) if f.lower().endswith(".fbx"))
files = files[start:start + count]

def hips_stats(arm):
    """World-space hips translation range across all frames."""
    scene = bpy.context.scene
    lo = [1e9] * 3
    hi = [-1e9] * 3
    pb = arm.pose.bones.get("mixamorig:Hips") or arm.pose.bones.get("mixamorig_Hips")
    if pb is None:
        return None
    for f in range(scene.frame_start, scene.frame_end + 1):
        scene.frame_set(f)
        w = arm.matrix_world @ pb.matrix.translation
        for i in range(3):
            lo[i] = min(lo[i], w[i])
            hi[i] = max(hi[i], w[i])
    return {"min": [round(v, 3) for v in lo], "max": [round(v, 3) for v in hi]}

for fname in files:
    rec = {"file": fname}
    try:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(ANIM_DIR, fname))
        arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
        rec["armatures"] = len(arms)
        if arms:
            arm = arms[0]
            rec["bones"] = len(arm.data.bones)
            act = arm.animation_data.action if arm.animation_data else None
            if act:
                rec["clip"] = act.name
                rec["frames"] = (act.frame_range[0], act.frame_range[1])
                rec["duration_s"] = round(
                    (act.frame_range[1] - act.frame_range[0]) /
                    bpy.context.scene.render.fps, 2)
            hs = hips_stats(arm)
            if hs:
                dx = hs["max"][0] - hs["min"][0]
                dz = hs["max"][2] - hs["min"][2]
                dy = hs["max"][1] - hs["min"][1]
                rec["hips_dx"] = round(dx, 3)
                rec["hips_dz"] = round(dz, 3)
                rec["hips_dy"] = round(dy, 3)
                # in-place: горизонтальный дрейф должен быть мал
                rec["in_place"] = bool(max(dx, dz) < 0.25)
        rec["ok"] = True
    except Exception as e:
        rec["ok"] = False
        rec["error"] = str(e)[:300]
    with open(REPORT, "a", encoding="utf-8") as fh:
        fh.write(json.dumps(rec, ensure_ascii=False) + "\n")
    print("INSPECTED %s" % fname)

print("CHUNK DONE")
