# -*- coding: utf-8 -*-
"""Материализация 24 конфигов ОМА из документы/оружие-v2.xlsx.

Обычный режим валидирует и записывает .tres. --check только сравнивает ожидаемый
текст с файлами и возвращает 1 при расхождении, ничего не записывая.
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

from weapon_catalog import WEAPONS
from weapon_progression import read_workbook, render_weapon, validate_weapon

ROOT = Path(__file__).resolve().parent.parent
OUTPUT = ROOT / "Resources" / "Weapons"
DEFAULT_WORKBOOK = ROOT.parent / "документы" / "оружие-v2.xlsx"


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="проверить без записи")
    parser.add_argument("--workbook", type=Path, default=DEFAULT_WORKBOOK)
    args = parser.parse_args(argv)

    ids = list(WEAPONS)
    try:
        progression = read_workbook(args.workbook, ids)
        expected = {}
        errors = []
        for weapon_id in ids:
            errors.extend(f"{weapon_id}: {error}" for error in validate_weapon(
                progression[weapon_id], {"WeaponId": weapon_id, **WEAPONS[weapon_id]}, ROOT))
            expected[weapon_id] = render_weapon(progression[weapon_id], WEAPONS[weapon_id])
        if errors:
            raise ValueError("\n".join(errors))
    except (OSError, ValueError, KeyError) as exc:
        print(f"EXPORT ERROR: {exc}", file=sys.stderr)
        return 1

    failed = False
    for weapon_id in ids:
        path = OUTPUT / f"{weapon_id}.tres"
        if args.check:
            try:
                actual = path.read_text(encoding="utf-8")
            except OSError as exc:
                print(f"CHECK FAIL {weapon_id}: {exc}", file=sys.stderr)
                failed = True
                continue
            if actual != expected[weapon_id]:
                print(f"CHECK FAIL {weapon_id}: ресурс отличается от XLSX", file=sys.stderr)
                failed = True
            else:
                print(f"check ok {weapon_id}")
        else:
            with path.open("w", encoding="utf-8", newline="\n") as stream:
                stream.write(expected[weapon_id])
            print(f"written {weapon_id}")
    print(("CHECK FAILED" if failed else "CHECK OK") if args.check else f"OK {len(ids)}")
    return int(failed)


if __name__ == "__main__":
    raise SystemExit(main())
