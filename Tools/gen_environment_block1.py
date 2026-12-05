# Генератор сцены реквизита блока 1 «Город».
# Раскладка по зонам — документы/пайплайн-окружение.md (раздел 2, координаты мир).
# Коллизия препятствий — физический слой 3 (бит, значение 4): враги уже
# сканируют его (collision_mask = 15 во всех 25 префабах), герою добавлен
# в player.tscn (маска 9 -> 13), снаряды (маска 2) не затронуты.
# Перегенерация: python Tools/gen_environment_block1.py (перезапишет tscn).

from pathlib import Path
import math

# «Высокие» объекты (решение 22.11): блокируют снаряды. Дополнительно
# сажаем их на слой 5 (бит 16) — снаряды рейкастятся только по нему.
# Остановка сознательно НЕ в списке: снаряды пробивают её насквозь.
TALL_BLOCKERS = {
    "env_bus", "env_car_minivan1", "env_car_minivan2",
    "env_car_pickup1_green", "env_car_pickup2_red", "env_kiosk",
}

ROOT = Path(__file__).resolve().parent.parent
MODELS = "Objects/Models/Environment/City_Block1"
OUT = ROOT / "Prefabs/Arena/environment_block1.tscn"

# collision: None (визуал без коллизии) или (size_x, size_y, size_z).
# Модели нормализованы Tripo до 1.0 по макс. габариту — scale = реальный
# размер. Коробка коллизии задаётся в метрах (мирный масштаб).
# mesh_fix: корректирующий поворот меша ВНУТРИ враппера (градусы),
# если длина модели идёт вдоль Z — чтобы во враппер-пространстве длина
# была вдоль X, как у коробки коллизии. По диагностике
# Tools/diag_car_orient.gd (21.11): длина по Z у sedan1, sedan3,
# minivan2, bus; у остальных авто по X.
PROPS = [
    # --- Авто: главная улица (припаркованы у бордюров z=±4) и парковка ---
    # Масштаб авто увеличен ×~1.33 по замечанию владельца 21.11
    # («машины надо делать крупнее на 30–50 %»).
    ("env_car_sedan1_blue.glb", 6.0, (6.0, 1.9, 2.6), [
        (-30, -4, 0), (49, -26, 90), (56, 3, 175),
    ], 90),
    ("env_car_sedan2_blue.glb", 6.0, (6.0, 1.9, 2.6), [
        (-44, 4, 180), (33, -26, 90), (15, 57, 5),
    ], 0),
    ("env_car_sedan3_black.glb", 6.0, (6.0, 1.9, 2.6), [
        (24, -4, 0), (33, -44, -90), (-6, -56, 180),
    ], 90),
    ("env_car_minivan1.glb", 6.4, (6.4, 2.1, 2.6), [
        (-12, -4, 0), (41, -44, -90),
    ], 0),
    ("env_car_minivan2.glb", 6.4, (6.4, 2.1, 2.6), [
        (-22, 4, 180), (41, -26, 90), (54, -3.5, 95),
    ], 90),
    ("env_car_pickup1_green.glb", 6.6, (6.6, 2.1, 2.7), [
        (6, -4, 0), (49, -44, -90), (3, -55, 0),
    ], 0),
    ("env_car_pickup2_red.glb", 6.6, (6.6, 2.1, 2.7), [
        (2, 4, 180), (-56, 3, -80),
    ], 0),
    # env_bus: меш Tripo «расплющен» (локально 0.84 × 0.41 × 1.0 вместо
    # ~0.21 × 0.25 × 1.0 у реального автобуса) — сплющиваем модель
    # неравномерным масштабом до силуэта 14.5 × 3.8 × 3.3 = коллизии.
    # Высота намеренно завышена до 4.5 м (scale Y 11.0): игровая камера
    # под −60° сжимает вертикаль вдвое, и честные 3.8 м читаются как
    # «плита». 11.0 — ровно та высота первой (равномерной) версии, которая
    # читалась нормально; ширина/длина прижаты к коллизии (проверено
    # рендером с игровым углом, C:/tmp/bus_gamecam2.png).
    ("env_bus.glb", (3.93, 11.0, 14.5), (14.5, 4.5, 3.3), [
        (-52, 0, 0),
    ], 90),
    # --- Переулок (z 27..33) и служебные места ---
    ("env_dumpster.glb", 2.2, (2.2, 1.3, 1.2), [
        (-20, 30, 0), (53, -50, 90),
    ]),
    ("env_trashbags1.glb", 1.2, None, [
        (-36, 31.5, 0), (12, 28.5, 15), (51.5, -47, 0),
    ]),
    # --- Плаза 1 (центр круга -10,-18): фонтан + памятник ---
    ("env_fountain.glb", 3.0, (2.6, 1.5, 2.6), [
        (-10, -18, 0),
    ]),
    ("env_statue.glb", 5.0, (1.3, 5.0, 1.3), [
        (-10, -27, 0),
    ]),
    # --- Парк (x<-35, z>15) и плаза 2 (-30,30) ---
    ("env_tree1.fbx", 6.0, (0.6, 4.0, 0.6), [
        (-45, 25, 0), (-41, 36, 0), (-40, 48, 0), (-55, 20, 0),
        (-34, 33, 0), (-26, 35, 0),
    ]),
    ("env_bench.glb", 1.8, (1.8, 0.7, 0.6), [
        (-45, 30, 90), (-30, 22, 0),
    ]),
    # --- Тротуары: фонари и мелочь ---
    # «кобра» модели смотрит по локальному +X: поворачиваем светильник НА дорогу.
    # Главная (z ±7.5): с южного тротуара (z=-7.5) кобра → +z (rot -90),
    # с северного (z=+7.5) → -z (rot +90). Второстепенная: строго на тротуар
    # (x=9.5 западный / x=20.5 восточный), кобра → на проезжую часть.
    ("env_streetlamp.glb", 6.0, (0.35, 6.0, 0.35), [
        (-50, -7.5, -90), (-30, 7.5, 90), (-10, -7.5, -90), (10, 7.5, 90),
        (30, -7.5, -90), (50, 7.5, 90), (9.5, -30, 0), (20.5, 10, 180),
    ]),
    ("env_hydrant.glb", 0.8, (0.5, 0.8, 0.5), [
        (-26, 8, 0), (15, -8, 0),
    ]),
    # --- Барьеры: «дорожные работы» у второстепенной + тупик переулка ---
    ("env_barrier.glb", 1.25, (1.25, 0.8, 0.5), [
        (15.5, -1.2, 90), (15.5, 0.2, 90), (15.5, 1.6, 90),
        (-56, 28.5, 0), (-56, 31, 0),
        # перекрытие выездов с арены (решение 24.11): пробка/работы у рамки
        (54.5, -2.5, 90), (54.5, 0.5, 90),          # главная, восток
        (-54, -2, 90), (-54, 1.5, 90),              # главная, запад
        (13.5, 54, 0), (16.5, 54.5, 0),             # второстепенная, север
        (-4, -55, 90), (1, -55.5, 90),              # главная, юг
    ]),
    # --- Задник без коллизии (вогнутые формы) ---
    ("env_fence.glb", 2.0, None, [
        (-35, 17, 90), (-35, 19.5, 90), (-35, 22, 90),
        (-35, 24.5, 90), (-35, 27, 90), (-35, 29.5, 90),
        (58.5, -30, 90), (58.5, -27.5, 90), (58.5, -25, 90),
        (-20, 58.5, 0), (-17.5, 58.5, 0), (-15, 58.5, 0),
    ]),
    ("env_bus_stop.glb", 3.5, None, [
        (35, 8.5, 180),
    ]),
    ("env_kiosk.glb", 2.5, (2.2, 2.1, 2.1), [
        (33, 30, -90),
    ]),
]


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
    lines.append("")
    for col, sid in shape_ids.items():
        lines.append(f'[sub_resource type="BoxShape3D" id="{sid}"]')
        lines.append(f"size = Vector3({col[0]}, {col[1]}, {col[2]})")
        lines.append("")

    # --- Пруд парка (решение 24.11): процедурная вода, бортик нарисован
    # маской пола (апрон вокруг). Поверхность пола — на y=0.13, поэтому
    # дно (0.15) и вода (0.21) подняты выше неё; дно тёмное — даёт
    # иллюзию глубины без выемки в террейне. Коллизия не даёт герою/орде
    # заходить в воду (слой 3, маска 4 — как у прочих препятствий).
    lines.append('[sub_resource type="PlaneMesh" id="pond_water_mesh"]')
    lines.append("size = Vector2(13, 18)")
    lines.append("")
    lines.append('[sub_resource type="ShaderMaterial" id="pond_water_mat"]')
    lines.append('shader = ExtResource("water_shader")')
    lines.append("")
    lines.append('[sub_resource type="PlaneMesh" id="pond_bottom_mesh"]')
    lines.append("size = Vector2(13.3, 18.3)")
    lines.append("")
    lines.append('[sub_resource type="StandardMaterial3D" id="pond_bottom_mat"]')
    lines.append("albedo_color = Color(0.045, 0.11, 0.14, 1)")
    lines.append("roughness = 0.9")
    lines.append("")
    lines.append('[sub_resource type="BoxShape3D" id="pond_box"]')
    lines.append("size = Vector3(13.4, 1.2, 18.4)")
    lines.append("")

    lines.append('[node name="EnvironmentBlock1" type="Node3D"]')
    lines.append("")

    counts = {}
    for entry in PROPS:
        fname, scale, col, items = entry[0], entry[1], entry[2], entry[3]
        mesh_fix = entry[4] if len(entry) > 4 else 0
        base = Path(fname).stem
        for (x, z, rot) in items:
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
            # масштаб и корректировка ориентации меша — только на модели:
            # коллизия ниже задана в метрах мира во враппер-пространстве.
            # scale может быть числом (равномерно) или кортежем (sx, sy, sz)
            # для поправки пропорций кривых мешей (см. env_bus).
            if isinstance(scale, tuple):
                lines.append(
                    f"scale = Vector3({scale[0]}, {scale[1]}, {scale[2]})"
                )
            else:
                lines.append(f"scale = Vector3({scale}, {scale}, {scale})")
            if mesh_fix:
                lines.append(f"rotation = Vector3(0, {math.radians(mesh_fix):.6f}, 0)")
            lines.append("")
            if col:
                lines.append(f'[node name="Body" type="StaticBody3D" parent="{name}"]')
                # обычные: слой 3 (mask 4, ходьба); высокие: + слой 5
                # (mask 16) — блокировка снарядов.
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

    lines.append('[node name="ParkPondBottom" type="MeshInstance3D" parent="."]')
    lines.append("position = Vector3(-52.5, 0.15, 45)")
    lines.append('mesh = SubResource("pond_bottom_mesh")')
    lines.append('material_override = SubResource("pond_bottom_mat")')
    lines.append("")
    lines.append('[node name="ParkPondWater" type="MeshInstance3D" parent="."]')
    lines.append("position = Vector3(-52.5, 0.21, 45)")
    lines.append('mesh = SubResource("pond_water_mesh")')
    lines.append('material_override = SubResource("pond_water_mat")')
    lines.append("")
    lines.append('[node name="ParkPondBody" type="StaticBody3D" parent="."]')
    lines.append("position = Vector3(-52.5, 0, 45)")
    lines.append("collision_layer = 4")
    lines.append("collision_mask = 0")
    lines.append("")
    lines.append('[node name="Shape" type="CollisionShape3D" parent="ParkPondBody"]')
    lines.append("position = Vector3(0, 0.6, 0)")
    lines.append('shape = SubResource("pond_box")')
    lines.append("")

    OUT.write_text("\n".join(lines), encoding="utf-8")
    total = sum(len(entry[3]) for entry in PROPS)
    print(f"written: {OUT}  ({total} props, {n_ext} models, {n_shape} shapes)")


if __name__ == "__main__":
    main()
