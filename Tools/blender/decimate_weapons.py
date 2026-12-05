# -*- coding: utf-8 -*-
# Декимация арсенала OMA: сжатие трисов + даунскейл текстур, экспорт поверх .glb.
# Оригиналы бэкапируются в _source_highpoly/ (один раз).
# Запуск: blender.exe -b -P decimate_weapons.py -- <папка с weapon>

import bpy
import json
import os
import shutil
import sys

ARGS = sys.argv[sys.argv.index("--") + 1:]
WEAPON_DIR = ARGS[0]
BACKUP_DIR = os.path.join(WEAPON_DIR, "_source_highpoly")
REPORT = os.path.join(WEAPON_DIR, "_decimate_report.json")

# Целевое количество трисов: 100000 = фактически без декимации,
# ужимаем только текстуры (решение владельца: оригинальная геометрия + текстуры 1024).
TARGETS = {
    "wpn_back_mount": 100000,
    "wpn_chain_blades": 100000,
    "wpn_cyclon": 100000,
    "wpn_plasmatron": 100000,
    "wpn_plazmagan": 100000,
    "wpn_tolchok": 100000,
    "wpn_zalp": 100000,
    "wpn_emi_morta": 100000,
    "wpn_krio_blaster": 100000,
    "wpn_zalp_rocket": 100000,
    "wpn_dalnoboy": 100000,
    "wpn_kuvarda": 100000,
    "wpn_relsotron": 100000,
    "wpn_plazma_igly": 100000,
    "wpn_myasorubka": 100000,
    "wpn_grom": 100000,
    "wpn_repulsory": 100000,
    "wpn_electro_sabres": 100000,
    "wpn_titan_blades": 100000,
    "wpn_chain_blades_disc": 0,  # текстура и так 512 — не трогаем
}

# Текстуры: максимальный размер по ширине исходной текстуры
TEX_LIMIT_LARGE = 1024   # было 4096/2048 -> 1024
TEX_LIMIT_SMALL = 1024   # ручное оружие крупное у камеры — держим 1024


def count_tris():
    total = 0
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.data.calc_loop_triangles()
            total += len(o.data.loop_triangles)
    return total


def downscale_textures():
    for img in bpy.data.images:
        w, h = img.size
        if w == 0 or h == 0:
            continue
        limit = TEX_LIMIT_LARGE if max(w, h) > 2048 else TEX_LIMIT_SMALL
        if max(w, h) > limit:
            nw = max(1, w * limit // max(w, h))
            nh = max(1, h * limit // max(w, h))
            img.scale(nw, nh)
            print("TEX %s: %dx%d -> %dx%d" % (img.name, w, h, nw, nh))


def decimate_to(target):
    before = count_tris()
    if before <= target:
        return before, before
    ratio = target / before
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        mod = o.modifiers.new("dec", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=mod.name)
    after = count_tris()
    return before, after


def process(name, target):
    path = os.path.join(WEAPON_DIR, name + ".glb")
    if not os.path.exists(path):
        print("SKIP (нет файла): " + name)
        return None
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)

    src_size = os.path.getsize(path)
    before, after = (count_tris(), count_tris())
    if target > 0:
        before, after = decimate_to(target)
    downscale_textures()

    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB")
    dst_size = os.path.getsize(path)
    print("DONE %s: %d -> %d tris, %.0f KB -> %.0f KB" % (name, before, after, src_size / 1024, dst_size / 1024))
    return {
        "name": name,
        "tris_before": before,
        "tris_after": after,
        "kb_before": round(src_size / 1024, 1),
        "kb_after": round(dst_size / 1024, 1),
    }


def main():
    os.makedirs(BACKUP_DIR, exist_ok=True)
    results = []
    for name in sorted(TARGETS):
        src = os.path.join(WEAPON_DIR, name + ".glb")
        bak = os.path.join(BACKUP_DIR, name + ".glb")
        if os.path.exists(src) and not os.path.exists(bak):
            shutil.copy2(src, bak)
        r = process(name, TARGETS[name])
        if r:
            results.append(r)
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(results, f, ensure_ascii=False, indent=2)
    print("REPORT: " + REPORT)


main()
