# Генератор сцены реквизита блока 2 «Порт».
# Раскладка — решение владельца 24.11:
#   восток (x=+60) и север (z=-60) — водные границы: причальная полоса,
#   кромка env_dock_edge, болларды, катер; за краем — процедурная вода;
#   запад (x=-60) — стена из 40-футовых контейнеров + козловой кран;
#   юг (z=+60) — промзабор с воротами, пакгауз, офисный контейнер.
# Коллизия препятствий — физический слой 3 (бит, значение 4), высокие
# объекты дополнительно на слой 5 (бит 16) — блокировка снарядов
# (как в блоке 1). Задник (кромка, забор, кран, катер, мачты) — без
# коллизии. Перегенерация: python Tools/gen_environment_block2.py.

from pathlib import Path
import math

# «Высокие» объекты — блокируют снаряды (слоай 5, маска 20).
TALL_BLOCKERS = {
    "env_container_20_blue", "env_container_40_orange",
    "env_warehouse", "env_office_container", "env_crates_stack",
    "env_pipe_rack", "env_forklift",
}

ROOT = Path(__file__).resolve().parent.parent
MODELS = "Objects/Models/Environment/Harbor_Block2"
OUT = ROOT / "Prefabs/Arena/environment_block2.tscn"

# Модели Tripo обычно нормированы до 1.0 по макс. габариту — scale =
# реальный размер; НО контейнеры исключение (см. замер 24.11 ниже).
# Кортеж = неравномерный масштаб (как автобус в блоке 1).
# collision: None (задник) или (sx, sy, sz) в осях враппера (м).
# Ориентации по диагностике (24.11): контейнеры/кромка/катер/трубы —
# длина по Z; кран/забор/офис/пакгауз — по X.
WALL40 = [-49, -36.7, -24.4, -12.1, 0.2, 12.5, 24.8, 37.1, 49.4]

PROPS = [
    # --- Запад: стена 40-футовых контейнеров (чередуем синий/оранж) ---
    # ВАЖНО (замер 24.11): родные пропорции GLB контейнеров искажены
    # Tripo — 0.5 × 0.47 × 1.0 (нормировка не по макс. габариту!),
    # поэтому scale на контейнерах ≈ (5, 5.7, L), а не (2.5, 2.7, L).
    ("env_container_40_orange.glb", (5.0, 5.74, 12.2), (2.6, 2.7, 12.4), [
        (-57.5, WALL40[0], 0), (-57.5, WALL40[2], 0), (-57.5, WALL40[4], 0),
        (-57.5, WALL40[6], 0), (-57.5, WALL40[8], 0),
    ]),
    ("env_container_20_blue.glb", (4.96, 5.4, 6.1), (2.6, 2.7, 6.2), [
        (-57.5, WALL40[1], 0), (-57.5, WALL40[3], 0, "red"),
        (-57.5, WALL40[5], 0), (-57.5, WALL40[7], 0, "green"),
    ]),
    # пара 40-футовых вторым эшелоном перед стеной
    ("env_container_40_orange.glb", (5.0, 5.74, 12.2), (2.6, 2.7, 12.4), [
        (-49.5, -30, 90), (-49.5, 20, 90),
    ]),
    # складская половина — 20-футовые по разметке боксов (как блок 1)
    ("env_container_20_blue.glb", (4.96, 5.4, 6.1), (2.6, 2.7, 6.2), [
        (-52.75, -43, 0), (-46.35, -43, 0, "green"),
        (-52.75, -11, 0, "red"), (-46.35, -11, 0),
        (-52.75, 15, 0),
    ]),
    ("env_container_40_orange.glb", (5.0, 5.74, 12.2), (2.6, 2.7, 12.4), [
        (-49.55, -33, 0), (-49.55, -1, 0), (-49.55, 25, 0),
    ]),
    # --- Запад: козловой кран (задник над стеной, без коллизии) ---
    ("env_gantry_crane.glb", 20.0, None, [
        (-57, 8, 0),
    ]),
    # --- Юг: промзабор с воротами по всему краю ---
    ("env_port_fence.glb", 4.0, None, [
        (x, 61, 0) for x in [ -58 + 4 * i for i in range(30) ]
    ]),
    # пакгауз и офисный контейнер вдоль южного забора
    ("env_warehouse.glb", 16.0, (15, 10, 14), [
        (-8, 53, 180),
    ]),
    ("env_office_container.glb", 7.0, (6.6, 3.5, 4.6), [
        (30, 56, 180),
    ]),
    # --- Восток: причальная кромка (15 сегментов по 8 м) ---
    ("env_dock_edge.glb", 8.0, None, [
        (63, z, 0) for z in [ -56 + 8 * i for i in range(15) ]
    ]),
    # катер у причала (в воде, за ареной)
    ("env_patrol_boat.glb", 8.0, None, [
        (74, -25, 200),
    ]),
    # болларды вдоль обоих причалов
    ("env_bollard.glb", 0.9, None, [
        (57, z, 0) for z in range(-52, 53, 13)
    ] + [
        (x, -57, 0) for x in range(-52, 53, 13)
    ]),
    # --- Север: трубные стеллажи на причальной полосе ---
    ("env_pipe_rack.glb", 12.0, (5.0, 2.6, 11.5), [
        (-30, -56, 90), (-10, -56, 90), (10, -56, 90), (28, -56, 90),
    ]),
    # --- Терминал в поле боя ---
    ("env_forklift.glb", 3.6, (1.6, 2.4, 3.2), [
        (33, -28, 90), (46, -40, -70),
    ]),
    ("env_crates_stack.glb", 2.6, (2.0, 2.3, 2.6), [
        (-44, 10, 15), (-20, -32, 40), (10, 26, -10), (38, 12, 105),
    ]),
    ("env_pallet_sacks.glb", 2.2, (2.1, 1.5, 1.9), [
        (-36, -8, 0), (16, 16, 75),
    ]),
    ("env_pallet_sacks2.glb", 2.4, (2.2, 1.3, 2.0), [
        (-6, -44, 30), (52, 30, -15),
    ]),
    ("env_cable_reel.glb", 2.4, (1.9, 2.3, 2.5), [
        (-26, 20, 0), (55, 6, 90),
    ]),
    ("env_barrel.glb", 1.0, (0.75, 1.0, 0.75), [
        (50, 20, 0), (51.2, 21.4, 0), (49.2, 21.8, 0),
        (-52, -34, 0), (-53.2, -32.8, 0), (12, 44, 0),
    ]),
    # осветительные мачты
    ("env_light_mast.glb", 13.0, None, [
        (38, 28, 0), (-32, -22, 0), (-48, 50, 0), (44, 50, 0),
    ]),
]

# Варианты перекраски 20-футового контейнера (текстуры рядом с GLB,
# готовит Tools/make_container_variants.py). В кортеж позиции можно
# добавить 4-й элемент — ключ варианта: (x, z, rot, "red").
# Внутреннее имя меш-ноды GLB (по inspect_tree.gd, 24.11).
CONTAINER_MESH_NODE = "tripo_node_6c292334-11cc-4fca-bc20-4059734991bd"
MAT_VARIANTS = {
    "red": "container_red.png",
    "green": "container_green.png",
}

# Вода за восточным и северным краями: одна L-образная плоскость
# (прямоугольник x 65..220, z -220..65) на y=0.10 — чуть ниже пола
# арены (0.13), шов закрывает причальная кромка.
WATER_POS = (142.5, 0.10, -77.5)
WATER_SIZE = (155, 285)


def main():
    lines = []
    ext_ids = {}
    shape_ids = {}
    n_ext = 0
    n_shape = 0

    for entry in PROPS:
        fname, scale, col, items = entry[0], entry[1], entry[2], entry[3]
        if fname not in ext_ids:
            n_ext += 1
            ext_ids[fname] = f"m{n_ext}"
        if col and col not in shape_ids:
            n_shape += 1
            shape_ids[col] = f"box{n_shape}"

    lines.append("[gd_scene format=4]")
    lines.append("")
    for fname, eid in ext_ids.items():
        lines.append(
            f'[ext_resource type="PackedScene" '
            f'path="res://{MODELS}/{fname}" id="{eid}"]'
        )
    lines.append(
        '[ext_resource type="Shader" path="res://Shaders/water_surface.gdshader" '
        'id="water_shader"]'
    )
    mat_ids = {}
    for key, png in MAT_VARIANTS.items():
        n_ext += 1
        mat_ids[key] = (f"tex_{key}", f"mat_{key}")
        lines.append(
            f'[ext_resource type="Texture2D" path="res://{MODELS}/{png}" '
            f'id="tex_{key}"]'
        )
    lines.append("")
    for col, sid in shape_ids.items():
        lines.append(f'[sub_resource type="BoxShape3D" id="{sid}"]')
        lines.append(f"size = Vector3({col[0]}, {col[1]}, {col[2]})")
        lines.append("")
    for key, (tex_id, mat_id) in mat_ids.items():
        lines.append(f'[sub_resource type="StandardMaterial3D" id="{mat_id}"]')
        lines.append(f'albedo_texture = ExtResource("{tex_id}")')
        lines.append("roughness = 0.9")
        lines.append("")
    lines.append('[sub_resource type="PlaneMesh" id="harbor_water_mesh"]')
    lines.append(f"size = Vector2({WATER_SIZE[0]}, {WATER_SIZE[1]})")
    lines.append("")
    lines.append('[sub_resource type="ShaderMaterial" id="harbor_water_mat"]')
    lines.append('shader = ExtResource("water_shader")')
    lines.append("")

    lines.append('[node name="EnvironmentBlock2" type="Node3D"]')
    lines.append("")

    counts = {}
    for entry in PROPS:
        fname, scale, col, items = entry[0], entry[1], entry[2], entry[3]
        mesh_fix = entry[4] if len(entry) > 4 else 0
        base = Path(fname).stem
        for item in items:
            x, z, rot = item[0], item[1], item[2]
            mat_key = item[3] if len(item) > 3 else None
            counts[base] = counts.get(base, 0) + 1
            name = f"{base}_{counts[base]}"
            ry = math.radians(rot)
            lines.append(f'[node name="{name}" type="Node3D" parent="."]')
            lines.append(f"position = Vector3({x}, 0, {z})")
            if rot:
                lines.append(f"rotation = Vector3(0, {ry:.6f}, 0)")
            lines.append("")
            lines.append(
                f'[node name="Model" parent="{name}" '
                f'instance=ExtResource("{ext_ids[fname]}")]'
            )
            if isinstance(scale, tuple):
                lines.append(
                    f"scale = Vector3({scale[0]}, {scale[1]}, {scale[2]})"
                )
            else:
                lines.append(f"scale = Vector3({scale}, {scale}, {scale})")
            if mesh_fix:
                lines.append(f"rotation = Vector3(0, {math.radians(mesh_fix):.6f}, 0)")
            lines.append("")
            if mat_key:
                # Перекраска: material_override на меш-ноде внутри инстанса
                lines.append(
                    f'[node name="{CONTAINER_MESH_NODE}" '
                    f'parent="{name}/Model" index="0"]'
                )
                lines.append(
                    f'material_override = SubResource("mat_{mat_key}")'
                )
                lines.append("")
            if col:
                lines.append(f'[node name="Body" type="StaticBody3D" parent="{name}"]')
                layer = 20 if base in TALL_BLOCKERS else 4
                lines.append(f"collision_layer = {layer}")
                lines.append("collision_mask = 0")
                lines.append("")
                lines.append(
                    f'[node name="Shape" type="CollisionShape3D" parent="{name}/Body"]'
                )
                lines.append(f"position = Vector3(0, {col[1] / 2}, 0)")
                lines.append(f'shape = SubResource("{shape_ids[col]}")')
                lines.append("")

    lines.append('[node name="HarborWater" type="MeshInstance3D" parent="."]')
    lines.append(
        f"position = Vector3({WATER_POS[0]}, {WATER_POS[1]}, {WATER_POS[2]})"
    )
    lines.append('mesh = SubResource("harbor_water_mesh")')
    lines.append('material_override = SubResource("harbor_water_mat")')
    lines.append("")

    OUT.write_text("\n".join(lines), encoding="utf-8")
    total = sum(len(entry[3]) for entry in PROPS)
    print(f"written: {OUT}  ({total} props, {n_ext} models, {n_shape} shapes)")


if __name__ == "__main__":
    main()
