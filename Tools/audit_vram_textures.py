"""Аудит текстур для этапа B (VRAM-диета): ищет изображения с
compress/mode=0 (без VRAM-компрессии) и крупные файлы.

Запуск из SurvivorsStarterKit/: python Tools/audit_vram_textures.py
Вывод: список кандидатов на переключение в compress/mode=2 (S3TC/BPTC).
"""
import configparser
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXTS = {".png", ".jpg", ".jpeg", ".tga", ".webp", ".bmp"}
SIZE_LIMIT = 512 * 1024  # меньше 512 КБ не смотрим

rows = []
for dirpath, _dirs, files in os.walk(ROOT):
    if ".godot" in dirpath or ".git" in dirpath:
        continue
    for f in files:
        ext = os.path.splitext(f)[1].lower()
        if ext not in EXTS:
            continue
        path = os.path.join(dirpath, f)
        sz = os.path.getsize(path)
        imp = path + ".import"
        mode, vram = "?", "?"
        if os.path.exists(imp):
            txt = open(imp, encoding="utf-8", errors="replace").read()
            for line in txt.splitlines():
                if line.startswith("compress/mode="):
                    mode = line.split("=", 1)[1].strip()
            vram = "yes" if '"vram_texture": true' in txt or "vram_texture=true" in txt else "no"
        rows.append((sz, os.path.relpath(path, ROOT), mode, vram))

rows.sort(reverse=True)
total_big = sum(r[0] for r in rows if r[0] >= SIZE_LIMIT)
uncomp = [r for r in rows if r[0] >= SIZE_LIMIT and r[2] == "0"]
print(f"всего изображений >=512КБ: {sum(1 for r in rows if r[0]>=SIZE_LIMIT)}, "
      f"сумма {total_big/1048576:.0f} МБ")
print(f"некомпрессированных (compress/mode=0): {len(uncomp)}, "
      f"сумма {sum(r[0] for r in uncomp)/1048576:.0f} МБ")
print()
print("=== некомпрессированные >= 512 КБ ===")
for sz, rel, mode, vram in uncomp:
    print(f"{sz/1048576:7.1f} МБ  {rel}")
print()
print("=== крупнейшие компрессированные (контроль) ===")
for sz, rel, mode, vram in rows[:8]:
    print(f"{sz/1048576:7.1f} МБ  mode={mode} vram={vram}  {rel}")
