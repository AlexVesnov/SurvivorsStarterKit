"""Обходная проверка компиляции игрового C# без NuGet (27.10).
Сессия агента обрезает системные переменные Windows -> dotnet build
падает на «Failed to load NuGet settings (path1 null)». Поэтому:
csc.dll из SDK + реф-пак Microsoft.NETCore.App.Ref 8.0.31 + GodotSharp.dll
из последней сборки владельца (.godot/mono/temp/bin/Debug).
Проверяет синтаксис/типы (CS8785 от генератора Godot подавлен).
Критерий: ERRORS: 0. Запуск: python Tools/check_compile.py
"""
import glob
import os
import subprocess

PROJ = r"C:\Users\Alex Vesnov\Documents\kimi\Workspaces\Superhero survivors\SurvivorsStarterKit"
REFPACK = r"C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\8.0.31\ref\net8.0"
CSC = r"C:\Program Files\dotnet\sdk\8.0.425\Roslyn\bincore\csc.dll"
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
GODOTSHARP = os.path.join(PROJ, ".godot", "mono", "temp", "bin", "Debug", "GodotSharp.dll")
RSP = r"C:\Temp\csc.rsp"
OUT = r"C:\Temp\compile_check.dll"

lines = ["/nologo", "/target:library", "/nullable:disable", "/langversion:latest",
         "/nowarn:CS8785,CS1701,CS1702", f"/out:{OUT}"]
for d in sorted(glob.glob(os.path.join(REFPACK, "*.dll"))):
    lines.append(f'-r:"{d}"')
lines.append(f'-r:"{GODOTSHARP}"')
for root, _, files in os.walk(os.path.join(PROJ, "Scripts")):
    for f in sorted(files):
        if f.endswith(".cs"):
            lines.append(f'"{os.path.join(root, f)}"')
open(RSP, "w", encoding="utf-8").write("\n".join(lines))

r = subprocess.run([DOTNET, CSC, f"@{RSP}", "/noconfig"],
                   capture_output=True, text=True, encoding="utf-8", errors="replace")
out = (r.stdout or "") + (r.stderr or "")
errs = [l for l in out.splitlines() if "error" in l.lower()]
print("ERRORS:", len(errs))
for e in errs[:15]:
    print(e[:250])
