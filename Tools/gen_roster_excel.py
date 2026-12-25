# -*- coding: utf-8 -*-
"""Генератор реестров в Excel: супергерои.xlsx (характеристики 4 героев)
и оружие.xlsx (реестр оружия 4 героев, лист на героя).
Запуск из cwd = SurvivorsStarterKit: python Tools/gen_roster_excel.py
Источники: Resources/Progression/hero_*.tres (OMA, Рикошет — реальные
числа), дизайн-документы героев (Тарантул, Элементалист — предварительно).
"""
import os, re
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment
from openpyxl.utils import get_column_letter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))  # SurvivorsStarterKit
OUT = os.path.dirname(ROOT)  # workspace root

# ---------- парсер .tres ----------
def parse_tres(path):
    blocks, current = {}, None
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.rstrip("\n")
            m = re.match(r'\[sub_resource type="Resource" id="(\w+)"\]', line)
            if m:
                current = m.group(1); blocks[current] = {}; continue
            if line.strip() == "[resource]":
                current = "__res__"; blocks[current] = {}; continue
            if line.startswith("["):
                current = None; continue
            if current and " = " in line:
                k, v = line.split(" = ", 1)
                blocks[current][k.strip()] = v.strip()
    res = blocks.pop("__res__", {})
    lvl_ids = re.findall(r'SubResource\("(\w+)"\)', res.get("Levels", ""))
    lvls = [blocks[i] for i in lvl_ids if i in blocks]
    return res, lvls

def num(s):
    if s is None: return None
    s = s.strip()
    if s.startswith('"'):
        return s.strip('"')
    try:
        f = float(s)
        return int(f) if f == int(f) and "." not in s else f
    except ValueError:
        return s

def fnum(d, k, default=0.0):
    v = num(d.get(k))
    return float(v) if isinstance(v, (int, float)) else default

# ---------- индекс оружия ----------
def load_weapons():
    idx_id, idx_name = {}, {}
    wdir = os.path.join(ROOT, "Resources/Weapons")
    for fn in sorted(os.listdir(wdir)):
        if not fn.endswith(".tres"):
            continue
        res, lvls = parse_tres(os.path.join(wdir, fn))
        if not res.get("WeaponId"):
            continue
        rec = dict(
            id=res.get("WeaponId", "").strip('"'),
            name=res.get("DisplayName", "").strip('"'),
            symbol=res.get("Symbol", "").strip('"'),
            slot=int(fnum(res, "Slot", 0)),
            price=int(fnum(res, "Price", 0)),
            desc=res.get("Description", "").strip('"'),
            dtype=int(fnum(res, "DamageType", 0)),
            style=int(fnum(res, "Style", 0)),
            scale=int(fnum(res, "DamageScale", 0)),
            grade=int(fnum(res, "GradeEffect", 0)),
            scene=res.get("WeaponScenePath", "").strip('"'),
            model=res.get("ModelPath", "").strip('"'),
            pmodel=res.get("ProjectileModelPath", "").strip('"'),
            branch=int(fnum(res, "Branch", 0)),
            lvls=lvls,
        )
        idx_id[rec["id"]] = rec
        idx_name[rec["name"]] = rec
    return idx_id, idx_name

# ---------- отображения ----------
SLOT_RU = {0: "Руки", 1: "Плечи", 2: "Спина"}
DTYPE_RU = {0: "Кинетика", 1: "Огонь", 2: "Техно"}
STYLE_RU = {0: "Ближний", 1: "Дальний"}
SCALE_RU = {0: "Мили", 1: "Дальний", 2: "Стихийный", 3: "Командование"}
BRANCH_OMA = {0: "Оружейная", 1: "Мили", 2: "Технологичная", 3: "Роботизированная"}
BRANCH_RIC = {0: "Рендж", 1: "Мили", 2: "Ниндзя"}

RIC_ICONS = {
    "ricback_try_kill": "try_kill", "ricback_park": "park_walk",
    "ricback_spine": "spine_brain", "ricback_accord": "death_accord",
    "ricback_dodge": "ninja_sense", "ricback_killer": "killer_instincts",
    "ricup_explosive": "explosive_rounds", "ricup_pierce": "piercing_rounds",
    "ricup_underslung": "underslung_gl", "ricup_bounce_ammo": "ricochet_ammo",
    "ricup_wide": "wider_pain", "ricup_magnet": "magnet_grips",
    "ricup_poison": "slow_agony", "ricup_bleed": "bleeding",
    "ricup_shadow": "shadow_step", "ricup_smoke": "smoke_screen",
    "ricup_shuriken_bounce": "shuriken_bounce", "ricup_crit": "sharp_eye",
}

RIC_ABILITIES = {
    "ric_sword": "Тяжёлый взмах (высокий урон)",
    "ric_knife": "Одиночный меткий удар (×3, крит)",
    "ric_knuckles": "Серия из 3 быстрых ударов по одной цели",
    "ric_tomahawk": "Усиленный бросок: прошивает линию врагов",
    "ric_pistol": "«Дуэль» — два мощных выстрела по одной цели",
    "ric_smg": "«Подавление» — длинная очередь по вееру",
    "ric_rifle": "«Залп» — мощная очередь",
    "ric_revolver": "«Шестерёнка» — быстрая серия на опустошение барабана",
    "ric_tanto": "«Финка» — одиночный меткий удар (×3, крит)",
    "ric_shuriken": "«Веер» — залп по сектору",
    "ric_katana": "«Крест» — перекрёстный взмах",
    "ric_kusarigama": "«Стянуть» — герой летит к цели по цепи + удар",
}
RIC_SLOT2 = {1: "Плечи (апгрейды)", 2: "Спина (пассивы)"}

# ---------- колонки оружия ----------
WCOLS = [
    ("ID", 14), ("Название", 22), ("Слот", 18), ("Ветка", 16),
    ("Тип урона", 11), ("Стиль", 10), ("Шкала урона", 13),
    ("Цена", 8), ("Реализовано", 12),
    ("Уровней", 9), ("Урон (ур.1)", 11), ("Урон (макс)", 11),
    ("Кулдаун с (ур.1)", 12), ("Кулдаун с (макс)", 12),
    ("Дальность (ур.1)", 12), ("Радиус области (ур.1)", 13),
    ("Количество (ур.1)", 12), ("Скорость снаряда (ур.1)", 13),
    ("Время жизни с (ур.1)", 13), ("Крит шанс +", 10), ("Крит множ. ×", 10),
    ("Вампиризм %", 11), ("Отброс (ур.1)", 11), ("Пробитие (ур.1)", 11),
    ("Падение урона за пробитие", 14), ("Отскоки (ур.1)", 11),
    ("Радиус поиска отскока", 13), ("Падение цепи", 11), ("Пол цепи", 9),
    ("Скорость орбиты", 12), ("Тик с", 8), ("Дуга ° (ур.1)", 11),
    ("Grade-эффект", 11), ("Модель 3D", 40), ("Иконка", 28),
    ("Авто-поведение", 45), ("Способность", 45), ("Описание", 45),
]

def weapon_row(rec=None, *, id="", name="", slot="", branch="", auto="",
               ability="", dtype="", style="", scale="", price=0,
               implemented="нет"):
    z = 0
    if rec is None:
        return [id, name, slot, branch, dtype, style, scale, price,
                implemented, 0] + [z] * 21 + ["", "", auto, ability, ""]
    lvls = rec["lvls"]
    l1 = lvls[0] if lvls else {}
    lN = lvls[-1] if lvls else {}
    icon = RIC_ICONS.get(rec["id"], "")
    icon_path = f"Resources/UI/Icons/Ricochet/{icon}.png" if icon else ""
    return [
        rec["id"], rec["name"],
        RIC_SLOT2.get(rec["slot"], SLOT_RU.get(rec["slot"], rec["slot"])),
        BRANCH_RIC.get(rec["branch"], rec["branch"]),
        DTYPE_RU.get(rec["dtype"], rec["dtype"]),
        STYLE_RU.get(rec["style"], rec["style"]),
        SCALE_RU.get(rec["scale"], rec["scale"]),
        rec["price"], "да", len(lvls),
        fnum(l1, "Damage"), fnum(lN, "Damage"),
        fnum(l1, "CooldownSec"), fnum(lN, "CooldownSec"),
        fnum(l1, "AttackRange"), fnum(l1, "AreaRadius"),
        int(fnum(l1, "Amount")), fnum(l1, "ProjectileSpeed"),
        fnum(l1, "Lifetime"), fnum(l1, "CritChanceBonus"),
        fnum(l1, "CritMultiplier", 1), fnum(l1, "LifestealPercent"),
        fnum(l1, "Knockback"), int(fnum(l1, "Pierce")),
        fnum(l1, "PierceDamageFalloff", 1), int(fnum(l1, "Bounces")),
        fnum(l1, "SeekRadius"), fnum(l1, "DamageFalloff", 1),
        fnum(l1, "FalloffFloor", 0.5), fnum(l1, "OrbitSpeed"),
        fnum(l1, "TickInterval"), fnum(l1, "ArcAngle", 100),
        rec["grade"], rec["model"] or rec["pmodel"], icon_path,
        auto, ability, rec["desc"],
    ]

def oma_row(idx_name, name, branch, slot, auto):
    rec = idx_name.get(name)
    if rec is None:
        return weapon_row(id="—", name=name, slot=slot, branch=branch,
                          auto=auto + " (числа: дизайн-документ, не реализовано)")
    lvls = rec["lvls"]
    l1 = lvls[0] if lvls else {}
    lN = lvls[-1] if lvls else {}
    return [
        rec["id"], rec["name"], SLOT_RU.get(rec["slot"], rec["slot"]),
        BRANCH_OMA.get(rec["branch"], branch),
        DTYPE_RU.get(rec["dtype"], rec["dtype"]),
        STYLE_RU.get(rec["style"], rec["style"]),
        SCALE_RU.get(rec["scale"], rec["scale"]),
        rec["price"], "да", len(lvls),
        fnum(l1, "Damage"), fnum(lN, "Damage"),
        fnum(l1, "CooldownSec"), fnum(lN, "CooldownSec"),
        fnum(l1, "AttackRange"), fnum(l1, "AreaRadius"),
        int(fnum(l1, "Amount")), fnum(l1, "ProjectileSpeed"),
        fnum(l1, "Lifetime"), fnum(l1, "CritChanceBonus"),
        fnum(l1, "CritMultiplier", 1), fnum(l1, "LifestealPercent"),
        fnum(l1, "Knockback"), int(fnum(l1, "Pierce")),
        fnum(l1, "PierceDamageFalloff", 1), int(fnum(l1, "Bounces")),
        fnum(l1, "SeekRadius"), fnum(l1, "DamageFalloff", 1),
        fnum(l1, "FalloffFloor", 0.5), fnum(l1, "OrbitSpeed"),
        fnum(l1, "TickInterval"), fnum(l1, "ArcAngle", 100),
        rec["grade"], rec["model"] or rec["pmodel"], "",
        auto, "", rec["desc"],
    ]

def design_row(id_, name, slot, branch, auto, ability, desc="", price=0):
    return weapon_row(id=id_, name=name, slot=slot, branch=branch,
                      auto=auto, ability=ability, price=price)

# ---------- реестры из дизайн-документов ----------
OMA_REGISTRY = [
    ("Оружейная", "Руки", "Гром", "Авто-пистолеты: очереди по ближним целям"),
    ("Оружейная", "Руки", "Судья", "Тяжёлые магумы: медленные выстрелы с мини-пробитием"),
    ("Оружейная", "Руки", "Мясорубка", "Авто-дробовик: конус дроби, силён вплотную"),
    ("Оружейная", "Руки", "Оса", "Пистолет-пулемёт: очень высокий темп, разброс, низкий урон"),
    ("Оружейная", "Плечи", "Дальнобой", "Снайперская винтовка: редкие выстрелы, пробитие линии"),
    ("Оружейная", "Плечи", "Молот", "Крупнокалиберная пушка: разрывной снаряд + отброс в точке"),
    ("Оружейная", "Плечи", "Кувалда", "Гранатомёт: гранаты с отскоком, урон по площади"),
    ("Оружейная", "Плечи", "Жар", "Огнемёт: конус + поджог (burning)"),
    ("Оружейная", "Спина", "Залп", "Ракетница: самонаводящиеся ракеты по разным целям"),
    ("Оружейная", "Спина", "Буран", "Тяжёлая ракета большого радиуса, дробится на бомблеты"),
    ("Оружейная", "Спина", "Циклон", "Пулемёт: темп растёт стоя, падает в движении"),
    ("Оружейная", "Спина", "Ливень", "Миномёт: навесной огонь по скоплениям вокруг героя"),
    ("Технологичная", "Руки", "Репульсоры", "Быстрые заряды из ладоней по ближним"),
    ("Технологичная", "Руки", "Импульсные пистолеты", "Медленнее репульсоров, с отбросом"),
    ("Технологичная", "Руки", "Плазменные иглы", "Высокий темп, низкий урон, дот «перегрев»"),
    ("Технологичная", "Руки", "Лучевые кастеты", "Короткие лучи, пробивают первую цель"),
    ("Технологичная", "Плечи", "Тесла-модули", "Цепная дуга по скоплениям"),
    ("Технологичная", "Плечи", "Сканер", "Авто-вращающийся луч по кругу вокруг героя"),
    ("Технологичная", "Плечи", "Крио-бластер", "Урон + замедление целей"),
    ("Технологичная", "Плечи", "Рельсотрон", "Редкий болт, пробивает линию насквозь"),
    ("Технологичная", "Спина", "Плазмаган", "Тяжёлые сгустки со всплеском по площади"),
    ("Технологичная", "Спина", "Орбитальные излучатели", "Спутники вокруг героя, стреляют сами"),
    ("Технологичная", "Спина", "Микроволновый излучатель", "Постоянный поток по конусу перед героем"),
    ("Технологичная", "Спина", "ЭМИ-мортира", "Залп по области: враги в зоне теряют скорость атаки"),
    ("Роботизированная", "Руки", "Мина", "Установка: враг наступает → взрыв в заданном радиусе"),
    ("Роботизированная", "Руки", "Дрон-стрелок", "Призыв дрона с пистолетами-пулемётами"),
    ("Роботизированная", "Руки", "Дрон-поддержка", "Раз в интервал восстанавливает часть здоровья герою"),
    ("Роботизированная", "Плечи", "Тесла-пушка", "Урон электричеством + замедление; линк между соседними теслами усиливает"),
    ("Роботизированная", "Плечи", "Турель", "Стационарная: обычные снаряды, повышенная скорострельность"),
    ("Роботизированная", "Плечи", "Турель-мортира", "Навесной огонь по площади с задержкой (видимая траектория)"),
    ("Роботизированная", "Спина", "Осадный дрон", "Крупный дрон: автомат + ракеты с кулдауном"),
    ("Роботизированная", "Спина", "Турель-мишинган", "Очень высокая скорострельность; медленно следует за героем на воздушной подушке"),
    ("Мили", "Руки", "Титановые клинки", "Широкие дуги, стабильный урон"),
    ("Мили", "Руки", "Электросабли", "Быстрые серии, разряд перескакивает на соседей"),
    ("Мили", "Руки", "Плазма-клинки", "Высокий урон по одиночной цели + поджог"),
    ("Мили", "Руки", "Джек", "Силовые кулаки: редкие мощные удары со станом"),
    ("Мили", "Плечи", "Резак", "Импульсный резак: широкая дуга с большим радиусом"),
    ("Мили", "Плечи", "Цепные диски", "Вылетают сквозь орду и возвращаются — урон туда и обратно"),
    ("Мили", "Плечи", "Гладиус", "Боевые диски-бумеранги, бьют по пути туда-обратно"),
    ("Мили", "Плечи", "Грави-крюк", "Притягивает орду с дистанции к герою"),
    ("Мили", "Спина", "Эгида", "Генератор щита: каждые n сек поглощает m урона"),
    ("Мили", "Спина", "Ёж", "Штыки: периодический урон по кругу 360°"),
    ("Мили", "Спина", "Толчок", "Землетряс: урон по радиусу + замедление"),
    ("Мили", "Спина", "Клинки-прыгуны", "Самонаводящиеся клинки выскакивают в ближайших врагов"),
]

TARANTUL_MID = "Предчувствие опасности"
TARANTUL_REGISTRY = [
    # (слот, ветка, название, авто, способность)
    ("Руки", "Мили", "Когти", "Пара коротких когтей, быстрые дуги", "«Рассечение» — мощная двойная дуга перед героем"),
    ("Руки", "Мили", "Хитиновые клинки", "Широкие дуги с липким налётом (замедление)", "«Ловчий взмах» — большая дуга, сильное замедление"),
    ("Руки", "Рендж", "Пускатель", "Быстрые залпы паутинных комков, замедление", "«Сеть» — залп: все в конусе замедлены"),
    ("Руки", "Рендж", "Нить", "Точный дальний выстрел с пробитием линии врагов", "«Перетяжка» — врагов в конусе стягивает в точку попадания"),
    ("Руки", "Токсин", "Жало", "Мили атака, маленький урон, 1 стак яда за атаку", "«Укус» — одиночный выпад, 2–3 стака яда"),
    ("Руки", "Токсин", "Ядовитый плевок", "Залпы, 2 стака яда за попадание в небольшом конусе", "«Вспышка токсина» — мгновенный разрыв всех стаков яда на цели"),
    ("Руки", "Рой", "Ядовитые мехопаучки", "До 3 мех-паучков рядом, кусают ближайших, укус вешает яд", "«Жатва» — усиленный укус всех паучков: AoE + 1 стак яда"),
    ("Руки", "Рой", "Взрывные мехопаучки", "Бегут к ближайшей цели и взрываются, AoE урон", "«Расплод» — мгновенно +3 паучка"),
    (TARANTUL_MID, "Мили", "Контрукус", "При увороте — контратака по атаковавшему", "«Ответный удар» — 6 с: контратаки ×3"),
    (TARANTUL_MID, "Мили", "Запутывание", "Враг, промахнувшийся, замедлен 2 с", "«Паутинный туман» — зона замедления вокруг героя, 5 с"),
    (TARANTUL_MID, "Рендж", "Ярость уклонения", "После уворота +скорость атаки на 2 с", "«Неудержимый» — 6 с: темп мили ×2"),
    (TARANTUL_MID, "Рендж", "Арахнофобия", "После уворота следующий урон ×2", "«Мёртвая точка» — 6 с: все залпы ×2"),
    (TARANTUL_MID, "Токсин", "Ядовитый фонтан", "При увороте — мини-всплеск яда вокруг", "«Рой в крови» — 6 с: всплески чаще и сильнее"),
    (TARANTUL_MID, "Токсин", "Ядовитый допинг", "+реген за каждого врага с ядом рядом", "«Пиршество» — 5 с: реген ×3"),
    (TARANTUL_MID, "Рой", "Умные помощники", "+радиус сбора монеток", "«Радар» — 8 с: монетки из большого радиуса летят к герою"),
    (TARANTUL_MID, "Рой", "Синхрон", "При увороте паучки проводят залп", "«Единый рой» — 6 с: залп роя при каждом увороте, урон роя ×2"),
    ("Спина", "Мили", "Мгновенное убийство", "Мили урон по кругу 360°", "«Осада» — 3 с: повышенная скорость атаки"),
    ("Спина", "Мили", "Паучий прыжок", "Прыжок в точку, урон + отталкивание", "«Могучий» — прыжок, разлёт паутины (урон + отброс + замедление)"),
    ("Спина", "Рендж", "Паутинная бомба", "Урон врагам в AoE", "«Лов» — большое AoE-зона"),
    ("Спина", "Рендж", "Паучья ловушка", "Стягивает всех врагов и замедляет", "«Западня» — большая паутинная зона долгого действия"),
    ("Спина", "Токсин", "Инкубатор", "При 5 стаках яда цель «взрывается», AoE урон", "«Вспышка заразы» — разрыв всех стаков яда у всех врагов в большом радиусе"),
    ("Спина", "Токсин", "Чумная зона", "Зона яда на полу: урон + стак яда каждые 3 с", "«Карантин» — зона дополнительно замедляет на 1,5 с"),
    ("Спина", "Рой", "Мехопаук", "Усиленный паук: бафф мехопаучков + свой урон", "«Переполнение» — 6 с: скорость атаки мехопаучков выше"),
    ("Спина", "Рой", "Атомный паук", "Каждую секунду 3 с создаёт взрывного паучка, затем сам идёт к цели и взрывается", "«Комбайн» — атомный паук живёт на 3 с дольше"),
]

EL_MID = "Единение со стихией"
EL_REGISTRY = [
    ("Руки", "Огонь", "Огненная стрела", "Быстрые огненные сгустки, высокий темп", "«Прожарка» — мощный сгусток с пробитием"),
    ("Руки", "Огонь", "Жар-птица", "Самонаводящийся пламенный залп", "«Феникс» — большой самонаводящийся снаряд + Burning"),
    (EL_MID, "Огонь", "Огненный шар", "Огненный шар взрывается при столкновении и поджигает", "«Жар» — радиус взрыва +3 с"),
    (EL_MID, "Огонь", "Огненная сфера", "Сфера летит сквозь врагов, урон всем на пути", "«Извержение» — всплеск магмы по радиусу сферы"),
    ("Спина (Аура)", "Огонь", "Пожарище", "Аура: всем в радиусе Burning", "«Выжигание» — 6 с: тики чаще, урон выше"),
    ("Спина (Аура)", "Огонь", "Зной", "Враги в радиусе наносят меньше урона", "«Изнурение» — 6 с: срез урона врагов сильнее"),
    ("Руки", "Вода/лёд", "Сосулька", "Ледяной кинжал, высокий темп", "«Ледяной гвоздь» — бросок кинжалом по прямой, пробивает все цели"),
    ("Руки", "Вода/лёд", "Ледяное касание", "Урон в мили + замедление", "«Область обморожения» — большой короткий конус, сильное замедление"),
    (EL_MID, "Вода/лёд", "Ледяная броня", "+броня, атакующие в мили враги замедлены", "«Стужа» — 3 с: атакующие замораживаются на 1 с"),
    (EL_MID, "Вода/лёд", "Ледяной туман", "Замедленные враги рядом получают повышенный урон", "«Пелена» — 3 с: бонус урона ×2"),
    ("Спина (Аура)", "Вода/лёд", "Вечная мерзлота", "Сильное замедление всех в радиусе", "«Стужа» — 1,5 с: заморозка всего в радиусе"),
    ("Спина (Аура)", "Вода/лёд", "Ледяные клинки", "Клинки летают вокруг, постоянный урон", "Способность: +скорость вращения клинков на 3 с"),
    ("Руки", "Земля", "Стебли", "Стебли из земли атакуют по короткой линии", "«Сокрушитель» — одиночный мощный удар со мини-станом"),
    ("Руки", "Земля", "Шип", "Земляной шип под целью: тик урона каждые 0,5 с в зоне", "«Шипастая полоса» — ряд шипов по линии"),
    (EL_MID, "Земля", "Каменный кулак", "Каменный кулак атакует в небольшом AoE", "«Гранитный кулак» — 3 с: враги отталкиваются при атаках"),
    (EL_MID, "Земля", "Колючая лоза", "+броня, атакующие враги получают урон", "«Дикобраз» — залп иглами вокруг"),
    ("Спина (Аура)", "Земля", "Землетрясение", "Периодические толчки: малый урон + короткий стан", "«Сотрясение» — мощный толчок со станом 1 с"),
    ("Спина (Аура)", "Земля", "Кристаллы", "Враги в радиусе получают +% урона от призванных существ", "«Драгоценный жил» — AoE урон вокруг кристаллов"),
    ("Руки", "Воздух", "Ветер", "Быстрые порывы, замедление, низкий урон", "«Ударная волна» — конус, сильный отброс"),
    ("Руки", "Воздух", "Цепная молния", "Цепной разряд по нескольким целям", "«Грозовой разряд» — увеличенная длина цепи"),
    (EL_MID, "Воздух", "Шаровая молния", "Шар летит по прямой, бьёт молниями всех на пути", "«Разбушевавшийся шторм» — урон выше, микростан"),
    (EL_MID, "Воздух", "Попутный ветер", "+скорость героя", "«Порыв» — 3 с: скорость выше + 50% уклонения"),
    ("Спина (Аура)", "Воздух", "Небесная кара", "Мощный разряд молнии по AoE", "«Разбушевавшийся шторм» — урон выше, микростан"),
    ("Спина (Аура)", "Воздух", "Ураган", "Периодический отброс врагов от героя", "«Смерчевой вал» — один мощный отброс всех в радиусе с уроном"),
]

# ---------- супергерои ----------
HERO_STATS = [
    ("HeroId", "ID героя", 16), ("Имя", "Имя", 14), ("Символ", "Символ", 8),
    ("MaxHealth", "Здоровье", 10), ("Armor", "Броня", 8),
    ("HealthRegen", "Регенерация ОЗ/с", 12), ("ShieldRegen", "Восстановление щита/5с", 14),
    ("Dodge", "Уклонение (0-1)", 12), ("Lifesteal", "Кража жизни (0-1)", 12),
    ("MoveSpeed", "Скорость, м/с", 11), ("SpeedPercent", "Скорость +%", 10),
    ("ExperiencePercent", "Опыт +%", 10), ("PickupRadius", "Дальность сбора, м", 12),
    ("DurationPercent", "Продолжительность +%", 14), ("Damage", "Урон +% (все)", 11),
    ("MeleeDamage", "Урон мили (флэт)", 12), ("RangedDamage", "Урон дальний (флэт)", 13),
    ("ElementalDamage", "Урон стихийный (флэт)", 14), ("CommandDamage", "Урон командование (флэт)", 15),
    ("AttackSpeed", "Скорость атаки (множ.)", 13), ("CritChance", "Шанс крита (0-1)", 11),
    ("CritMultiplier", "Множитель крита", 11), ("RangeBonus", "Дальность атаки +, м", 13),
    ("RangePercent", "Дальность атаки +%", 13),
    ("ExplosionDamage", "Взрывной урон +%", 12), ("ExplosionRadius", "Радиус взрыва +%", 12),
    ("KnockbackBonus", "Отталкивание +, м", 13), ("BounceBonus", "Отскоки +", 10),
    ("PierceBonus", "Пробивание +", 11), ("AreaScale", "Масштаб области (множ.)", 13),
    ("Концепт", "Концепт", 60), ("Источник", "Источник значений", 30),
]

HERO_IDS = ["one_man_army", "ricochet", "tarantul", "elementalist"]

def load_hero(tres_name):
    res, _ = parse_tres(os.path.join(ROOT, "Resources/Progression", tres_name))
    return {k: num(v) for k, v in res.items() if k != "script"}

def hero_row(h, concept, source):
    row = []
    for key, _, _ in HERO_STATS:
        if key == "HeroId": row.append(h.get("HeroId", ""))
        elif key == "Имя": row.append(h.get("DisplayName", ""))
        elif key == "Символ": row.append(h.get("Symbol", ""))
        elif key == "Концепт": row.append(concept)
        elif key == "Источник": row.append(source)
        else: row.append(h.get(key, 0))
    return row

# ---------- стилизация ----------
HDR_FILL = PatternFill("solid", fgColor="2F5496")
HDR_FONT = Font(bold=True, color="FFFFFF")
IMPL_FILL = PatternFill("solid", fgColor="E2EFDA")

def write_sheet(wb, title, headers_widths, rows, note=None):
    ws = wb.create_sheet(title)
    hdr = [h for h, _ in headers_widths]
    ws.append(hdr)
    for c in range(1, len(hdr) + 1):
        cell = ws.cell(row=1, column=c)
        cell.fill = HDR_FILL; cell.font = HDR_FONT
        cell.alignment = Alignment(wrap_text=True, vertical="center")
        ws.column_dimensions[get_column_letter(c)].width = headers_widths[c - 1][1]
    ws.freeze_panes = "C2"
    for r in rows:
        ws.append(r)
    # заливка реализованных строк (по колонке «Реализовано»)
    if "Реализовано" in hdr:
        ci = hdr.index("Реализовано") + 1
        for row in ws.iter_rows(min_row=2):
            if row[ci - 1].value == "да":
                for cell in row:
                    cell.fill = IMPL_FILL
    if note:
        ws.append([])
        ws.append([note])
    return ws

def main():
    idx_id, idx_name = load_weapons()

    # === книга 1: супергерои ===
    wb = Workbook()
    ws = wb.active
    ws.title = "Супергерои"
    hdr = [ru for _, ru, _ in HERO_STATS]
    widths = [(ru, w) for _, ru, w in HERO_STATS]
    ws.append(hdr)
    for c in range(1, len(hdr) + 1):
        cell = ws.cell(row=1, column=c)
        cell.fill = HDR_FILL; cell.font = HDR_FONT
        cell.alignment = Alignment(wrap_text=True, vertical="center")
        ws.column_dimensions[get_column_letter(c)].width = widths[c - 1][1]
    ws.freeze_panes = "D2"

    oma = load_hero("hero_one_man_army.tres")
    ric = load_hero("hero_ricochet.tres")
    tar = dict(HeroId="tarantul", DisplayName="Тарантул", Symbol="🕷",
               MaxHealth=37.5, Armor=0.5, HealthRegen=0, ShieldRegen=0,
               Dodge=0.175, Lifesteal=0, MoveSpeed=10, SpeedPercent=0,
               ExperiencePercent=0, PickupRadius=2.5, DurationPercent=0,
               Damage=0, MeleeDamage=0, RangedDamage=0, ElementalDamage=0,
               CommandDamage=0, AttackSpeed=1, CritChance=0, CritMultiplier=2,
               RangeBonus=0, RangePercent=0, ExplosionDamage=0,
               ExplosionRadius=0, KnockbackBonus=0, BounceBonus=0,
               PierceBonus=0, AreaScale=1)
    el = dict(tar, HeroId="elementalist", DisplayName="The Elementalist",
              Symbol="✦", Dodge=0, MoveSpeed=9)

    ws.append(hero_row(oma,
        "Бело-металлическая боевая платформа. Армия одного человека: вся мощь — в носимом модульном вооружении.",
        "hero_one_man_army.tres (реализовано)"))
    ws.append(hero_row(ric,
        "Болтливый наёмник с фактором регенерации. Три ветки оружия (рендж/мили/ниндзя), апгрейды на оружие и пассивные усиления.",
        "hero_ricochet.tres (реализовано)"))
    ws.append(hero_row(tar,
        "Ловкач-хозяин поля: самый мобильный герой, уклоняется вместо танкования, расставляет орду под удары. Паутина = контроль, рой мехопаучков.",
        "герой-tarantul.md v0.2 (предварительно; ОЗ 35–40, броня 0–1, уклонение 15–20 %, скорость 10+)"))
    ws.append(hero_row(el,
        "Современный супергерой-элементалист: вся сила — в теле и костюме, каст из ладоней. Четыре стихии — четыре ветки. «Стеклянная пушка».",
        "герой-the-elementalist.md v0.1 (предварительно; ОЗ 35–40, броня 0–1, скорость 9)"))

    path1 = os.path.join(OUT, "супергерои.xlsx")
    wb.save(path1)

    # === книга 2: оружие ===
    wb2 = Workbook()
    wb2.remove(wb2.active)

    # --- OMA ---
    rows = []
    for branch, slot, name, auto in OMA_REGISTRY:
        rows.append(oma_row(idx_name, name, branch, slot, auto))
    write_sheet(wb2, "OMA", WCOLS, rows,
                note="Реестр 4.1–4.4 (герой-one-man-army.md): 4 ветки × 12. Зелёным — реализованные (18 в магазине). Роботизированная ветка — 8 единиц (добор после тестов).")

    # --- Рикошет ---
    order = ["ric_pistol", "ric_smg", "ric_revolver", "ric_rifle",
             "ric_sword", "ric_knife", "ric_knuckles", "ric_tomahawk",
             "ric_tanto", "ric_shuriken", "ric_katana", "ric_kusarigama",
             "ricup_explosive", "ricup_pierce", "ricup_underslung",
             "ricup_bounce_ammo", "ricup_wide", "ricup_magnet",
             "ricup_poison", "ricup_bleed", "ricup_shadow", "ricup_smoke",
             "ricup_shuriken_bounce", "ricup_crit",
             "ricback_try_kill", "ricback_park", "ricback_spine",
             "ricback_accord", "ricback_dodge", "ricback_killer"]
    rows = []
    for wid in order:
        rec = idx_id[wid]
        ability = RIC_ABILITIES.get(wid, "")
        auto = rec["desc"]
        rows.append(weapon_row(rec, auto=auto, ability=ability))
    write_sheet(wb2, "Рикошет", WCOLS, rows,
                note="Все 30 единиц реализованы и в магазине. Плечи = апгрейды на оружие в руках (работают только со своей веткой), спина = пассивы. Урон/кулдаун: уровень 1 → максимум (10 уровней у оружия, 1 у апгрейдов/пассивов).")

    # --- Тарантул ---
    rows = []
    for slot, branch, name, auto, ability in TARANTUL_REGISTRY:
        rows.append(design_row("—", name, slot, branch, auto, ability))
    write_sheet(wb2, "Тарантул", WCOLS, rows,
                note="Числа = 0 (дизайн-документ v0.2, не реализовано; калибровка на финальном балансном этапе). «Предчувствие опасности» — 8 из 16 приёмов, вторая половина реестра на ревизии. Рой — юниты (Command-контракт, отдельный этап).")

    # --- Элементалист ---
    rows = []
    for slot, branch, name, auto, ability in EL_REGISTRY:
        rows.append(design_row("—", name, slot, branch, auto, ability))
    write_sheet(wb2, "Элементалист", WCOLS, rows,
                note="Числа = 0 (дизайн-документ v0.1, не реализовано). Слот «Единение со стихией» — орбита-усилитель вокруг героя; спина — аура выбранной стихии.")

    path2 = os.path.join(OUT, "оружие.xlsx")
    wb2.save(path2)
    print("OK:", path1)
    print("OK:", path2)

if __name__ == "__main__":
    main()
