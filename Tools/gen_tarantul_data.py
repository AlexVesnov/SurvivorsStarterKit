# -*- coding: utf-8 -*-
"""Генератор данных героя Tarantul: 8 рук + 8 «Паучье чутьё» + 8 спины,
сцены префабов, hero_tarantul.tres, копия иконок, патч shop_data.tres.
Запуск из cwd = SurvivorsStarterKit: python Tools/gen_tarantul_data.py
"""
import os, shutil

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WPREFAB = "res://Prefabs/Powerups"
MODELS = "res://Objects/Models/Heroes/Tarantul/weapon"

TRES_HEAD = '[gd_resource type="Resource" script_class="WeaponConfig" load_steps={steps} format=3]\n\n[ext_resource type="Script" path="res://Scripts/Combat/WeaponConfig.cs" id="1_cfg"]\n[ext_resource type="Script" path="res://Scripts/Combat/WeaponLevelData.cs" id="1_lvl"]\n'
TRES_HEAD_STA = TRES_HEAD + '[ext_resource type="Script" path="res://Scripts/Combat/StatusApplicationSpec.cs" id="1_sta"]\n'

class Color:
    def __init__(self, r, g, b): self.r, self.g, self.b = r, g, b

class Raw(str):
    """Строка без кавычек (ссылка на SubResource и т.п.)."""

def fmt(v):
    if isinstance(v, float):
        return f"{v:.4f}".rstrip("0").rstrip(".")
    return str(v)

def lvl_block(i, fields):
    lines = [f'[sub_resource type="Resource" id="lvl{i}"]', 'script = ExtResource("1_lvl")']
    for k, v in fields:
        if isinstance(v, Raw):
            lines.append(f"{k} = {v}")
        elif isinstance(v, str):
            lines.append(f'{k} = "{v}"')
        else:
            lines.append(f"{k} = {fmt(v)}")
    return "\n".join(lines)

def write_config(path, cfg, levels, status=None):
    """status: (type, chance, duration, stacks) — один спек на все уровни."""
    steps = 2 + len(levels) + 1 + (1 if status else 0)
    body = (TRES_HEAD_STA if status else TRES_HEAD).format(steps=steps)
    if status:
        t, ch, dur, st = status
        body += (f'[sub_resource type="Resource" id="sta"]\n'
                 f'script = ExtResource("1_sta")\n'
                 f'Type = {t}\nChance = {fmt(ch)}\nDurationSec = {fmt(dur)}\nStacks = {st}\n')
    if status:
        # в каждый уровень добавляем ссылку на спек статуса
        levels = [f + [("StatusApplications", Raw('Array[StatusApplicationSpec]([SubResource("sta")])'))]
                  for f in levels]
    body += "\n".join(lvl_block(i + 1, f) for i, f in enumerate(levels))
    body += "\n\n[resource]\nscript = ExtResource(\"1_cfg\")\n"
    for k, v in cfg:
        if isinstance(v, Color):
            body += f"Tint = Color({v.r}, {v.g}, {v.b}, 1)\n"
        elif isinstance(v, str):
            body += f'{k} = "{v}"\n'
        else:
            body += f"{k} = {fmt(v)}\n"
    body += "Levels = Array[WeaponLevelData]([" + ", ".join(
        f'SubResource("lvl{i+1}")' for i in range(len(levels))) + "])\n"
    with open(path, "w", encoding="utf-8") as f:
        f.write(body)

def progress(base_dmg, base_cd, n=10, cd_step=0.05):
    out = []
    for i in range(1, n + 1):
        dmg = round(base_dmg * (1 + 0.1 * (i - 1)), 1)
        cd = round(base_cd * (1 - cd_step * ((i - 1) // 3)), 2)
        out.append((dmg, cd))
    return out

NOTES_10 = [
    "Базовый образец.", "Больше урон.", "Больше урон.",
    "Скорострельность выше.", "Ещё больше урон.", "Эффективность выше.",
    "Больше урон.", "Скорострельность выше.", "Больше урон.",
    "Максимум прокачки.",
]

PURPLE = Color(0.62, 0.42, 0.85)
VIOLET = Color(0.55, 0.35, 0.8)
TOX = Color(0.45, 0.75, 0.4)
WEB = Color(0.75, 0.7, 0.95)

SLOWED = (3, 1.0, 2.0, 1)   # Type 3, шанс 1, 2 с, 1 стак
POISON = (6, 1.0, 3.0, 1)   # Type 6 (Poisoned), 3 с, 1 стак
POISON2 = (6, 1.0, 3.0, 2)

# kind: melee | shoot | swarm; scene mapping ниже
HANDS = [
    dict(id="tar_claws", name="Когти", sym="⋔", branch=1, style=0, scale=0, price=25,
         desc="Быстрые удары когтями в упор, высокий темп.",
         tint=PURPLE, kind="melee", model="",
         base=dict(dmg=6, cd=0.35, rng=2.0, arc=80, kb=1.0), status=None),
    dict(id="tar_chitin_blades", name="Хитиновые клинки", sym="‡", branch=1, style=0, scale=0, price=30,
         desc="Клинки из хитина «вылезают» над кистями: тяжёлые дуги, замедление.",
         tint=VIOLET, kind="melee", model="wpn_tarantul_chitin_blades.glb",
         base=dict(dmg=12, cd=0.8, rng=2.6, arc=110, kb=3.0), status=SLOWED),
    dict(id="tar_sting", name="Жало", sym="†", branch=2, style=0, scale=2, price=25,
         desc="Колющий удар жалом: средний темп, отравляет цель.",
         tint=TOX, kind="melee", model="",
         base=dict(dmg=8, cd=0.5, rng=2.2, arc=90, kb=1.5), status=POISON),
    dict(id="tar_web_launcher", name="Пускатель", sym="⌐", branch=0, style=1, scale=1, price=25,
         desc="Паутинные залпы: две нити за выстрел, замедляют цель.",
         tint=WEB, kind="shoot", model="wpn_web_launcher.glb",
         base=dict(dmg=6, cd=0.55, amount=2, rng=14, speed=30, life=0.8, kb=0.5), status=SLOWED),
    dict(id="tar_thread", name="Нить", sym="⋙", branch=0, style=1, scale=1, price=25,
         desc="Плотный рой режущих нитей: очереди по конусу, низкий урон за нить.",
         tint=WEB, kind="shoot", model="",
         base=dict(dmg=4, cd=0.4, amount=3, rng=12, speed=28, life=0.7, kb=0.3), status=None),
    dict(id="tar_poison_spit", name="Ядовитый плевок", sym="☄", branch=2, style=1, scale=2, price=25,
         desc="Плевки токсином: два стака яда за попадание.",
         tint=TOX, kind="shoot", model="",
         base=dict(dmg=5, cd=0.5, amount=1, rng=10, speed=24, life=0.7, kb=0.3), status=POISON2),
    dict(id="tar_spider_poison", name="Ядовитые паучки", sym="✣", branch=3, style=1, scale=3, price=30,
         desc="Роевой модуль выпускает паучков: кусают ближних, оставляя яд.",
         tint=PURPLE, kind="swarm", model="",
         base=dict(dmg=5, cd=1.2, amount=2, rng=10), status=None),
    dict(id="tar_spider_bomb", name="Взрывные паучки", sym="✸", branch=3, style=1, scale=3, price=30,
         desc="Паучки-подрывники: бегут к цели и взрываются с отравлением.",
         tint=Color(0.85, 0.55, 0.4), kind="swarm", model="",
         base=dict(dmg=14, cd=2.5, amount=1, rng=12, area=2.2), status=None),
]

SENSE = [
    ("tar_sense_counter", "Контрукус", "↯", 1, "При увороте контрудар по атаковавшему (10 урона, короткий кулдаун)."),
    ("tar_sense_tangle", "Запутывание", "⌁", 1, "При увороте атаковавший запутывается в паутине: замедление."),
    ("tar_sense_fury", "Ярость уклонения", "↷", 1, "После уворота +35% к скорости атаки на 2 секунды."),
    ("tar_sense_phobia", "Арахнофобия", "◉", 1, "После уворота следующий урон героя ×2."),
    ("tar_sense_fountain", "Ядовитый фонтан", "☣", 2, "При увороте мини-всплеск яда вокруг героя."),
    ("tar_sense_doping", "Ядовитый допинг", "❥", 2, "Регенерация +1 за каждого отравленного врага рядом (радиус 8 м)."),
    ("tar_sense_helpers", "Умные помощники", "✚", 3, "Паучки-прислужники: +2 м к радиусу сбора."),
    ("tar_sense_sync", "Синхрон", "⇶", 3, "После уворота следующий залп роя бьёт дважды."),
]

# kind: back (TarBack) | swarm (TarSwarm) | melee (MeleeSweep, execute)
BACKS = [
    dict(id="tar_back_execute", name="Мгновенное убийство", sym="☠", branch=1, kind="melee",
         desc="Круговой удар клинками на 360° вокруг героя.",
         base=dict(dmg=20, cd=1.6, rng=2.6, arc=360, kb=2.0), status=None),
    dict(id="tar_back_jump", name="Паучий прыжок", sym="↟", branch=1, kind="back",
         desc="Прыжок с разворотом: нова вокруг героя, отброс и замедление.",
         base=dict(dmg=16, cd=4.0, area=3.0, kb=4.0), status=SLOWED),
    dict(id="tar_back_web_bomb", name="Паутинная бомба", sym="●", branch=0, kind="back",
         desc="Навесной бросок бомбы: взрыв по площади и замедление.",
         base=dict(dmg=15, cd=3.5, rng=16, speed=14, area=2.5), status=SLOWED),
    dict(id="tar_back_web_trap", name="Паучья ловушка", sym="◠", branch=0, kind="back",
         desc="Кольцо паутины у ног: врагов притягивает к герою и замедляет.",
         base=dict(dmg=1, cd=5.0, area=4.0, life=4.0), status=None),
    dict(id="tar_back_incubator", name="Инкубатор", sym="✺", branch=2, kind="back",
         desc="Трупы с ядом взрываются, заражая соседей (урон + яд).",
         base=dict(dmg=10, cd=1.0, area=3.0), status=None),
    dict(id="tar_back_plague", name="Чумная зона", sym="☣", branch=2, kind="back",
         desc="До двух чумных зон у врагов: тикающий урон и стаки яда.",
         base=dict(dmg=6, cd=4.0, rng=14, area=3.0, amount=2, life=3.0, tick=0.5), status=None),
    dict(id="tar_back_spider_heavy", name="Мехопаук", sym="✜", branch=3, kind="swarm",
         desc="Тяжёлый мехопаук: дальние выстрелы; все паучки роя бьют сильнее, пока он жив.",
         base=dict(dmg=10, cd=1.5, rng=14), status=None),
    dict(id="tar_back_spider_atomic", name="Атомный паук", sym="☢", branch=3, kind="swarm",
         desc="Огромный паук: первые секунды рождает взрывных паучков, затем самодетонация.",
         base=dict(dmg=30, cd=12.0, rng=16, area=4.5), status=None),
]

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
SCENE_TARSENSE = SCENE_MELEE.replace("MeleeSweep.cs", "TarSense.cs")
SCENE_TARBACK = SCENE_MELEE.replace("MeleeSweep.cs", "TarBack.cs")
SCENE_TARSWARM = SCENE_MELEE.replace("MeleeSweep.cs", "TarSwarm.cs")

def pascal(sid):
    return "".join(w.capitalize() for w in sid.split("_"))

def hand_levels(w):
    b, kind = w["base"], w["kind"]
    levels = []
    for i, (dmg, cd) in enumerate(progress(b["dmg"], b["cd"])):
        if kind == "melee":
            rng = b["rng"] * (1.1 if i >= 5 else 1.0)
            arc = b["arc"] + (15 if i in (2, 4) else 0)
            fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", round(rng, 2)),
                      ("ArcAngle", arc), ("Knockback", b["kb"]), ("Note", NOTES_10[i])]
        elif kind == "shoot":
            amount = b["amount"] + (1 if i == 5 else 0)
            fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                      ("Amount", amount), ("ProjectileSpeed", b["speed"]), ("Lifetime", b["life"]),
                      ("Knockback", b["kb"]), ("Note", NOTES_10[i])]
        else:  # swarm: урон укуса/взрыва, кулдаун залпа, дальность поиска цели
            amount = b["amount"] + (1 if i == 5 else 0)
            fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                      ("Amount", amount), ("Note", NOTES_10[i])]
            if "area" in b:
                fields.insert(3, ("AreaRadius", b["area"]))
        levels.append(fields)
    return levels

def main():
    n = 0
    # --- руки ---
    for w in HANDS:
        cfg = [("WeaponId", w["id"]), ("DisplayName", w["name"]), ("Symbol", w["sym"]),
               ("Slot", 0), ("Price", w["price"]), ("Description", w["desc"]),
               ("DamageType", 0), ("Style", w["style"]), ("DamageScale", w["scale"]),
               ("__tint__", w["tint"]),
               ("GradeEffect", 0), ("GradeEffectParam1", 0.0), ("GradeEffectParam2", 0.0),
               ("WeaponScenePath", f"{WPREFAB}/{w['id']}.tscn"),
               ("ModelPath", f"{MODELS}/{w['model']}" if w["model"] else ""),
               ("Branch", w["branch"]), ("AbilityConfigPath", "")]
        write_config(os.path.join(ROOT, "Resources/Weapons", w["id"] + ".tres"),
                     cfg, hand_levels(w), status=w["status"])
        scene = {"melee": SCENE_MELEE, "shoot": SCENE_SHOOT, "swarm": SCENE_TARSWARM}[w["kind"]]
        with open(os.path.join(ROOT, "Prefabs/Powerups", w["id"] + ".tscn"), "w", encoding="utf-8") as f:
            f.write(scene.format(id=w["id"], node=pascal(w["id"])))
        n += 1

    # --- чутьё (плечи, пассивы) ---
    for uid, name, sym, branch, desc in SENSE:
        fields = [("Damage", 1.0), ("CooldownSec", 1.0), ("AttackRange", 10.0), ("Note", desc)]
        cfg = [("WeaponId", uid), ("DisplayName", name), ("Symbol", sym), ("Slot", 1),
               ("Price", 120), ("Description", desc), ("DamageType", 0), ("Style", 0),
               ("DamageScale", 0), ("__tint__", PURPLE),
               ("GradeEffect", 0), ("GradeEffectParam1", 0.0), ("GradeEffectParam2", 0.0),
               ("WeaponScenePath", f"{WPREFAB}/{uid}.tscn"), ("ModelPath", ""),
               ("Branch", branch), ("AbilityConfigPath", "")]
        write_config(os.path.join(ROOT, "Resources/Weapons", uid + ".tres"), cfg, [fields])
        with open(os.path.join(ROOT, "Prefabs/Powerups", uid + ".tscn"), "w", encoding="utf-8") as f:
            f.write(SCENE_TARSENSE.format(id=uid, node=pascal(uid)))
        n += 1

    # --- спина ---
    for w in BACKS:
        b = w["base"]
        fields = [("Damage", float(b["dmg"])), ("CooldownSec", float(b["cd"]))]
        if "rng" in b: fields.append(("AttackRange", float(b["rng"])))
        if "area" in b: fields.append(("AreaRadius", float(b["area"])))
        if "amount" in b: fields.append(("Amount", b["amount"]))
        if "life" in b: fields.append(("Lifetime", float(b["life"])))
        if "tick" in b: fields.append(("TickInterval", float(b["tick"])))
        if "speed" in b: fields.append(("ProjectileSpeed", float(b["speed"])))
        if "kb" in b: fields.append(("Knockback", float(b["kb"])))
        if "arc" in b: fields.append(("ArcAngle", float(b["arc"])))
        fields.append(("Note", w["desc"]))
        cfg = [("WeaponId", w["id"]), ("DisplayName", w["name"]), ("Symbol", w["sym"]),
               ("Slot", 2), ("Price", 150), ("Description", w["desc"]), ("DamageType", 0),
               ("Style", 0), ("DamageScale", 0), ("__tint__", PURPLE),
               ("GradeEffect", 0), ("GradeEffectParam1", 0.0), ("GradeEffectParam2", 0.0),
               ("WeaponScenePath", f"{WPREFAB}/{w['id']}.tscn"), ("ModelPath", ""),
               ("Branch", w["branch"]), ("AbilityConfigPath", "")]
        write_config(os.path.join(ROOT, "Resources/Weapons", w["id"] + ".tres"), cfg, [fields],
                     status=w["status"])
        scene = {"melee": SCENE_MELEE, "back": SCENE_TARBACK, "swarm": SCENE_TARSWARM}[w["kind"]]
        with open(os.path.join(ROOT, "Prefabs/Powerups", w["id"] + ".tscn"), "w", encoding="utf-8") as f:
            f.write(scene.format(id=w["id"], node=pascal(w["id"])))
        n += 1

    # --- hero_tarantul.tres ---
    hero = '''[gd_resource type="Resource" script_class="HeroConfig" format=3]

[ext_resource type="Script" path="res://Scripts/Progression/HeroConfig.cs" id="1_hero"]

[resource]
script = ExtResource("1_hero")
HeroId = "tarantul"
DisplayName = "Тарантул"
Symbol = "🕸"
Concept = "Скользкий охотник-полукровка: высокий уворот, контратаки, яд и роевые мехопаучки. Три ветки: мили-клинки, паутинный огонь и рой."
MaxHealth = 35.0
Armor = 0.0
HealthRegen = 0.0
ShieldRegen = 0.0
Dodge = 0.15
Lifesteal = 0.05
MoveSpeed = 10.0
SpeedPercent = 0.0
ExperiencePercent = 0.10
PickupRadius = 2.5
DurationPercent = 0.0
Damage = 0.10
MeleeDamage = 0.0
RangedDamage = 0.0
ElementalDamage = 0.0
CommandDamage = 0.0
AttackSpeed = 1.0
CritChance = 0.0
CritMultiplier = 1.5
RangeBonus = 0.0
ExplosionDamage = 0.0
ExplosionRadius = 0.0
KnockbackBonus = 0.0
BounceBonus = 0.0
PierceBonus = 0.0
AreaScale = 1.0
'''
    with open(os.path.join(ROOT, "Resources/Progression", "hero_tarantul.tres"), "w", encoding="utf-8") as f:
        f.write(hero)

    # --- иконки ---
    icon_map = {
        "Когти": "claws", "Жало": "sting", "Пускатель": "web_launcher", "Нить": "thread",
        "Ядовитый плевок": "poison_spit", "Контрукус": "counter", "Запутывание": "tangle",
        "Ярость уклонения": "dodge_fury", "Арахнофобия": "phobia",
        "Ядовитый фонтан": "poison_fountain", "Ядовитый допинг": "poison_doping",
        "Умные помощники": "smart_helpers", "Синхрон": "sync",
        "Мгновенное убийство": "execute", "Паучий прыжок": "spider_jump",
        "Инкубатор": "incubator", "Чумная зона": "plague",
    }
    dst_dir = os.path.join(ROOT, "Resources/UI/Icons/Tarantul")
    os.makedirs(dst_dir, exist_ok=True)
    src_dir = os.path.join(ROOT, "Objects/Models/Heroes/Tarantul/icons")
    copied = 0
    for ru, lat in icon_map.items():
        src = os.path.join(src_dir, ru + ".png")
        if os.path.exists(src):
            shutil.copyfile(src, os.path.join(dst_dir, lat + ".png"))
            copied += 1
        else:
            print(f"  !! нет иконки: {src}")

    # --- патч shop_data.tres ---
    shop_path = os.path.join(ROOT, "Resources/Economy/shop_data.tres")
    with open(shop_path, encoding="utf-8") as f:
        shop = f.read()
    all_ids = [w["id"] for w in HANDS] + [u[0] for u in SENSE] + [w["id"] for w in BACKS]
    if "TarantulCatalog" in shop:
        print("shop_data.tres уже пропатчен — пропускаю")
    else:
        ext_lines = "".join(
            f'[ext_resource type="Resource" path="res://Resources/Weapons/{sid}.tres" id="tar{i+1}"]\n'
            for i, sid in enumerate(all_ids))
        shop = shop.replace("[resource]\n", ext_lines + "[resource]\n", 1)
        shop += "TarantulCatalog = Array[WeaponConfig]([" + ", ".join(
            f'ExtResource("tar{i+1}")' for i in range(len(all_ids))) + "])\n"
        import re
        m = re.search(r"load_steps=(\d+)", shop)
        shop = shop.replace(f"load_steps={m.group(1)}", f"load_steps={int(m.group(1)) + len(all_ids)}", 1)
        with open(shop_path, "w", encoding="utf-8") as f:
            f.write(shop)

    print(f"OK: {n} конфигов+сцен, hero_tarantul.tres, {copied} иконок, "
          f"shop_data.tres (+{len(all_ids)})")

if __name__ == "__main__":
    main()
