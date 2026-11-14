# -*- coding: utf-8 -*-
"""Генерация бесшовных текстур пола арены (блок 1 «Город»), splat-маски и превью.

Бесшовность: value-noise на решётке с wrap-around (индексы по модулю),
поэтому противоположные края текстуры совпадают и тайлинг без швов.

Выход:
  Objects/Textures/Ground/Block1/asphalt_{albedo,normal,roughness}.png
  Objects/Textures/Ground/Block1/pavement_{albedo,normal,roughness}.png
  Objects/Textures/Ground/Block1/grass_{albedo,normal,roughness}.png
  Objects/Textures/Ground/Block1/splat_mask.png        (R=asphalt G=pavement B=grass)
  Objects/Textures/Ground/Block1/preview.jpg          (имитация бленда сверху)
"""
import os
import numpy as np
from PIL import Image, ImageFilter

SIZE = 1024
OUT = os.path.join(os.path.dirname(__file__), "..", "Objects", "Textures", "Ground", "Block1")
os.makedirs(OUT, exist_ok=True)

rng = np.random.default_rng(20261114)


def smoothstep(t):
    return t * t * (3.0 - 2.0 * t)


def value_noise(size, freq, seed_rng):
    """Бесшовный value-noise: решётка freq×freq, билинейная интерполяция с wrap."""
    g = seed_rng.random((freq, freq))
    ys = np.linspace(0, freq, size, endpoint=False).astype(int)
    xs = np.linspace(0, freq, size, endpoint=False).astype(int)
    # доли внутри ячейки
    fy = (np.linspace(0, freq, size, endpoint=False) % 1.0)
    fx = (np.linspace(0, freq, size, endpoint=False) % 1.0)
    ty = smoothstep(fy)[:, None]
    tx = smoothstep(fx)[None, :]

    y0, x0 = ys[:, None], xs[None, :]
    y1, x1 = (y0 + 1) % freq, (x0 + 1) % freq

    v00 = g[y0, x0]
    v01 = g[y0, x1]
    v10 = g[y1, x0]
    v11 = g[y1, x1]

    top = v00 * (1 - tx) + v01 * tx
    bot = v10 * (1 - tx) + v11 * tx
    return (top * (1 - ty) + bot * ty)


def fbm(size, base_freq, octaves, seed_rng):
    total = np.zeros((size, size))
    amp, freq, norm = 1.0, base_freq, 0.0
    for _ in range(octaves):
        total += amp * value_noise(size, freq, seed_rng)
        norm += amp
        amp *= 0.5
        freq = min(freq * 2, size // 2)
    return total / norm


def normal_from_height(h, strength=2.0):
    """Нормали из heightmap через np.roll — бесшовно."""
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    nz = np.ones_like(h)
    length = np.sqrt(dx * dx + dy * dy + nz * nz)
    nx, ny, nz = -dx / length, dy / length, nz / length  # ny перевёрнут для OpenGL/Godot
    img = np.stack([(nx * 0.5 + 0.5), (ny * 0.5 + 0.5), (nz * 0.5 + 0.5)], axis=-1)
    return Image.fromarray((img * 255).astype(np.uint8))


def save(img_array, name):
    path = os.path.join(OUT, name)
    Image.fromarray(np.clip(img_array, 0, 255).astype(np.uint8)).save(path)
    print("saved", name)


# ---------------------------------------------------------------- asphalt
def gen_asphalt():
    base = fbm(SIZE, 8, 5, rng)
    grain = value_noise(SIZE, 512, rng)          # агрегат крупный
    fine = value_noise(SIZE, 1024, rng)          # песчинки
    # крупные ремонтные пятна
    patches = np.clip((fbm(SIZE, 3, 3, rng) - 0.55) * 6, 0, 1)
    # потёртости от колёс: протяжённые полосы
    wear = fbm(SIZE, 6, 3, rng)

    lum = 0.44 + base * 0.13 + grain * 0.06 + fine * 0.05 - patches * 0.07 - wear * 0.09
    albedo = np.stack([lum * 255, lum * 255, (lum * 1.04) * 255], axis=-1)
    save(albedo, "asphalt_albedo.png")

    height = base * 0.6 + grain * 0.25 + fine * 0.15
    normal_from_height(height, strength=1.6).save(os.path.join(OUT, "asphalt_normal.png"))
    print("saved asphalt_normal.png")

    rough = 225 + fine * 25 - patches * 15
    save(np.stack([rough, rough, rough], axis=-1), "asphalt_roughness.png")


# ---------------------------------------------------------------- pavement (плитка)
def gen_pavement():
    cells = 4                                   # 4×4 плитки на тайл 1024 (плитка ~2.5 м при tile 2.5)
    csize = SIZE // cells
    brick = np.zeros((SIZE, SIZE))
    jitter = np.zeros((SIZE, SIZE))
    cj = rng.random((cells, cells))
    for cy in range(cells):
        for cx in range(cells):
            y0, x0 = cy * csize, cx * csize
            brick[y0:y0 + csize, x0:x0 + csize] = 0.92   # тело плитки
            jitter[y0:y0 + csize, x0:x0 + csize] = cj[cy, cx]
    # швы: затемнённые полосы по границам ячеек
    seam = np.ones((SIZE, SIZE))
    w = max(3, csize // 32)
    for k in range(cells):
        seam[k * csize:k * csize + w, :] *= 0.55
        seam[:, k * csize:k * csize + w] *= 0.55
    noise = fbm(SIZE, 16, 4, rng)
    lum = (0.62 + jitter * 0.07 + noise * 0.09) * brick * seam + (1 - brick) * 0.32
    lum = np.clip(lum, 0, 1)
    albedo = np.stack([(lum * 1.02) * 255, lum * 255, (lum * 0.94) * 255], axis=-1)
    save(albedo, "pavement_albedo.png")

    height = brick * seam * (0.7 + noise * 0.3)
    normal_from_height(height, strength=3.0).save(os.path.join(OUT, "pavement_normal.png"))
    print("saved pavement_normal.png")

    rough = 215 + noise * 30
    save(np.stack([rough, rough, rough], axis=-1), "pavement_roughness.png")


# ---------------------------------------------------------------- grass
def gen_grass():
    patches = fbm(SIZE, 4, 4, rng)               # перепады густоты
    blades = value_noise(SIZE, 1024, rng)        # «травинки»
    dry = np.clip((fbm(SIZE, 5, 3, rng) - 0.58) * 5, 0, 1)  # подсохшие участки
    # полосы косьбы — крупные, читаются издалека
    yy = np.arange(SIZE)[:, None] / SIZE
    mow = np.sin(yy * 6.283 * 8) * 0.5 + 0.5     # 8 полос на тайл
    mow = mow * (0.5 + 0.5 * value_noise(SIZE, 2, rng))

    g = 0.42 + patches * 0.24 + blades * 0.11 + mow * 0.07
    r = g * (0.60 + dry * 0.40)
    b = g * 0.50
    albedo = np.stack([r * 255, g * 255, b * 255], axis=-1)
    save(albedo, "grass_albedo.png")

    height = patches * 0.5 + blades * 0.5
    normal_from_height(height, strength=2.2).save(os.path.join(OUT, "grass_normal.png"))
    print("saved grass_normal.png")

    rough = 235 + blades * 20
    save(np.stack([rough, rough, rough], axis=-1), "grass_roughness.png")


# ---------------------------------------------------------------- splat-маска
def gen_mask():
    """R=асфальт (дороги-крест), G=плитка (тротуар по краю + центральная плаза), B=газон (парки в углах)."""
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32) / SIZE  # 0..1
    cx = np.abs(xx - 0.5)
    cy = np.abs(yy - 0.5)

    road_w = 0.13          # полуширина дороги
    road = np.clip((road_w - np.minimum(cx, cy)) * 120, 0, 1)     # крест через центр
    curb = np.clip((np.maximum(cx, cy) - 0.44) * 120, 0, 1)       # тротуар-рамка по краям арены

    dist_c = np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2)
    plaza = np.clip((0.24 - dist_c) * 120, 0, 1)                  # центральная плаза

    # газон: всё, что не дорога и не плитка (углы внутри арены + подтравка у плазы)
    lawns = np.clip((dist_c - 0.20) * 120, 0, 1)

    pavement = np.clip(curb + plaza * 0.9, 0, 1) * (1 - road)

    r = road
    g = pavement
    b = np.clip(lawns, 0, 1) * (1 - road) * (1 - pavement)

    # размытие границ
    img = Image.fromarray((np.stack([r, g, b], axis=-1) * 255).astype(np.uint8))
    img = img.filter(ImageFilter.GaussianBlur(6))

    a = np.asarray(img).astype(np.float32) / 255.0
    total = a.sum(axis=-1, keepdims=True)
    total = np.where(total < 1e-3, 1.0, total)
    a = a / total                                          # R+G+B = 1
    Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(OUT, "splat_mask.png"))
    print("saved splat_mask.png")

    # превью бленда
    a8 = (a * 255).astype(np.uint8)
    aa = np.asarray(Image.fromarray(a8).resize((512, 512), Image.BILINEAR)).astype(np.float32) / 255.0
    out = np.zeros((512, 512, 3), np.float32)
    for i, name in enumerate(["asphalt_albedo.png", "pavement_albedo.png", "grass_albedo.png"]):
        tex = np.asarray(Image.open(os.path.join(OUT, name)).resize((512, 512), Image.BILINEAR)).astype(np.float32)
        out += tex * aa[..., i:i + 1]
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "preview.jpg"), quality=88)
    print("saved preview.jpg")


# ---------------------------------------------------------------- decals (альфа-текстуры)
def gen_decals():
    S = 512
    # люк: тёмный диск с кольцом и решёткой
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    px = img.load()
    cx = cy = S / 2
    R = S * 0.42
    n = value_noise(S, 64, rng)
    for y in range(S):
        for x in range(S):
            d = ((x - cx) ** 2 + (y - cy) ** 2) ** 0.5
            if d < R:
                base = 45 + n[y, x] * 25
                a = 255
                ring = 0.78 * R
                if abs(d - ring) < 5:
                    base -= 25
                # решётка
                if abs(((x + y) % 64) - 32) < 6 and d < ring - 8:
                    base -= 15
                px[x, y] = (int(base), int(base), int(base + 5), a)
    img.save(os.path.join(OUT, "decal_manhole.png"))
    print("saved decal_manhole.png")

    # трещины: случайные полилинии
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    from PIL import ImageDraw
    dr = ImageDraw.Draw(img)
    for _ in range(7):
        x, y = rng.random() * S, rng.random() * S
        ang = rng.random() * 6.283
        pts = [(x, y)]
        for _ in range(24):
            ang += (rng.random() - 0.5) * 1.1
            step = 8 + rng.random() * 14
            x = (x + np.cos(ang) * step) % S
            y = (y + np.sin(ang) * step) % S
            pts.append((x, y))
        dr.line(pts, fill=(25, 25, 28, 235), width=3)
    img = img.filter(ImageFilter.GaussianBlur(1))
    img.save(os.path.join(OUT, "decal_cracks.png"))
    print("saved decal_cracks.png")

    # масляное пятно
    blob = fbm(S, 6, 4, rng)
    alpha = np.clip((blob - 0.52) * 8, 0, 1) * 220
    oil = np.zeros((S, S, 4), np.uint8)
    oil[..., 0] = 18; oil[..., 1] = 16; oil[..., 2] = 22
    oil[..., 3] = alpha.astype(np.uint8)
    Image.fromarray(oil, "RGBA").save(os.path.join(OUT, "decal_oil.png"))
    print("saved decal_oil.png")

    # латок асфальта: рваный тёмный прямоугольник
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    px = img.load()
    n = value_noise(S, 32, rng)
    for y in range(S):
        for x in range(S):
            # рваные края через шум на расстоянии до прямоугольника
            dx = max(abs(x - S / 2) - S * 0.38, 0)
            dy = max(abs(y - S / 2) - S * 0.30, 0)
            dist = (dx ** 2 + dy ** 2) ** 0.5
            edge = n[y, x] * 26
            if dist < edge:
                v = 38 + n[y, x] * 22
                px[x, y] = (int(v), int(v), int(v + 4), 255)
    img.save(os.path.join(OUT, "decal_patch.png"))
    print("saved decal_patch.png")


gen_asphalt()
gen_pavement()
gen_grass()
gen_mask()
gen_decals()
print("OK ->", os.path.abspath(OUT))
