#!/usr/bin/env python3
"""Сводный read-only анализ повторов PERF P0; не запускает игру и не меняет замеры."""

from __future__ import annotations

import argparse
import csv
import json
import math
import re
import statistics
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FIELDS = ("frame_ms", "process_ms", "physics_ms", "draw_calls", "primitives")
SAMPLE_FIELDS = (
    "gold_coins", "omni_lights", "enemies_alive", "nodes", "objects",
    "gpu_particles", "damage_labels", "pool_active", "static_mem_mb", "video_mem_mb",
)


def mean(values):
    return statistics.fmean(values) if values else float("nan")


def slope(xs, ys):
    mx, my = mean(xs), mean(ys)
    denominator = sum((x - mx) ** 2 for x in xs)
    return sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / denominator if denominator else float("nan")


def correlation(xs, ys):
    mx, my = mean(xs), mean(ys)
    xx = sum((x - mx) ** 2 for x in xs)
    yy = sum((y - my) ** 2 for y in ys)
    if not xx or not yy:
        return float("nan")
    return sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / math.sqrt(xx * yy)


def read_csv(path):
    with path.open("r", encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))


def numeric_rows(rows):
    converted = []
    for row in rows:
        values = {}
        for key, value in row.items():
            if key in ("scenario", "pools_by_key"):
                continue
            try:
                values[key] = float(value)
            except (TypeError, ValueError):
                pass
        converted.append(values)
    return converted


def segment(rows, start, end):
    return [row for row in rows if start <= row["elapsed_sec"] < end]


def interpolate(samples, elapsed, field):
    if elapsed <= samples[0]["elapsed_sec"]:
        return samples[0][field]
    for left, right in zip(samples, samples[1:]):
        if elapsed <= right["elapsed_sec"]:
            span = right["elapsed_sec"] - left["elapsed_sec"]
            weight = (elapsed - left["elapsed_sec"]) / span if span else 0.0
            return left[field] + weight * (right[field] - left[field])
    return samples[-1][field]


def select_reports(directory, scenario):
    reports = {}
    pattern = re.compile(rf"PERF_{re.escape(scenario)}_.+_r(\d+)_\d{{4}}-\d{{2}}-\d{{2}}T\d{{2}}-\d{{2}}-\d{{2}}\.json$")
    for path in directory.glob(f"PERF_{scenario}_*.json"):
        match = pattern.match(path.name)
        if match:
            repetition = int(match.group(1))
            reports.setdefault(repetition, []).append(path)
    return [max(paths, key=lambda path: path.name) for _, paths in sorted(reports.items())]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--scenario", default="B04")
    parser.add_argument("--directory", type=Path, default=ROOT / "документы" / "замеры")
    args = parser.parse_args()
    paths = select_reports(args.directory, args.scenario)
    if not paths:
        raise SystemExit("Отчёты не найдены")

    loaded = []
    all_frame_pairs = {field: ([], []) for field in SAMPLE_FIELDS}
    for path in paths:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
        base = str(path)[:-5]
        frames = numeric_rows(read_csv(Path(base + "_frames.csv")))
        samples = numeric_rows(read_csv(Path(base + "_samples.csv")))
        loaded.append((path, data, frames, samples))

    print("FILES")
    for path, data, frames, samples in loaded:
        meta = data["metadata"]
        print(f"{path.name}: frames={len(frames)} samples={len(samples)} "
              f"quality={meta['quality_argument']} resolution={meta['resolution_actual']} "
              f"seed={meta['seed']} difficulty={meta['difficulty']} hero={meta['hero']} "
              f"commit={meta['commit']} dirty={meta['working_tree_dirty']}")

    print("\nRUN SUMMARY")
    print("run | actual_s | frames | fps | frame_avg | p95 | p99 | max | process_avg | physics_avg | draws_avg | prims_avg_M")
    for path, data, frames, samples in loaded:
        ft, pr, ph = data["frame_time_ms"], data["process_time_ms"], data["physics_time_ms"]
        print(f"r{data['metadata']['repetition']} | {data['actual_measure_sec']:.4f} | {data['frames']} | "
              f"{ft['fps']:.3f} | {ft['avg']:.3f} | {ft['p95']:.3f} | {ft['p99']:.3f} | {ft['max']:.3f} | "
              f"{pr['avg']:.3f} | {ph['avg']:.3f} | {data['draw_calls']['avg']:.1f} | "
              f"{data['primitives']['avg'] / 1e6:.3f}")

    fps_values = [data["frame_time_ms"]["fps"] for _, data, _, _ in loaded]
    avg_values = [data["frame_time_ms"]["avg"] for _, data, _, _ in loaded]
    print(f"Aggregate: mean_fps={mean(fps_values):.3f}; mean_frame_ms={mean(avg_values):.3f}; "
          f"fps_range={(max(fps_values) - min(fps_values)) / mean(fps_values) * 100:.2f}%")

    print("\nTIME DYNAMICS: first 40 s -> last 40 s (mean)")
    for path, data, frames, samples in loaded:
        first, last = segment(frames, 0, 40), segment(frames, 80, 120.001)
        values = []
        for field in FIELDS:
            a, b = mean([row[field] for row in first]), mean([row[field] for row in last])
            scale = 1e6 if field == "primitives" else 1
            values.append(f"{field}={a / scale:.2f}->{b / scale:.2f} ({(b / a - 1) * 100:+.1f}%)")
        print(f"r{data['metadata']['repetition']}: " + "; ".join(values))

    print("\nSAMPLE DYNAMICS: first -> last; min..max; least-squares slope/s")
    for path, data, frames, samples in loaded:
        print(f"r{data['metadata']['repetition']}:")
        xs = [row["elapsed_sec"] for row in samples]
        for field in SAMPLE_FIELDS:
            ys = [row[field] for row in samples]
            print(f"  {field}: {ys[0]:.2f}->{ys[-1]:.2f}; {min(ys):.2f}..{max(ys):.2f}; slope={slope(xs, ys):+.4f}")
        coin_deltas = [b["gold_coins"] - a["gold_coins"] for a, b in zip(samples, samples[1:])]
        game_elapsed = samples[-1]["game_time"] - samples[0]["game_time"]
        print(f"  coin_intervals_negative={sum(delta < 0 for delta in coin_deltas)}/{len(coin_deltas)}; "
              f"game_time_delta={game_elapsed:.3f}s; game_time/real_time={game_elapsed / data['actual_measure_sec']:.4f}")
        for row in frames:
            for field in SAMPLE_FIELDS:
                all_frame_pairs[field][0].append(row["frame_ms"])
                all_frame_pairs[field][1].append(interpolate(samples, row["elapsed_sec"], field))

    print("\nPEARSON r(frame_ms, interpolated sample), pooled runs; association only, not causation")
    for field, (xs, ys) in all_frame_pairs.items():
        print(f"  {field}: {correlation(xs, ys):+.4f}")

    print("\nFINAL SNAPSHOTS AND COUNTER RATIOS")
    for path, data, frames, samples in loaded:
        final = data["final_snapshot"]
        ratio = final["separation_candidates"] / final["separation_pairs"] * 100
        print(f"r{data['metadata']['repetition']}: coins={final['gold_coins']}; lights={final['omni_lights']}; "
              f"enemies={final['enemies_alive']}/{final['enemies_total']}; particles={final['gpu_particles']}; "
              f"labels={final['damage_labels']}; pairs={final['separation_pairs']}; "
              f"candidates={final['separation_candidates']} ({ratio:.4f}%); "
              f"pool_active/cached={final['pool_active']}/{final['pool_cached']}; pool_created={final['pool_created']}; "
              f"coins_created/freed={final['coins_created']}/{final['coins_freed']}; "
              f"enemies_spawned/freed={final['enemies_spawned']}/{final['enemies_freed']}")


if __name__ == "__main__":
    main()
