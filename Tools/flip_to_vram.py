"""Этап B: переключение крупных текстур на VRAM Compressed (compress/mode=2).

Трогает только изображения >=512 КБ с compress/mode=0, исключая UI-арты
(Resources/UI — 2D-экраны, мелочь по документу) и бэкапы. После правки
.import удаляет .md5-маркер реимпорта, чтобы headless-редактор
гарантированно пересобрал .ctex.

Запуск из SurvivorsStarterKit/: python Tools/flip_to_vram.py [--apply]
Без --apply — только печать, что было бы переключено.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GODOT_IMPORTED = os.path.join(ROOT, ".godot", "imported")
EXTS = {".png", ".jpg", ".jpeg", ".tga", ".webp", ".bmp"}
SIZE_LIMIT = 512 * 1024
SKIP_PREFIXES = ("Resources/UI/", "Objects/Textures/Ground/",)


def flip(path: str) -> bool:
    imp = path + ".import"
    txt = open(imp, encoding="utf-8", errors="replace").read()
    if "\ncompress/mode=0" not in txt:
        return False
    new = txt.replace("compress/mode=0", "compress/mode=2", 1)
    # vram_texture-флаг редактор выставит сам при реимпорте по mode=2.
    open(imp, "w", encoding="utf-8", newline="\n").write(new)
    # форс-реимпорт: убрать md5-маркер
    base = os.path.basename(path)
    for f in os.listdir(GODOT_IMPORTED):
        if f.startswith(base) and f.endswith(".md5"):
            os.remove(os.path.join(GODOT_IMPORTED, f))
    return True


def main() -> int:
    apply_mode = "--apply" in sys.argv
    todo = []
    for dirpath, _dirs, files in os.walk(ROOT):
        if ".godot" in dirpath or ".git" in dirpath:
            continue
        for f in files:
            if os.path.splitext(f)[1].lower() not in EXTS:
                continue
            path = os.path.join(dirpath, f)
            if os.path.getsize(path) < SIZE_LIMIT:
                continue
            rel = os.path.relpath(path, ROOT).replace("\\", "/")
            if any(rel.startswith(p) for p in SKIP_PREFIXES):
                continue
            imp = path + ".import"
            if not os.path.exists(imp):
                continue
            txt = open(imp, encoding="utf-8", errors="replace").read()
            if "\ncompress/mode=0" in txt:
                todo.append((os.path.getsize(path), rel, path))
    todo.sort(reverse=True)
    total = sum(t[0] for t in todo)
    print(f"кандидатов: {len(todo)}, исходников суммой {total/1048576:.0f} МБ")
    for sz, rel, _ in todo:
        print(f"  {sz/1048576:7.1f} МБ  {rel}")
    if not apply_mode:
        print("\nбез --apply: только показ. Ground-текстуры и маски отдельным шагом.")
        return 0
    n = 0
    for _sz, _rel, path in todo:
        if flip(path):
            n += 1
    print(f"\nпереключено .import: {n}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
