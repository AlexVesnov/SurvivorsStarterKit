# -*- coding: utf-8 -*-
"""Генератор данных героя Ricochet: 12 конфигов оружия + 18 апгрейдов/пассивов,
сцены префабов, hero_ricochet.tres, копия иконок, патч shop_data.tres.
Запуск из cwd = SurvivorsStarterKit: python Tools/gen_ricochet_data.py
"""
import os, shutil, math

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WCFG = "res://Resources/Weapons"
WPREFAB = "res://Prefabs/Powerups"
MODELS = "res://Objects/Models/Heroes/Ricochet/weapon"

# ---------- шаблоны ----------
TRES_HEAD = '[gd_resource type="Resource" script_class="WeaponConfig" load_steps={steps} format=3]\n\n[ext_resource type="Script" path="res://Scripts/Combat/WeaponConfig.cs" id="1_cfg"]\n[ext_resource type="Script" path="res://Scripts/Combat/WeaponLevelData.cs" id="1_lvl"]\n'

def lvl_block(i, fields):
    lines = [f'[sub_resource type="Resource" id="lvl{i}"]', 'script = ExtResource("1_lvl")']
    for k, v in fields:
        if isinstance(v, float):
            v = f"{v:.4f}".rstrip("0").rstrip(".")
            lines.append(f"{k} = {v}")
        elif isinstance(v, str):
            lines.append(f'{k} = "{v}"')
        else:
            lines.append(f"{k} = {v}")
    return "\n".join(lines)

def write_tres(path, cfg, levels):
    body = TRES_HEAD.format(steps=2 + len(levels) + 1)
    body += "\n".join(lvl_block(i + 1, f) for i, f in enumerate(levels))
    body += "\n\n[resource]\nscript = ExtResource(\"1_cfg\")\n"
    for k, v in cfg:
        if isinstance(v, str):
            body += f'{k} = "{v}"\n'
        elif isinstance(v, Color):
            body += f"Tint = Color({v.r}, {v.g}, {v.b}, 1)\n"
        else:
            body += f"{k} = {v}\n"
    with open(path, "w", encoding="utf-8") as f:
        f.write(body)

class Color:
    def __init__(self, r, g, b): self.r, self.g, self.b = r, g, b

def progress(base_dmg, base_cd, n=10, cd_step=0.0):
    """10 уровней: урон +10%/уровень, раз в 3 уровня чуть быстрее кд."""
    out = []
    for i in range(1, n + 1):
        dmg = round(base_dmg * (1 + 0.1 * (i - 1)), 1)
        cd = round(base_cd * (1 - cd_step * ((i - 1) // 3)), 2)
        out.append((dmg, cd))
    return out

# ---------- руки: 12 оружий ----------
# kind: shoot | melee | disc
WEAPONS = [
    dict(id="ric_pistol", name="Пистолет", sym="⌐", branch=0, style=1, scale=1, price=25,
         desc="Акимбо-пистолеты: высокий темп, две пули за выстрел.",
         tint=Color(1, 0.85, 0.3), kind="shoot", model="wpn_rikoshet_pistol.glb",
         base=dict(dmg=5, cd=0.5, amount=2, rng=14, speed=30, life=0.8, kb=0.5)),
    dict(id="ric_smg", name="Пистолет-пулемёт", sym="⋙", branch=0, style=1, scale=1, price=25,
         desc="Очереди по конусу: разброс, низкий урон за пулю, много пуль.",
         tint=Color(1, 0.75, 0.2), kind="shoot", model="wpn_rikoshet_smg.glb",
         base=dict(dmg=3, cd=0.55, amount=3, rng=12, speed=30, life=0.7, kb=0.3)),
    dict(id="ric_revolver", name="Револьвер", sym="◉", branch=0, style=1, scale=1, price=25,
         desc="Тяжёлые пули: медленнее пистолета, но каждая бьёт больно.",
         tint=Color(0.95, 0.6, 0.25), kind="shoot", model="wpn_rikoshet_revolver.glb",
         base=dict(dmg=14, cd=0.7, amount=1, rng=16, speed=35, life=0.8, kb=1.0)),
    dict(id="ric_rifle", name="Автомат", sym="╬", branch=0, style=1, scale=1, price=30,
         desc="Винтовочные залпы по ближней целе; живёт в двух руках.",
         tint=Color(0.9, 0.9, 0.95), kind="shoot", model="wpn_rikoshet_rifle.glb",
         base=dict(dmg=8, cd=0.6, amount=2, rng=18, speed=40, life=0.9, kb=0.6)),
    dict(id="ric_sword", name="Меч", sym="⚔", branch=1, style=0, scale=0, price=25,
         desc="Средние дуги, стабильный урон.",
         tint=Color(0.85, 0.88, 0.92), kind="melee", model="wpn_rikoshet_sword.glb",
         base=dict(dmg=12, cd=0.8, rng=2.6, arc=110, kb=3.0)),
    dict(id="ric_knife", name="Спецназовский нож", sym="‡", branch=1, style=0, scale=0, price=25,
         desc="Очень быстрые серии, низкий урон за удар.",
         tint=Color(0.8, 0.85, 0.9), kind="melee", model="wpn_rikoshet_knife.glb",
         base=dict(dmg=6, cd=0.35, rng=2.0, arc=80, kb=1.0)),
    dict(id="ric_knuckles", name="Кастет", sym="⋔", branch=1, style=0, scale=0, price=25,
         desc="Быстрые удары в упор, малая досягаемость.",
         tint=Color(0.9, 0.7, 0.5), kind="melee", model="wpn_rikoshet_knuckles.glb",
         base=dict(dmg=4, cd=0.25, rng=1.6, arc=70, kb=0.8)),
    dict(id="ric_tomahawk", name="Томагавк", sym="⌒", branch=1, style=1, scale=0, price=30,
         desc="Метательный топорик: пробивает линию врагов и возвращается.",
         tint=Color(0.85, 0.75, 0.6), kind="disc", model="wpn_rikoshet_tomahawk.glb",
         base=dict(dmg=10, cd=1.2, rng=10, speed=18, life=1.2, kb=2.0)),
    dict(id="ric_tanto", name="Кинжал", sym="†", branch=2, style=0, scale=0, price=25,
         desc="Быстрые точные тычки и броски, средний темп.",
         tint=Color(0.7, 0.75, 0.85), kind="melee", model="wpn_rikoshet_tanto.glb",
         base=dict(dmg=7, cd=0.4, rng=2.2, arc=70, kb=1.0)),
    dict(id="ric_shuriken", name="Сюрикен", sym="✶", branch=2, style=1, scale=1, price=25,
         desc="Метательные звёзды: высокий темп, низкий урон.",
         tint=Color(0.75, 0.85, 0.9), kind="shoot", model="wpn_rikoshet_shuriken.glb",
         base=dict(dmg=4, cd=0.45, amount=1, rng=12, speed=25, life=0.8, kb=0.5)),
    dict(id="ric_katana", name="Катана", sym="╱", branch=2, style=0, scale=0, price=30,
         desc="Широкие дуги, высокий урон за удар.",
         tint=Color(0.9, 0.9, 0.98), kind="melee", model="wpn_rikoshet_katana.glb",
         base=dict(dmg=13, cd=0.75, rng=2.8, arc=130, kb=3.5)),
    dict(id="ric_kusarigama", name="Кусаригама", sym="⌁", branch=2, style=0, scale=0, price=30,
         desc="Удар по дуге на дистанции через цепь.",
         tint=Color(0.7, 0.8, 0.75), kind="melee", model="wpn_rikoshet_kusarigama.glb",
         base=dict(dmg=9, cd=0.65, rng=3.2, arc=90, kb=2.0)),
]

NOTES_SHOOT = [
    "Базовый образец.",
    "Больше урон.",
    "Больше урон.",
    "Скорострельность выше.",
    "Ещё больше урон.",
    "Снарядов больше на единицу.",
    "Больше урон.",
    "Скорострельность выше.",
    "Больше урон.",
    "Максимум прокачки.",
]
NOTES_MELEE = [
    "Базовый образец.",
    "Больше урон.",
    "Дуга шире.",
    "Взмахи чаще.",
    "Больше урон.",
    "Радиус больше.",
    "Больше урон.",
    "Взмахи чаще.",
    "Больше урон.",
    "Максимум прокачки.",
]

# ---------- плечи (12) и спина (6) ----------
UPGRADES = [
    # id, имя, символ, ветка, описание, price, extra-поля уровня
    ("ricup_explosive", "Разрывные патроны", "✸", 0, "Каждое попадание огнестрела даёт взрыв = 50% урона оружия в малом радиусе.", 120, {}),
    ("ricup_pierce", "Пробивные патроны", "⇶", 0, "Снаряды огнестрела пробивают до 2 целей насквозь.", 120, {}),
    ("ricup_underslung", "Подствольник", "●", 0, "Подствольный гранатомёт: периодически выстрел гранатой (только с автоматом).", 150, {"Damage": 15.0, "CooldownSec": 4.0, "AreaRadius": 2.5}),
    ("ricup_bounce_ammo", "Патроны-рикошеты", "↝", 0, "Снаряды огнестрела отскакивают в соседнюю цель.", 130, {}),
    ("ricup_wide", "Шире и больнее", "◠", 1, "+35% к радиусу атаки мили-оружия.", 120, {}),
    ("ricup_magnet", "Магнитные рукояти", "∩", 1, "Мили-оружие периодически летит вперёд с пробитием по линии и возвращается.", 130, {"Damage": 10.0, "CooldownSec": 3.0}),
    ("ricup_poison", "Медленное страдание", "☠", 1, "Удары мили-оружия накладывают стакающийся яд (DoT).", 120, {}),
    ("ricup_bleed", "Кровотечение", "❥", 1, "Удары мили-оружия накладывают стаки кровотечения (DoT).", 120, {}),
    ("ricup_shadow", "Теневой шаг", "◐", 2, "После уворота следующая атака наносит ×2 урона.", 130, {}),
    ("ricup_smoke", "Дымовая завеса", "☁", 2, "При увороте шанс облака дыма: враги внутри замедлены.", 120, {}),
    ("ricup_shuriken_bounce", "Рикошет сюрикена", "✶", 2, "Сюрикены отскакивают к ещё одной цели.", 120, {}),
    ("ricup_crit", "Меткий глаз", "✜", 2, "+15% к шансу критического удара.", 120, {}),
    ("ricback_try_kill", "Попробуй убей", "✚", 1, "+5 к регенерации здоровья.", 150, {}),
    ("ricback_park", "Прогулка в парке", "⇒", 1, "+10% к скорости передвижения.", 150, {}),
    ("ricback_spine", "Прокаченный спинной мозг", "⚡", 0, "+50% к скорости атаки.", 150, {}),
    ("ricback_accord", "Предсмертный аккорд", "♪", 0, "+30% к урону, пока здоровье ниже 50%.", 150, {}),
    ("ricback_dodge", "Чутьё ниндзя", "↷", 2, "+30% к уворотам.", 150, {}),
    ("ricback_killer", "Инстинкты убийцы", "✖", 2, "+20% к урону.", 150, {}),
]

# ---------- сцены ----------
SCENE_SHOOT = '''[gd_scene load_steps=4 format=3]

[ext_resource type="Script" path="res://Scripts/Combat/Weapons/Shooting.cs" id="1"]
[ext_resource type="PackedScene" uid="uid://be0fj2ysqm1a4" path="res://Prefabs/Powerups/bullet.tscn" id="2"]
[ext_resource type="Resource" path="res://Resources/Weapons/{id}.tres" id="3"]

[node name="{node}" type="Node3D"]
script = ExtResource("1")
Config = ExtResource("3")
BulletPrefab = ExtResource("2")
'''
SCENE_MELEE = '''[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://Scripts/Combat/Weapons/MeleeSweep.cs" id="1"]
[ext_resource type="Resource" path="res://Resources/Weapons/{id}.tres" id="2"]

[node name="{node}" type="Node3D"]
script = ExtResource("1")
Config = ExtResource("2")
'''
SCENE_DISC = SCENE_MELEE.replace("MeleeSweep.cs", "ChainDiscs.cs")
SCENE_UP = '''[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://Scripts/Combat/Weapons/RicUpgrade.cs" id="1"]
[ext_resource type="Resource" path="res://Resources/Weapons/{id}.tres" id="2"]

[node name="{node}" type="Node3D"]
script = ExtResource("1")
Config = ExtResource("2")
'''

def pascal(sid):
    return "".join(w.capitalize() for w in sid.split("_"))

def main():
    n_res = 0
    # --- оружие ---
    for w in WEAPONS:
        b = w["base"]
        levels = []
        for i, (dmg, cd) in enumerate(progress(b["dmg"], b["cd"], 10, cd_step=0.05)):
            if w["kind"] == "melee":
                rng = b["rng"] * (1.1 if i >= 5 else 1.0)
                arc = b["arc"] + (15 if i in (2, 4) else 0)
                fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", round(rng, 2)),
                          ("ArcAngle", arc), ("Knockback", b["kb"]), ("Note", NOTES_MELEE[i])]
            elif w["kind"] == "disc":
                fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                          ("ProjectileSpeed", b["speed"]), ("Lifetime", b["life"]),
                          ("Knockback", b["kb"]), ("Note", NOTES_SHOOT[i])]
            else:
                amount = b["amount"] + (1 if i == 5 else 0)
                fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                          ("Amount", amount), ("ProjectileSpeed", b["speed"]), ("Lifetime", b["life"]),
                          ("Knockback", b["kb"]), ("Note", NOTES_SHOOT[i])]
            levels.append(fields)
        cfg = [
            ("WeaponId", w["id"]), ("DisplayName", w["name"]), ("Symbol", w["sym"]),
            ("Slot", 0), ("Price", w["price"]), ("Description", w["desc"]),
            ("DamageType", 0), ("Style", w["style"]), ("DamageScale", w["scale"]),
            ("__tint__", w["tint"]),
            ("GradeEffect", 0), ("GradeEffectParam1", 0.0), ("GradeEffectParam2", 0.0),
            ("WeaponScenePath", f"{WPREFAB}/{w['id']}.tscn"),
            ("ModelPath", f"{MODELS}/{w['model']}"),
        ]
        if w["kind"] == "disc":
            cfg.append(("ProjectileModelPath", f"{MODELS}/{w['model']}"))
        cfg.append(("Branch", w["branch"]))
        cfg.append(("AbilityConfigPath", ""))
        # Tint пишем до GradeEffect, как у существующих конфигов: пересоберём порядок
        ordered = cfg[:9] + [("__tint__", w["tint"])] + cfg[10:]
        text = []
        for k, v in ordered:
            if k == "__tint__":
                t = v
                text.append(("Tint", f"Color({t.r}, {t.g}, {t.b}, 1)"))
            else:
                text.append((k, v))
        # подмена writer для Tint-строки
        body = TRES_HEAD.format(steps=2 + len(levels) + 1)
        body += "\n".join(lvl_block(i + 1, f) for i, f in enumerate(levels))
        body += "\n\n[resource]\nscript = ExtResource(\"1_cfg\")\n"
        for k, v in text:
            if k == "Tint":
                body += f"{k} = {v}\n"
            elif isinstance(v, str):
                body += f'{k} = "{v}"\n'
            else:
                body += f"{k} = {v}\n"
        body += "Levels = Array[WeaponLevelData]([" + ", ".join(
            f'SubResource("lvl{i+1}")' for i in range(len(levels))) + "])\n"
        with open(os.path.join(ROOT, "Resources/Weapons", w["id"] + ".tres"), "w", encoding="utf-8") as f:
            f.write(body)
        n_res += 1
        scene = {"shoot": SCENE_SHOOT, "melee": SCENE_MELEE, "disc": SCENE_DISC}[w["kind"]]
        with open(os.path.join(ROOT, "Prefabs/Powerups", w["id"] + ".tscn"), "w", encoding="utf-8") as f:
            f.write(scene.format(id=w["id"], node=pascal(w["id"])))

    # --- апгрейды/пассивы ---
    for uid, name, sym, branch, desc, price, extra in UPGRADES:
        slot = 1 if uid.startswith("ricup_") else 2
        fields = [("Damage", float(extra.get("Damage", 1))), ("CooldownSec", float(extra.get("CooldownSec", 1))),
                  ("AttackRange", 10.0)]
        if "AreaRadius" in extra:
            fields.append(("AreaRadius", float(extra["AreaRadius"])))
        fields.append(("Note", desc))
        cfg = [("WeaponId", uid), ("DisplayName", name), ("Symbol", sym), ("Slot", slot),
               ("Price", price), ("Description", desc), ("DamageType", 0), ("Style", 0),
               ("DamageScale", 0), ("__tint__", Color(0.9, 0.85, 0.7)),
               ("GradeEffect", 0), ("GradeEffectParam1", 0.0), ("GradeEffectParam2", 0.0),
               ("WeaponScenePath", f"{WPREFAB}/{uid}.tscn"), ("ModelPath", ""),
               ("Branch", branch), ("AbilityConfigPath", "")]
        body = TRES_HEAD.format(steps=4)
        body += lvl_block(1, fields)
        body += "\n\n[resource]\nscript = ExtResource(\"1_cfg\")\n"
        for k, v in cfg:
            if k == "__tint__":
                t = v
                body += f"Tint = Color({t.r}, {t.g}, {t.b}, 1)\n"
            elif isinstance(v, str):
                body += f'{k} = "{v}"\n'
            else:
                body += f"{k} = {v}\n"
        body = body.replace('Levels = ', 'Levels = ')  # Levels добавим вручную
        body += 'Levels = Array[WeaponLevelData]([SubResource("lvl1")])\n'
        with open(os.path.join(ROOT, "Resources/Weapons", uid + ".tres"), "w", encoding="utf-8") as f:
            f.write(body)
        n_res += 1
        with open(os.path.join(ROOT, "Prefabs/Powerups", uid + ".tscn"), "w", encoding="utf-8") as f:
            f.write(SCENE_UP.format(id=uid, node=pascal(uid)))

    # --- hero_ricochet.tres ---
    hero = '''[gd_resource type="Resource" script_class="HeroConfig" format=3]

[ext_resource type="Script" path="res://Scripts/Progression/HeroConfig.cs" id="1_hero"]

[resource]
script = ExtResource("1_hero")
HeroId = "ricochet"
DisplayName = "Рикошет"
Symbol = "✚"
Concept = "Болтливый наёмник с фактором регенерации. Классическое оружие трёх веток (рендж/мили/ниндзя), апгрейды на оружие и пассивные усиления. Несовместимость веток — фича и вызов."
MaxHealth = 60.0
Armor = 1.0
HealthRegen = 3.0
ShieldRegen = 0.0
Dodge = 0.12
Lifesteal = 0.0
MoveSpeed = 9.0
SpeedPercent = 0.0
ExperiencePercent = 0.0
PickupRadius = 2.5
DurationPercent = 0.0
Damage = 0.0
MeleeDamage = 0.0
RangedDamage = 0.0
ElementalDamage = 0.0
CommandDamage = 0.0
AttackSpeed = 1.0
CritChance = 0.0
CritMultiplier = 2.0
RangeBonus = 0.0
ExplosionDamage = 0.0
ExplosionRadius = 0.0
KnockbackBonus = 0.0
BounceBonus = 0.0
PierceBonus = 0.0
AreaScale = 1.0
'''
    with open(os.path.join(ROOT, "Resources/Progression", "hero_ricochet.tres"), "w", encoding="utf-8") as f:
        f.write(hero)

    # --- иконки ---
    icon_map = {
        "Попробуй убей": "try_kill", "Прогулка в парке": "park_walk",
        "Прокаченный спинной мозг": "spine_brain", "Предсмертный аккорд": "death_accord",
        "Чутьё ниндзя": "ninja_sense", "Инстинкты убийцы": "killer_instincts",
        "Разрывные патроны": "explosive_rounds", "Пробивные патроны": "piercing_rounds",
        "Подствольный гранатомёт": "underslung_gl", "Патроны-рикошеты": "ricochet_ammo",
        "Шире и больнее": "wider_pain", "Магнитные рукояти": "magnet_grips",
        "Медленное страдание": "slow_agony", "Кровотечение": "bleeding",
        "Теневой шаг": "shadow_step", "Дымовая завеса": "smoke_screen",
        "Рикошет сюрикена": "shuriken_bounce", "Меткий глаз": "sharp_eye",
    }
    dst_dir = os.path.join(ROOT, "Resources/UI/Icons/Ricochet")
    os.makedirs(dst_dir, exist_ok=True)
    src_dir = os.path.join(ROOT, "Objects/Models/Heroes/Ricochet/icons")
    for ru, lat in icon_map.items():
        src = os.path.join(src_dir, ru + ".png")
        dst = os.path.join(dst_dir, lat + ".png")
        shutil.copyfile(src, dst)

    # --- патч shop_data.tres ---
    shop_path = os.path.join(ROOT, "Resources/Economy/shop_data.tres")
    with open(shop_path, encoding="utf-8") as f:
        shop = f.read()
    all_ids = [w["id"] for w in WEAPONS] + [u[0] for u in UPGRADES]
    ext_lines = "".join(
        f'[ext_resource type="Resource" path="res://Resources/Weapons/{sid}.tres" id="ric{i+1}"]\n'
        for i, sid in enumerate(all_ids))
    if "RicochetCatalog" in shop:
        print("shop_data.tres уже пропатчен — пропускаю")
    else:
        shop = shop.replace("[resource]\n", ext_lines + "[resource]\n", 1)
        cat = "RicochetCatalog = Array[WeaponConfig]([" + ", ".join(
            f'ExtResource("ric{i+1}")' for i in range(len(all_ids))) + "])\n"
        shop += cat
        import re
        m = re.search(r"load_steps=(\d+)", shop)
        shop = shop.replace(f"load_steps={m.group(1)}", f"load_steps={int(m.group(1)) + len(all_ids)}", 1)
        with open(shop_path, "w", encoding="utf-8") as f:
            f.write(shop)

    print(f"OK: {n_res} конфигов+сцен, hero_ricochet.tres, {len(icon_map)} иконок, shop_data.tres (+{len(all_ids)})")

if __name__ == "__main__":
    main()
