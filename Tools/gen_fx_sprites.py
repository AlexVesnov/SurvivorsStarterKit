"""FX-2 (06.12): генерация спрайтов для боевых эффектов.

Процедурные RGBA-спрайты (белые — тонировка цветом в материале Godot):
  fx_glow    — мягкий радиальный глоу (ядра вспышек, искры, головы трассеров)
  fx_spark   — вытянутая искра-штрих (разлетающиеся осколки взрывов)
  fx_smoke   — шумный дымный клубок (альфа-бленд, поднимается после взрыва)
  fx_flame   — язык пламени (каплевидный, яркое основание)
  fx_star    — четырёхлучевая звезда (дульный огонь, блики)
  fx_ring    — кольцо с мягкими краями (шоквейвы, ударные волны)
  fx_fireball— мотыльчатое ядро взрыва

Запуск из SurvivorsStarterKit/: python Tools/gen_fx_sprites.py
Пишет в Objects/Textures/Fx/. Импорт (VRAM Compressed) — отдельным шагом:
headless-редактор, затем правка .import (см. память, этап B).
"""
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Objects", "Textures", "Fx")
os.makedirs(OUT, exist_ok=True)


def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(np.float64)
    return (x / (w - 1)) * 2 - 1, (y / (h - 1)) * 2 - 1  # -1..1, y вниз


def save(name, alpha):
    alpha = np.clip(alpha, 0.0, 1.0)
    h, w = alpha.shape
    rgba = np.ones((h, w, 4), dtype=np.uint8) * 255
    rgba[..., 3] = (alpha * 255).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(OUT, name))
    print("ok", name, f"{w}x{h}")


def blur_noise(w, h, sigma_px):
    n = (np.random.default_rng(7).random((h, w)) * 255).astype(np.uint8)
    return np.asarray(
        Image.fromarray(n).filter(
            __import__("PIL.ImageFilter", fromlist=["GaussianBlur"]).GaussianBlur(sigma_px)
        ),
        dtype=np.float64,
    ) / 255.0


def glow():
    w = h = 256
    x, y = grid(w, h)
    r = np.sqrt(x * x + y * y)
    core = np.exp(-r * r * 7.0)          # горячее ядро
    halo = np.clip(1.0 - r, 0, 1) ** 2.2  # широкий мягкий ореол
    save("fx_glow.png", core * 0.95 + halo * 0.5)


def spark():
    w, h = 128, 256
    x, y = grid(w, h)
    a = np.exp(-((x / 0.10) ** 2) - ((y / 0.46) ** 2))
    save("fx_spark.png", a)


def smoke():
    w = h = 256
    x, y = grid(w, h)
    r = np.sqrt(x * x + y * y)
    noise = blur_noise(w, h, 18)
    noise = 0.55 + 0.45 * noise                     # контраст кляксы
    mask = np.clip(1.0 - r, 0, 1) ** 1.4            # мягкая круглая форма
    save("fx_smoke.png", noise * mask * 0.85)


def flame():
    w, h = 128, 256
    x, y = grid(w, h)
    v = 1.0 - (y + 1) / 2.0                          # 1 у основания (низ)
    width = np.sin(np.clip(v, 0, 1) * np.pi) ** 0.65 * 0.55 + 0.02
    body = np.exp(-((x / width) ** 2))
    heat = v ** 1.3                                  # ярче у основания
    flicker = 0.75 + 0.25 * blur_noise(w, h, 6)
    save("fx_flame.png", body * heat * flicker)


def star():
    w = h = 256
    x, y = grid(w, h)
    r = np.sqrt(x * x + y * y)
    theta = np.arctan2(y, x)
    rays = np.abs(np.cos(2 * theta)) ** 12           # 4 луча
    fall = np.clip(1.0 - r, 0, 1) ** 1.2             # clip ДО степени: r>1 иначе NaN
    a = np.clip(rays * fall, 0, 1) * 1.1
    a += np.exp(-r * r * 22.0)                       # яркое ядро
    save("fx_star.png", a)


def ring():
    w = h = 256
    x, y = grid(w, h)
    r = np.sqrt(x * x + y * y)
    up = np.clip((r - 0.78) / 0.06, 0, 1)
    down = np.clip((1.0 - r) / 0.05, 0, 1)
    save("fx_ring.png", up * down * 0.95)


def fireball():
    w = h = 256
    x, y = grid(w, h)
    r = np.sqrt(x * x + y * y)
    base = np.clip(1.0 - r, 0, 1) ** 1.5
    noise = 0.55 + 0.55 * blur_noise(w, h, 10)
    core = np.exp(-r * r * 9.0)
    save("fx_fireball.png", np.clip(base * noise + core * 0.6, 0, 1))


if __name__ == "__main__":
    glow()
    spark()
    smoke()
    flame()
    star()
    ring()
    fireball()
