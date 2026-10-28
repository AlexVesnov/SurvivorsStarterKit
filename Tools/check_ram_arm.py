#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""Амплитуда костей левой руки (щит) по клипам GLB — до/после фикса Тарана."""
import sys
import numpy as np

sys.path.insert(0, ".")
from check_glb_anims import read_glb, accessor_data

BONES = ("LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand")

def quat_angle(q1, q2):
    d = min(1.0, abs(float(np.dot(q1, q2))))
    return 2 * np.degrees(np.arccos(d))

def check(path, only=None):
    g, binbuf = read_glb(path)
    nodes = g.get("nodes", [])
    print("=== %s" % path.split("\\")[-1])
    for anim in g.get("animations", []):
        name = anim.get("name", "?")
        if only and name not in only:
            continue
        per_bone = {}
        for ch in anim.get("channels", []):
            tgt = ch.get("target", {})
            if tgt.get("path") != "rotation":
                continue
            bname = nodes[tgt["node"]].get("name", "")
            if not any(b in bname for b in BONES):
                continue
            sampler = anim["samplers"][ch["sampler"]]
            out = accessor_data(g, binbuf, sampler["output"])
            arr = out.reshape(len(out) // 4, 4)
            a = 0.0
            ref = arr[0]
            for i in range(1, len(arr)):
                a = max(a, quat_angle(ref, arr[i]))
            per_bone[bname] = max(per_bone.get(bname, 0.0), a)
        tot = sum(per_bone.values())
        parts = " ".join("%s=%.1f" % (k.split(":")[-1], v) for k, v in sorted(per_bone.items()))
        print("  %-18s сумма=%6.1f  %s" % (name, tot, parts))

if __name__ == "__main__":
    base = r"C:\Users\Alex Vesnov\Documents\kimi\Workspaces\Superhero survivors\SurvivorsStarterKit\Objects\Models\Enemies\Bandits"
    check(base + r"\enemy_ram.glb")
