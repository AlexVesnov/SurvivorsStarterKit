#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""Амплитуда анимаций GLB: max угол поворота костей и диапазон смещения
бёдер за клип. Ловит 'варьируется, но еле-еле' — невидимую анимацию."""
import json, sys
import numpy as np

sys.path.insert(0, ".")
from check_glb_anims import read_glb, accessor_data

def quat_angle(q1, q2):
    d = abs(float(np.dot(q1, q2)))
    d = min(1.0, d)
    return 2 * np.degrees(np.arccos(d))

def check(path, names):
    g, binbuf = read_glb(path)
    nodes = g.get("nodes", [])
    print("=== %s" % path.split("\\")[-1])
    for anim in g.get("animations", []):
        name = anim.get("name", "?")
        if name not in names:
            continue
        max_ang = 0.0
        max_tr = 0.0
        for ch in anim.get("channels", []):
            tgt = ch.get("target", {})
            sampler = anim["samplers"][ch["sampler"]]
            out = accessor_data(g, binbuf, sampler["output"])
            n = len(out) // 4 if tgt.get("path") == "rotation" else len(out) // 3
            arr = out.reshape(n, -1)
            if tgt.get("path") == "rotation":
                for i in range(n):
                    for j in range(i + 1, n):
                        a = quat_angle(arr[i], arr[j])
                        if a > max_ang:
                            max_ang = a
            elif tgt.get("path") == "translation" and "Hips" in nodes[tgt["node"]].get("name", ""):
                for i in range(3):
                    rng = float(arr[:, i].max() - arr[:, i].min())
                    max_tr = max(max_tr, rng)
        print("  %-28s max_bone_angle=%.1f° hips_range=%.3f m" % (name, max_ang, max_tr))

if __name__ == "__main__":
    base = r"C:\Users\Alex Vesnov\Documents\kimi\Workspaces\Superhero survivors\SurvivorsStarterKit\Objects\Models\Enemies\Bandits"
    clips = ["pistol_run_6m", "pistol_run_backward_6m", "pistol_strafe_left_6m",
             "rifle_run_5m", "rifle_run_backward_6m"]
    check(base + r"\bandit_gunner.glb", clips)
    check(base + r"\bandit_rifleman.glb", clips)
