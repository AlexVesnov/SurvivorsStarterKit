# -*- coding: utf-8 -*-
"""Генерация поверхности арены блока 2 «Порт» (терминал).

Компоновка (мир, площадка 120×120 внутри плоскости 130×130),
решение 24.11 (зеркалит структуру блока 1, те же три слоя шейдера),
правка 12.12 (решение владельца): все проезды уже на 30%
(12 м → 8.4 м, 8 м → 5.6 м); главный проезд обрезан с востока
у продольного — восточная ветка упиралась в причал и воду,
перекрёсток стал Т-образным.
Вторая правка 12.12 (решение владельца): проезды ещё на 20%
уже (8.4 м → 6.72 м, 5.6 м → 4.48 м); главный проезд обрезан
с запада у x=−44 (раньше упирался в козловой кран и стену
контейнеров); продольный обрезан с севера на перекрёстке
с главным (раньше упирался в северный причал и катера) —
вторая Т-образная развязка:
  - главный проезд (6.72 м) по оси X от x=−44 до x=+19
    (тупики у крана и у продольного — Т-перекрёсток);
  - продольный проезд (4.48 м) по Z от главного (z≈+2) до юга;
  - поперечный проезд (4.48 м) по Z≈+30 с тупиком на востоке;
  - западная половина — складская: разметка штабельных рядов под
    контейнеры и ящики (белые боксы на бетоне);
  - восточный край — причальная полоса (гравий) и предупреждающие
    полосы жёлтого/тёмного у кромки; сама вода — за пределами арены;
  - южный край — площадка у пакгауза (бетон + потёртости).

Слои splat-маски (те же каналы, что у блока 1, тот же шейдер):
  R = concrete  (мощёные бетонные плиты терминала — «асфальтовый» слот)
  G = asphalt   (проезды — тёмный асфальт, слот «плитки»)
  B = gravel    (причальная полоса/отсыпка — слот «газона»)

Выход (Objects/Textures/Ground/Block2):
  splat_mask.png, overlay.png, preview.jpg, декали,
  текстуры 1024² (albedo/normal/roughness) × 3 поверхности
"""
import os
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

SIZE = 2048
MASK = 2048
PLANE = 130.0
BLOCK = 120.0
SCALE = MASK / PLANE

OUT = os.path.join(os.path.dirname(__file__), "..", "Objects", "Textures", "Ground", "Block2")
os.makedirs(OUT, exist_ok=True)

rng = np.random.default_rng(20261124)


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


# ---------------------------------------------------------------- concrete
def gen_concrete():
    """Мощёный бетон терминала: плиты с деформационными швами, потёртости,
    масляные тени. Светлее городского асфальта, тёплый серый тон."""
    cells = 4                       # 4×4 плиты на тайл (тайл ≈3.25 м → плита ~0.8 м)
    csize = SIZE // cells
    base = fbm(SIZE, 8, 5, rng)
    grain = value_noise(SIZE, 512, rng)
    fine = value_noise(SIZE, 1024, rng)
    micro = value_noise(SIZE, 2048, rng)
    stains = np.clip((fbm(SIZE, 4, 3, rng) - 0.57) * 5, 0, 1)   # тёмные потёртости
    wear = fbm(SIZE, 6, 3, rng)
    tint = fbm(SIZE, 5, 3, rng)
    mottle = (value_noise(SIZE, 96, rng) - 0.5) * 0.07 \
        + (value_noise(SIZE, 48, rng) - 0.5) * 0.04

    # швы между плитами: едва заметная тёмная линия с шумом по краям
    seam = np.ones((SIZE, SIZE))
    w = max(2, csize // 90)
    for k in range(cells):
        seam[k * csize:k * csize + w, :] *= 0.78
        seam[:, k * csize:k * csize + w] *= 0.78
    seam *= 0.85 + 0.15 * value_noise(SIZE, 64, rng)

    lum = (0.565 + base * 0.07 + grain * 0.05 + fine * 0.045 + micro * 0.04
           + mottle - stains * 0.06 - wear * 0.05)
    lum = lum * seam

    # масляные пятна потяжелее городских
    oil = np.clip((fbm(SIZE, 7, 3, rng) - 0.62) * 7, 0, 1)
    lum -= oil * 0.12

    speck = np.clip(value_noise(SIZE, 1024, rng) - 0.90, 0, 1) * 9
    lum += speck * 0.10

    r = lum * (1.02 + (tint - 0.5) * 0.05)
    g = lum
    b = lum * (0.97 - (tint - 0.5) * 0.04)
    albedo = np.stack([r * 255, g * 255, b * 255], axis=-1)
    save(albedo, "asphalt_albedo.png")          # слот R шейдера (asphalt_*)

    height = base * 0.4 + grain * 0.2 + fine * 0.16 + micro * 0.1 + mottle
    height -= (1 - seam) * 0.6
    height -= oil * 0.3
    normal_from_height(height, strength=2.0).save(os.path.join(OUT, "asphalt_normal.png"))
    print("saved asphalt_normal.png")

    rough = 205 + fine * 30 + micro * 18 - stains * 25 - oil * 40 + speck * 10
    save(np.stack([rough, rough, rough], axis=-1), "asphalt_roughness.png")


# ---------------------------------------------------------------- asphalt (проезды)
def crack_layer(size, n, seed_rng, width=2):
    img = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(img)
    for _ in range(n):
        x, y = seed_rng.random() * size, seed_rng.random() * size
        ang = seed_rng.random() * 6.283
        pts = [(x, y)]
        for _ in range(30):
            ang += (seed_rng.random() - 0.5) * 0.9
            step = 12 + seed_rng.random() * 22
            x += np.cos(ang) * step
            y += np.sin(ang) * step
            pts.append((x, y))
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                d.line([(px + ox, py + oy) for px, py in pts],
                       fill=255, width=width)
    img = img.filter(ImageFilter.GaussianBlur(1))
    return np.asarray(img).astype(np.float32) / 255.0


def gen_asphalt():
    """Проезды терминала — тот же рецепт, что городской асфальт (решение
    24.11: единый «дорожный» материал во всех блоках, отличие — разметка)."""
    base = fbm(SIZE, 8, 5, rng)
    grain = value_noise(SIZE, 512, rng)
    fine = value_noise(SIZE, 1024, rng)
    micro = value_noise(SIZE, 2048, rng)
    patches = np.clip((fbm(SIZE, 3, 3, rng) - 0.52) * 7, 0, 1)
    wear = fbm(SIZE, 6, 3, rng)
    tint = fbm(SIZE, 5, 3, rng)
    mottle = (value_noise(SIZE, 96, rng) - 0.5) * 0.10 \
        + (value_noise(SIZE, 48, rng) - 0.5) * 0.06

    lum = (0.395 + base * 0.11 + grain * 0.07 + fine * 0.06 + micro * 0.05
           + mottle - patches * 0.08 - wear * 0.07)
    cracks = crack_layer(SIZE, 30, rng, width=2)
    lum -= cracks * 0.15
    speck = np.clip(value_noise(SIZE, 1024, rng) - 0.90, 0, 1) * 9
    lum += speck * 0.12
    dark_stone = np.clip(value_noise(SIZE, 1024, rng) - 0.90, 0, 1) * 9
    lum -= dark_stone * 0.10

    r = lum * (1.0 + (tint - 0.5) * 0.06)
    g = lum
    b = lum * (1.05 - (tint - 0.5) * 0.05)
    albedo = np.stack([r * 255, g * 255, b * 255], axis=-1)
    save(albedo, "pavement_albedo.png")         # слот G шейдера (pavement_*)

    height = base * 0.5 + grain * 0.22 + fine * 0.17 + micro * 0.11
    height += mottle * 1.2
    height -= cracks * 0.5
    normal_from_height(height, strength=2.4).save(os.path.join(OUT, "pavement_normal.png"))
    print("saved pavement_normal.png")

    rough = 215 + fine * 30 + micro * 18 - patches * 30 - speck * 20 + dark_stone * 10
    save(np.stack([rough, rough, rough], axis=-1), "pavement_roughness.png")


# ---------------------------------------------------------------- gravel (причал)
def gen_gravel():
    """Отсыпка причальной полосы: многослойная каменная крошка.
    Слот B шейдера (grass_*) — те же имена файлов, чтобы материал блока 2
    отличался от блока 1 только папкой текстур."""
    base = fbm(SIZE, 6, 4, rng)
    # камешки: три градации зерна, светлые и тёмные
    s1 = np.clip(value_noise(SIZE, 512, rng) - 0.72, 0, 1) * 3.2
    s2 = np.clip(value_noise(SIZE, 1024, rng) - 0.78, 0, 1) * 3.6
    s3 = np.clip(value_noise(SIZE, 2048, rng) - 0.84, 0, 1) * 4.0
    stones = s1 + s2 + s3
    fine = value_noise(SIZE, 1024, rng)
    tint = fbm(SIZE, 5, 3, rng)
    dust = np.clip((fbm(SIZE, 8, 3, rng) - 0.58) * 5, 0, 1)  # пыль между камнями

    lum = (0.40 + base * 0.10 + stones * 0.16 + fine * 0.05 - dust * 0.10)
    lum = np.clip(lum, 0.1, 1.0)
    r = lum * (1.03 + (tint - 0.5) * 0.07)
    g = lum
    b = lum * (0.94 - (tint - 0.5) * 0.05)
    albedo = np.stack([r * 255, g * 255, b * 255], axis=-1)
    albedo = np.asarray(
        Image.fromarray(albedo.astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)))
    save(albedo, "grass_albedo.png")

    height = base * 0.3 + stones * 0.9 + fine * 0.08
    normal_from_height(height, strength=4.2).save(os.path.join(OUT, "grass_normal.png"))
    print("saved grass_normal.png")

    rough = 235 + stones * 18 - dust * 25
    save(np.stack([rough, rough, rough], axis=-1), "grass_roughness.png")


# ---------------------------------------------------------------- схема терминала
def w2px(v):
    return (v + PLANE / 2) * SCALE


def rect(draw, x0, z0, x1, z1, fill):
    draw.rectangle([w2px(x0), w2px(z0), w2px(x1), w2px(z1)], fill=fill)


def gen_scheme():
    """Возвращает бинарные маски (MASK×MASK float 0/1):
    concrete, asphalt, gravel."""
    # асфальт: проезды + площадка маневрирования у пакгауза (юго-восток)
    # ширины и концы — правки 12.12: все проезды −30% и ещё −20%;
    # главный обрезан с запада у x=−44 (козловой кран) и с востока у
    # продольного (причал); продольный обрезан с севера у главного (катера)
    img = Image.new("L", (MASK, MASK), 0)
    d = ImageDraw.Draw(img)
    rect(d, -44, -3.36, 19, 3.36, 255)    # главный проезд, 6.72 м, тупики x=−44 / x=19
    rect(d, 12.76, 2, 17.24, 60, 255)     # продольный, 4.48 м (x=+15), от главного на юг
    rect(d, -60, 27.76, 35, 32.24, 255)   # поперечный, 4.48 м, тупик x=35
    rect(d, 25, -52, 55, -20, 255)        # площадка погрузки СВ углу
    asphalt = np.asarray(img).astype(np.float32) / 255.0

    # гравий: причальная полоса вдоль восточного края и северного
    # (север/восток — водные границы карты, решение владельца 24.11)
    img2 = Image.new("L", (MASK, MASK), 0)
    d2 = ImageDraw.Draw(img2)
    rect(d2, 44, -60, 60, 60, 255)        # восточная причальная полоса, 16 м
    rect(d2, -60, -60, 60, -44, 255)      # северная причальная полоса, 16 м
    gravel = np.asarray(img2).astype(np.float32) / 255.0

    # бетон — всё остальное (база)
    concrete = np.clip(1.0 - np.maximum(asphalt, gravel), 0, 1)

    # рамка по краю площадки — бетон с тем же контуром, что у блока 1
    img3 = Image.new("L", (MASK, MASK), 0)
    d3 = ImageDraw.Draw(img3)
    d3.rectangle([w2px(-60), w2px(-60), w2px(60), w2px(60)], outline=255,
                 width=int(4 * SCALE))
    frame_band = np.asarray(img3).astype(np.float32) / 255.0
    concrete = np.maximum(concrete, frame_band * (1.0 - np.maximum(asphalt, gravel)))

    return concrete, asphalt, gravel


def gen_mask():
    concrete, asphalt, gravel = gen_scheme()
    r = concrete
    g = np.clip(asphalt - concrete, 0, 1)
    b = np.clip(gravel - np.maximum(r, g), 0, 1)
    # если слои пересеклись — приоритет: асфальт > гравий > бетон
    b = np.clip(gravel - asphalt, 0, 1)
    r = np.clip(1.0 - g - b, 0, 1)

    img = Image.fromarray((np.stack([r, g, b], axis=-1) * 255).astype(np.uint8))
    img = img.filter(ImageFilter.GaussianBlur(1))

    a = np.asarray(img).astype(np.float32) / 255.0
    total = a.sum(axis=-1, keepdims=True)
    total = np.where(total < 1e-3, 1.0, total)
    a = a / total
    Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(OUT, "splat_mask.png"))
    print("saved splat_mask.png")
    return a


# ---------------------------------------------------------------- разметка терминала
def gen_overlay():
    """Разметка порта: жёлтые линии проездов, белые боксы штабельных рядов,
    предупреждающие полосы у причальной кромки, стоп-линии."""
    concrete, asphalt, _ = gen_scheme()
    img = Image.new("RGBA", (MASK, MASK), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    YELLOW = (215, 175, 60, 255)
    WHITE = (230, 228, 220, 255)
    DARK = (35, 35, 38, 255)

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

    # осевая жёлтая на проездах (ветки к причалу и к крану сняты — 12.12)
    dash_h(0, -48, 8.5, YELLOW)
    dash_v(15, 5.5, 58, YELLOW)
    dash_h(30, -58, 33, YELLOW)

    # боксы штабельных мест — СТРОГО под реальные слоты контейнеров
    # (синхронизировано с PROPS в gen_environment_block2.py; при сдвиге
    # контейнеров обновить и здесь — иначе разметка «плывёт»):
    # 20-футовые: центры x −52.75/−46.35, z −43/−11/15 (бокс 2.5×6);
    # 40-футовые: центр x −49.55, z −33/−1/25 (бокс 2.5×12).
    def box(x0, z0, w, l):
        d.rectangle([w2px(x0), w2px(z0), w2px(x0 + w), w2px(z0 + 0.14)], fill=WHITE)
        d.rectangle([w2px(x0), w2px(z0 + l), w2px(x0 + w), w2px(z0 + l + 0.14)], fill=WHITE)
        d.rectangle([w2px(x0), w2px(z0), w2px(x0 + 0.14), w2px(z0 + l)], fill=WHITE)
        d.rectangle([w2px(x0 + w), w2px(z0), w2px(x0 + w + 0.14), w2px(z0 + l)], fill=WHITE)

    for cx in (-52.75, -46.35):
        for cz in (-43, -11, 15):
            box(cx - 1.25, cz - 3.0, 2.5, 6.0)
    for cz in (-33, -1, 25):
        box(-49.55 - 1.25, cz - 6.0, 2.5, 12.0)

    # предупреждающая полоса у причальной кромки (восточная, x≈44):
    # жёлто-тёмные диагонали под 45° — классическая hazard-разметка терминалов
    x0, x1 = 42.8, 44.4
    slope = 1.6                    # сдвиг диагонали на ширину полосы (м)
    period = 3.2
    z = -62.0
    while z < 62.0:
        for k, color in enumerate((YELLOW, DARK)):
            za = z + k * (period / 2)
            pts = [(w2px(x0), w2px(za)), (w2px(x1), w2px(za + slope)),
                   (w2px(x1), w2px(za + slope + period / 2)),
                   (w2px(x0), w2px(za + period / 2))]
            d.polygon(pts, fill=color)
        z += period

    # северная кромка: та же полоса, повёрнутая на 90° (z ≈ -43)
    z0, z1 = -44.4, -42.8
    x = -62.0
    while x < 62.0:
        for k, color in enumerate((YELLOW, DARK)):
            xa = x + k * (period / 2)
            pts = [(w2px(xa), w2px(z0)), (w2px(xa + slope), w2px(z1)),
                   (w2px(xa + slope + period / 2), w2px(z1)),
                   (w2px(xa + period / 2), w2px(z0))]
            d.polygon(pts, fill=color)
        x += period

    # белая кромка у причалов (за предупреждающими полосами)
    d.rectangle([w2px(44.8), w2px(-60), w2px(45.1), w2px(60)], fill=WHITE)
    d.rectangle([w2px(-60), w2px(-45.1), w2px(60), w2px(-44.8)], fill=WHITE)

    # стоп-линия на главном проезде (западная; восточная снята вместе
    # с восточной веткой главного — решение 12.12). Отступ 1.4 м от
    # кромки продольного (11−1.4=9.6 → 12.76−1.4=11.36)
    xc = 11.36
    d.rectangle([w2px(xc - 0.25), w2px(-3.0), w2px(xc + 0.25), w2px(3.0)], fill=WHITE)

    # площадка погрузки СВ: парковочные места погрузчиков (2 ряда × 5 мест)
    for row_z in (-49.5, -41.5):
        for i in range(5):
            x0 = 27 + i * 3.1
            d.rectangle([w2px(x0), w2px(row_z), w2px(x0 + 0.12), w2px(row_z + 5.2)], fill=WHITE)
        d.rectangle([w2px(27), w2px(row_z + 5.2), w2px(27 + 4 * 3.1 + 0.12), w2px(row_z + 5.2 + 0.12)], fill=WHITE)

    # белая кромка у причала (за предупреждающей полосой)
    d.rectangle([w2px(44.8), w2px(-60), w2px(45.1), w2px(60)], fill=WHITE)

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


# ---------------------------------------------------------------- decals (порт)
def gen_decals():
    S = 512
    # масляное пятно (у погрузчиков чаще, чем в городе)
    blob = fbm(S, 6, 4, rng)
    alpha = np.clip((blob - 0.50) * 8, 0, 1) * 230
    oil = np.zeros((S, S, 4), np.uint8)
    oil[..., 0] = 18; oil[..., 1] = 16; oil[..., 2] = 22
    oil[..., 3] = alpha.astype(np.uint8)
    Image.fromarray(oil, "RGBA").save(os.path.join(OUT, "decal_oil.png"))
    print("saved decal_oil.png")

    # потёртости шин: две параллельные тёмные полосы с шумным краем
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    px = img.load()
    n = value_noise(S, 48, rng)
    for y in range(S):
        for x in range(S):
            band1 = abs(y - S * 0.38) < 14 + n[y, x] * 10
            band2 = abs(y - S * 0.62) < 14 + n[y, x] * 10
            if band1 or band2:
                v = 42 + n[y, x] * 20
                px[x, y] = (int(v), int(v), int(v + 4), 150)
    img = img.filter(ImageFilter.GaussianBlur(2))
    img.save(os.path.join(OUT, "decal_tiretracks.png"))
    print("saved decal_tiretracks.png")


gen_concrete()
gen_asphalt()
gen_gravel()
mask_a = gen_mask()
gen_overlay()
gen_preview(mask_a)
gen_decals()
print("OK ->", os.path.abspath(OUT))
