# -*- coding: utf-8 -*-
"""Разбор телеметрии забегов Superhero Survivors → таблица для тюнинга.

Читает run_*.json из user://telemetry Godot и печатает сводную таблицу:
по строке на забег + итоги по классам врагов. Метод калибровки
scaling_model.tres (исследование 9.1: TTK-скейлинг по телеметрии).

Запуск:
    python Tools/parse_telemetry.py                 # последние 20 забегов
    python Tools/parse_telemetry.py --all           # все
    python Tools/parse_telemetry.py --csv out.csv   # в CSV для Excel
"""

import csv
import glob
import json
import os
import sys

TELEMETRY_DIR = os.path.join(
    os.environ.get("APPDATA", os.path.expanduser("~")),
    "Godot", "app_userdata", "Survivors Starter Kit", "telemetry",
)

# Колонки сводной таблицы: (заголовок, ключ JSON, ширина)
COLUMNS = [
    ("забег (UTC)",       "stamp",            20),
    ("итог",              "reason",           14),
    ("мин",               "durationMin",      6),
    ("ур",                "playerLevel",      4),
    ("enrage",            "enrageStage",      6),
    ("смерть мин",        "deathMinute",      10),
    ("урон",              "damageDealt",      9),
    ("комбо",             "comboDamage",      9),
    ("получил",           "damageTaken",      8),
    ("макс удар",         "maxHit",           9),
    ("золото",            "goldCollected",    7),
    ("сундуки",           "chestsTotal",      7),
    ("левел-апов",        "levelUpCount",     10),
    ("убито",             "killsTotal",       7),
]


def load_runs(limit=None):
    files = sorted(glob.glob(os.path.join(TELEMETRY_DIR, "run_*.json")))
    if limit:
        files = files[-limit:]
    runs = []
    for path in files:
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
        data["stamp"] = os.path.basename(path)[4:-5]
        runs.append(data)
    return runs


def enrich(run):
    """Производные поля для таблицы."""
    run = dict(run)
    run["durationMin"] = f"{run.get('durationSec', 0) / 60:.1f}"
    run["killsTotal"] = sum((run.get("killsByClass") or {}).values())
    run["chestsTotal"] = sum((run.get("chestsOpened") or {}).values())
    for key in ("playerLevel", "enrageStage", "deathMinute", "goldCollected",
                "levelUpCount", "maxHit"):
        run.setdefault(key, 0)
    run.setdefault("reason", "?")
    for key in ("damageDealt", "comboDamage", "damageTaken"):
        run[key] = f"{run.get(key, 0):.0f}"
    return run


def print_table(runs):
    header = " ".join(name.ljust(w) for name, _, w in COLUMNS)
    print(header)
    print("-" * len(header))
    for run in runs:
        row = enrich(run)
        print(" ".join(str(row.get(key, "")).ljust(w) for _, key, w in COLUMNS))

    # Итоги по классам: TTK средний по всем забегам — главная метрика калибровки.
    ttk_sum, ttk_n, kills_sum, dmg_sum = {}, {}, {}, {}
    for run in runs:
        for cls, ttk in (run.get("ttkAvgByClassSec") or {}).items():
            kills = (run.get("killsByClass") or {}).get(cls, 0)
            ttk_sum[cls] = ttk_sum.get(cls, 0.0) + ttk * kills
            ttk_n[cls] = ttk_n.get(cls, 0) + kills
        for cls, k in (run.get("killsByClass") or {}).items():
            kills_sum[cls] = kills_sum.get(cls, 0) + k
        for cls, d in (run.get("damageByClass") or {}).items():
            dmg_sum[cls] = dmg_sum.get(cls, 0.0) + d

    print()
    print("Классы врагов (по всем забегам):")
    print(f"  {'класс':<10} {'убито':>7} {'урон':>10} {'TTK ср, с':>10}")
    for cls in sorted(kills_sum, key=lambda c: -kills_sum[c]):
        ttk = ttk_sum.get(cls, 0) / ttk_n[cls] if ttk_n.get(cls) else 0
        print(f"  {cls:<10} {kills_sum[cls]:>7} {dmg_sum.get(cls, 0):>10.0f} {ttk:>10.1f}")


def write_csv(runs, path):
    keys = sorted({k for run in runs for k in run if k != "stamp"})
    with open(path, "w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=["stamp"] + keys)
        writer.writeheader()
        for run in runs:
            flat = {k: v for k, v in run.items() if not isinstance(v, dict)}
            for k, v in run.items():
                if isinstance(v, dict):
                    for sub, val in v.items():
                        flat[f"{k}.{sub}"] = val
            writer.writerow(flat)
    print(f"CSV записан: {path}")


def main():
    args = sys.argv[1:]
    limit = None
    if "--all" not in args:
        limit = 20
    runs = load_runs(limit)
    if not runs:
        print(f"Нет run_*.json в {TELEMETRY_DIR}")
        return 1
    print_table(runs)
    if "--csv" in args:
        idx = args.index("--csv")
        if idx + 1 < len(args):
            write_csv(runs, args[idx + 1])
    return 0


if __name__ == "__main__":
    sys.exit(main())
