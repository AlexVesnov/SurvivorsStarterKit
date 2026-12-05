# -*- coding: utf-8 -*-
"""Мокапы v3: магазин (схема реализации), HUD в бою, экран итогов забега.

Магазин по схеме владельца 25.11: ряд экипировки (5 ячеек) → 4 карточки
оружия на продажу → витрина из 5 карточек (слот 1 — карточка уровня
экипированного оружия с повышенным шансом 75 %, далее предметы).
"""
from ui_screens_mockups import *  # panel, ctext, fit_font, wrap, шрифты, ROOT...
from ui_screens_mockups import spec_icon  # не нужен, но безопасно
from shop_screen import item_glyph
from PIL import Image, ImageDraw
import os

REFS = os.path.join(ROOT, "refs")


# ----------------------------------------------------------------- магазин v3
def shop_v3(lang="ru"):
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    title = "МАГАЗИН" if lang == "ru" else "SHOP"
    eq_lab = "ЭКИПИРОВКА" if lang == "ru" else "EQUIPMENT"
    sale_lab = "ОРУЖИЕ НА ПРОДАЖУ" if lang == "ru" else "WEAPONS FOR SALE"
    show_lab = "ВИТРИНА" if lang == "ru" else "SHOWCASE"
    reroll = "РЕРОЛЛ" if lang == "ru" else "REROLL"
    nxt = "ДАЛЕЕ ▶" if lang == "ru" else "NEXT ▶"
    gold = 247

    panel(draw, (W // 2 - 260, 20, W // 2 + 260, 102), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 32, title, font(50))
    panel(draw, (1620, 26, 1880, 100), ORANGE, border=6, skew=16)
    draw.ellipse([1642, 46, 1674, 78], fill=YELLOW, outline=INK, width=4)
    draw.text((1688, 42), str(gold), font=font(38), fill=INK)
    draw.text((1772, 52), "з." if lang == "ru" else "G", font=font(24), fill=INK)
    # кнопки верхнего ряда (характеристики / мои предметы — оверлеи из v2)
    panel(draw, (40, 26, 320, 100), BLUE, border=6, skew=16)
    lab = "ХАРАКТЕРИСТИКИ" if lang == "ru" else "CHARACTER STATS"
    ctext(draw, 180, 48, lab, fit_font(draw, lab, 250, 28))

    # --- ряд 1: экипировка (компактные полные карточки)
    draw.text((70, 118), eq_lab, font=font(26), fill=YELLOW)
    slots = [("РУКА 1", "grom"), ("РУКА 2", None), ("ПЛЕЧО 1", "lock3"),
             ("ПЛЕЧО 2", "lock3"), ("СПИНА", "lock5")]
    sw, sh, sgap = 330, 380, 24
    grom = os.path.join(ROOT, "grom_cutout.png")
    empty = "ПУСТО" if lang == "ru" else "EMPTY"
    locked_t = "С {n} УР." if lang == "ru" else "AT LVL {n}"
    for i, (sl_name, content) in enumerate(slots):
        x = 60 + i * (sw + sgap)
        y = 150
        panel(draw, (x, y, x + sw, y + sh), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + sw - 7, y + sh - 7], outline=GRAY, width=5)
        ctext(draw, x + sw // 2, y + 12, sl_name, font(22))
        if content and content.startswith("lock"):
            ctext(draw, x + sw // 2, y + sh // 2 - 20, locked_t.format(n=content[4:]),
                  font(22), fill=(120, 118, 110))
        elif content is None:
            ctext(draw, x + sw // 2, y + sh // 2 - 20, empty, font(24), fill=(120, 118, 110))
        else:
            a = Image.open(grom).convert("RGB")
            s = min((sw - 140) / a.width, 106 / a.height)
            a = a.resize((int(a.width * s), int(a.height * s)))
            img.paste(a, (x + (sw - a.width) // 2, y + 40))
            ctext(draw, x + sw // 2, y + 154, "ГРОМ", font(26))
            ctext(draw, x + sw // 2, y + 190, "Огнестрел · пистолет", font(16), fill=(90, 88, 80))
            for r_i, (k, v) in enumerate([("УРОН", "12"), ("КУЛДАУН", "0.8 с"),
                                          ("ДАЛЬНОСТЬ", "12 м"), ("КРИТ", "5 %")]):
                yy = y + 216 + r_i * 22
                draw.text((x + 30, yy), k, font=font(16), fill=(70, 68, 62))
                b = draw.textbbox((0, 0), v, font=font(16))
                draw.text((x + sw - 32 - (b[2] - b[0]), yy), v, font=font(16), fill=INK)
            for lv in range(20):
                seg = (sw - 84) // 10
                lx = x + 36 + (lv % 10) * seg
                ly = y + 312 + (lv // 10) * 12
                c = YELLOW if lv < 1 else (210, 206, 192)
                draw.rectangle([lx, ly, lx + seg - 4, ly + 7], fill=c, outline=INK, width=1)
            panel(draw, (x + 14, y + sh - 36, x + 208, y + sh - 8), ORANGE, border=4, skew=8)
            t = "ГРЕЙД 5 — 100 з." if lang == "ru" else "GRADE 5 — 100 G"
            ctext(draw, x + 111, y + sh - 33, t, fit_font(draw, t, 180, 18))
            panel(draw, (x + 216, y + sh - 36, x + sw - 14, y + sh - 8), GRAY, border=4, skew=8)
            t2 = "ПРОДАТЬ" if lang == "ru" else "SELL"
            ctext(draw, x + (216 + sw - 14) // 2, y + sh - 33, t2, fit_font(draw, t2, 92, 18))

    # --- ряд 2: четыре карточки оружия на продажу
    draw.text((70, 548), sale_lab, font=font(26), fill=YELLOW)
    panel(draw, (420, 544, 630, 586), BLUE, border=5, skew=12)
    ctext(draw, 525, 550, f"{reroll} — 10 з.", font(22))
    sale = [("ЦЕПНЫЕ ДИСКИ", "Энерго · диски · руки", "50 з.", None),
            ("МЯСОРУБКА", "Огнестрел · дробовик · руки", "40 з.", None),
            ("ЗАЛП", "Огнестрел · ракеты · плечи", "70 з.", None),
            ("ДАЛЬНОБОЙ", "Огнестрел · снайпер · плечи", "60 з.", None)]
    ww, wh = 420, 180
    for i, (nm, sub, pr, art) in enumerate(sale):
        x = 60 + i * (ww + 24)
        y = 596
        panel(draw, (x, y, x + ww, y + wh), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + ww - 7, y + wh - 7], outline=GRAY, width=5)
        # арт слева
        draw.rectangle([x + 16, y + 30, x + 130, y + 130], fill=(228, 225, 214), outline=INK, width=3)
        ctext(draw, x + 73, y + 66, "ART", font(22), fill=(120, 118, 110))
        ctext(draw, x + 150, y + 20, nm, fit_font(draw, nm, ww - 170, 22))
        ctext(draw, x + 150, y + 52, sub, font(15), fill=(90, 88, 80))
        for r_i, (k, v) in enumerate([("УРОН", "12"), ("КУЛДАУН", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м")]):
            yy = y + 72 + r_i * 21
            draw.text((x + 150, yy), k, font=font(15), fill=(70, 68, 62))
            b = draw.textbbox((0, 0), v, font=font(15))
            draw.text((x + 272 - (b[2] - b[0]), yy), v, font=font(15), fill=INK)
        panel(draw, (x + ww - 130, y + wh - 44, x + ww - 16, y + wh - 8), GREEN, border=5, skew=10)
        ctext(draw, x + ww - 73, y + wh - 39, pr, font(22))

    # --- ряд 3: витрина из 5 карточек (слот 1 — уровень экипированного оружия)
    draw.text((70, 792), show_lab, font=font(26), fill=YELLOW)
    panel(draw, (300, 788, 510, 830), BLUE, border=5, skew=12)
    ctext(draw, 405, 794, f"{reroll} — 15 з.", font(22))
    items = [
        ("weapon", None, "ГРОМ · УР. 2",
         "Карточка уровня: +1 уровень экипированного оружия «Гром».",
         "25 з.", BLUE),
        ("item", ("♥", GREEN), "Пирожное от благодарных жителей",
         "Жители района испекли по случаю спасения. +10 к максимуму ОЗ и мгновенное лечение на 10. −2 % ко всему урону.",
         "20 з.", GREEN),
        ("item", ("▲", GREEN), "Термитная паста",
         "Свойства, открытые в гараже. +3 к стихийному урону. −2 к дальнему урону.",
         "24 з.", GREEN),
        ("item", ("↯", BLUE), "Рефлексы супергероя",
         "Тело реагирует раньше мысли. +5 % уклонения. Прок: 50 % исцелиться на 4 ОЗ при уклонении.",
         "65 з.", BLUE),
        ("item", ("▶", GREEN), "Тренировочный монтаж",
         "Нарезка лучших подвигов для вдохновения (намёк 🥚). +2 к «Самосовершенствованию». −2 % скорости атаки.",
         "34 з.", GREEN),
    ]
    cw3, ch3 = 344, 232
    for i, (kind, glyph, nm, desc, pr, rc) in enumerate(items):
        x = 60 + i * (cw3 + 16)
        y = 840
        panel(draw, (x, y, x + cw3, y + ch3), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + cw3 - 7, y + ch3 - 7], outline=rc, width=6)
        if kind == "weapon":
            ctext(draw, x + cw3 // 2, y + 22, nm, fit_font(draw, nm, cw3 - 40, 22))
            for j, ln in enumerate(wrap(draw, desc, font(15), cw3 - 44, 4)):
                ctext(draw, x + cw3 // 2, y + 66 + j * 22, ln, font(15), fill=(70, 68, 62))
            tag = "ОРУЖИЕ · УРОВЕНЬ" if lang == "ru" else "WEAPON · LEVEL"
            ctext(draw, x + cw3 // 2, y + ch3 - 100, tag, font(15), fill=BLUE)
        else:
            sym, gc = glyph
            item_glyph(draw, x + 46, y + 44, 28, sym, gc)
            draw.text((x + 88, y + 26), nm, font=fit_font(draw, nm, cw3 - 110, 19), fill=INK)
            for j, ln in enumerate(wrap(draw, desc, font(14), cw3 - 40, 4)):
                draw.text((x + 22, y + 88 + j * 19), ln, font=font(14), fill=(70, 68, 62))
        panel(draw, (x + cw3 // 2 - 64, y + ch3 - 46, x + cw3 // 2 + 64, y + ch3 - 8),
              GREEN, border=5, skew=10)
        ctext(draw, x + cw3 // 2, y + ch3 - 41, pr, font(22))

    panel(draw, (1560, 1022, 1880, 1074), ORANGE, border=7, skew=16)
    ctext(draw, 1720, 1030, nxt, font(36))

    out = os.path.join(ROOT, f"shop_v3_{lang}.jpg")
    img.save(out, quality=92)
    print(out)


# ----------------------------------------------------------------- магазин v4
def shop_v4(lang="ru"):
    """Правки владельца 26.11: экипировка — иконки, продажа — полные карточки.

    Раскладка 1080p: заголовок 20–100; экипировка-иконки 145–365;
    оружие на продажу (полные карточки) 415–725; витрина 770–1030;
    ДАЛЕЕ правый нижний угол.
    """
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    T = {
        "ru": dict(title="МАГАЗИН", eq="ЭКИПИРОВКА", sale="ОРУЖИЕ НА ПРОДАЖУ",
                   show="ВИТРИНА", reroll="РЕРОЛЛ", nxt="ДАЛЕЕ »",
                   stats="ХАРАКТЕРИСТИКИ", mine="МОИ ПРЕДМЕТЫ",
                   empty="ПУСТО", locked="С {n} УР.", grade="ГРЕЙД {p} з.",
                   sell="ПРОДАТЬ", lvl="УР. {n}", g="з."),
        "en": dict(title="SHOP", eq="EQUIPMENT", sale="WEAPONS FOR SALE",
                   show="SHOWCASE", reroll="REROLL", nxt="NEXT »",
                   stats="CHARACTER STATS", mine="MY ITEMS",
                   empty="EMPTY", locked="AT LVL {n}", grade="GRADE {p} G",
                   sell="SELL", lvl="LVL {n}", g="G"),
    }[lang]
    gold = 247

    panel(draw, (W // 2 - 260, 16, W // 2 + 260, 98), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 28, T["title"], font(48))
    panel(draw, (1630, 22, 1880, 96), ORANGE, border=6, skew=16)
    draw.ellipse([1652, 42, 1684, 74], fill=YELLOW, outline=INK, width=4)
    draw.text((1698, 38), str(gold), font=font(36), fill=INK)
    draw.text((1782, 48), T["g"], font=font(22), fill=INK)
    panel(draw, (30, 22, 320, 96), BLUE, border=6, skew=16)
    ctext(draw, 175, 44, T["stats"], fit_font(draw, T["stats"], 270, 26))
    panel(draw, (336, 22, 606, 96), BLUE, border=6, skew=16)
    ctext(draw, 471, 44, T["mine"], fit_font(draw, T["mine"], 250, 26))

    # --- ряд 1: экипировка — компактные ячейки (иконка + уровень + кнопки)
    draw.text((60, 112), T["eq"], font=font(24), fill=YELLOW)
    slots = [("РУКА 1", "grom"), ("РУКА 2", None), ("ПЛЕЧО 1", "lock3"),
             ("ПЛЕЧО 2", "lock3"), ("СПИНА", "lock5")]
    sw, sh, sgap = 296, 218, 24
    grom = os.path.join(ROOT, "grom_cutout.png")
    for i, (sl_name, content) in enumerate(slots):
        x = 60 + i * (sw + sgap)
        y = 146
        panel(draw, (x, y, x + sw, y + sh), PAPER, border=6, skew=0)
        draw.rectangle([x + 6, y + 6, x + sw - 6, y + sh - 6], outline=GRAY, width=4)
        ctext(draw, x + sw // 2, y + 10, sl_name, font(17))
        if content and content.startswith("lock"):
            ctext(draw, x + sw // 2, y + 88, T["locked"].format(n=content[4:]),
                  font(19), fill=(120, 118, 110))
        elif content is None:
            ctext(draw, x + sw // 2, y + 88, T["empty"], font(20), fill=(120, 118, 110))
        else:
            a = Image.open(grom).convert("RGB")
            s = min((sw - 150) / a.width, 84 / a.height)
            a = a.resize((int(a.width * s), int(a.height * s)))
            img.paste(a, (x + (sw - a.width) // 2, y + 34))
            ctext(draw, x + sw // 2, y + 122, "ГРОМ · УР. 1", font(19))
            for lv in range(10):
                lx = x + (sw - 10 * 22) // 2 + lv * 22
                draw.rectangle([lx, y + 150, lx + 16, y + 158],
                               fill=YELLOW if lv < 1 else (210, 206, 192),
                               outline=INK, width=1)
            panel(draw, (x + 10, y + sh - 40, x + sw // 2 + 2, y + sh - 10),
                  ORANGE, border=4, skew=8)
            t = T["grade"].format(p=100)
            ctext(draw, (x + 10 + x + sw // 2 + 2) // 2, y + sh - 36, t,
                  fit_font(draw, t, sw // 2 - 16, 16))
            panel(draw, (x + sw // 2 + 12, y + sh - 40, x + sw - 10, y + sh - 10),
                  GRAY, border=4, skew=8)
            ctext(draw, (x + sw // 2 + 12 + x + sw - 10) // 2, y + sh - 36,
                  T["sell"], fit_font(draw, T["sell"], sw // 2 - 34, 16))

    # --- ряд 2: четыре ПОЛНЫЕ карточки оружия на продажу
    draw.text((60, 380), T["sale"], font=font(24), fill=YELLOW)
    panel(draw, (430, 376, 640, 416), BLUE, border=5, skew=12)
    ctext(draw, 535, 381, f"{T['reroll']} — 10 {T['g']}", font(20))
    sale = [("ЦЕПНЫЕ ДИСКИ", "Энерго · диски · руки", "50"),
            ("МЯСОРУБКА", "Огнестрел · дробовик · руки", "40"),
            ("ЗАЛП", "Огнестрел · ракеты · плечи", "70"),
            ("ДАЛЬНОБОЙ", "Огнестрел · снайпер · плечи", "60")]
    ww, wh = 450, 308
    stats = [("УРОН", "12"), ("ПЕРЕЗАРЯДКА", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м"), ("КРИТ", "5 %")] \
        if lang == "ru" else [("DMG", "12"), ("COOLDOWN", "0.8 s"), ("RANGE", "12 m"), ("CRIT", "5 %")]
    for i, (nm, sub, pr) in enumerate(sale):
        x = 30 + i * (ww + 20)
        y = 424
        panel(draw, (x, y, x + ww, y + wh), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + ww - 7, y + wh - 7], outline=GRAY, width=5)
        # арт слева
        draw.rectangle([x + 18, y + 44, x + 150, y + 176], fill=(228, 225, 214),
                       outline=INK, width=3)
        ctext(draw, x + 84, y + 98, "ART", font(20), fill=(120, 118, 110))
        ctext(draw, x + 168, y + 18, nm, fit_font(draw, nm, ww - 190, 22))
        ctext(draw, x + 168, y + 50, sub, font(14), fill=(90, 88, 80))
        for r_i, (k, v) in enumerate(stats):
            yy = y + 84 + r_i * 22
            draw.text((x + 168, yy), k, font=font(15), fill=(70, 68, 62))
            b = draw.textbbox((0, 0), v, font=font(15))
            draw.text((x + 330 - (b[2] - b[0]), yy), v, font=font(15), fill=INK)
        for lv in range(8):
            lx = x + 18 + lv * 20
            draw.rectangle([lx, y + wh - 56, lx + 14, y + wh - 46],
                           fill=YELLOW if lv < 4 else (210, 206, 192), outline=INK, width=1)
        panel(draw, (x + ww - 150, y + wh - 60, x + ww - 18, y + wh - 16),
              GREEN, border=5, skew=10)
        ctext(draw, x + ww - 84, y + wh - 54, f"{pr} {T['g']}", font(21))

    # --- ряд 3: витрина из 5 карточек (без изменений по схеме, шрифты мельче)
    draw.text((60, 748), T["show"], font=font(24), fill=YELLOW)
    panel(draw, (300, 744, 520, 784), BLUE, border=5, skew=12)
    ctext(draw, 410, 749, f"{T['reroll']} — 15 {T['g']}", font(20))
    items = [
        ("weapon", None, "ГРОМ · УР. 2",
         "Карточка уровня: +1 уровень экипированного оружия «Гром».",
         "25", BLUE),
        ("item", ("♥", GREEN), "Пирожное от благодарных жителей",
         "Жители района испекли по случаю спасения. +10 к максимуму ОЗ и мгновенное лечение на 10. −2 % ко всему урону.",
         "20", GREEN),
        ("item", ("▲", GREEN), "Термитная паста",
         "Свойства, открытые в гараже. +3 к стихийному урону. −2 к дальнему урону.",
         "24", GREEN),
        ("item", ("↯", BLUE), "Рефлексы супергероя",
         "Тело реагирует раньше мысли. +5 % уклонения. Прок: 50 % исцелиться на 4 ОЗ при уклонении.",
         "65", BLUE),
        ("item", ("▶", GREEN), "Тренировочный монтаж",
         "Нарезка лучших подвигов для вдохновения (намёк 🥚). +2 к «Самосовершенствованию». −2 % скорости атаки.",
         "34", GREEN),
    ]
    cw3, ch3 = 352, 252
    for i, (kind, glyph, nm, desc, pr, rc) in enumerate(items):
        x = 60 + i * (cw3 + 16)
        y = 794
        panel(draw, (x, y, x + cw3, y + ch3), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + cw3 - 7, y + ch3 - 7], outline=rc, width=6)
        if kind == "weapon":
            ctext(draw, x + cw3 // 2, y + 20, nm, fit_font(draw, nm, cw3 - 40, 21))
            for j, ln in enumerate(wrap(draw, desc, font(14), cw3 - 44, 3)):
                ctext(draw, x + cw3 // 2, y + 58 + j * 20, ln, font(14), fill=(70, 68, 62))
            tag = "ОРУЖИЕ · УРОВЕНЬ" if lang == "ru" else "WEAPON · LEVEL"
            ctext(draw, x + cw3 // 2, y + ch3 - 96, tag, font(14), fill=BLUE)
        else:
            sym, gc = glyph
            item_glyph(draw, x + 44, y + 40, 26, sym, gc)
            draw.text((x + 84, y + 24), nm, font=fit_font(draw, nm, cw3 - 106, 17), fill=INK)
            for j, ln in enumerate(wrap(draw, desc, font(13), cw3 - 36, 5)):
                draw.text((x + 20, y + 82 + j * 17), ln, font=font(13), fill=(70, 68, 62))
        panel(draw, (x + cw3 // 2 - 62, y + ch3 - 44, x + cw3 // 2 + 62, y + ch3 - 8),
              GREEN, border=5, skew=10)
        ctext(draw, x + cw3 // 2, y + ch3 - 39, f"{pr} {T['g']}", font(20))

    panel(draw, (1600, 736, 1880, 790), ORANGE, border=7, skew=16)
    ctext(draw, 1740, 743, T["nxt"], font(34))

    out = os.path.join(ROOT, f"shop_v4_{lang}.jpg")
    img.save(out, quality=92)
    print(out)


# ----------------------------------------------------------------- HUD
def hud(lang="ru"):
    img = Image.open(os.path.join(REFS, "arena_city.png")).convert("RGB").resize((W, H))
    draw = ImageDraw.Draw(img, "RGBA")

    def pnl(box, fill, border=5, skew=12):
        panel(draw, box, fill, border=border, skew=skew)

    # верх слева: портрет + ОЗ + уровень (полоса щита — только при наличии щита)
    p = Image.open(os.path.join(REFS, "portrait_tarantul.png")).resize((96, 96))
    img.paste(p, (28, 24))
    draw.ellipse([24, 20, 132, 128], outline=INK, width=6)
    pnl((150, 28, 560, 66), (32, 34, 44), border=4, skew=8)   # ОЗ
    draw.rectangle([158, 34, 158 + int(396 * 0.72), 60], fill=(90, 200, 90))
    ctext(draw, 355, 32, "36 / 50", font(22), fill=PAPER)
    draw.ellipse([470, 66, 530, 126], fill=YELLOW, outline=INK, width=5)
    ctext(draw, 500, 76, "7", font(34))
    draw.text((486, 106), "УР." if lang == "ru" else "LVL", font=font(14), fill=INK)

    # верх по центру: таймер; ниже — баннер активной эскалации; ниже — полоса босса
    pnl((W // 2 - 140, 20, W // 2 + 140, 76), (32, 34, 44), border=5, skew=14)
    ctext(draw, W // 2, 26, "02:47", font(40), fill=PAPER)
    # эскалация: НЕ обратный отсчёт — баннер появляется, когда она началась
    panel(draw, (W // 2 - 200, 84, W // 2 + 200, 130), ORANGE, border=6, skew=18)
    lab = "!! ЭСКАЛАЦИЯ !!" if lang == "ru" else "!! ENRAGE !!"
    ctext(draw, W // 2, 90, lab, font(30))
    note = "(показывается, когда эскалация уже идёт)" if lang == "ru" \
        else "(shown while enrage is active)"
    b = draw.textbbox((0, 0), note, font=font(15))
    draw.text((W // 2 - (b[2] - b[0]) / 2 - b[0], 138), note, font=font(15),
              fill=(215, 215, 220), stroke_width=3, stroke_fill=(20, 20, 24))
    # полоса здоровья — только боссы и мини-боссы
    pnl((W // 2 - 320, 168, W // 2 + 320, 212), (60, 26, 26), border=4, skew=10)
    draw.rectangle([W // 2 - 310, 176, W // 2 - 310 + int(620 * 0.35), 204], fill=RED)
    boss = "МИНИ-БОСС · РАЗЪЯРЁННЫЙ БРОНЕХОД" if lang == "ru" else "MINI-BOSS · ENRAGED ARMOR"
    ctext(draw, W // 2, 176, boss, font(20), fill=PAPER)
    note2 = "полоса здоровья — только у боссов и мини-боссов" if lang == "ru" \
        else "health bar — bosses and mini-bosses only"
    b = draw.textbbox((0, 0), note2, font=font(14))
    draw.text((W // 2 - (b[2] - b[0]) / 2 - b[0], 220), note2, font=font(14),
              fill=(215, 215, 220), stroke_width=3, stroke_fill=(20, 20, 24))

    # верх справа: золото + убийства
    pnl((1620, 24, 1880, 72), (32, 34, 44), border=4, skew=10)
    draw.ellipse([1636, 36, 1662, 62], fill=YELLOW, outline=INK, width=3)
    draw.text((1674, 32), "247", font=font(28), fill=PAPER)
    pnl((1620, 82, 1880, 126), (32, 34, 44), border=4, skew=10)
    kills = "УБИТО: 342" if lang == "ru" else "KILLS: 342"
    ctext(draw, 1750, 88, kills, font(24), fill=PAPER)

    # всплывающий урон (пример)
    draw.text((1150, 430), "128", font=font(34), fill=YELLOW, stroke_width=3, stroke_fill=INK)
    draw.text((1260, 380), "312 КРИТ!" if lang == "ru" else "312 CRIT!",
              font=font(40), fill=ORANGE, stroke_width=3, stroke_fill=INK)

    # снизу по ЦЕНТРУ: активные способности Q/E/ПРОБЕЛ (слоты авто-оружия убраны)
    abils = [("Q", "РЫВОК", 0.0), ("E", "ПАУТИНА", 0.3),
             ("SPACE", "УЛЬТА", 0.65)]
    bw_, bgap = 110, 16
    x0 = W // 2 - (3 * bw_ + 2 * bgap) // 2
    y = H - 200
    lab3 = "СПОСОБНОСТИ" if lang == "ru" else "ABILITIES"
    b = draw.textbbox((0, 0), lab3, font=font(18))
    ctext(draw, W // 2, y - 28, lab3, font(18), fill=PAPER)
    for i, (key, nm, cdv) in enumerate(abils):
        x = x0 + i * (bw_ + bgap)
        pnl((x, y, x + bw_, y + 100), (242, 234, 214), border=5, skew=8)
        draw.rectangle([x + 8, y + 8, x + bw_ - 8, y + 92],
                       outline=BLUE if cdv == 0 else GRAY, width=4)
        ctext(draw, x + bw_ // 2, y + 12, key, fit_font(draw, key, bw_ - 20, 28))
        ctext(draw, x + bw_ // 2, y + 54, nm, fit_font(draw, nm, bw_ - 20, 15))
        if cdv > 0:
            ov = Image.new("RGBA", (bw_ - 16, int(84 * cdv)), (20, 20, 24, 170))
            img.paste(ov, (x + 8, y + 92 - int(84 * cdv)), ov)
            ctext(draw, x + bw_ // 2, y + 30, f"{cdv:.0f}", font(26), fill=PAPER)

    # полоса XP снизу на всю ширину
    draw.rectangle([0, H - 26, W, H], fill=(32, 34, 44))
    draw.rectangle([0, H - 26, int(W * 0.68), H], fill=(110, 200, 110))
    draw.rectangle([0, H - 26, W, H], outline=INK, width=3)
    ctext(draw, W // 2, H - 30, "XP 68 %", font(20), fill=PAPER)

    out = os.path.join(ROOT, f"hud_{lang}.jpg")
    img.convert("RGB").save(out, quality=92)
    print(out)


# ----------------------------------------------------------------- итоги забега
def run_results(lang="ru", victory=True):
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    head = "ПОБЕДА!" if victory else "ЗАБЕГ ОКОНЧЕН"
    col_head = GREEN if victory else RED
    panel(draw, (W // 2 - 330, 40, W // 2 + 330, 140), col_head, border=10, skew=26)
    ctext(draw, W // 2, 54, head, font(64))
    sub = "Блок 1 зачищен · 5 / 15 уровней" if victory else "Герой пал на 7-м уровне"
    ctext(draw, W // 2, 160, sub, font(28), fill=PAPER)

    # герой слева
    px0, py0, px1, py1 = 120, 220, 620, 900
    panel(draw, (px0, py0, px1, py1), PAPER, border=9, skew=20)
    p = Image.open(os.path.join(REFS, "portrait_tarantul.png"))
    s = min((px1 - px0 - 80) / p.width, (py1 - py0 - 220) / p.height)
    p = p.resize((int(p.width * s), int(p.height * s)))
    img.paste(p, (px0 + (px1 - px0 - p.width) // 2, py0 + 30))
    ctext(draw, (px0 + px1) // 2, py1 - 170, "TARANTUL", font(38))
    ctext(draw, (px0 + px1) // 2, py1 - 118, "Ближний бой · Опытный", font(22), fill=(90, 88, 80))

    # статистика справа
    sx0, sx1 = 700, 1420
    panel(draw, (sx0, 220, sx1, 640), DARKPANEL, border=7, skew=20)
    draw.text((sx0 + 40, 240), "СТАТИСТИКА" if lang == "ru" else "STATISTICS",
              font=font(28), fill=YELLOW)
    rows = [("Время забега", "08:42"), ("Уровень героя", "12"),
            ("Убийства", "3 412"), ("Золото собрано", "1 240"),
            ("Урон нанесён", "148 320"), ("Уклонений", "287")]
    for i, (k, v) in enumerate(rows):
        y = 292 + i * 54
        draw.text((sx0 + 40, y), k, font=font(24), fill=PAPER)
        b = draw.textbbox((0, 0), v, font=font(24))
        draw.text((sx1 - 50 - (b[2] - b[0]), y), v, font=font(24), fill=YELLOW)

    # собранный билд: оружие + предметы
    panel(draw, (sx0, 670, sx1, 900), DARKPANEL, border=7, skew=20)
    draw.text((sx0 + 40, 690), "БИЛД" if lang == "ru" else "BUILD", font=font(28), fill=YELLOW)
    bw = ["ГРОМ ур.9", "МЯСОРУБКА ур.6"]
    for i, t in enumerate(bw):
        x = sx0 + 40 + i * 220
        panel(draw, (x, 740, x + 200, 810), PAPER, border=4, skew=8)
        ctext(draw, x + 100, 758, t, fit_font(draw, t, 180, 20))
    owned = [("♥", GREEN), ("▲", GREEN), ("↯", BLUE)]
    for i, (sym, rc) in enumerate(owned):
        item_glyph(draw, sx0 + 70 + i * 90, 860, 28, sym, rc)

    # награды мета-прогрессии
    nx0 = 1480
    panel(draw, (nx0, 220, 1820, 420), ORANGE, border=8, skew=20)
    ctext(draw, (nx0 + 1820) // 2, 240, "НАГРАДЫ" if lang == "ru" else "REWARDS", font(30))
    ctext(draw, (nx0 + 1820) // 2, 300, "+180", font(48))
    ctext(draw, (nx0 + 1820) // 2, 366, "очков апгрейдов" if lang == "ru" else "upgrade points",
          font(18))

    # кнопки
    panel(draw, (700, 950, 1060, 1022), ORANGE, border=8, skew=18)
    ctext(draw, 880, 960, "ЗАНОВО" if lang == "ru" else "RETRY", font(40))
    panel(draw, (1100, 950, 1420, 1022), BLUE, border=7, skew=18)
    lab = "В МЕНЮ" if lang == "ru" else "MAIN MENU"
    ctext(draw, 1260, 960, lab, font(36))
    panel(draw, (1460, 950, 1820, 1022), GREEN, border=7, skew=18)
    lab = "УЛУЧШЕНИЯ" if lang == "ru" else "UPGRADES"
    ctext(draw, 1640, 960, lab, font(36))

    out = os.path.join(ROOT, f"run_results_{lang}.jpg")
    img.save(out, quality=92)
    print(out)


if __name__ == "__main__":
    shop_v3("ru")
    shop_v4("ru")
    hud("ru")
    run_results("ru")



# ----------------------------------------------------------------- магазин v5
def _lock_glyph(draw, cx, cy, s, col=(120, 118, 110)):
    """Векторный замок: корпус + дужка."""
    draw.rectangle([cx - s * 0.55, cy - s * 0.05, cx + s * 0.55, cy + s * 0.6],
                   fill=col, outline=INK, width=3)
    draw.arc([cx - s * 0.38, cy - s * 0.55, cx + s * 0.38, cy + s * 0.25],
             start=180, end=360, fill=col, width=6)


def shop_v5(lang="ru"):
    """Магазин v5: справа герой с экипированным оружием (мини-превью,
    при наведении — карточка), слева 4 компактные карточки продажи + витрина.
    """
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    T = {
        "ru": dict(title="МАГАЗИН", sale="ОРУЖИЕ НА ПРОДАЖУ", show="ВИТРИНА",
                   reroll="РЕРОЛЛ", nxt="ДАЛЕЕ »", stats="ХАРАКТЕРИСТИКИ",
                   mine="МОИ ПРЕДМЕТЫ", empty="ПУСТО", equipped="ЭКИПИРОВАНО",
                   hover="при наведении — карточка", g="з."),
        "en": dict(title="SHOP", sale="WEAPONS FOR SALE", show="SHOWCASE",
                   reroll="REROLL", nxt="NEXT »", stats="CHARACTER STATS",
                   mine="MY ITEMS", empty="EMPTY", equipped="EQUIPPED",
                   hover="hover — item card", g="G"),
    }[lang]
    gold = 247

    panel(draw, (W // 2 - 260, 16, W // 2 + 260, 98), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 28, T["title"], font(48))
    panel(draw, (1630, 22, 1880, 96), ORANGE, border=6, skew=16)
    draw.ellipse([1652, 42, 1684, 74], fill=YELLOW, outline=INK, width=4)
    draw.text((1698, 38), str(gold), font=font(36), fill=INK)
    draw.text((1782, 48), T["g"], font=font(22), fill=INK)
    panel(draw, (30, 22, 320, 96), BLUE, border=6, skew=16)
    ctext(draw, 175, 44, T["stats"], fit_font(draw, T["stats"], 270, 26))
    panel(draw, (336, 22, 606, 96), BLUE, border=6, skew=16)
    ctext(draw, 471, 44, T["mine"], fit_font(draw, T["mine"], 250, 26))

    LX0, LX1 = 30, 1300  # левая зона: продажа + витрина

    # --- правая панель: герой + мини-превью экипировки
    HX0, HX1 = 1320, 1890
    panel(draw, (HX0, 110, HX1, 1040), DARKPANEL, border=9, skew=0)
    draw.rectangle([HX0 + 9, 110 + 9, HX1 - 9, 1040 - 9], outline=YELLOW, width=5)
    ctext(draw, (HX0 + HX1) // 2, 124, "TARANTUL", font(30), fill=PAPER)
    ctext(draw, (HX0 + HX1) // 2, 162, "Ближний бой · УР. 7", font(18),
          fill=(200, 200, 205))
    p = Image.open(os.path.join(REFS, "portrait_tarantul.png")).convert("RGB")
    s = min(470 / p.width, 330 / p.height)
    p = p.resize((int(p.width * s), int(p.height * s)))
    img.paste(p, (HX0 + (HX1 - HX0 - p.width) // 2, 196))
    # мини-превью экипированного оружия (5 квадратов)
    ctext(draw, (HX0 + HX1) // 2, 894, T["equipped"], font(17), fill=YELLOW)
    grom = Image.open(os.path.join(ROOT, "grom_cutout.png")).convert("RGB")
    qs, qgap = 78, 12
    qx0 = HX0 + (HX1 - HX0 - (5 * qs + 4 * qgap)) // 2
    qy = 924
    slots = [("grom", 1), (None, 0), ("lock", 3), ("lock", 3), ("lock", 5)]
    for i, (kind, lv) in enumerate(slots):
        x = qx0 + i * (qs + qgap)
        panel(draw, (x, qy, x + qs, qy + qs), PAPER, border=4, skew=0)
        if kind == "grom":
            sc = min(60 / grom.width, 46 / grom.height)
            a = grom.resize((int(grom.width * sc), int(grom.height * sc)))
            img.paste(a, (x + (qs - a.width) // 2, qy + 6))
            draw.rectangle([x + 8, qy + qs - 16, x + 8 + int((qs - 16) * 1 / 10),
                            qy + qs - 9], fill=YELLOW)
        elif kind == "lock":
            _lock_glyph(draw, x + qs // 2, qy + qs // 2 - 4, 30)
            ctext(draw, x + qs // 2, qy + qs - 22, str(lv), font(13))
        else:
            ctext(draw, x + qs // 2, qy + qs // 2 - 12, "—", font(24),
                  fill=(120, 118, 110))
    # пример всплывающей карточки (наведение на 1-й квадрат)
    tx0, ty0, tx1, ty1 = 1330, 540, 1880, 884
    panel(draw, (tx0, ty0, tx1, ty1), PAPER, border=7, skew=0)
    draw.rectangle([tx0 + 7, ty0 + 7, tx1 - 7, ty1 - 7], outline=GRAY, width=5)
    draw.polygon([(qx0 + qs // 2 - 14, ty1), (qx0 + qs // 2 + 14, ty1),
                  (qx0 + qs // 2, ty1 + 24)], fill=PAPER)
    ctext(draw, (tx0 + tx1) // 2, ty0 + 14, "ГРОМ · УР. 1", font(24))
    ctext(draw, (tx0 + tx1) // 2, ty0 + 48, "Огнестрел · пистолет · рука",
          font(16), fill=(90, 88, 80))
    sc = min(230 / grom.width, 108 / grom.height)
    a = grom.resize((int(grom.width * sc), int(grom.height * sc)))
    img.paste(a, ((tx0 + tx1 - a.width) // 2, ty0 + 76))
    stats = [("УРОН", "12"), ("ПЕРЕЗАРЯДКА", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м"),
             ("КРИТ", "5 %")]
    for r_i, (k, v) in enumerate(stats):
        yy = ty0 + 200 + r_i * 21
        draw.text((tx0 + 34, yy), k, font=font(15), fill=(70, 68, 62))
        b = draw.textbbox((0, 0), v, font=font(15))
        draw.text((tx0 + 250 - (b[2] - b[0]), yy), v, font=font(15), fill=INK)
    panel(draw, (tx0 + 290, ty0 + 196, tx0 + 530, ty0 + 258), ORANGE, border=5, skew=10)
    ctext(draw, tx0 + 410, ty0 + 208, "ГРЕЙД — 100 з." if lang == "ru" else "GRADE — 100 G",
          fit_font(draw, "ГРЕЙД — 100 з." if lang == "ru" else "GRADE — 100 G", 220, 17))
    panel(draw, (tx0 + 290, ty0 + 270, tx0 + 530, ty1 - 16), GRAY, border=5, skew=10)
    ctext(draw, tx0 + 410, ty0 + 284, "ПРОДАТЬ +50 %" if lang == "ru" else "SELL +50 %",
          fit_font(draw, "ПРОДАТЬ +50 %" if lang == "ru" else "SELL +50 %", 220, 17))

    # --- ряд 1: 4 компактные карточки оружия на продажу
    draw.text((LX0, 112), T["sale"], font=font(24), fill=YELLOW)
    panel(draw, (LX0 + 360, 108, LX0 + 570, 148), BLUE, border=5, skew=12)
    ctext(draw, LX0 + 465, 113, f"{T['reroll']} — 10 {T['g']}", font(20))
    sale = [("ЦЕПНЫЕ ДИСКИ", "Энерго · диски", "50"),
            ("МЯСОРУБКА", "Огнестрел · дробовик", "40"),
            ("ЗАЛП", "Огнестрел · ракеты", "70"),
            ("ДАЛЬНОБОЙ", "Огнестрел · снайпер", "60")]
    ww, wh = 307, 368
    stats4 = [("УРОН", "12"), ("ПЕРЕЗАРЯДКА", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м"),
              ("КРИТ", "5 %")]
    for i, (nm, sub, pr) in enumerate(sale):
        x = LX0 + i * (ww + 14)
        y = 158
        panel(draw, (x, y, x + ww, y + wh), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + ww - 7, y + wh - 7], outline=GRAY, width=5)
        draw.rectangle([x + 18, y + 18, x + ww - 18, y + 128], fill=(228, 225, 214),
                       outline=INK, width=3)
        ctext(draw, x + ww // 2, y + 58, "ART", font(20), fill=(120, 118, 110))
        ctext(draw, x + ww // 2, y + 140, nm, fit_font(draw, nm, ww - 40, 21))
        ctext(draw, x + ww // 2, y + 172, sub, font(14), fill=(90, 88, 80))
        for r_i, (k, v) in enumerate(stats4):
            yy = y + 206 + r_i * 23
            draw.text((x + 26, yy), k, font=font(15), fill=(70, 68, 62))
            b = draw.textbbox((0, 0), v, font=font(15))
            draw.text((x + ww - 30 - (b[2] - b[0]), yy), v, font=font(15), fill=INK)
        for lv in range(8):
            lx = x + 24 + lv * 18
            draw.rectangle([lx, y + wh - 62, lx + 13, y + wh - 52],
                           fill=YELLOW if lv < 4 else (210, 206, 192),
                           outline=INK, width=1)
        panel(draw, (x + ww - 120, y + wh - 70, x + ww - 16, y + wh - 14),
              GREEN, border=5, skew=10)
        ctext(draw, x + ww - 68, y + wh - 62, f"{pr} {T['g']}", font(20))

    # --- ряд 2: витрина из 5 карточек
    draw.text((LX0, 548), T["show"], font=font(24), fill=YELLOW)
    panel(draw, (LX0 + 240, 544, LX0 + 460, 584), BLUE, border=5, skew=12)
    ctext(draw, LX0 + 350, 549, f"{T['reroll']} — 15 {T['g']}", font(20))
    items = [
        ("weapon", None, "ГРОМ · УР. 2",
         "Карточка уровня: +1 уровень экипированного оружия «Гром».",
         "25", BLUE),
        ("item", ("♥", GREEN), "Пирожное от благодарных жителей",
         "Жители района испекли по случаю спасения. +10 к максимуму ОЗ и мгновенное лечение на 10. −2 % ко всему урону.",
         "20", GREEN),
        ("item", ("▲", GREEN), "Термитная паста",
         "Свойства, открытые в гараже. +3 к стихийному урону. −2 к дальнему урону.",
         "24", GREEN),
        ("item", ("↯", BLUE), "Рефлексы супергероя",
         "Тело реагирует раньше мысли. +5 % уклонения. Прок: 50 % исцелиться на 4 ОЗ при уклонении.",
         "65", BLUE),
        ("item", ("▶", GREEN), "Тренировочный монтаж",
         "Нарезка лучших подвигов для вдохновения (намёк). +2 к «Самосовершенствованию». −2 % скорости атаки.",
         "34", GREEN),
    ]
    cw3, ch3 = 244, 330
    for i, (kind, glyph, nm, desc, pr, rc) in enumerate(items):
        x = LX0 + i * (cw3 + 12)
        y = 596
        panel(draw, (x, y, x + cw3, y + ch3), PAPER, border=7, skew=0)
        draw.rectangle([x + 7, y + 7, x + cw3 - 7, y + ch3 - 7], outline=rc, width=6)
        if kind == "weapon":
            ctext(draw, x + cw3 // 2, y + 20, nm, fit_font(draw, nm, cw3 - 36, 20))
            for j, ln in enumerate(wrap(draw, desc, font(13), cw3 - 36, 4)):
                ctext(draw, x + cw3 // 2, y + 56 + j * 19, ln, font(13),
                      fill=(70, 68, 62))
            tag = "ОРУЖИЕ · УРОВЕНЬ" if lang == "ru" else "WEAPON · LEVEL"
            ctext(draw, x + cw3 // 2, y + ch3 - 108, tag, font(13), fill=BLUE)
        else:
            sym, gc = glyph
            item_glyph(draw, x + 38, y + 38, 24, sym, gc)
            draw.text((x + 72, y + 22), nm,
                      font=fit_font(draw, nm, cw3 - 92, 15), fill=INK)
            for j, ln in enumerate(wrap(draw, desc, font(12), cw3 - 30, 8)):
                draw.text((x + 16, y + 78 + j * 16), ln, font=font(12),
                          fill=(70, 68, 62))
        panel(draw, (x + cw3 // 2 - 60, y + ch3 - 44, x + cw3 // 2 + 60, y + ch3 - 8),
              GREEN, border=5, skew=10)
        ctext(draw, x + cw3 // 2, y + ch3 - 39, f"{pr} {T['g']}", font(19))

    panel(draw, (1060, 1000, 1300, 1052), ORANGE, border=7, skew=16)
    ctext(draw, 1180, 1008, T["nxt"], font(32))

    out = os.path.join(ROOT, f"shop_v5_{lang}.jpg")
    img.save(out, quality=92)
    print(out)
