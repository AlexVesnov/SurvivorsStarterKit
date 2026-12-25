# -*- coding: utf-8 -*-
"""XLSX → схема 3: база, обычные уровни и купленные грейды разделены.

Модуль не импортирует Godot и не меняет файлы. Неизвестный DSL — ошибка:
экспорт не должен молча выбрасывать эффект из строки таблицы.
"""
from __future__ import annotations

import json
import math
import re
from copy import deepcopy
from dataclasses import dataclass, field
from pathlib import Path
from typing import Optional

from openpyxl import load_workbook

from weapon_catalog import ORDER

SCHEMA_VERSION = 3
UPGRADE_COUNT = 10
FIRST_GRADE_LEVEL = 5

BASE_COLUMNS = {
    "dmg": "Базовый урон", "cd": "Базовая скорость атаки",
    "rng": "Базовая дальность атаки", "area": "Базовый радиус зоны поражения",
    "amount": "Количество снарядов в 1 выстреле", "pspeed": "Скорость снаряда",
    "life": "Время жизни снаряда", "critC": "Базовый критический шанс",
    "critM": "Базовый крит множитель", "lifesteal": "Базовый вампиризм",
    "kb": "Базовое отталкивание", "pierce": "Базовое пробивание",
    "pierceFall": "Базовое падение урона при пробитии",
    "bounces": "Базовое кол-во отскоков", "seek": "Базовый радиус поиска отскока",
    "falloff": "Базовые падение урона по цепи", "floor": "Нижняя граница падения",
    "orbit": "Скорость вращения на орбите", "tick": "Частота тика зоны, с",
    "arc": "Сектор удара, градусы", "evolves": "Эволюция",
}

# Спецлист → явные поля WeaponLevelData. Никакого двойного смысла у общих
# Damage/CooldownSec/AttackRange/Lifetime здесь больше нет.
SPECIAL_COLUMNS = {
    "ShieldCapacity": "Базовая ёмкость щита",
    "ShieldRecoverySec": "Базовое время восстановления щита, с",
    "ShieldMeleeScale": "Множитель флэт-бонуса ближнего боя для ёмкости",
    "ShieldAttackSpeedScale": "Множитель скорости атаки для восстановления щита",
    "HealingAmount": "Базовое лечение",
    "HealingIntervalSec": "Базовый интервал лечения, с",
    "PlacementCooldownSec": "Базовый КД установки, с",
    "FirstPlacementDelaySec": "Задержка первой установки, с",
    "ActivationDelaySec": "Задержка активации, с",
    "LeashRange": "Leash-радиус, м",
    "LeashRangeMod": "Множитель модификаторов дальности для leash",
    "DisappearanceTimeoutSec": "Таймаут исчезновения, с",
    "ContinuousFireSec": "Базовый запас непрерывной атаки, с",
    "OverheatCooldownSec": "Базовое время охлаждения, с",
    "BeamWidth": "Базовая ширина луча, м",
    "PlasmaStripWidth": "Базовая ширина плазменной полосы, м",
    "EmpZoneRadius": "Базовый радиус ЭМИ-зоны, м",
    "EmpZoneLifetimeSec": "Базовое время жизни ЭМИ-зоны, с",
    "EmpZoneCooldownSec": "Базовый КД ЭМИ-зоны, с",
    "DischargeRadius": "Базовый радиус электроразряда, м",
    "DischargeIntervalSec": "Базовый интервал электроразряда, с",
    "RocketIntervalSec": "Базовый интервал ракеты, с",
    "RocketRadius": "Базовый радиус ракеты, м",
}

# Параметры эффектов грейдов тоже явные; Enabled-флаги гарантируют, что
# присутствие базового радиуса/интервала само по себе не включает механику.
SPECIAL_BOOLS = {
    "ShieldSlowEnabled", "ShieldBurstEnabled", "EmpZoneEnabled",
    "PlasmaArmorEnabled", "PlasmaStripEnabled", "StunEnabled",
    "ShrapnelEnabled", "DischargeEnabled", "TeslaNetworkEnabled",
    "RocketEnabled", "BurningZoneEnabled",
}
SPECIAL_EXPORTS = [
    *SPECIAL_COLUMNS,
    "ShieldSlowEnabled", "ShieldSlowPercent", "ShieldSlowDurationSec",
    "ShieldBurstEnabled", "ShieldBurstRadius", "ShieldBurstDamageFraction",
    "EmpZoneEnabled", "EmpZoneDamageFraction", "EmpZoneTickSec",
    "EmpZoneSlowPercent", "EmpZonePullMinSec", "EmpZonePullMaxSec",
    "PlasmaArmorEnabled", "ArmorBonus", "ArmorEffectDurationSec",
    "PlasmaStripEnabled", "PlasmaStripLifetimeSec", "PlasmaStripTickSec",
    "PlasmaStripDamageFraction", "StunEnabled", "StunIntervalSec",
    "StunDurationSec", "ShrapnelEnabled", "ShrapnelDamageFraction",
    "ShrapnelCount", "DischargeEnabled", "DischargeDamageFraction",
    "DischargeSlowPercent", "DischargeSlowDurationSec", "TeslaNetworkEnabled",
    "LinkRange", "LinkDamagePerOther", "LinkLightningDamageFraction",
    "RocketEnabled", "RocketDamageFraction", "BurningZoneEnabled",
    "BurningZoneLifetimeSec", "BurningZoneTickSec", "BurningZoneDamageFraction",
]

RUNTIME_FIELD_TOKENS = {
    "amount": ("Current.Amount", "level.Amount"),
    "area": ("Current.AreaRadius", "level.AreaRadius"),
    "pspeed": ("Current.ProjectileSpeed", "level.ProjectileSpeed"),
    "life": ("FlightLifetime", "Current.Lifetime", "level.Lifetime"),
    "pierce": ("TotalPierce", "Current.Pierce", "level.Pierce"),
    "pierceFall": ("PierceDamageFalloff",),
    "bounces": ("TotalBounces", "Current.Bounces", "level.Bounces"),
    "seek": ("SeekRadius",),
    "falloff": ("DamageFalloff",),
    "floor": ("FalloffFloor",),
    "orbit": ("OrbitSpeed",),
    "tick": ("TickInterval",),
    "arc": ("ArcAngle",),
}
# Эти поля уже типизированы и сохранены, но их бой относится к этапам 1+.
# Они не попадают в общие числа и не маскируются под другие характеристики.
DEFERRED_RUNTIME_FIELDS = {"max_count", "command", "explosion_damage", "global_range", "orbit_mode"}
# Общие по смыслу поля, которые получат единый боевой resolver на этапах 2–7.
# Перечисление по оружию не даёт неизвестным правилам пройти незамеченными.
DEFERRED_WEAPON_FIELDS = {
    ("titan_blades", "pierce"), ("plasmatron", "pierce"),
    ("emi_morta", "pierce"), ("plazmagan", "pierce"), ("oma_tesla", "area"),
}


@dataclass(frozen=True)
class Status:
    kind: str
    type: int
    chance: float
    duration: float
    stacks: int


@dataclass
class Level:
    dmg: float
    cd: float
    rng: float
    area: float = 0.0
    amount: int = 1
    pspeed: float = 0.0
    life: float = 0.0
    critC: float = 0.0
    critM: float = 1.5
    lifesteal: float = 0.0
    kb: float = 0.0
    pierce: int = 0
    pierceFall: float = 0.0
    bounces: int = 0
    seek: float = 0.0
    falloff: float = 0.0
    floor: float = 0.0
    orbit: float = 0.0
    tick: float = 0.0
    arc: float = 0.0
    evolves: str = ""
    max_count: int = 0
    command: int = 0
    explosion_damage: float = 0.0
    global_range: float = 0.0
    orbit_mode: bool = False
    special: dict[str, float] = field(default_factory=dict)
    status: Optional[Status] = None
    note: str = ""


@dataclass
class WeaponProgression:
    weapon_id: str
    base: Level
    upgrades: list[Level]
    mods: dict[str, float]
    source_row: int
    grade1: list[Level] = field(default_factory=list)
    grade2: Optional[Level] = None
    grade1_price: int = 100
    grade2_price: int = 350
    grade1_text: str = ""
    grade2_text: str = ""
    special_source: bool = False


def _number(value, field: str) -> float:
    if value in (None, ""):
        return 0.0
    try:
        result = float(str(value).replace(",", "."))
    except ValueError as exc:
        raise ValueError(f"{field}: ожидалось число, получено {value!r}") from exc
    if not math.isfinite(result):
        raise ValueError(f"{field}: не конечное число {value!r}")
    return result


def _value(text: str) -> float:
    match = re.search(r"[+-]?\s*\d+(?:\.\d+)?", text)
    if not match:
        raise ValueError(f"В правиле нет числа: {text!r}")
    return float(match.group(0).replace(" ", ""))


def _percent(text: str) -> float:
    if "%" not in text:
        raise ValueError(f"Ожидался процент: {text!r}")
    return _value(text)


def _grade_prices(raw: object, weapon_id: str) -> tuple[int, int]:
    match = re.fullmatch(r"\s*(\d+)\s*/\s*(\d+)\s*", str(raw or ""))
    if not match:
        raise ValueError(f"{weapon_id}: цены грейдов должны иметь вид 100/350, получено {raw!r}")
    return int(match.group(1)), int(match.group(2))


def _read_specials(workbook, weapon_ids: list[str]) -> dict[str, dict[str, float]]:
    sheet_name = "Спецпараметры ОМА"
    if sheet_name not in workbook.sheetnames:
        raise ValueError(f"Для One-Man-Army нет обязательного листа {sheet_name!r}")
    sheet = workbook[sheet_name]
    headers = {str(cell.value).strip(): cell.column for cell in sheet[1] if cell.value not in (None, "")}
    missing = [name for name in ("ID", *SPECIAL_COLUMNS.values()) if name not in headers]
    if missing:
        raise ValueError(f"В листе {sheet_name} нет колонок: {missing}")
    result = {}
    seen_ids = set()
    for row in range(2, sheet.max_row + 1):
        weapon_id = sheet.cell(row, headers["ID"]).value
        if weapon_id in (None, ""):
            continue
        if weapon_id in seen_ids:
            raise ValueError(f"Спецпараметры: повтор ID {weapon_id} на строке {row}")
        seen_ids.add(weapon_id)
        if weapon_id not in weapon_ids:
            continue
        result[weapon_id] = {
            export: _number(sheet.cell(row, headers[column]).value, f"{weapon_id}:{column}")
            for export, column in SPECIAL_COLUMNS.items()
        }
    return result


def apply_rule(level: Level, raw_text: object, context: str = "правило") -> None:
    """Применяет атомарное или составное правило к копируемому снапшоту."""
    if raw_text in (None, ""):
        return
    original = str(raw_text).strip()
    lowered = original.lower().replace("ё", "е").replace("−", "-")
    normalized = re.sub(r"(?<=\d),(?=\d)", ".", lowered)
    special = level.special

    # Поведенческие правила имеют собственные поля и Enabled-флаги. Их текст
    # также сохраняется в Grade1Description/Grade2Description для UI и этапов 3+.
    if "оставляет горящую зону" in normalized:
        special.update(BurningZoneEnabled=1, BurningZoneLifetimeSec=6,
                       BurningZoneTickSec=2, BurningZoneDamageFraction=0.5)
        return
    if "горение по пораженным целям" in normalized or "накладывает горение" in normalized:
        level.status = Status("burn", 0, 1.0, 4.0, 5)
        return
    if "ударивший активный щит" in normalized:
        special.update(ShieldSlowEnabled=1,
                       ShieldSlowPercent=special.get("ShieldSlowPercent", 0) + 0.10,
                       ShieldSlowDurationSec=2)
        return
    if "при снижении щита до 0" in normalized:
        special.update(ShieldBurstEnabled=1, ShieldBurstRadius=10,
                       ShieldBurstDamageFraction=_percent(normalized) / 100.0)
        return
    if "запасу непрерывной атаки" in normalized:
        special["ContinuousFireSec"] = special.get("ContinuousFireSec", 0) + _value(normalized)
        cooling = re.search(r"охлаждение[^;]*?([+-]?\s*\d+(?:\.\d+)?)\s*с", normalized)
        if cooling:
            special["OverheatCooldownSec"] = special.get("OverheatCooldownSec", 0) + float(cooling.group(1).replace(" ", ""))
        return
    if "эми-зону" in normalized and "следующий выстрел" in normalized:
        special.update(EmpZoneEnabled=1, EmpZoneDamageFraction=0.25, EmpZoneTickSec=2)
        return
    if "эми-зона живет" in normalized:
        special.update(EmpZoneEnabled=1, EmpZoneLifetimeSec=8, EmpZoneDamageFraction=0.25,
                       EmpZoneTickSec=2, EmpZoneSlowPercent=0.10,
                       EmpZonePullMinSec=0.3, EmpZonePullMaxSec=0.5)
        return
    if "брони у целей" in normalized:
        special.update(PlasmaArmorEnabled=1, ArmorBonus=_value(normalized), ArmorEffectDurationSec=4)
        return
    if "статичная плазменная полоса" in normalized:
        special.update(PlasmaStripEnabled=1, PlasmaStripLifetimeSec=4,
                       PlasmaStripTickSec=2, PlasmaStripDamageFraction=0.5)
        return
    if "электроразряд" in normalized:
        special.update(DischargeEnabled=1, DischargeDamageFraction=0.5,
                       DischargeSlowPercent=0.10, DischargeSlowDurationSec=2)
        return
    if "самостоятельно выпускает ракету" in normalized:
        special.update(RocketEnabled=1, RocketDamageFraction=0.5)
        return
    if "цепь транзитивна" in normalized:
        level.max_count += int(_value(normalized))
        special.update(TeslaNetworkEnabled=1, LinkRange=16, LinkDamagePerOther=0.05,
                       LinkLightningDamageFraction=0.25)
        return
    if "оглушает врагов" in normalized:
        numbers = re.findall(r"\d+(?:\.\d+)?", normalized)
        if len(numbers) < 2:
            raise ValueError(f"{context}: не заданы интервал и длительность оглушения")
        special.update(StunEnabled=1, StunIntervalSec=float(numbers[0]), StunDurationSec=float(numbers[1]))
        return
    if "осколочные ракеты" in normalized:
        special.update(ShrapnelEnabled=1, ShrapnelDamageFraction=0.5, ShrapnelCount=3)
        return
    if "второй диск летит" in normalized:
        level.amount += int(_value(normalized))
        return
    if "переходят на орбиту" in normalized:
        level.amount += int(_value(normalized))
        level.orbit_mode = True
        return

    clauses = [part.strip() for part in re.split(r"[,;]", normalized) if part.strip()]
    for clause in clauses:
        if "скорости восстановления щита" in clause:
            special["ShieldRecoverySec"] = special.get("ShieldRecoverySec", 0) / (1.0 + _percent(clause) / 100.0)
            continue
        if "скорости лечения" in clause:
            special["HealingIntervalSec"] = special.get("HealingIntervalSec", 0) / (1.0 + _percent(clause) / 100.0)
            continue
        if "скорости установки" in clause:
            special["PlacementCooldownSec"] = special.get("PlacementCooldownSec", 0) / (1.0 + _percent(clause) / 100.0)
            continue
        if "кд установки" in clause:
            special["PlacementCooldownSec"] = special.get("PlacementCooldownSec", 0) + _value(clause)
            continue
        if "емкости щита" in clause or "ёмкости щита" in clause:
            special["ShieldCapacity"] = special.get("ShieldCapacity", 0) + _value(clause)
            continue
        if "замедлению врагов" in clause:
            special["ShieldSlowPercent"] = special.get("ShieldSlowPercent", 0) + _percent(clause) / 100.0
            continue
        if "к лечению" in clause:
            special["HealingAmount"] = special.get("HealingAmount", 0) + _value(clause)
            continue
        if "коммандование" in clause or "командование" in clause:
            level.command += int(_value(clause))
            continue
        if re.search(r"\bмин(?:а|ы)?\b", clause) and "установ" not in clause:
            level.max_count += int(_value(clause))
            continue
        if "тесла-пушк" in clause or "турель" in clause or "дрон-стрелок" in clause:
            level.max_count += int(_value(clause))
            continue
        if "ширине луча" in clause:
            special["BeamWidth"] = special.get("BeamWidth", 0) + _value(clause)
            continue
        if "сектор" in clause and "%" in clause:
            level.arc *= 1.0 + _percent(clause) / 100.0
            continue
        if "взрывному урону" in clause:
            level.explosion_damage += _percent(clause) / 100.0
            continue
        if "замедление" in clause:
            stacks = int(round(_percent(clause) / 10.0))
            if stacks <= 0:
                raise ValueError(f"{context}: некорректное замедление {original!r}")
            level.status = Status("slow", 3, 1.0, 2.0, stacks)
            continue
        if "радиус атаки" in clause:
            level.rng *= 1.0 + _percent(clause) / 100.0
            continue
        if "радиус" in clause and "%" in clause:
            level.area *= 1.0 + _percent(clause) / 100.0
            continue
        if "скорост" in clause:
            level.cd /= 1.0 + _percent(clause) / 100.0
            continue
        if "падени" in clause and "цеп" in clause:
            level.falloff += _percent(clause) / 100.0
            continue

        value = _value(clause)
        if "отскок" in clause:
            if re.search(r"\d\s*м\b", clause):
                level.seek += value
            else:
                level.bounces += int(value)
        elif "дальность атаки всего оружия" in clause:
            level.global_range += value
        elif "дальност" in clause:
            level.rng += value
        elif "урон" in clause:
            level.dmg += value
        elif any(word in clause for word in ("отталкив", "отбрасыв", "отброс")):
            level.kb += value
        elif "пробиван" in clause or "пробитие" in clause:
            level.pierce += int(value)
        elif "сектор" in clause:
            level.arc += value
        elif "снаряд" in clause or "диск" in clause or "ракет" in clause:
            level.amount += int(value)
        elif "радиус" in clause:
            level.area += value
        else:
            raise ValueError(f"{context}: неизвестное правило {original!r}; фрагмент {clause!r}")


def read_workbook(path: Path, weapon_ids: list[str], sheet_name: str = "One-Man-Army") -> dict[str, WeaponProgression]:
    workbook = load_workbook(path, read_only=True, data_only=True)
    try:
        if sheet_name not in workbook.sheetnames:
            raise ValueError(f"В {path} нет листа {sheet_name!r}")
        sheet = workbook[sheet_name]
        headers = {str(cell.value).strip(): cell.column for cell in sheet[1] if cell.value not in (None, "")}
        required = ["ID", "Уровней в конфиге", "Макс. кол-во", "Цена грейд ап 1/грейд ап 2",
                    *BASE_COLUMNS.values(), *[f"Ур.{i}" for i in range(1, 11)],
                    "Грейд ап 1", "Грейд ап 2", "Влияние модификаторов атаки",
                    "Влияние модификаторов скорости атаки", "Влияние модификаторов дальности атаки"]
        missing = [name for name in required if name not in headers]
        if missing:
            raise ValueError(f"В листе {sheet_name} нет колонок: {missing}")
        specials = _read_specials(workbook, weapon_ids) if sheet_name == "One-Man-Army" else {}

        rows = {}
        for row in range(2, sheet.max_row + 1):
            weapon_id = sheet.cell(row, headers["ID"]).value
            if weapon_id not in weapon_ids:
                continue
            if weapon_id in rows:
                raise ValueError(f"{weapon_id}: повтор ID на строке {row}")
            rows[weapon_id] = row
        absent = [weapon_id for weapon_id in weapon_ids if weapon_id not in rows]
        if absent:
            raise ValueError(f"В XLSX нет выбранных оружий: {absent}")

        result = {}
        for weapon_id in weapon_ids:
            row_number = rows[weapon_id]
            get = lambda name: sheet.cell(row_number, headers[name]).value
            if int(_number(get("Уровней в конфиге"), weapon_id)) != UPGRADE_COUNT:
                raise ValueError(f"{weapon_id}: ожидалось 10 улучшений")
            values = {key: _number(get(column), f"{weapon_id}:{column}") for key, column in BASE_COLUMNS.items()}
            if values["critM"] <= 0:  # не задано у неатакующего оружия
                values["critM"] = 1.5
            base = Level(**values)
            base.amount = int(base.amount)
            base.pierce = int(base.pierce)
            base.bounces = int(base.bounces)
            base.max_count = int(_number(get("Макс. кол-во"), weapon_id))
            base.special = deepcopy(specials.get(weapon_id, {}))
            base.evolves = "" if get("Эволюция") in (None, "", 0, "0") else str(get("Эволюция"))
            base.note = "База (уровень 0)"

            current = deepcopy(base)
            upgrades = []
            for index in range(1, UPGRADE_COUNT + 1):
                current = deepcopy(current)
                upgrade_text = get(f"Ур.{index}")
                apply_rule(current, upgrade_text, f"{weapon_id}:Ур.{index}")
                current.note = "" if upgrade_text in (None, "") else str(upgrade_text)
                upgrades.append(deepcopy(current))

            grade1_text = "" if get("Грейд ап 1") in (None, "") else str(get("Грейд ап 1"))
            grade2_text = "" if get("Грейд ап 2") in (None, "") else str(get("Грейд ап 2"))
            grade1 = []
            for ordinary in upgrades[FIRST_GRADE_LEVEL - 1:]:
                graded = deepcopy(ordinary)
                apply_rule(graded, grade1_text, f"{weapon_id}:Грейд ап 1")
                graded.note = " | ".join(text for text in (ordinary.note, grade1_text) if text)
                grade1.append(graded)
            grade2 = deepcopy(grade1[-1])
            apply_rule(grade2, grade2_text, f"{weapon_id}:Грейд ап 2")
            grade2.note = " | ".join(text for text in (grade2.note, grade2_text) if text)
            grade1_price, grade2_price = _grade_prices(get("Цена грейд ап 1/грейд ап 2"), weapon_id)

            mods = {
                "ModDamage": _number(get("Влияние модификаторов атаки"), weapon_id),
                "ModAttackSpeed": _number(get("Влияние модификаторов скорости атаки"), weapon_id),
                "ModRange": _number(get("Влияние модификаторов дальности атаки"), weapon_id),
            }
            result[weapon_id] = WeaponProgression(
                weapon_id, base, upgrades, mods, row_number, grade1, grade2,
                grade1_price, grade2_price, grade1_text, grade2_text, weapon_id in specials)
        return result
    finally:
        workbook.close()


def _runtime_source(metadata: dict, project_root: Path) -> str:
    """Возвращает C# корневого узла WeaponScenePath, без наследуемых классов."""
    scene_path = metadata.get("WeaponScenePath", "")
    if not scene_path.startswith("res://"):
        return ""
    scene_file = project_root / scene_path[6:]
    if not scene_file.is_file():
        return ""
    scene = scene_file.read_text(encoding="utf-8")
    resources = {}
    for match in re.finditer(r'\[ext_resource[^\]]*type="Script"[^\]]*path="([^"]+)"[^\]]*id="([^"]+)"', scene):
        resources[match.group(2)] = match.group(1)
    root_script = re.search(r'(?m)^script = ExtResource\("([^"]+)"\)', scene)
    if not root_script or root_script.group(1) not in resources:
        return ""
    source_path = resources[root_script.group(1)]
    if not source_path.startswith("res://"):
        return ""
    source_file = project_root / source_path[6:]
    return source_file.read_text(encoding="utf-8") if source_file.is_file() else ""


ZERO_GENERAL_FIELDS = {
    "aegis": ("dmg", "cd"),
    "oma_support_drone": ("dmg", "cd", "rng"),
    "oma_mine": ("cd", "amount", "life"),
    "oma_tesla": ("rng", "amount"),
    "relsotron": ("area",),
    "plazmagan": ("area",),
}
REQUIRED_SPECIALS = {
    "aegis": ("ShieldCapacity", "ShieldRecoverySec", "ShieldMeleeScale", "ShieldAttackSpeedScale"),
    "cyclon": ("ContinuousFireSec", "OverheatCooldownSec"),
    "repulsory": ("BeamWidth",),
    "relsotron": ("BeamWidth",),
    "plazmagan": ("PlasmaStripWidth",),
    "emi_morta": ("EmpZoneRadius", "EmpZoneLifetimeSec", "EmpZoneCooldownSec"),
    "oma_mine": ("PlacementCooldownSec", "ActivationDelaySec"),
    "oma_support_drone": ("HealingAmount", "HealingIntervalSec", "DischargeRadius", "DischargeIntervalSec"),
    "oma_tesla": ("PlacementCooldownSec", "FirstPlacementDelaySec", "LeashRange", "LeashRangeMod", "DisappearanceTimeoutSec"),
    "oma_turret": ("PlacementCooldownSec", "FirstPlacementDelaySec", "DisappearanceTimeoutSec"),
    "oma_siege_drone": ("RocketIntervalSec", "RocketRadius"),
}


def validate_weapon(data: WeaponProgression, metadata: dict, project_root: Path) -> list[str]:
    errors = []
    if data.weapon_id != metadata.get("WeaponId", data.weapon_id):
        errors.append("WeaponId не совпадает с каталогом")
    if len(data.upgrades) != UPGRADE_COUNT:
        errors.append(f"ожидалось 10 улучшений, получено {len(data.upgrades)}")
    if len(data.grade1) != UPGRADE_COUNT - FIRST_GRADE_LEVEL + 1:
        errors.append("Grade1Levels должен содержать состояния уровней 5–10")
    if data.grade2 is None:
        errors.append("не заполнен Grade2Level")
    if data.grade1_price <= 0 or data.grade2_price <= 0:
        errors.append("цены грейдов должны быть положительными")
    for key in ("DisplayName", "Description", "WeaponScenePath", "Branch"):
        if key not in metadata:
            errors.append(f"нет обязательного metadata.{key}")
    for key, value in data.mods.items():
        if not 0 <= value <= 1:
            errors.append(f"{key} вне [0;1]: {value}")

    snapshots = [data.base, *data.upgrades, *data.grade1]
    if data.grade2 is not None:
        snapshots.append(data.grade2)
    for level in snapshots:
        if level.dmg < 0 or level.cd < 0:
            errors.append("отрицательные общие урон/кулдаун")
        if level.rng < 0 or level.area < 0:
            errors.append("отрицательная дальность/зона")
        if level.amount < 0 or int(level.amount) != level.amount:
            errors.append("Amount < 0 или дробный")
        if level.max_count < 0 or int(level.max_count) != level.max_count:
            errors.append("MaxCount < 0 или дробный")
        if not 0 <= level.critC <= 1:
            errors.append("CritChanceBonus вне [0;1]")
        if level.critM <= 0:
            errors.append("CritMultiplier <= 0")
        for field_name in ("pierce", "bounces"):
            value = getattr(level, field_name)
            if value < 0 or int(value) != value:
                errors.append(f"{field_name} < 0 или дробный")
        for special_name, value in level.special.items():
            if special_name not in SPECIAL_EXPORTS:
                errors.append(f"неизвестный спецпараметр {special_name}")
            if not math.isfinite(value):
                errors.append(f"не конечный спецпараметр {special_name}")

    # Нулевой общий параметр разрешён только там, где смысл вынесен в явные
    # спецполя. Для обычного оружия это по-прежнему ошибка заполнения.
    for level_number, level in enumerate([data.base, *data.upgrades]):
        shield_or_heal = level.special.get("ShieldCapacity", 0) > 0 or level.special.get("HealingAmount", 0) > 0
        own_timer = level.special.get("ShieldRecoverySec", 0) > 0 or level.special.get("HealingIntervalSec", 0) > 0 or level.special.get("PlacementCooldownSec", 0) > 0
        if level.dmg <= 0 and not shield_or_heal:
            errors.append(f"ур.{level_number}: Damage <= 0 без щита/лечения")
        if level.cd <= 0 and not own_timer:
            errors.append(f"ур.{level_number}: CooldownSec <= 0 без спецтаймера")
    for field_name in ZERO_GENERAL_FIELDS.get(data.weapon_id, ()):
        if getattr(data.base, field_name) != 0:
            errors.append(f"общее поле {field_name} дублирует спецпараметр")
    for special_name in REQUIRED_SPECIALS.get(data.weapon_id, ()):
        if not data.special_source or special_name not in data.base.special:
            errors.append(f"нет спецпараметра {special_name}")
        elif data.base.special[special_name] <= 0 and not (data.weapon_id == "repulsory" and special_name == "BeamWidth"):
            errors.append(f"спецпараметр {special_name} должен быть положительным")

    runtime_source = _runtime_source(metadata, project_root)
    transitions = list(zip([data.base, *data.upgrades], data.upgrades))
    if data.grade1:
        transitions.append((data.upgrades[FIRST_GRADE_LEVEL - 1], data.grade1[0]))
        transitions.extend(zip(data.grade1, data.grade1[1:]))
    if data.grade2 is not None and data.grade1:
        transitions.append((data.grade1[-1], data.grade2))
    for previous, current in transitions:
        for field_name, tokens in RUNTIME_FIELD_TOKENS.items():
            if (field_name in DEFERRED_RUNTIME_FIELDS
                    or (data.weapon_id, field_name) in DEFERRED_WEAPON_FIELDS
                    or getattr(previous, field_name) == getattr(current, field_name)):
                continue
            if not runtime_source or not any(token in runtime_source for token in tokens):
                errors.append(f"поле {field_name} изменилось, но runtime-класс его не использует")
    for key in ("WeaponScenePath", "ModelPath", "ProjectileModelPath", "AbilityConfigPath"):
        value = metadata.get(key, "")
        if not value:
            continue
        if not value.startswith("res://"):
            errors.append(f"{key}: не res:// ({value})")
        elif not (project_root / value[6:]).is_file():
            errors.append(f"{key}: файл не найден ({value})")
    return errors


def fnum(value: float) -> str:
    if isinstance(value, int):
        return str(value)
    text = f"{value:.6f}".rstrip("0").rstrip(".")
    return "0" if text in ("", "-0") else text


def _quoted(value: str) -> str:
    return json.dumps(value, ensure_ascii=False)


def emit_level(level: Level, resource_id: str, status_ids: dict[Status, str]) -> str:
    lines = [f'[sub_resource type="Resource" id="{resource_id}"]', 'script = ExtResource("1_lvl")',
             f"Damage = {fnum(level.dmg)}", f"CooldownSec = {fnum(level.cd)}", f"AttackRange = {fnum(level.rng)}"]
    optional = [("AreaRadius", level.area, level.area > 0), ("Amount", level.amount, level.amount != 1),
                ("ProjectileSpeed", level.pspeed, level.pspeed > 0), ("Lifetime", level.life, level.life > 0),
                ("CritChanceBonus", level.critC, level.critC > 0), ("CritMultiplier", level.critM, level.critM != 1.0),
                ("LifestealPercent", level.lifesteal, level.lifesteal > 0), ("Knockback", level.kb, level.kb > 0),
                ("Pierce", level.pierce, level.pierce > 0), ("PierceDamageFalloff", level.pierceFall, level.pierceFall > 0),
                ("Bounces", level.bounces, level.bounces > 0), ("SeekRadius", level.seek, level.seek > 0),
                ("DamageFalloff", level.falloff, level.falloff > 0), ("FalloffFloor", level.floor, level.floor > 0),
                ("OrbitSpeed", level.orbit, level.orbit > 0), ("TickInterval", level.tick, level.tick > 0),
                ("ArcAngle", level.arc, level.arc > 0), ("MaxCount", level.max_count, level.max_count != 0),
                ("CommandBonus", level.command, level.command != 0),
                ("ExplosionDamageBonus", level.explosion_damage, level.explosion_damage != 0),
                ("GlobalRangeBonus", level.global_range, level.global_range != 0)]
    for name, value, enabled in optional:
        if enabled:
            lines.append(f"{name} = {fnum(value)}")
    if level.orbit_mode:
        lines.append("OrbitMode = true")
    for name in SPECIAL_EXPORTS:
        value = level.special.get(name, 0)
        if not value:
            continue
        lines.append(f"{name} = {'true' if name in SPECIAL_BOOLS else fnum(value)}")
    if level.status:
        lines.append(f'StatusApplications = Array[StatusApplicationSpec]([SubResource("{status_ids[level.status]}")])')
    if level.evolves:
        lines.append(f"EvolvesTo = {_quoted(level.evolves)}")
    lines.append(f"Note = {_quoted(level.note)}")
    return "\n".join(lines)


def render_weapon(data: WeaponProgression, metadata: dict) -> str:
    levels = [data.base, *data.upgrades, *data.grade1]
    if data.grade2 is not None:
        levels.append(data.grade2)
    statuses = []
    for level in levels:
        if level.status and level.status not in statuses:
            statuses.append(level.status)
    status_ids = {status: f"status_{status.kind}_{status.stacks}" for status in statuses}
    exts = [
        '[ext_resource type="Script" uid="uid://48w18yg0hg0ay" path="res://Scripts/Combat/WeaponConfig.cs" id="1_cfg"]',
        '[ext_resource type="Script" uid="uid://vt8yy4c73zm21" path="res://Scripts/Combat/WeaponLevelData.cs" id="1_lvl"]',
    ]
    if statuses:
        exts.append('[ext_resource type="Script" uid="uid://m7rv93xvm50fn" path="res://Scripts/Combat/StatusApplicationSpec.cs" id="1_sta"]')
    if metadata.get("use_bullet"):
        exts.append('[ext_resource type="PackedScene" uid="uid://be0fj2ysqm1a4" path="res://Prefabs/Powerups/bullet.tscn" id="1_blt"]')
    subs = []
    for status in statuses:
        subs.append("\n".join([f'[sub_resource type="Resource" id="{status_ids[status]}"]', 'script = ExtResource("1_sta")',
            f"Type = {status.type}", f"Chance = {fnum(status.chance)}",
            f"DurationSec = {fnum(status.duration)}", f"Stacks = {status.stacks}"]))
    subs.append(emit_level(data.base, "base", status_ids))
    for index, level in enumerate(data.upgrades, 1):
        subs.append(emit_level(level, f"lvl{index}", status_ids))
    for level_number, level in zip(range(FIRST_GRADE_LEVEL, UPGRADE_COUNT + 1), data.grade1):
        subs.append(emit_level(level, f"grade1_lvl{level_number}", status_ids))
    if data.grade2 is not None:
        subs.append(emit_level(data.grade2, "grade2_lvl10", status_ids))

    values = dict(metadata)
    values.update(SchemaVersion=SCHEMA_VERSION, WeaponId=data.weapon_id,
                  Grade1Price=data.grade1_price, Grade2Price=data.grade2_price,
                  Grade1Description=data.grade1_text, Grade2Description=data.grade2_text, **data.mods)
    resource_lines = ["[resource]", 'script = ExtResource("1_cfg")']
    string_fields = {"WeaponId", "DisplayName", "Symbol", "Description", "WeaponScenePath",
                     "ModelPath", "ProjectileModelPath", "AbilityConfigPath",
                     "Grade1Description", "Grade2Description"}
    legacy_grade_fields = {"GradeEffect", "GradeEffectParam1", "GradeEffectParam2"}
    for key in ORDER:
        if key in legacy_grade_fields:
            continue  # старые поведенческие ID не исполняются поверх схемы 3
        if key == "BaseLevel":
            value = 'SubResource("base")'
        elif key == "Levels":
            value = "Array[WeaponLevelData]([" + ", ".join(f'SubResource("lvl{i}")' for i in range(1, 11)) + "])"
        elif key == "Grade1Levels":
            value = "Array[WeaponLevelData]([" + ", ".join(f'SubResource("grade1_lvl{i}")' for i in range(5, 11)) + "])"
        elif key == "Grade2Level":
            value = 'SubResource("grade2_lvl10")'
        elif key not in values:
            continue
        else:
            value = values[key]
            if key in string_fields:
                value = _quoted(value)
        resource_lines.append(f"{key} = {value}")
    steps = len(exts) + len(subs) + 1
    return (f'[gd_resource type="Resource" script_class="WeaponConfig" load_steps={steps} format=3]\n\n'
            + "\n\n".join(exts) + "\n\n" + "\n\n".join(subs) + "\n\n"
            + "\n".join(resource_lines) + "\n")
