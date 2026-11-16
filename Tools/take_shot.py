#!/usr/bin/env python3
"""Снимок главной сцены игры (оконный запуск Godot, ~5-10 с).

Использование:
    python Tools/take_shot.py [путь_к_png] [--wait N]

Окно игры появляется на десктопе владельца на несколько секунд —
headless-режим Godot не рендерит, без окна кадр получить нельзя.
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GODOT = (r"C:\Users\Alex Vesnov\Apps\Godot\Godot_v4.7.2-stable_mono_win64"
         r"\Godot_v4.7.2-stable_mono_win64_console.exe")


def main() -> int:
    out = None
    extra = []
    i = 1
    while i < len(sys.argv):
        a = sys.argv[i]
        if a == "--wait" and i + 1 < len(sys.argv):
            extra += [a, sys.argv[i + 1]]
            i += 2
        elif a in ("--play",):
            extra += [a]
            i += 1
        elif not a.startswith("--") and out is None:
            out = a
            i += 1
        else:
            print("непонятный аргумент:", a)
            return 2
    if out is None:
        out = os.path.join(os.environ.get("TEMP", r"C:\tmp"), "arena_shot.png")
    # bash сессии манглит обратные слеши в argv — передаём Godot путь
    # со слешами вперёд (save_png его принимает).
    out = os.path.abspath(out).replace("\\", "/")
    cmd = [GODOT, "-s", "Tools/shot_scene.gd", "--", "--out", out, *extra]
    print("запуск:", " ".join(cmd))
    try:
        r = subprocess.run(cmd, cwd=ROOT, timeout=150,
                           capture_output=True, text=True)
    except subprocess.TimeoutExpired:
        print("ERROR: таймаут 150 с — Godot не завершился")
        return 1
    tail = (r.stdout or "").strip().splitlines()[-6:]
    print("\n".join(tail))
    if r.returncode != 0:
        print("stderr:", (r.stderr or "").strip()[-500:])
        return r.returncode or 1
    if not os.path.exists(out):
        print("ERROR: файл не создан:", out)
        return 1
    print("OK:", out, os.path.getsize(out), "байт")
    return 0


if __name__ == "__main__":
    sys.exit(main())
