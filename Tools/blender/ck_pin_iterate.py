"""Итеративная подгонка пина рук Crime King по замерам в Godot.

Цикл: IK (Blender) -> pin в рецепт -> сборка GLB -> замер кистей в Godot
-> коррекция целей (якобиан diag(1,-1,-1) между Blender-рест и Godot-аним)
-> повтор. Цели: сферы владельца из ck_calib.tscn, scale-1 Godot:
  HandR (0.00923, 0.57201, 0.13262), HandL (0.01913, 0.59840, 0.28628)

Запуск: python Tools/blender/ck_pin_iterate.py [число итераций]
"""
import io
import json
import math
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
GODOT = r"C:\Users\Alex Vesnov\Apps\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
RECIPE = os.path.join(HERE, "recipe_boss_crime_king.json")
TARGETS_JSON = os.path.join(HERE, "pose_ck_targets.json")
PROBE_GD = os.path.join(ROOT, "Tools", "tmp_ck_probe.gd")

# цели-кисти в Godot scale-1 (сферы владельца / 3)
GODOT_TARGETS = {"R": (0.00923, 0.57201, 0.13262),
                 "L": (0.01913, 0.59840, 0.28628)}
SIDE_BONE = {"R": "mixamorig_RightHand", "L": "mixamorig_LeftHand"}

ROUNDS = int(sys.argv[1]) if len(sys.argv) > 1 else 4

PROBE_SRC = """extends SceneTree
var sk: Skeleton3D = null
var ap: AnimationPlayer = null
func _initialize() -> void:
	call_deferred("_run")
func _run() -> void:
	var ps: PackedScene = load("res://Objects/Models/Bosses/crime_king/crime_king.glb")
	var n = ps.instantiate()
	root.add_child(n)
	_find(n)
	ap.play("walk")
	ap.seek(0.3, true)
	await process_frame
	await process_frame
	for b in ["mixamorig_RightHand", "mixamorig_LeftHand"]:
		var i = sk.find_bone(b)
		var p = sk.global_transform * sk.get_bone_global_pose(i)
		print("BONE %s = (%.5f, %.5f, %.5f)" % [b, p.origin.x, p.origin.y, p.origin.z])
	quit()
func _find(n: Node) -> void:
	if sk == null and n is Skeleton3D:
		sk = n
	if ap == null and n is AnimationPlayer:
		ap = n
	for c in n.get_children():
		_find(c)
"""


def run(cmd):
    p = subprocess.run(cmd, capture_output=True, text=True,
                       cwd=ROOT, timeout=600)
    return p.stdout + p.stderr


def godot_probe():
    io.open(PROBE_GD, "w", encoding="utf-8", newline="\n").write(PROBE_SRC)
    try:
        out = run([GODOT, "--headless", "--path", ".", "-s", "Tools/tmp_ck_probe.gd"])
    finally:
        os.remove(PROBE_GD)
    wrists = {}
    for m in re.finditer(r"BONE (mixamorig_\w+) = \((-?[\d.]+), (-?[\d.]+), (-?[\d.]+)\)", out):
        wrists["R" if "Right" in m.group(1) else "L"] = tuple(
            float(m.group(i)) for i in (2, 3, 4))
    if len(wrists) != 2:
        print("PROBE FAIL\n", out[-2000:])
        sys.exit(1)
    return wrists


def ik_and_rebuild():
    out = run([BLENDER, "-b", "-P", "Tools/blender/pose_ck_ik.py"])
    quats = {}
    for m in re.finditer(r"QUAT (\S+) = \[(-?[\d.]+), (-?[\d.]+), (-?[\d.]+), (-?[\d.]+)\]", out):
        quats[m.group(1)] = [float(m.group(i)) for i in (2, 3, 4, 5)]
    need = ["mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
            "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand"]
    if any(q not in quats for q in need):
        print("IK FAIL\n", out[-2000:])
        sys.exit(1)
    recipe = json.load(io.open(RECIPE, encoding="utf-8"))
    for q in need:
        recipe["pin_bones"][q] = quats[q]
    io.open(RECIPE, "w", encoding="utf-8", newline="\n").write(
        json.dumps(recipe, indent=2, ensure_ascii=False))
    out = run([BLENDER, "-b", "-P", "Tools/blender/build_enemy_glb.py", "--",
               "Tools/blender/recipe_boss_crime_king.json"])
    if "EXPORTED" not in out:
        print("BUILD FAIL\n", out[-2000:])
        sys.exit(1)


# стартовые цели: blender-рест = (gx, -gy, -gz) от godot-целей
targets = {s: [g[0], -g[1], -g[2]] for s, g in GODOT_TARGETS.items()}
io.open(TARGETS_JSON, "w", encoding="utf-8").write(json.dumps(targets))

for r in range(ROUNDS):
    ik_and_rebuild()
    wrists = godot_probe()
    err = {}
    for s in ("R", "L"):
        err[s] = [GODOT_TARGETS[s][i] - wrists[s][i] for i in range(3)]
    # коррекция целей: blender = (gx, -gy, -gz)
    for s in ("R", "L"):
        e = err[s]
        d = (e[0], -e[1], -e[2])
        targets[s] = [targets[s][i] + d[i] for i in range(3)]
    io.open(TARGETS_JSON, "w", encoding="utf-8").write(json.dumps(targets))
    mags = {s: round(math.dist(wrists[s], GODOT_TARGETS[s]), 4) for s in ("R", "L")}
    print("ROUND %d: wrists=%s err_mag=%s" % (r, wrists, mags))
    if max(mags.values()) < 0.01:
        print("CONVERGED")
        break
