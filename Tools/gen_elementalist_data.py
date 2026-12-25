# -*- coding: utf-8 -*-
"""Генератор данных героя The Elementalist: 8 рук + 8 «Единение» + 8 аур,
сцены префабов, hero_elementalist.tres, копия иконок, патч shop_data.tres.
Запуск из cwd = SurvivorsStarterKit: python Tools/gen_elementalist_data.py
"""
import os, shutil

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WPREFAB = "res://Prefabs/Powerups"
MODELS = "res://Objects/Models/Heroes/The Elementalist/weapon"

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

# Статусы (StatusType.cs): Burning=0 Stunned=1 Marked=2 Slowed=3
# Vulnerable=4 Poisoned=5 Bleeding=6
BURN = (0, 1.0, 2.0, 1)
BURN_SOFT = (0, 0.5, 2.0, 1)
BURN_HALF = (0, 0.35, 2.0, 1)
SLOW = (3, 1.0, 1.5, 1)
SLOW_SOFT = (3, 0.5, 1.5, 1)
SLOW_WIND = (3, 0.4, 1.0, 1)
STUN_SHORT = (1, 1.0, 0.5, 1)

FIRE = Color(1.0, 0.55, 0.25)
FIRE2 = Color(1.0, 0.65, 0.3)
ICE = Color(0.6, 0.85, 1.0)
ICE2 = Color(0.7, 0.9, 1.0)
EARTH = Color(0.72, 0.62, 0.5)
PLANT = Color(0.5, 0.8, 0.45)
AIR = Color(0.75, 0.95, 0.9)
BOLT = Color(0.85, 0.9, 1.0)
CRYSTAL = Color(0.75, 0.6, 0.95)

# branch: огонь=0 Арсенал, лёд=1 Мили, воздух=2 Техно, земля=3 Робо
# scale: огонь/воздух=2 стихийный, лёд=0 ближний, земля=3 командование
# kind → скрипт сцены: elemshoot/elemhoming/melee/chain/elemcast/
#                      elemearth/elemunity/elemaura/elemorbit
HANDS = [
    dict(id="elem_fire_arrow", name="Огненная стрела", sym="➶", branch=0, style=1, scale=2,
         dtype=1, price=25, desc="Быстрые огненные сгустки, высокий темп. Поджигает.",
         tint=FIRE, kind="elemshoot", model="", proj="", status=BURN_HALF,
         base=dict(dmg=5, cd=0.35, amount=1, rng=14, speed=26, life=0.7, kb=0)),
    dict(id="elem_fire_bird", name="Жар-птица", sym="❈", branch=0, style=1, scale=2,
         dtype=1, price=30, desc="Самонаводящийся пламенный залп: ракета догоняет цель и взрывается.",
         tint=FIRE2, kind="elemhoming", model="", proj="", status=BURN_SOFT,
         base=dict(dmg=9, cd=1.2, amount=1, rng=16, speed=18, life=2.0, kb=0.5, area=1.6)),
    dict(id="elem_icicle", name="Сосулька", sym="❄", branch=1, style=1, scale=0,
         dtype=0, price=25, desc="Ледяной кинжал-метатель: быстрые броски, замедляют цель.",
         tint=ICE, kind="elemshoot", model="wpn_elementalist_icicle.glb", proj="",
         status=SLOW_SOFT, base=dict(dmg=6, cd=0.45, amount=1, rng=13, speed=28, life=0.8, kb=0)),
    dict(id="elem_ice_touch", name="Ледяное касание", sym="❅", branch=1, style=0, scale=0,
         dtype=0, price=25, desc="Удар ледяной ладонью в упор: замедляет врага.",
         tint=ICE2, kind="melee", model="", proj="", status=SLOW,
         base=dict(dmg=9, cd=0.55, rng=2.2, arc=90, kb=1)),
    dict(id="elem_stalks", name="Стебли", sym="❧", branch=3, style=0, scale=3,
         dtype=0, price=25, desc="Из-под земли по линии к цели вылезают стебли: бьют всех на пути.",
         tint=PLANT, kind="elemearth", model="elementalist_stalks.glb", proj="", status=None,
         base=dict(dmg=10, cd=1.2, rng=6, area=1.6)),
    dict(id="elem_stone_spikes", name="Шип", sym="▲", branch=3, style=1, scale=3,
         dtype=0, price=25, desc="Каменный шип под целью: зона колет и замедляет каждые 0,5 с.",
         tint=EARTH, kind="elemearth", model="elementalist_stone_spikes.glb", proj="",
         status=SLOW, base=dict(dmg=4, cd=2.5, rng=12, area=2.2, life=3.0, tick=0.5)),
    dict(id="elem_wind", name="Ветер", sym="≋", branch=2, style=1, scale=2,
         dtype=0, price=25, desc="Быстрые порывы воздуха: низкий урон, высокий темп, замедление.",
         tint=AIR, kind="elemshoot", model="", proj="", status=SLOW_WIND,
         base=dict(dmg=3, cd=0.3, amount=1, rng=12, speed=30, life=0.6, kb=0.5)),
    dict(id="elem_chain_lightning", name="Цепная молния", sym="↯", branch=2, style=1, scale=2,
         dtype=0, price=25, desc="Разряд перепрыгивает на несколько целей вокруг первой.",
         tint=BOLT, kind="chain", model="", proj="", status=None,
         base=dict(dmg=7, cd=0.9, rng=12, bounces=2, seek=6)),
]

# «Единение» (плечи, слот 1): всегда активны, без гейта по стихии.
UNITY = [
    dict(id="elem_fireball", name="Огненный шар", sym="☄", branch=0, style=1, scale=2,
         dtype=1, price=120, desc="Навесной огненный шар: взрывается при падении и поджигает всех в радиусе.",
         tint=FIRE, kind="elemcast", model="", proj="elementalist_fireball.glb", status=BURN,
         base=dict(dmg=14, cd=2.2, rng=14, speed=16, area=2.4)),
    dict(id="elem_fire_orb", name="Огненная сфера", sym="◉", branch=0, style=1, scale=2,
         dtype=1, price=120, desc="Сфера пламени летит по прямой сквозь врагов, раня каждого.",
         tint=FIRE2, kind="elemcast", model="", proj="elementalist_fire_orb.glb", status=BURN_SOFT,
         base=dict(dmg=10, cd=1.8, rng=12, speed=14, life=1.3, area=0)),
    dict(id="elem_ice_armor", name="Ледяная броня", sym="❆", branch=1, style=0, scale=0,
         dtype=0, price=120, desc="Ледяной панцирь: +броня, ближние враги замедляются.",
         tint=ICE, kind="elemunity", model="", proj="", status=None,
         base=dict(dmg=3)),  # Damage = бонус брони
    dict(id="elem_ice_mist", name="Ледяной туман", sym="❉", branch=1, style=0, scale=0,
         dtype=0, price=120, desc="Замедленные враги рядом получают повышенный урон (+15 %).",
         tint=ICE2, kind="elemunity", model="", proj="", status=None,
         base=dict(dmg=1, rng=6)),
    dict(id="elem_stone_fist", name="Каменный кулак", sym="◆", branch=3, style=0, scale=3,
         dtype=0, price=120, desc="Каменный кулак крутится вокруг героя и периодически бьёт врагов вблизи.",
         tint=EARTH, kind="elemorbit", model="wpn_elementalist_stone_fist.glb", proj="", status=None,
         base=dict(dmg=12, cd=1.4, area=2.4, orbit=90)),
    dict(id="elem_thorny_vine", name="Колючая лоза", sym="✾", branch=3, style=0, scale=3,
         dtype=0, price=120, desc="Лозы дают +2 брони и колют врагов, подошедших вплотную.",
         tint=PLANT, kind="elemunity", model="", proj="", status=None,
         base=dict(dmg=5)),  # Damage = урон колючек за тик
    dict(id="elem_ball_lightning", name="Шаровая молния", sym="✹", branch=2, style=1, scale=2,
         dtype=0, price=120, desc="Шар молний летит по прямой и бьёт током всех врагов на пути.",
         tint=BOLT, kind="elemcast", model="", proj="wpn_elementalist_ball_lightning.glb", status=None,
         base=dict(dmg=4, cd=1.6, rng=12, speed=12, life=1.6, area=1.8, tick=0.25)),
    dict(id="elem_tailwind", name="Попутный ветер", sym="➤", branch=2, style=0, scale=2,
         dtype=0, price=120, desc="Попутный ветер подталкивает героя: +8 % к скорости передвижения.",
         tint=AIR, kind="elemunity", model="", proj="", status=None,
         base=dict(dmg=8)),  # Damage = +% скорости
]

# Аура (спина, слот 2): большая постоянная аура одной стихии.
BACKS = [
    dict(id="elem_blaze", name="Пожарище", sym="♨", branch=0, style=0, scale=2,
         dtype=1, price=150, desc="Аура жара: все враги в радиусе постоянно горят.",
         tint=FIRE, kind="elemaura", model="", proj="", status=None,
         base=dict(dmg=0, cd=1.0, rng=6)),
    dict(id="elem_heat", name="Зной", sym="☀", branch=0, style=0, scale=2,
         dtype=1, price=150, desc="Аура зноя: враги в радиусе наносят на 15 % меньше урона.",
         tint=FIRE2, kind="elemaura", model="", proj="", status=None,
         base=dict(dmg=0, cd=0.5, rng=6)),
    dict(id="elem_eternal_frost", name="Вечная мерзлота", sym="✻", branch=1, style=0, scale=0,
         dtype=0, price=150, desc="Аура ледника: все в радиусе сильно замедлены.",
         tint=ICE, kind="elemaura", model="", proj="", status=None,
         base=dict(dmg=0, cd=1.0, rng=6)),
    dict(id="elem_ice_blades", name="Ледяные клинки", sym="❋", branch=1, style=0, scale=0,
         dtype=0, price=150, desc="Ледяные клинки вращаются вокруг героя и ранят по касанию.",
         tint=ICE2, kind="elemorbit", model="wpn_elementalist_ice_blades.glb", proj="", status=None,
         base=dict(dmg=8, cd=1.0, amount=2, area=2.2, orbit=160)),
    dict(id="elem_earthquake", name="Землетрясение", sym="❖", branch=3, style=0, scale=3,
         dtype=0, price=150, desc="Периодические толчки: малый урон, короткий стан и отброс врагов.",
         tint=EARTH, kind="elemaura", model="", proj="", status=STUN_SHORT,
         base=dict(dmg=6, cd=2.5, rng=5, kb=3)),
    dict(id="elem_crystals", name="Кристаллы", sym="◈", branch=3, style=0, scale=3,
         dtype=0, price=150, desc="Кристаллы у ног: враги в радиусе получают +10 % урона (в том числе от призванных).",
         tint=CRYSTAL, kind="elemaura", model="wpn_elementalist_crystals.glb", proj="", status=None,
         base=dict(dmg=0, cd=1.0, rng=6)),
    dict(id="elem_sky_wrath", name="Небесная кара", sym="ϟ", branch=2, style=1, scale=2,
         dtype=0, price=150, desc="Мощный разряд молнии по врагу в радиусе ауры бьёт и его соседей.",
         tint=BOLT, kind="elemaura", model="", proj="", status=None,
         base=dict(dmg=20, cd=2.0, rng=8, area=2.0)),
    dict(id="elem_hurricane", name="Ураган", sym="❂", branch=2, style=0, scale=2,
         dtype=0, price=150, desc="Периодически отбрасывает всех врагов в радиусе от героя.",
         tint=AIR, kind="elemaura", model="", proj="", status=None,
         base=dict(dmg=2, cd=1.6, rng=5, kb=6)),
]

SCENE_SHOOT = '''[gd_scene load_steps=4 format=3]

[ext_resource type="Script" path="res://Scripts/Combat/Weapons/ElemShooting.cs" id="1"]
[ext_resource type="PackedScene" uid="uid://be0fj2ysqm1a4" path="res://Prefabs/Powerups/bullet.tscn" id="2"]
[ext_resource type="Resource" path="res://Resources/Weapons/{id}.tres" id="3"]

[node name="{node}" type="Node3D"]
script = ExtResource("1")
Config = ExtResource("3")
BulletPrefab = ExtResource("2")
'''
SCENE_HOMING = SCENE_SHOOT.replace("ElemShooting.cs", "ElemHoming.cs").replace(
    'BulletPrefab = ExtResource("2")\n', '')
SCENE_MELEE = '''[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://Scripts/Combat/Weapons/MeleeSweep.cs" id="1"]
[ext_resource type="Resource" path="res://Resources/Weapons/{id}.tres" id="2"]

[node name="{node}" type="Node3D"]
script = ExtResource("1")
Config = ExtResource("2")
'''
SCENE_CHAIN = SCENE_MELEE.replace("MeleeSweep.cs", "ChainLightning.cs")
SCENE_ELEMCAST = SCENE_MELEE.replace("MeleeSweep.cs", "ElemCast.cs")
SCENE_ELEMEARTH = SCENE_MELEE.replace("MeleeSweep.cs", "ElemEarth.cs")
SCENE_ELEMUNITY = SCENE_MELEE.replace("MeleeSweep.cs", "ElemUnity.cs")
SCENE_ELEMAURA = SCENE_MELEE.replace("MeleeSweep.cs", "ElemAura.cs")
SCENE_ELEMORBIT = SCENE_MELEE.replace("MeleeSweep.cs", "ElemOrbit.cs")

SCENE_BY_KIND = {
    "elemshoot": SCENE_SHOOT, "elemhoming": SCENE_HOMING, "melee": SCENE_MELEE,
    "chain": SCENE_CHAIN, "elemcast": SCENE_ELEMCAST, "elemearth": SCENE_ELEMEARTH,
    "elemunity": SCENE_ELEMUNITY, "elemaura": SCENE_ELEMAURA, "elemorbit": SCENE_ELEMORBIT,
}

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
        elif kind == "chain":
            fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                      ("Bounces", b["bounces"]), ("SeekRadius", b["seek"]),
                      ("DamageFalloff", 0.9), ("Note", NOTES_10[i])]
        elif kind == "elemearth":
            fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                      ("AreaRadius", b["area"]), ("Note", NOTES_10[i])]
            if "life" in b:
                fields += [("Lifetime", b["life"]), ("TickInterval", b["tick"])]
        else:  # shoot/homing
            fields = [("Damage", dmg), ("CooldownSec", cd), ("AttackRange", b["rng"]),
                      ("Amount", b["amount"]), ("ProjectileSpeed", b["speed"]),
                      ("Lifetime", b["life"]), ("Knockback", b["kb"]), ("Note", NOTES_10[i])]
            if "area" in b:
                fields.insert(4, ("AreaRadius", b["area"]))
        levels.append(fields)
    return levels

def unity_levels(w):
    b = w["base"]
    fields = [("Damage", float(b["dmg"])), ("CooldownSec", 1.0)]
    if "rng" in b:
        fields.append(("AttackRange", float(b["rng"])))
    fields.append(("Note", w["desc"]))
    return [fields]

def back_levels(w):
    b = w["base"]
    fields = [("Damage", float(b.get("dmg", 0))), ("CooldownSec", float(b.get("cd", 1.0)))]
    if "rng" in b: fields.append(("AttackRange", float(b["rng"])))
    if "area" in b: fields.append(("AreaRadius", float(b["area"])))
    if "amount" in b: fields.append(("Amount", b["amount"]))
    if "orbit" in b: fields.append(("OrbitSpeed", float(b["orbit"])))
    if "kb" in b: fields.append(("Knockback", float(b["kb"])))
    fields.append(("Note", w["desc"]))
    return [fields]

def unity_base_fields(w):
    """Поля единого уровня для единения (не-статовые виды)."""
    b = w["base"]
    kind = w["kind"]
    if kind == "elemcast":
        fields = [("Damage", float(b["dmg"])), ("CooldownSec", float(b["cd"])),
                  ("AttackRange", float(b["rng"])), ("ProjectileSpeed", float(b["speed"]))]
        if "life" in b: fields.append(("Lifetime", float(b["life"])))
        if "area" in b and b["area"]: fields.append(("AreaRadius", float(b["area"])))
        if "tick" in b: fields.append(("TickInterval", float(b["tick"])))
    elif kind == "elemorbit":
        fields = [("Damage", float(b["dmg"])), ("CooldownSec", float(b["cd"])),
                  ("AreaRadius", float(b["area"])), ("OrbitSpeed", float(b["orbit"]))]
    else:  # elemunity
        fields = unity_levels(w)[0][:-1]  # без Note, добавим ниже
    fields.append(("Note", w["desc"]))
    return [fields]

def cfg_fields(w, slot, price):
    return [("WeaponId", w["id"]), ("DisplayName", w["name"]), ("Symbol", w["sym"]),
            ("Slot", slot), ("Price", price), ("Description", w["desc"]),
            ("DamageType", w["dtype"]), ("Style", w["style"]), ("DamageScale", w["scale"]),
            ("__tint__", w["tint"]),
            ("GradeEffect", 0), ("GradeEffectParam1", 0.0), ("GradeEffectParam2", 0.0),
            ("WeaponScenePath", f"{WPREFAB}/{w['id']}.tscn"),
            ("ModelPath", f"{MODELS}/{w['model']}" if w["model"] else ""),
            ("ProjectileModelPath", f"{MODELS}/{w['proj']}" if w["proj"] else ""),
            ("Branch", w["branch"]), ("AbilityConfigPath", "")]

def write_weapon(w, slot, price, levels):
    cfg = cfg_fields(w, slot, price)
    write_config(os.path.join(ROOT, "Resources/Weapons", w["id"] + ".tres"),
                 cfg, levels, status=w["status"])
    scene = SCENE_BY_KIND[w["kind"]]
    with open(os.path.join(ROOT, "Prefabs/Powerups", w["id"] + ".tscn"), "w", encoding="utf-8") as f:
        f.write(scene.format(id=w["id"], node=pascal(w["id"])))

def main():
    n = 0
    # --- руки (10 уровней) ---
    for w in HANDS:
        write_weapon(w, 0, w["price"], hand_levels(w))
        n += 1

    # --- единение (плечи, 1 уровень) ---
    for w in UNITY:
        write_weapon(w, 1, w["price"], unity_base_fields(w))
        n += 1

    # --- аура (спина, 1 уровень) ---
    for w in BACKS:
        write_weapon(w, 2, w["price"], back_levels(w))
        n += 1

    # --- hero_elementalist.tres (база из супергерои.xlsx) ---
    hero = '''[gd_resource type="Resource" script_class="HeroConfig" format=3]

[ext_resource type="Script" path="res://Scripts/Progression/HeroConfig.cs" id="1_hero"]

[resource]
script = ExtResource("1_hero")
HeroId = "elementalist"
DisplayName = "Элементалист"
Symbol = "🜂"
Concept = "Стеклянная пушка четырёх стихий: касты из ладоней, орбиты и большие ауры. Много урона и контроля — но тонкий. Ветки: огонь, лёд, земля, воздух."
MaxHealth = 35.0
Armor = 0.0
HealthRegen = 0.0
ShieldRegen = 0.0
Dodge = 0.0
Lifesteal = 0.0
MoveSpeed = 8.0
SpeedPercent = 0.0
ExperiencePercent = 0.10
PickupRadius = 2.5
DurationPercent = 0.0
Damage = 0.0
MeleeDamage = 2.0
RangedDamage = 2.0
ElementalDamage = 2.0
CommandDamage = 2.0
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
    with open(os.path.join(ROOT, "Resources/Progression", "hero_elementalist.tres"), "w", encoding="utf-8") as f:
        f.write(hero)

    # --- иконки ---
    icon_map = {
        "Огненная стрела": "fire_arrow", "Огненные перья": "fire_bird",
        "Пожарище": "blaze", "Зной": "heat",
        "Ледяное касание": "ice_touch", "Ледяная броня": "ice_armor",
        "Ледяной туман": "ice_mist", "Вечная мерзлота": "eternal_frost",
        "Ледяные клинки": "ice_blades", "Колючая лоза": "thorny_vine",
        "Землетрясение": "earthquake", "Порывы ветра": "wind",
        "Цепная молния": "chain_lightning", "Шаровая молния": "ball_lightning",
        "Попутный ветер": "tailwind", "Небесная кара": "sky_wrath", "Ураган": "hurricane",
    }
    dst_dir = os.path.join(ROOT, "Resources/UI/Icons/Elementalist")
    os.makedirs(dst_dir, exist_ok=True)
    src_dir = os.path.join(ROOT, "Objects/Models/Heroes/The Elementalist/icons")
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
    all_ids = [w["id"] for w in HANDS] + [w["id"] for w in UNITY] + [w["id"] for w in BACKS]
    if "ElementalistCatalog" in shop:
        print("shop_data.tres уже пропатчен — пропускаю")
    else:
        ext_lines = "".join(
            f'[ext_resource type="Resource" path="res://Resources/Weapons/{sid}.tres" id="el{i+1}"]\n'
            for i, sid in enumerate(all_ids))
        shop = shop.replace("[resource]\n", ext_lines + "[resource]\n", 1)
        shop += "ElementalistCatalog = Array[WeaponConfig]([" + ", ".join(
            f'ExtResource("el{i+1}")' for i in range(len(all_ids))) + "])\n"
        import re
        m = re.search(r"load_steps=(\d+)", shop)
        shop = shop.replace(f"load_steps={m.group(1)}", f"load_steps={int(m.group(1)) + len(all_ids)}", 1)
        with open(shop_path, "w", encoding="utf-8") as f:
            f.write(shop)

    print(f"OK: {n} конфигов+сцен, hero_elementalist.tres, {copied} иконок, "
          f"shop_data.tres (+{len(all_ids)})")

if __name__ == "__main__":
    main()
