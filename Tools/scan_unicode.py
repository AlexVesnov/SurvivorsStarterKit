from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SKIP_DIRS = {".git", ".godot", "bin", "obj", "node_modules"}
TEXT_SUFFIXES = {
    ".cs", ".gd", ".tscn", ".tres", ".godot", ".cfg", ".ini", ".json",
    ".xml", ".txt", ".md", ".csv", ".py", ".html", ".css", ".js", ".ts",
    ".shader", ".gdshader", ".import", ".po", ".pot", ".translation",
}


def iter_files():
    for path in ROOT.rglob("*"):
        if not path.is_file() or any(part in SKIP_DIRS for part in path.relative_to(ROOT).parts):
            continue
        if path.suffix.lower() in TEXT_SUFFIXES or path.name in {"project.godot"}:
            yield path


def first_bad_utf8(data: bytes):
    try:
        data.decode("utf-8")
        return None
    except UnicodeDecodeError as exc:
        return exc


def unpaired_surrogates(text: str):
    for index, char in enumerate(text):
        code = ord(char)
        if 0xD800 <= code <= 0xDBFF:
            if index + 1 >= len(text) or not 0xDC00 <= ord(text[index + 1]) <= 0xDFFF:
                yield index, code
        elif 0xDC00 <= code <= 0xDFFF:
            if index == 0 or not 0xD800 <= ord(text[index - 1]) <= 0xDBFF:
                yield index, code


def main() -> int:
    problems = 0
    for path in iter_files():
        data = path.read_bytes()
        relative = path.relative_to(ROOT)
        error = first_bad_utf8(data)
        if error is not None:
            problems += 1
            line = data.count(b"\n", 0, error.start) + 1
            print(f"UTF8\t{relative}\tline={line}\toffset={error.start}\tbytes={data[error.start:error.end].hex()}\t{error.reason}")
            continue
        text = data.decode("utf-8")
        for offset, code in unpaired_surrogates(text):
            problems += 1
            line = text.count("\n", 0, offset) + 1
            print(f"SURROGATE\t{relative}\tline={line}\toffset={offset}\tU+{code:04X}")
        for offset, char in enumerate(text):
            if ord(char) > 0xFFFF:
                line = text.count("\n", 0, offset) + 1
                print(f"NONBMP\t{relative}\tline={line}\tU+{ord(char):05X}\t{char!r}")
    print(f"Scanned text files; problems={problems}")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
