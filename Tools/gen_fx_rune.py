#!/usr/bin/env python3
"""Процедурная руна призыва (fx_rune) — ВРЕМЕННАЯ заглушка.

Ночью 09→10.12.2026 Kaspersky стал рвать TLS-соединения длиннее ~32 с,
generate_image на шлюзе не укладывается — SDK-генерация недоступна.
Руна — чисто геометрический объект, поэтому рисуем её кодом: кольца,
радиальные засечки, кольцо «рун» (штриховые кластеры) и центральный сигил.
Белое на прозрачном, тонируется AlbedoColor как остальные FX-спрайты.
Как только генератор отпустит — заменим на AI-версию (тот же путь файла).
"""
import math
import random

from PIL import Image, ImageDraw, ImageFilter

random.seed(20261210)

S = 1024
C = S // 2
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
dr = ImageDraw.Draw(img)


def ring(cx, cy, r, w, a=255):
    dr.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(255, 255, 255, a), width=w)


def ticks(cx, cy, r0, r1, n, w, a=255, phase=0.0):
    for i in range(n):
        ang = phase + 2 * math.pi * i / n
        x0, y0 = cx + r0 * math.cos(ang), cy + r0 * math.sin(ang)
        x1, y1 = cx + r1 * math.cos(ang), cy + r1 * math.sin(ang)
        dr.line([x0, y0, x1, y1], fill=(255, 255, 255, a), width=w)


def rune(cx, cy, r, ang, size):
    """«Руна» — 2–4 штриха в локальном квадрате, повёрнутом на ang."""
    x, y = cx + r * math.cos(ang), cy + r * math.sin(ang)
    ca, sa = math.cos(ang + math.pi / 2), math.sin(ang + math.pi / 2)

    def pt(dx, dy):
        return (x + dx * ca - dy * sa, y + dx * sa + dy * ca)

    strokes = random.randint(2, 4)
    for _ in range(strokes):
        dx0, dy0 = random.uniform(-size, size), random.uniform(-size, size)
        dx1, dy1 = random.uniform(-size, size), random.uniform(-size, size)
        dr.line([pt(dx0, dy0), pt(dx1, dy1)], fill=(255, 255, 255, 235), width=6)


# Главные кольца
ring(C, C, 470, 10)
ring(C, C, 452, 3, a=200)
ring(C, C, 360, 6)
ring(C, C, 300, 3, a=180)

# Засечки: наружные (36) и внутренние (12)
ticks(C, C, 452, 490, 36, 4)
ticks(C, C, 300, 340, 12, 5, phase=math.pi / 12)

# Кольцо рун между 360 и 452 — 16 символов
for i in range(16):
    rune(C, C, 405, 2 * math.pi * i / 16 + math.pi / 16, 26)

# Треугольники-сигилы во внутреннем кольце: повороты 0/60/120° дают
# гексаграмму («звезду»), а не три наложенных треугольника (баг первой
# версии: шаг 120° у равностороннего треугольника его же и выдаёт).
for k in range(3):
    rot = math.pi * k / 3
    pts = []
    for j in range(3):
        ang = rot + 2 * math.pi * j / 3
        pts.append((C + 255 * math.cos(ang), C + 255 * math.sin(ang)))
    dr.polygon(pts, outline=(255, 255, 255, 190))

# Центральный сигил: ромб + точка
d = 60
dr.polygon([(C, C - d), (C + d, C), (C, C + d), (C - d, C)],
           outline=(255, 255, 255, 220))
ring(C, C, 14, 6)

# Мягкое свечение: размытая копия под резким слоем
glow = img.filter(ImageFilter.GaussianBlur(6))
base = Image.new("RGBA", (S, S), (0, 0, 0, 0))
base.alpha_composite(glow)
base.alpha_composite(img)

out = r"C:\Users\Alex Vesnov\Documents\Kimi\Workspaces\Superhero survivors\SurvivorsStarterKit\Objects\Textures\Fx\fx_rune.png"
base.save(out)
print("saved:", out)
