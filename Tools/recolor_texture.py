# -*- coding: utf-8 -*-
"""Перекраска запечённой текстуры (HSV) под варианты цвета одной модели.

Сценарий: владелец генерирует модель в Tripo в одном цвете (например,
синий контейнер), агент из неё делает бледно-красный/бледно-зелёный и
т.п. Тонирование материала не подходит: синий альбедо × красный тинт
даёт грязь. Здесь оттенок заменяется, а яркость (V) и структура износа
(модуляция S) сохраняются.

Использование:
    python Tools/recolor_texture.py <вход.png/jpg> <оттенок_градусы> <выход.png>
    # оттенок: 0=красный, 120=зелёный, 240=синий (стандартный HSV)

Несколько вариантов — несколько запусков. Исходный файл не трогает.
"""
import sys
import numpy as np
from PIL import Image


def recolor(src_path, target_hue_deg, dst_path, hue_spread=0.22, sat_gain=1.0):
    img = Image.open(src_path).convert("RGB")
    a = np.asarray(img).astype(np.float32) / 255.0
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx = np.max(a, axis=-1)
    mn = np.min(a, axis=-1)
    diff = mx - mn

    # HSV (векторно, без циклов)
    h = np.zeros_like(mx)
    m = diff > 1e-6
    idx = m & (mx == r)
    h[idx] = ((g[idx] - b[idx]) / diff[idx]) % 6.0
    idx = m & (mx == g)
    h[idx] = (b[idx] - r[idx]) / diff[idx] + 2.0
    idx = m & (mx == b)
    h[idx] = (r[idx] - g[idx]) / diff[idx] + 4.0
    h *= 60.0
    s = np.where(mx > 1e-6, diff / np.maximum(mx, 1e-6), 0.0)
    v = mx

    # базовый оттенок исходника — медиана по насыщенным пикселям
    sat_mask = s > 0.18
    base_hue = np.median(h[sat_mask]) if sat_mask.sum() > 50 else 220.0

    # новый оттенок: цель + часть исходного разброса (пятна/переливы живут),
    # градации яркости (износ, грязь) — через V и S, они не тронуты
    t = target_hue_deg % 360.0
    dh = (h - base_hue + 180.0) % 360.0 - 180.0
    h_new = (t + dh * hue_spread) % 360.0

    # бледность: чуть прижимаем насыщенность, как «выцветшая краска»
    s_new = np.clip(s * sat_gain, 0.0, 1.0)

    c = v * s_new
    x = c * (1.0 - np.abs((h_new / 60.0) % 2.0 - 1.0))
    z = v - c
    seg = (h_new / 60.0).astype(int) % 6
    rr = np.choose(seg, [c, x, 0, 0, x, c])
    gg = np.choose(seg, [x, c, c, x, 0, 0])
    bb = np.choose(seg, [0, 0, x, c, c, x])
    out = np.stack([rr + z, gg + z, bb + z], axis=-1)

    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(dst_path)
    print(f"OK {src_path} (base hue {base_hue:.0f}) -> {dst_path} (hue {t:.0f})")


if __name__ == "__main__":
    if len(sys.argv) != 4:
        print(__doc__)
        sys.exit(2)
    recolor(sys.argv[1], float(sys.argv[2]), sys.argv[3])
