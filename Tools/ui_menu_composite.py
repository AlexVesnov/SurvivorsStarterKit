# -*- coding: utf-8 -*-
"""Композит главного меню: обложка + комикс-панели кнопок с динамическим текстом.

Использование:
    python ui_menu_composite.py <обложка.png> [выход.png]

Кнопки и тексты берутся из словаря LANG ниже. Панели рисуются ПОВЕРХ обложки,
текст — реальный (не запечён в картинку), шрифт заменяемый.
"""
import sys
from PIL import Image, ImageDraw, ImageFont

# ---------------------------------------------------------------- локализация
# Временные шрифты: Comic Sans (есть кириллица). Финальные: Bangers (латиница)
# + Russo One (кириллический фолбэк) — см. состояние-проекта.md, доп. 25.11.
FONTS = [
    r"C:\Windows\Fonts\comicbd.ttf",   # Comic Sans Bold
    r"C:\Windows\Fonts\comic.ttf",     # Comic Sans
    r"C:\Windows\Fonts\impact.ttf",    # Impact (латиница, fallback)
]
FONT_SIZE_RATIO = 0.33  # размер шрифта от высоты кнопки

LANG = {
    "en": ["NEW GAME", "CONTINUE", "UPGRADES", "SURVIVORPEDIA", "SETTINGS", "EXIT"],
    "ru": ["НОВАЯ ИГРА", "ПРОДОЛЖИТЬ", "УЛУЧШЕНИЯ", "СУРВАЙВОПЕДИЯ", "НАСТРОЙКИ", "ВЫХОД"],
}

# ------------------------------------------------------------------ палитра
PANEL_FILL   = (255, 209, 63)    # жёлтый комикс
PANEL_FILL_2 = (255, 120, 40)    # оранжевый акцент
PANEL_FILL_3 = (90, 190, 255)    # голубой
PANEL_TEXT   = (25, 25, 30)
PANEL_BORDER = (20, 20, 24)
DISABLED_FILL = (150, 150, 155)


def load_font(px):
    for path in FONTS:
        try:
            return ImageFont.truetype(path, px)
        except OSError:
            continue
    return ImageFont.load_default()


def draw_panel(draw, x0, y0, x1, y1, fill, border=6, skew=14):
    """Параллелограмм с толстой чернильной обводкой (комикс-стиль)."""
    pts = [(x0 + skew, y0), (x1, y0), (x1 - skew, y1), (x0, y1)]
    draw.polygon(pts, fill=fill, outline=PANEL_BORDER, width=border)
    # тонкая внутренняя обводка для объёма
    inner = border + 3
    pts2 = [(x0 + skew + inner, y0 + inner), (x1 - inner, y0 + inner),
            (x1 - skew - inner, y1 - inner), (x0 + inner, y1 - inner)]
    draw.line(pts2 + [pts2[0]], fill=(255, 255, 255, 0) if False else PANEL_BORDER, width=2)


def fit_text(draw, text, font_path_candidates, max_h, max_w):
    px = int(max_h)
    while px > 8:
        for path in font_path_candidates:
            try:
                f = ImageFont.truetype(path, px)
            except OSError:
                continue
            w = draw.textbbox((0, 0), text, font=f)[2]
            if w <= max_w:
                return f
        px -= 2
    return load_font(10)


def compose(cover_path, out_path, lang="en", disabled=()):
    cover = Image.open(cover_path).convert("RGB")
    W, H = cover.size
    draw = ImageDraw.Draw(cover)

    labels = LANG[lang]
    n = len(labels)

    # зона кнопок — нижняя пятая кадра
    zone_h = int(H * 0.20)
    zone_y0 = H - zone_h
    # полупрозрачная тень-подложка для читаемости
    shade = Image.new("RGBA", (W, zone_h), (10, 10, 16, 110))
    cover.paste(shade, (0, zone_y0), shade)
    draw = ImageDraw.Draw(cover)

    gap = int(W * 0.012)
    side = int(W * 0.03)
    bw = (W - 2 * side - gap * (n - 1)) // n
    bh = int(zone_h * 0.62)
    by = zone_y0 + (zone_h - bh) // 2

    fills = [PANEL_FILL, PANEL_FILL_2, PANEL_FILL, PANEL_FILL_3, PANEL_FILL, PANEL_FILL_2]
    for i, label in enumerate(labels):
        bx = side + i * (bw + gap)
        fill = DISABLED_FILL if i in disabled else fills[i % len(fills)]
        draw_panel(draw, bx, by, bx + bw, by + bh, fill)
        if i in disabled:
            # диагональные штрихи «неактивно»
            for dx in range(-bh, bw, 18):
                draw.line([(bx + dx, by + bh), (bx + dx + bh, by)],
                          fill=(120, 120, 125), width=3)
        font = fit_text(draw, label, FONTS, bh * FONT_SIZE_RATIO, bw * 0.82)
        tb = draw.textbbox((0, 0), label, font=font)
        tw, th = tb[2] - tb[0], tb[3] - tb[1]
        draw.text((bx + (bw - tw) / 2 - tb[0], by + (bh - th) / 2 - tb[1]),
                  label, font=font, fill=PANEL_TEXT)

    cover.save(out_path, quality=92)
    print(out_path)


if __name__ == "__main__":
    cover = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else cover.replace(".png", "_menu.png")
    lang = sys.argv[3] if len(sys.argv) > 3 else "en"
    compose(cover, out, lang=lang)
