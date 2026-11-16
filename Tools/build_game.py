#!/usr/bin/env python3
"""Сборка игрового решения из агентской сессии (без NuGet «path1 null»).

Корень проблемы (16.11): NuGet при загрузке настроек ищет machine-wide
конфиги в %ProgramFiles(x86)%\\NuGet, а переменная `ProgramFiles(x86)`
вырезана из окружения сессии агента → Path.Combine(null,…) →
«Value cannot be null. (Parameter 'path1')». Скрипт восстанавливает
нужные переменные и запускает dotnet build. Собранная DLL ложится в
.godot/mono/temp/bin/Debug (туда же, куда собирает редактор).

Использование: python Tools/build_game.py [--tests] [прочие аргументы dotnet build]
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"

ENV_ADD = {
    "ProgramFiles(x86)": r"C:\Program Files (x86)",
    "ProgramFiles": r"C:\Program Files",
    "ProgramData": r"C:\ProgramData",
    "PROGRAMDATA": r"C:\ProgramData",
    "ALLUSERSPROFILE": r"C:\ProgramData",
}


def main() -> int:
    env = dict(os.environ)
    env.update(ENV_ADD)
    args = [DOTNET, "build"]
    project = None
    for a in sys.argv[1:]:
        if a == "--tests":
            project = os.path.join(ROOT, "Tests", "Tests.csproj")
        else:
            args.append(a)
    if project:
        args.append(project)
    print("dotnet build:", " ".join(args[2:]) or "(решение целиком)")
    r = subprocess.run(args, cwd=ROOT, env=env)
    if r.returncode == 0:
        dll = os.path.join(ROOT, ".godot", "mono", "temp", "bin", "Debug",
                           "Survivors Starter Kit.dll")
        if os.path.exists(dll):
            import datetime
            ts = datetime.datetime.fromtimestamp(os.path.getmtime(dll))
            print(f"DLL обновлена: {ts:%Y-%m-%d %H:%M:%S} ({dll})")
    return r.returncode


if __name__ == "__main__":
    sys.exit(main())
