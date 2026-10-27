#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""Проверка GLB без Godot, v2: читаем бинарные значения сэмплеров анимаций.

min/max у анимационных accessor'ов необязательны — сравниваем сами float-данные.
"""
import json, struct, sys
import numpy as np

COMP = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16,
        5125: np.uint32, 5126: np.float32}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

def read_glb(path):
    with open(path, "rb") as f:
        magic, version, length = struct.unpack("<III", f.read(12))
        assert magic == 0x46546C67
        gltf = None
        binbuf = None
        while f.tell() < length:
            clen, ctype = struct.unpack("<II", f.read(8))
            data = f.read(clen)
            if ctype == 0x4E4F534A:
                gltf = json.loads(data)
            elif ctype == 0x004E4942:
                binbuf = data
        return gltf, binbuf

def accessor_data(g, binbuf, idx):
    acc = g["accessors"][idx]
    bv = g["bufferViews"][acc["bufferView"]]
    off = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
    n = acc["count"] * NCOMP[acc["type"]]
    dt = COMP[acc["componentType"]]
    stride = bv.get("byteStride")
    if stride and stride != NCOMP[acc["type"]] * np.dtype(dt).itemsize:
        # tightly packed re-read по элементам
        elem = NCOMP[acc["type"]]
        itemsize = np.dtype(dt).itemsize
        out = np.zeros(acc["count"] * elem, dtype=dt)
        pos = off
        for i in range(acc["count"]):
            out[i*elem:(i+1)*elem] = np.frombuffer(binbuf, dtype=dt, count=elem, offset=pos)
            pos += stride
        return out
    return np.frombuffer(binbuf, dtype=dt, count=n, offset=off)

def check(path, only=None):
    g, binbuf = read_glb(path)
    print("=== %s" % path)
    nodes = g.get("nodes", [])
    for anim in g.get("animations", []):
        name = anim.get("name", "?")
        if only and name not in only:
            continue
        total = varied = 0
        const_names = []
        for ch in anim.get("channels", []):
            sampler = anim["samplers"][ch["sampler"]]
            out = accessor_data(g, binbuf, sampler["output"])
            total += 1
            if float(out.max()) != float(out.min()):
                varied += 1
            else:
                tgt = ch.get("target", {})
                nm = nodes[tgt["node"]].get("name", "?") if "node" in tgt else "?"
                const_names.append("%s:%s" % (nm, tgt.get("path", "?")))
        print("  %-28s channels=%d varied=%d const=%d" % (name, total, varied, total - varied))
        if const_names:
            shown = const_names[:6]
            more = " ..." if len(const_names) > 6 else ""
            print("      const: %s%s" % (", ".join(shown), more))

if __name__ == "__main__":
    import glob, os
    args = sys.argv[1:]
    if not args:
        base = r"C:\Users\Alex Vesnov\Documents\kimi\Workspaces\Superhero survivors\SurvivorsStarterKit\Objects\Models\Enemies\Bandits"
        args = [base]
    for a in args:
        if os.path.isdir(a):
            for f in sorted(glob.glob(os.path.join(a, "*.glb"))):
                try:
                    check(f)
                except Exception as e:
                    print("!!! %s: %s" % (f, e))
        else:
            check(a)
