#!/usr/bin/env python3
"""Последовательный запуск живых P0-benchmark прогонов владельца.

Пример из корня репозитория:
    python Tools/run_perf_p0.py --scenario B04 --quality high --repeats 3

Скрипт не анализирует FPS и не объявляет оптимизацию: он только запускает
настоящую main_scene через Tools/bench_p0.gd и сохраняет stdout/stderr рядом
с JSON/TXT/CSV в workspace/документы/замеры.
"""
from __future__ import annotations

import argparse
import datetime as dt
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
WORKSPACE = ROOT.parent
DEFAULT_GODOT = Path(
    r"C:\Users\Alex Vesnov\Apps\Godot\Godot_v4.7.2-stable_mono_win64"
    r"\Godot_v4.7.2-stable_mono_win64_console.exe"
)
DEFAULT_OUTPUT = WORKSPACE / "документы" / "замеры"
SCENARIOS = [f"B{i:02d}" for i in range(12)]


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--scenario", default="B04", type=str.upper,
                        choices=[*SCENARIOS, "ALL"])
    parser.add_argument("--quality", default="high", choices=["low", "medium", "high"])
    parser.add_argument("--repeats", default=3, type=int)
    parser.add_argument("--seed", default=23012, type=int)
    parser.add_argument("--difficulty", default=0, type=int)
    parser.add_argument("--warmup-sec", default=10.0, type=float)
    parser.add_argument("--measure-sec", default=120.0, type=float)
    parser.add_argument("--resolution", default="1920x1080")
    parser.add_argument("--godot", type=Path, default=DEFAULT_GODOT)
    parser.add_argument("--output-dir", type=Path, default=DEFAULT_OUTPUT)
    args = parser.parse_args()
    if args.repeats < 1 or args.warmup_sec < 0 or args.measure_sec <= 0:
        parser.error("repeats >= 1, warmup-sec >= 0 и measure-sec > 0 обязательны")
    try:
        width, height = args.resolution.lower().split("x", 1)
        if int(width) < 320 or int(height) < 240:
            raise ValueError
    except ValueError:
        parser.error("--resolution должен быть вида 1920x1080")
    return args


def run_one(args: argparse.Namespace, scenario: str, repetition: int) -> bool:
    output_dir = args.output_dir.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)
    stamp = dt.datetime.now().strftime("%Y%m%d_%H%M%S")
    log_path = output_dir / (
        f"PERF_{scenario}_{args.quality}_{args.resolution}_seed{args.seed}"
        f"_r{repetition}_console_{stamp}.log"
    )
    command = [
        str(args.godot), "--path", str(ROOT),
        "--script", "res://Tools/bench_p0.gd",
        "--resolution", args.resolution,
        "--",
        f"--scenario={scenario}", f"--seed={args.seed}",
        f"--repetition={repetition}", f"--difficulty={args.difficulty}",
        f"--warmup-sec={args.warmup_sec}", f"--measure-sec={args.measure_sec}",
        f"--quality={args.quality}", f"--resolution={args.resolution}",
        f"--output-dir={output_dir}",
    ]
    print(f"\n=== {scenario}, повторение {repetition}/{args.repeats} ===", flush=True)
    print("Команда:", subprocess.list2cmdline(command), flush=True)
    report_path = None
    script_error = False
    env = dict(os.environ)
    env.setdefault("PYTHONDONTWRITEBYTECODE", "1")
    with log_path.open("w", encoding="utf-8", newline="\n") as log:
        log.write("command=" + subprocess.list2cmdline(command) + "\n")
        log.write("started=" + dt.datetime.now().isoformat(timespec="seconds") + "\n")
        log.flush()
        process = subprocess.Popen(
            command, cwd=ROOT, env=env,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
            text=True, encoding="utf-8", errors="replace", bufsize=1,
        )
        try:
            assert process.stdout is not None
            for line in process.stdout:
                print(line, end="", flush=True)
                log.write(line)
                log.flush()
                if "SCRIPT ERROR:" in line:
                    script_error = True
                if line.startswith("[PERF] report="):
                    report_path = line.strip().split("=", 1)[1]
            return_code = process.wait()
        except KeyboardInterrupt:
            process.terminate()
            try:
                process.wait(timeout=5)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
            log.write("interrupted=KeyboardInterrupt\n")
            raise
        log.write(f"exit_code={return_code}\n")
        log.write(f"report={report_path or 'missing'}\n")
        log.write("finished=" + dt.datetime.now().isoformat(timespec="seconds") + "\n")
    if return_code != 0 or script_error or not report_path:
        print(f"Прогон не принят: exit={return_code}, script_error={script_error}, "
              f"report={report_path or 'missing'}", file=sys.stderr)
        print("Консольный журнал:", log_path, file=sys.stderr)
        return False
    report = Path(report_path)
    if not report.is_file():
        print("Godot сообщил отчёт, но JSON не найден:", report, file=sys.stderr)
        return False
    print("JSON:", report)
    print("Консольный журнал:", log_path)
    return True


def main() -> int:
    args = parse_args()
    if not args.godot.is_file():
        print("Godot не найден:", args.godot, file=sys.stderr)
        print("Передайте путь через --godot.", file=sys.stderr)
        return 2
    scenarios = SCENARIOS if args.scenario == "ALL" else [args.scenario]
    total = len(scenarios) * args.repeats
    completed = 0
    for scenario in scenarios:
        for repetition in range(1, args.repeats + 1):
            if not run_one(args, scenario, repetition):
                print(f"Серия остановлена: выполнено {completed}/{total}.", file=sys.stderr)
                return 1
            completed += 1
    print(f"\nГотово: {completed}/{total}. Отчёты: {args.output_dir.resolve()}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
