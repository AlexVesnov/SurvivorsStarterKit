"""Генератор калибровочных сцен врагов (Tools/enemy_calib/*.tscn).
Парсит префабы текстово (без Godot): для каждого с BoneFollower3D
создаёт сцену — модель врага, сокет на кости, оружие с текущим
калибровочным трансформом. Dr Cataclysm пропускается (руки ок).

Запуск: python Tools/make_enemy_calib_scenes.py
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PREFAB_DIR = os.path.join(ROOT, "Prefabs", "Enemies")
OUT_DIR = os.path.join(ROOT, "Tools", "enemy_calib")
SKIP = {"boss_dr_cataclysm.tscn"}


def parse_tscn(path):
    """Возвращает dict: ext (id->path), nodes (имя+parent -> {props}), order."""
    ext = {}
    nodes = {}
    cur = None
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            m = re.match(r'\[ext_resource [^\]]*type="PackedScene"[^\]]*\]', line)
            if m:
                seg = m.group(0)
                p = re.search(r' path="([^"]+)"', seg)
                i = re.search(r' id="([^"]+)"', seg)
                if p and i:
                    ext[i.group(1)] = p.group(1)
                continue
            m = re.match(r'\[node name="([^"]+)"(?: type="[^"]+")?(?: parent="([^"]+)")?[^\]]*\]', line)
            if m:
                cur = (m.group(1), (m.group(2) or "").lstrip("."))
                nodes[cur] = {"props": {}}
                mi = re.search(r'instance=ExtResource\("([^"]+)"\)', line)
                if mi:
                    nodes[cur]["props"]["instance"] = 'ExtResource("%s")' % mi.group(1)
                continue
            if cur and "=" in line and line.endswith(")"):
                k, v = line.split(" = ", 1)
                nodes[cur]["props"][k] = v
    return ext, nodes


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    made = 0
    for f in sorted(os.listdir(PREFAB_DIR)):
        if not f.endswith(".tscn") or f in SKIP:
            continue
        path = os.path.join(PREFAB_DIR, f)
        text = open(path, encoding="utf-8").read()
        if "BoneFollower3D" not in text:
            continue
        ext, nodes = parse_tscn(path)

        # оружие: нода-потомок BoneFollower3D
        weapon = None
        for (name, parent), data in nodes.items():
            if parent.endswith("BoneFollower3D"):
                weapon = (name, parent, data)
                break
        if weapon is None:
            print("SKIP (нет оружия):", f)
            continue
        wname, wparent, wdata = weapon
        inst = wdata["props"].get("instance", "")
        m = re.match(r'ExtResource\("([^"]+)"\)', inst)
        if not m or m.group(1) not in ext:
            print("SKIP (нет сцены оружия):", f)
            continue
        weapon_glb = ext[m.group(1)]
        wtransform = wdata["props"].get(
            "transform", "Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0)")

        # visual: нода Visual (instance GLB) + её transform
        visual = None
        for (name, parent), data in nodes.items():
            if name == "Visual" and parent == "":
                visual = data
                break
        if visual is None:
            print("SKIP (нет Visual):", f)
            continue
        vinst = visual["props"].get("instance", "")
        m = re.match(r'ExtResource\("([^"]+)"\)', vinst)
        if not m or m.group(1) not in ext:
            print("SKIP (visual не instance):", f)
            continue
        visual_glb = ext[m.group(1)]
        vtransform = visual["props"].get(
            "transform", "Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0)")

        # bone_name из секции BoneFollower3D (дефолт — правая кисть)
        bone = "&\"mixamorig_RightHand\""
        for (name, parent), data in nodes.items():
            if name == "BoneFollower3D":
                bone = data["props"].get("bone_name", bone)
                break

        out = f"""[gd_scene format=3]

[ext_resource type="Script" path="res://Tools/enemy_calib_preview.gd" id="1_prev"]
[ext_resource type="Script" uid="uid://fbgnjo52c520" path="res://Scripts/Enemies/BoneFollower3D.gd" id="2_follower"]
[ext_resource type="PackedScene" path="{visual_glb}" id="3_visual"]
[ext_resource type="PackedScene" path="{weapon_glb}" id="4_weapon"]

[node name="EnemyCalib" type="Node3D"]
script = ExtResource("1_prev")

[node name="Visual" parent="." instance=ExtResource("3_visual")]
transform = {vtransform}

[node name="BoneFollower3D" type="Node3D" parent="Visual"]
script = ExtResource("2_follower")
bone_name = {bone}
prop_path = NodePath("{wname}")

[node name="{wname}" parent="Visual/BoneFollower3D" instance=ExtResource("4_weapon")]
transform = {wtransform}
"""
        out_path = os.path.join(OUT_DIR, f)
        with open(out_path, "w", encoding="utf-8") as fo:
            fo.write(out)
        made += 1
        print("SAVED", f, "| bone", bone, "| prop", wname)
    print("DONE scenes=", made)


if __name__ == "__main__":
    main()
