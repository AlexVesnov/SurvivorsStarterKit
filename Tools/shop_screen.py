# Магазин (v2): увеличенная экипировка с полными карточками, блок продажи
# оружия (только оружие), витрина предметов с описаниями, оверлеи
# «Характеристики» и «Мои предметы». Запуск: python shop_screen.py
from ui_screens_mockups import *  # panel, ctext, fit_font, wrap, шрифты, ROOT...
from PIL import Image, ImageDraw
import os


def item_glyph(draw, cx, cy, r, symbol, rank_col):
    """Иконка предмета: круг цвета ранга + векторный символ."""
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=rank_col, outline=INK, width=5)
    t = INK
    if symbol == "♥":  # сердце
        draw.ellipse([cx - r * 0.62, cy - r * 0.55, cx - r * 0.02, cy + r * 0.05], fill=t)
        draw.ellipse([cx + r * 0.02, cy - r * 0.55, cx + r * 0.62, cy + r * 0.05], fill=t)
        draw.polygon([(cx - r * 0.58, cy - r * 0.1), (cx + r * 0.58, cy - r * 0.1),
                      (cx, cy + r * 0.65)], fill=t)
    elif symbol == "▲":  # треугольник вверх
        draw.polygon([(cx, cy - r * 0.6), (cx + r * 0.6, cy + r * 0.45),
                      (cx - r * 0.6, cy + r * 0.45)], fill=t)
    elif symbol == "↯":  # молния
        draw.polygon([(cx + r * 0.25, cy - r * 0.6), (cx - r * 0.55, cy + r * 0.1),
                      (cx - r * 0.05, cy + r * 0.1), (cx - r * 0.25, cy + r * 0.6),
                      (cx + r * 0.55, cy - r * 0.1), (cx + r * 0.05, cy - r * 0.1)], fill=t)
    else:  # ▶ треугольник вправо
        draw.polygon([(cx - r * 0.5, cy - r * 0.55), (cx + r * 0.6, cy),
                      (cx - r * 0.5, cy + r * 0.55)], fill=t)


def equipped_card(draw, img, x, y, w, h, slot_label, content, lang):
    """Полная карточка слота экипировки (оружие со статами) или пустой слот."""
    empty = "ПУСТО" if lang == "ru" else "EMPTY"
    locked_t = "ОТКРОЕТСЯ С {n} УР." if lang == "ru" else "UNLOCKS AT LVL {n}"
    upg = "ГРЕЙД {n} — {p} з." if lang == "ru" else "GRADE {n} — {p} G"
    sell = "ПРОДАТЬ" if lang == "ru" else "SELL"
    panel(draw, (x, y, x + w, y + h), PAPER, border=8, skew=0)
    draw.rectangle([x + 8, y + 8, x + w - 8, y + h - 8], outline=GRAY, width=6)
    ctext(draw, x + w // 2, y + 14, slot_label, font(24))
    if content == "lock3":
        ctext(draw, x + w // 2, y + h // 2 - 30, locked_t.format(n=3), font(22), fill=(120, 118, 110))
    elif content == "lock5":
        ctext(draw, x + w // 2, y + h // 2 - 30, locked_t.format(n=5), font(22), fill=(120, 118, 110))
    elif content is None:
        ctext(draw, x + w // 2, y + h // 2 - 30, empty, font(26), fill=(120, 118, 110))
        ctext(draw, x + w // 2, y + h // 2 + 14,
              "купите в блоке ниже" if lang == "ru" else "buy from the block below",
              font(18), fill=(120, 118, 110))
    else:
        grom = os.path.join(ROOT, "grom_cutout.png")
        a = Image.open(grom).convert("RGB")
        aw, ah = w - 120, 130
        s = min(aw / a.width, ah / a.height)
        a = a.resize((int(a.width * s), int(a.height * s)))
        img.paste(a, (x + (w - a.width) // 2, y + 46))
        ctext(draw, x + w // 2, y + 184, "ГРОМ", font(28))
        ctext(draw, x + w // 2, y + 222, "Огнестрел · пистолет", font(18), fill=(90, 88, 80))
        stats = [("УРОН", "12"), ("КУЛДАУН", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м"), ("КРИТ", "5 %")]
        for i, (k, v) in enumerate(stats):
            yy = y + 256 + i * 28
            draw.text((x + 34, yy), k, font=font(18), fill=(70, 68, 62))
            b = draw.textbbox((0, 0), v, font=font(18))
            draw.text((x + w - 36 - (b[2] - b[0]), yy), v, font=font(18), fill=INK)
        # пипсы уровня 1–20
        for lv in range(20):
            lx = x + 40 + (lv % 10) * ((w - 90) // 10 + 1)
            ly = y + 372 + (lv // 10) * 13
            c = YELLOW if lv < 1 else (210, 206, 192)
            draw.rectangle([lx, ly, lx + (w - 90) // 10 - 4, ly + 8], fill=c, outline=INK, width=1)
        panel(draw, (x + 16, y + h - 40, x + w - 110, y + h - 10), ORANGE, border=4, skew=8)
        t = upg.format(n=5, p=100)
        ctext(draw, x + (16 + w - 110) // 2, y + h - 37, t, fit_font(draw, t, w - 165, 19))
        panel(draw, (x + w - 100, y + h - 40, x + w - 14, y + h - 10), GRAY, border=4, skew=8)
        ctext(draw, x + w - 57, y + h - 37, sell, fit_font(draw, sell, 76, 19))


def sale_weapon_card(draw, img, x, y, w, h, name, sub, price, art, lang):
    """Карточка оружия в блоке покупки (заполнение пустых слотов)."""
    panel(draw, (x, y, x + w, y + h), PAPER, border=8, skew=0)
    draw.rectangle([x + 8, y + 8, x + w - 8, y + h - 8], outline=GRAY, width=6)
    if art and os.path.exists(art):
        a = Image.open(art).convert("RGB")
        s = min((w - 120) / a.width, 90 / a.height)
        a = a.resize((int(a.width * s), int(a.height * s)))
        img.paste(a, (x + (w - a.width) // 2, y + 40))
    else:
        ctext(draw, x + w // 2, y + 60, "ART", font(26), fill=(120, 118, 110))
    ctext(draw, x + w // 2, y + 140, name, fit_font(draw, name, w - 40, 24))
    ctext(draw, x + w // 2, y + 174, sub, font(17), fill=(90, 88, 80))
    stats = [("УРОН", "12"), ("КУЛДАУН", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м")]
    for i, (k, v) in enumerate(stats):
        yy = y + 192 + i * 23
        draw.text((x + 28, yy), k, font=font(17), fill=(70, 68, 62))
        b = draw.textbbox((0, 0), v, font=font(17))
        draw.text((x + w - 30 - (b[2] - b[0]), yy), v, font=font(17), fill=INK)
    panel(draw, (x + w // 2 - 70, y + h - 48, x + w // 2 + 70, y + h - 10), GREEN, border=5, skew=10)
    ctext(draw, x + w // 2, y + h - 43, price, font(24))


def sale_item_card(draw, x, y, w, h, symbol, name, desc, price, rank_col, lang):
    """Карточка предмета витрины: символ, название, описание (флейвор+эффекты), цена."""
    panel(draw, (x, y, x + w, y + h), PAPER, border=8, skew=0)
    draw.rectangle([x + 8, y + 8, x + w - 8, y + h - 8], outline=rank_col, width=7)
    item_glyph(draw, x + 52, y + 66, 34, symbol, rank_col)
    f = fit_font(draw, name, w - 130, 24)
    draw.text((x + 104, y + 48), name, font=f, fill=INK)
    for j, ln in enumerate(wrap(draw, desc, font(17), w - 56, 6)):
        draw.text((x + 28, y + 126 + j * 24), ln, font=font(17), fill=(70, 68, 62))
    panel(draw, (x + w // 2 - 70, y + h - 54, x + w // 2 + 70, y + h - 12), GREEN, border=5, skew=10)
    ctext(draw, x + w // 2, y + h - 48, price, font(24))


def shop_screen(lang="ru", state="normal"):
    """Магазин между уровнями. state: normal | stats | items (открытые оверлеи)."""
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    title = "МАГАЗИН" if lang == "ru" else "SHOP"
    eq_lab = "ЭКИПИРОВКА" if lang == "ru" else "EQUIPMENT"
    sale_lab = "ОРУЖИЕ НА ПРОДАЖУ" if lang == "ru" else "WEAPONS FOR SALE"
    show_lab = "ВИТРИНА ПРЕДМЕТОВ" if lang == "ru" else "ITEM SHOWCASE"
    stats_btn = "ХАРАКТЕРИСТИКИ" if lang == "ru" else "CHARACTER STATS"
    myitems_btn = "МОИ ПРЕДМЕТЫ (3)" if lang == "ru" else "MY ITEMS (3)"
    reroll_sale = "РЕРОЛЛ — 10 з." if lang == "ru" else "REROLL — 10 G"
    reroll_show = "РЕРОЛЛ — 15 з." if lang == "ru" else "REROLL — 15 G"
    nxt = "ДАЛЕЕ ▶" if lang == "ru" else "NEXT ▶"
    gold = 247

    # заголовок + золото + кнопка характеристик
    panel(draw, (W // 2 - 260, 24, W // 2 + 260, 110), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 38, title, font(52))
    panel(draw, (1620, 30, 1880, 108), ORANGE, border=6, skew=16)
    draw.ellipse([1645, 52, 1677, 84], fill=YELLOW, outline=INK, width=4)
    draw.text((1692, 46), str(gold), font=font(40), fill=INK)
    draw.text((1776, 56), "з." if lang == "ru" else "G", font=font(26), fill=INK)
    panel(draw, (40, 30, 360, 100), BLUE, border=6, skew=16)
    ctext(draw, 200, 52, stats_btn, fit_font(draw, stats_btn, 290, 30))

    # --- ряд экипировки: полные карточки
    draw.text((70, 128), eq_lab, font=font(30), fill=YELLOW)
    slots = [("РУКА 1", "grom"), ("РУКА 2", None), ("ПЛЕЧО 1", "lock3"),
             ("ПЛЕЧО 2", "lock3"), ("СПИНА", "lock5")]
    sw, sh, sgap = 330, 440, 24
    for i, (sl_name, content) in enumerate(slots):
        equipped_card(draw, img, 60 + i * (sw + sgap), 168, sw, sh, sl_name, content, lang)

    # --- блок продажи оружия (только оружие, заполнение пустых слотов)
    draw.text((70, 632), sale_lab, font=font(28), fill=YELLOW)
    panel(draw, (420, 628, 660, 672), BLUE, border=5, skew=12)
    ctext(draw, 540, 634, reroll_sale, fit_font(draw, reroll_sale, 220, 22))
    grom = os.path.join(ROOT, "grom_cutout.png")
    sale_weapons = [("ЦЕПНЫЕ ДИСКИ", "Энерго · диски · руки", "50 з.", None),
                    ("МЯСОРУБКА", "Огнестрел · дробовик · руки", "40 з.", None)]
    for i, (nm, sub, pr, art) in enumerate(sale_weapons):
        sale_weapon_card(draw, img, 60 + i * 310, 684, 290, 326, nm, sub, pr, art, lang)

    # --- витрина предметов: полные карточки с описаниями
    draw.text((700, 632), show_lab, font=font(28), fill=YELLOW)
    panel(draw, (1050, 628, 1290, 672), BLUE, border=5, skew=12)
    ctext(draw, 1170, 634, reroll_show, fit_font(draw, reroll_show, 220, 22))
    panel(draw, (1500, 628, 1810, 672), GREEN, border=5, skew=12)
    ctext(draw, 1655, 634, myitems_btn, fit_font(draw, myitems_btn, 290, 22))
    items = [
        ("♥", "Пирожное от благодарных жителей",
         "Жители района испекли по случаю спасения. +10 к максимуму ОЗ и мгновенное лечение на 10. −2 % ко всему урону.",
         "20 з.", GREEN),
        ("▲", "Термитная паста",
         "Свойства, открытые в гараже. +3 к стихийному урону. −2 к дальнему урону.",
         "24 з.", GREEN),
        ("↯", "Рефлексы супергероя",
         "Тело реагирует раньше мысли. +5 % уклонения. Прок: 50 % исцелиться на 4 ОЗ при уклонении.",
         "65 з.", BLUE),
    ]
    for i, (sym, nm, desc, pr, rc) in enumerate(items):
        sale_item_card(draw, 700 + i * 395, 684, 380, 326, sym, nm, desc, pr, rc, lang)

    panel(draw, (W // 2 - 220, 1024, W // 2 + 220, 1076), ORANGE, border=8, skew=20)
    ctext(draw, W // 2, 1030, nxt, font(38))

    # --- оверлей характеристик персонажа
    if state == "stats":
        ov = Image.new("RGBA", (W, H), (10, 10, 16, 150))
        img.paste(ov, (0, 0), ov)
        draw = ImageDraw.Draw(img)
        ox0, oy0, ox1, oy1 = 400, 130, 1520, 960
        panel(draw, (ox0, oy0, ox1, oy1), PAPER, border=10, skew=20)
        htitle = "ХАРАКТЕРИСТИКИ — TARANTUL · БЛИЖНИЙ БОЙ" if lang == "ru" \
            else "STATS — TARANTUL · MELEE"
        ctext(draw, (ox0 + ox1) // 2, oy0 + 26, htitle, fit_font(draw, htitle, 1000, 36))
        stat_rows = [
            ("ОЗ", "50", "+10 (Пирожное)"), ("Броня", "2", "+1 (специализация)"),
            ("Регенерация", "0", "—"), ("Скорость", "+0 %", "−10 % (спец.)"),
            ("Скорость атаки", "+0 %", "+5 % (специализация)"),
            ("Уклонение", "0 %", "+5 % (Рефлексы)"), ("Крит", "0 %", "—"),
            ("Кража жизни", "0 %", "—"),
            ("Урон: ближний", "0", "+2 (специализация)"), ("Урон: дальний", "0", "−3 (специализация)"),
            ("Урон: стихийный", "0", "—"), ("Урон: командование", "0", "−3 (специализация)"),
            ("Дальность атаки", "+0 %", "—"), ("Дальность сбора", "+0 %", "—"),
            ("Продолжительность", "+0 %", "—"), ("Самосовершенствование", "0", "—"),
        ]
        for i, (k, v, src) in enumerate(stat_rows):
            col = i // 8
            row = i % 8
            x = ox0 + 60 + col * 540
            y = oy0 + 100 + row * 62
            draw.text((x, y), k, font=font(21), fill=INK)
            b = draw.textbbox((0, 0), v, font=font(21))
            draw.text((x + 290 - (b[2] - b[0]), y), v, font=font(21), fill=INK)
            draw.text((x + 308, y + 4), src, font=font(15), fill=(110, 108, 100))
        hint = "Закрыть — клик по фону или ESC" if lang == "ru" else "Close — click outside or ESC"
        ctext(draw, (ox0 + ox1) // 2, oy1 - 56, hint, font(22), fill=(110, 108, 100))

    # --- оверлей «Мои предметы»
    if state == "items":
        ov = Image.new("RGBA", (W, H), (10, 10, 16, 150))
        img.paste(ov, (0, 0), ov)
        draw = ImageDraw.Draw(img)
        ox0, oy0, ox1, oy1 = 520, 200, 1400, 900
        panel(draw, (ox0, oy0, ox1, oy1), PAPER, border=10, skew=20)
        htitle = "МОИ ПРЕДМЕТЫ" if lang == "ru" else "MY ITEMS"
        ctext(draw, (ox0 + ox1) // 2, oy0 + 24, htitle, font(40))
        owned = [
            ("♥", "Пирожное от благодарных жителей", "×1", GREEN,
             "+10 ОЗ, лечение 10 / −2 % урон"),
            ("▲", "Термитная паста", "×2", GREEN,
             "+6 стихийный / −4 дальний"),
            ("▶", "Тренировочный монтаж", "×1", GREEN,
             "+2 Самосовершенствование / −2 % скорость атаки"),
        ]
        for i, (sym, nm, cnt, rc, eff) in enumerate(owned):
            y = oy0 + 110 + i * 130
            panel(draw, (ox0 + 40, y, ox1 - 40, y + 110), (228, 225, 214), border=5, skew=10)
            item_glyph(draw, ox0 + 105, y + 55, 34, sym, rc)
            draw.text((ox0 + 170, y + 18), nm + "  " + cnt, font=font(26), fill=INK)
            draw.text((ox0 + 170, y + 62), eff, font=font(21), fill=(70, 68, 62))
        note = "Предметы не продаются (как в Brotato). Копии стекаются." if lang == "ru" \
            else "Items can't be sold (as in Brotato). Copies stack."
        ctext(draw, (ox0 + ox1) // 2, oy1 - 60, note, font(21), fill=(110, 108, 100))

    suffix = {"normal": "", "stats": "stats_", "items": "items_"}[state]
    out = os.path.join(ROOT, f"shop_{suffix}{lang}.jpg")
    img.save(out, quality=92)
    print(out)


if __name__ == "__main__":
    cut_portraits()
    hero_select("ru")
    weapon_cards("ru")
    difficulty_loadout("ru")
    shop_screen("ru")
    shop_screen("ru", state="stats")
    shop_screen("ru", state="items")
