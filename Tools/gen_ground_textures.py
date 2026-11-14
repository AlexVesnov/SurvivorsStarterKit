# -*- coding: utf-8 -*-
"""Генерация поверхности арены блока 1 «Квартал».

Компоновка (мир, квартал 120×120 внутри плоскости 130×130):
  - главная улица (12 м) по оси X через центр;
  - второстепенная (8 м) по Z, смещена на x=+15;
  - переулок (6 м) по Z≈+30 с тупиком на востоке;
  - парковка северо-восточный угол;
  - две плазы (центральная севернее главной, вторая у переулка);
  - тротуары 3 м вдоль дорог, рамка по краю квартала, парк на северо-западе.

Выход:
  splat_mask.png    2048²  R=асфальт G=плитка B=газон (границы, размытие 1 px)
  overlay.png       2048²  разметка + бордюрная кромка (альфа)
  preview.jpg       имитация бленда сверху
  текстуры пола 1024² (albedo/normal/roughness) × 3 поверхностей
"""
import os
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

SIZE = 1024          # текстуры пола
MASK = 2048          # маска и оверлей
PLANE = 130.0        # плоскость, м
BLOCK = 120.0        # квартал, м
SCALE = MASK / PLANE  # px на метр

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
    fy = (np.linspace(0, freq, size, endpoint=False) % 1.0)
    fx = (np.linspace(0, freq, size, endpoint=False) % 1.0)
    ty = smoothstep(fy)[:, None]
    tx = smoothstep(fx)[None, :]
    y0, x0 = ys[:, None], xs[None, :]
    y1, x1 = (y0 + 1) % freq, (x0 + 1) % freq
    v00, v01 = g[y0, x0], g[y0, x1]
    v10, v11 = g[y1, x0], g[y1, x1]
    top = v00 * (1 - tx) + v01 * tx
    bot = v10 * (1 - tx) + v11 * tx
    return top * (1 - ty) + bot * ty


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
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    nz = np.ones_like(h)
    length = np.sqrt(dx * dx + dy * dy + nz * nz)
    nx, ny, nz = -dx / length, dy / length, nz / length
    img = np.stack([(nx * 0.5 + 0.5), (ny * 0.5 + 0.5), (nz * 0.5 + 0.5)], axis=-1)
    return Image.fromarray((img * 255).astype(np.uint8))


def save(img_array, name):
    path = os.path.join(OUT, name)
    Image.fromarray(np.clip(img_array, 0, 255).astype(np.uint8)).save(path)
    print("saved", name)


# ---------------------------------------------------------------- asphalt
def gen_asphalt():
    base = fbm(SIZE, 8, 5, rng)
    grain = value_noise(SIZE, 512, rng)
    fine = value_noise(SIZE, 1024, rng)
    patches = np.clip((fbm(SIZE, 3, 3, rng) - 0.55) * 6, 0, 1)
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
    cells = 4
    csize = SIZE // cells
    brick = np.zeros((SIZE, SIZE))
    jitter = np.zeros((SIZE, SIZE))
    cj = rng.random((cells, cells))
    for cy in range(cells):
        for cx in range(cells):
            y0, x0 = cy * csize, cx * csize
            brick[y0:y0 + csize, x0:x0 + csize] = 0.92
            jitter[y0:y0 + csize, x0:x0 + csize] = cj[cy, cx]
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
    patches = fbm(SIZE, 4, 4, rng)
    blades = value_noise(SIZE, 1024, rng)
    dry = np.clip((fbm(SIZE, 5, 3, rng) - 0.58) * 5, 0, 1)
    yy = np.arange(SIZE)[:, None] / SIZE
    mow = np.sin(yy * 6.283 * 8) * 0.5 + 0.5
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


# ---------------------------------------------------------------- схема квартала
def w2px(v):
    """Мир (м) → px на маске (плоскость 130, центр 0)."""
    return (v + PLANE / 2) * SCALE


def odd(v):
    """Округление к нечётному (PIL MaxFilter требует 2k+1)."""
    n = max(1, int(v))
    return n if n % 2 == 1 else n + 1


def rect(draw, x0, z0, x1, z1, fill):
    draw.rectangle([w2px(x0), w2px(z0), w2px(x1), w2px(z1)], fill=fill)


def gen_scheme():
    """Возвращает бинарные маски (MASK×MASK float 0/1): road, sidewalk, parking.

    Вся геометрия — прямые прямоугольники/окружности, без морфологических
    фильтров (MaxFilter на 2048² с большим ядром работает минутами).
    """
    img = Image.new("L", (MASK, MASK), 0)
    d = ImageDraw.Draw(img)

    # дороги
    rect(d, -60, -6, 60, 6, 255)          # главная, 12 м
    rect(d, 11, -60, 19, 60, 255)         # второстепенная, 8 м (x=+15)
    rect(d, -60, 27, 35, 33, 255)         # переулок, 6 м, тупик x=35
    road = np.asarray(img).astype(np.float32) / 255.0

    # парковка — тоже асфальт, разметка отдельно
    img2 = Image.new("L", (MASK, MASK), 0)
    d2 = ImageDraw.Draw(img2)
    rect(d2, 25, -52, 55, -20, 255)
    parking = np.asarray(img2).astype(np.float32) / 255.0

    asphalt = np.maximum(road, parking)

    # тротуары: дороги/парковка, расширенные на 3 м, минус сам асфальт.
    # Пересекающиеся прямоугольники корректно закрывают углы перекрёстков.
    img3 = Image.new("L", (MASK, MASK), 0)
    d3 = ImageDraw.Draw(img3)
    rect(d3, -60, -9, 60, 9, 255)          # главная + тротуар
    rect(d3, 8, -60, 22, 60, 255)          # второстепенная + тротуар
    rect(d3, -60, 24, 35, 36, 255)         # переулок + тротуар
    rect(d3, 22, -55, 58, -17, 255)        # парковка + тротуар
    grown = np.asarray(img3).astype(np.float32) / 255.0
    sidewalk = np.clip(grown - asphalt, 0, 1)

    # рамка по краю квартала (4 м): контур квадрата 120×120
    img4 = Image.new("L", (MASK, MASK), 0)
    d4 = ImageDraw.Draw(img4)
    d4.rectangle([w2px(-60), w2px(-60), w2px(60), w2px(60)], outline=255,
                 width=int(4 * SCALE))
    frame_band = np.asarray(img4).astype(np.float32) / 255.0
    sidewalk = np.maximum(sidewalk, frame_band)

    # плазы
    plaza_img = Image.new("L", (MASK, MASK), 0)
    dp = ImageDraw.Draw(plaza_img)
    dp.ellipse([w2px(-10 - 13), w2px(-18 - 13), w2px(-10 + 13), w2px(-18 + 13)], fill=255)
    dp.ellipse([w2px(-30 - 9), w2px(30 - 9), w2px(-30 + 9), w2px(30 + 9)], fill=255)
    plaza = np.asarray(plaza_img).astype(np.float32) / 255.0
    sidewalk = np.maximum(sidewalk, plaza)

    # пешеходные дорожки в парке (северо-запад)
    path_img = Image.new("L", (MASK, MASK), 0)
    dpa = ImageDraw.Draw(path_img)
    pts1 = [(-58, -8), (-45, -20), (-40, -35), (-30, -50), (-15, -58)]
    pts2 = [(-58, -35), (-45, -38), (-35, -45)]
    w_path = 3.0
    for pts in (pts1, pts2):
        dpa.line([(w2px(x), w2px(z)) for x, z in pts], fill=255,
                 width=int(w_path * SCALE), joint="curve")
    paths = np.asarray(path_img).astype(np.float32) / 255.0
    sidewalk = np.maximum(sidewalk, paths)

    return asphalt, sidewalk, parking


def gen_mask():
    asphalt, sidewalk, _ = gen_scheme()

    r = asphalt
    g = np.clip(sidewalk - asphalt, 0, 1)
    b = np.clip(1.0 - r - g, 0, 1)

    img = Image.fromarray((np.stack([r, g, b], axis=-1) * 255).astype(np.uint8))
    img = img.filter(ImageFilter.GaussianBlur(1))      # чёткие границы, мягкий стык

    a = np.asarray(img).astype(np.float32) / 255.0
    total = a.sum(axis=-1, keepdims=True)
    total = np.where(total < 1e-3, 1.0, total)
    a = a / total
    Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(OUT, "splat_mask.png"))
    print("saved splat_mask.png")
    return a


def gen_overlay():
    """Разметка (белая/жёлтая) + бордюрная кромка по краю асфальта."""
    asphalt, _, parking = gen_scheme()
    img = Image.new("RGBA", (MASK, MASK), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # бордюрная кромка: контур дорог и парковки толщиной ~0.6 м, светло-серый;
    # на перекрёстках контур закрыт асфальтом — бордюр естественно прерывается
    ring_img = Image.new("L", (MASK, MASK), 0)
    dr = ImageDraw.Draw(ring_img)
    w_b = max(3, int(0.6 * SCALE))
    for x0, z0, x1, z1 in [(-60, -6, 60, 6), (11, -60, 19, 60),
                           (-60, 27, 35, 33), (25, -52, 55, -20)]:
        dr.rectangle([w2px(x0), w2px(z0), w2px(x1), w2px(z1)], outline=255, width=w_b)
    ring = np.asarray(ring_img).astype(np.float32) / 255.0
    ring_img = Image.fromarray((np.clip(ring, 0, 1) * 255).astype(np.uint8))
    band = Image.new("RGBA", (MASK, MASK), (200, 200, 205, 255))
    img.paste(band, (0, 0), ring_img)
    d = ImageDraw.Draw(img)

    WHITE = (230, 228, 220, 255)
    YELLOW = (215, 175, 60, 255)

    # осевая пунктирная на главной (x от -58 до 58, пропуск перекрёстка)
    def dash_h(z, x0, x1, color, dash=3.0, gap=2.0, width=0.18):
        x = x0
        while x < x1:
            xa, xb = x, min(x + dash, x1)
            d.rectangle([w2px(xa), w2px(z - width), w2px(xb), w2px(z + width)], fill=color)
            x += dash + gap

    def dash_v(x, z0, z1, color, dash=3.0, gap=2.0, width=0.18):
        z = z0
        while z < z1:
            za, zb = z, min(z + dash, z1)
            d.rectangle([w2px(x - width), w2px(za), w2px(x + width), w2px(zb)], fill=color)
            z += dash + gap

    dash_h(0, -58, 8.5, YELLOW)          # главная, западная часть
    dash_h(0, 21.5, 58, YELLOW)          # главная, восточная часть
    dash_v(15, -58, 51.5, WHITE)         # второстепенная
    dash_v(15, 68.5, 58, WHITE)
    dash_h(30, -58, 33, WHITE)           # переулок

    # зебры у перекрёстка (через главную, по обе стороны второстепенной)
    for xc in (8.8, 20.2):
        z = -5.2
        while z < 5.2:
            d.rectangle([w2px(xc - 0.35), w2px(z), w2px(xc + 0.35), w2px(z + 0.55)], fill=WHITE)
            z += 1.15

    # стоп-линии на главной перед перекрёстком
    for xc in (9.6, 19.4):
        d.rectangle([w2px(xc - 0.25), w2px(-5.6), w2px(xc + 0.25), w2px(5.6)], fill=WHITE)

    # парковочные боксы: две колонны по длинной стороне
    for row_z in (-49.5, -41.5):
        for i in range(9):
            x0 = 27 + i * 3.1
            d.rectangle([w2px(x0), w2px(row_z), w2px(x0 + 0.12), w2px(row_z + 5.2)], fill=WHITE)
        d.rectangle([w2px(27), w2px(row_z + 5.2), w2px(27 + 8 * 3.1 + 0.12), w2px(row_z + 5.2 + 0.12)], fill=WHITE)

    img.save(os.path.join(OUT, "overlay.png"))
    print("saved overlay.png")


def gen_preview(mask_a):
    a8 = (mask_a * 255).astype(np.uint8)
    aa = np.asarray(Image.fromarray(a8).resize((768, 768), Image.BILINEAR)).astype(np.float32) / 255.0
    out = np.zeros((768, 768, 3), np.float32)
    for i, name in enumerate(["asphalt_albedo.png", "pavement_albedo.png", "grass_albedo.png"]):
        tex = np.asarray(Image.open(os.path.join(OUT, name)).resize((768, 768), Image.BILINEAR)).astype(np.float32)
        out += tex * aa[..., i:i + 1]
    over = np.asarray(Image.open(os.path.join(OUT, "overlay.png")).resize((768, 768), Image.BILINEAR)).astype(np.float32)
    alpha = (over[..., 3:4] / 255.0)
    out = out * (1 - alpha) + over[..., :3] * alpha
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "preview.jpg"), quality=88)
    print("saved preview.jpg")


# ---------------------------------------------------------------- decals (альфа-текстуры)
def gen_decals():
    S = 512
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
                ring = 0.78 * R
                if abs(d - ring) < 5:
                    base -= 25
                if abs(((x + y) % 64) - 32) < 6 and d < ring - 8:
                    base -= 15
                px[x, y] = (int(base), int(base), int(base + 5), 255)
    img.save(os.path.join(OUT, "decal_manhole.png"))
    print("saved decal_manhole.png")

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

    blob = fbm(S, 6, 4, rng)
    alpha = np.clip((blob - 0.52) * 8, 0, 1) * 220
    oil = np.zeros((S, S, 4), np.uint8)
    oil[..., 0] = 18; oil[..., 1] = 16; oil[..., 2] = 22
    oil[..., 3] = alpha.astype(np.uint8)
    Image.fromarray(oil, "RGBA").save(os.path.join(OUT, "decal_oil.png"))
    print("saved decal_oil.png")

    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    px = img.load()
    n = value_noise(S, 32, rng)
    for y in range(S):
        for x in range(S):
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
mask_a = gen_mask()
gen_overlay()
gen_preview(mask_a)
gen_decals()
print("OK ->", os.path.abspath(OUT))
