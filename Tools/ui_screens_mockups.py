# -*- coding: utf-8 -*-
"""Мокапы UI в комикс-стиле: выбор героя, карточки оружия, сложность + стартовое оружие.

Все тексты — динамические (словарь LANG), шрифты временные (Comic Sans/Impact),
финальные: Bangers + Russo One. Арты героев нарезаны из обложки меню.
Соответствует состоянию-проекта.md: шаблон характеристик M8, специализации
героя (25.11), шкалы урона (ближний/дальний/стихийный/командование).
"""
from PIL import Image, ImageDraw, ImageFont
import os

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "документы", "ui-мокапы")
REFS = os.path.join(ROOT, "refs")

FONTS = [r"C:\Windows\Fonts\comicbd.ttf", r"C:\Windows\Fonts\comic.ttf",
         r"C:\Windows\Fonts\impact.ttf"]

INK = (20, 20, 24)
PAPER = (242, 234, 214)
YELLOW = (255, 209, 63)
ORANGE = (255, 120, 40)
BLUE = (90, 190, 255)
RED = (230, 60, 60)
GREEN = (110, 200, 110)
GRAY = (150, 152, 160)
BUFF = (60, 170, 80)
DEBUFF = (220, 70, 60)
DARKPANEL = (32, 34, 44)

W, H = 1920, 1080


def font(px, bold=True):
    for p in FONTS:
        try:
            return ImageFont.truetype(p, px)
        except OSError:
            continue
    return ImageFont.load_default()


def fit_font(draw, text, max_w, start_px):
    px = start_px
    while px > 10:
        f = font(px)
        if draw.textbbox((0, 0), text, font=f)[2] <= max_w:
            return f
        px -= 2
    return font(10)


def halftone_bg(draw, W, H, dot=26, color=(58, 62, 78)):
    draw.rectangle([0, 0, W, H], fill=(40, 43, 56))
    for y in range(0, H, dot):
        for x in range(0, W, dot):
            d = max(2, int(6 * (1 - min(x, W - x, y, H - y) / (0.45 * min(W, H)))))
            if d > 2:
                draw.ellipse([x - d, y - d, x + d, y + d], fill=color)


def panel(draw, box, fill, border=8, skew=16, inner=True):
    x0, y0, x1, y1 = box
    pts = [(x0 + skew, y0), (x1, y0), (x1 - skew, y1), (x0, y1)]
    draw.polygon(pts, fill=fill, outline=INK)
    draw.line(pts + [pts[0]], fill=INK, width=border)
    if inner:
        i = border + 4
        pts2 = [(x0 + skew + i, y0 + i), (x1 - i, y0 + i), (x1 - skew - i, y1 - i), (x0 + i, y1 - i)]
        draw.line(pts2 + [pts2[0]], fill=INK, width=2)
    return pts


def ctext(draw, cx, y, text, f, fill=INK):
    b = draw.textbbox((0, 0), text, font=f)
    draw.text((cx - (b[2] - b[0]) / 2 - b[0], y), text, font=f, fill=fill)


def wrap(draw, text, f, max_w, max_lines=4):
    words = text.split()
    lines, cur = [], ""
    for w_ in words:
        t = (cur + " " + w_).strip()
        if draw.textbbox((0, 0), t, font=f)[2] > max_w:
            lines.append(cur)
            cur = w_
        else:
            cur = t
        if len(lines) >= max_lines:
            break
    if cur and len(lines) < max_lines:
        lines.append(cur)
    return lines


# ------------------------------------------------------------------ портреты
def cut_portraits():
    im = Image.open(os.path.join(REFS, "menu_reference.png")).convert("RGB")
    crops = {
        "elementalist": (0.02, 0.28, 0.33, 0.77),
        "oma":          (0.26, 0.30, 0.56, 0.77),
        "tarantul":     (0.48, 0.38, 0.77, 0.77),
        "deadpool":     (0.70, 0.30, 1.00, 0.77),
    }
    for name, (a, b, c, d) in crops.items():
        im.crop((int(a * 1024), int(b * 1024), int(c * 1024), int(d * 1024))).save(
            os.path.join(REFS, f"portrait_{name}.png"))


HEROES = [
    # (ключ, имя RU, титул RU, имя EN, титул EN, цвет акцента, статы M8)
    ("oma",          "ONE-MAN ARMY", "Бронированный штурмовик", "ONE-MAN ARMY", "Armored assault trooper", BLUE,   (8, 6, 4, 9, 2)),
    ("tarantul",     "TARANTUL",     "Мастер уклонения",        "TARANTUL",     "Evasion master",          RED,    (6, 7, 9, 3, 4)),
    ("deadpool",     "РИКОШЕТ",      "Наёмник-неуязвимый",      "RICOCHET",     "Unkillable mercenary",    ORANGE, (9, 7, 6, 4, 3)),
    ("elementalist", "ЭЛЕМЕНТАЛИСТ", "Повелитель стихий",       "ELEMENTALIST", "Master of the elements",  GREEN,  (4, 10, 5, 2, 5)),
]

# Базовые характеристики M8 (черновые значения, согласовать с балансом)
HERO_STATS_RU = ["ОЗ", "БРОНЯ", "РЕГЕН", "СКОРОСТЬ", "УКЛОНЕНИЕ", "КРИТ"]
HERO_STATS_EN = ["HP", "ARMOR", "REGEN", "SPEED", "DODGE", "CRIT"]

SPECS_RU = [
    ("СБАЛАНСИРОВАННАЯ", ["+2 брони"]),
    ("СТРЕЛКОВАЯ",       ["+1 дальний урон", "+10 % дальность атаки",
                         "−5 ближний урон", "−10 % скорость передвижения"]),
    ("БЛИЖНИЙ БОЙ",      ["+2 ближний урон", "+1 брони", "+5 % скорость атаки",
                         "−3 дальний урон", "−3 командование"]),
    ("ТЕХНОЛОГИЧНАЯ",   ["+3 стихийный урон", "+1 регенерация",
                         "−2 брони", "−5 % скорость передвижения"]),
]
SPECS_EN = [
    ("BALANCED",  ["+2 armor"]),
    ("RANGED",    ["+1 ranged damage", "+10 % attack range",
                   "−5 melee damage", "−10 % move speed"]),
    ("MELEE",     ["+2 melee damage", "+1 armor", "+5 % attack speed",
                   "−3 ranged damage", "−3 command"]),
    ("TECH",      ["+3 elemental damage", "+1 regen",
                   "−2 armor", "−5 % move speed"]),
]


def spec_icon(draw, cx, cy, r, i, active):
    """Иконки специализаций: 0 сбаланс.-щит, 1 стрелок-прицел, 2 мечи, 3 тех-шестерёнка."""
    col = YELLOW if active else (110, 114, 132)
    t = INK if active else (40, 43, 56)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col, outline=INK, width=5)
    if i == 0:  # щит
        draw.polygon([(cx, cy - r * 0.55), (cx + r * 0.45, cy - r * 0.35),
                      (cx + r * 0.45, cy + r * 0.15), (cx, cy + r * 0.6),
                      (cx - r * 0.45, cy + r * 0.15), (cx - r * 0.45, cy - r * 0.35)],
                     fill=t)
    elif i == 1:  # прицел
        draw.ellipse([cx - r * 0.5, cy - r * 0.5, cx + r * 0.5, cy + r * 0.5],
                     outline=t, width=6)
        draw.line([(cx - r * 0.75, cy), (cx + r * 0.75, cy)], fill=t, width=6)
        draw.line([(cx, cy - r * 0.75), (cx, cy + r * 0.75)], fill=t, width=6)
    elif i == 2:  # скрещенные мечи
        draw.line([(cx - r * 0.5, cy - r * 0.5), (cx + r * 0.4, cy + r * 0.4)], fill=t, width=7)
        draw.line([(cx + r * 0.5, cy - r * 0.5), (cx - r * 0.4, cy + r * 0.4)], fill=t, width=7)
        draw.line([(cx - r * 0.55, cy + r * 0.15), (cx - r * 0.15, cy + r * 0.55)], fill=t, width=6)
        draw.line([(cx + r * 0.55, cy + r * 0.15), (cx + r * 0.15, cy + r * 0.55)], fill=t, width=6)
    else:  # шестерёнка
        import math
        for k in range(8):
            a = k * math.pi / 4
            x0, y0 = cx + math.cos(a) * r * 0.62, cy + math.sin(a) * r * 0.62
            x1, y1 = cx + math.cos(a) * r * 0.85, cy + math.sin(a) * r * 0.85
            draw.line([(x0, y0), (x1, y1)], fill=t, width=7)
        draw.ellipse([cx - r * 0.42, cy - r * 0.42, cx + r * 0.42, cy + r * 0.42],
                     outline=t, width=6)


def hero_select(lang="ru"):
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)

    title = "ВЫБОР ГЕРОЯ" if lang == "ru" else "SELECT YOUR HERO"
    fight = "В БОЙ!" if lang == "ru" else "FIGHT!"
    back = "НАЗАД" if lang == "ru" else "BACK"
    speclab = "СПЕЦИАЛИЗАЦИЯ" if lang == "ru" else "SPECIALIZATION"
    stats_lab = HERO_STATS_RU if lang == "ru" else HERO_STATS_EN
    specs = SPECS_RU if lang == "ru" else SPECS_EN

    panel(draw, (W // 2 - 330, 24, W // 2 + 330, 116), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 40, title, font(52))

    sel = 1
    # --- левая колонка: ростер
    rx0, ry0, rw, rh, rgap = 40, 150, 320, 190, 20
    for i, (key, nm_ru, tt_ru, nm_en, tt_en, accent, stats) in enumerate(HEROES):
        nm = nm_ru if lang == "ru" else nm_en
        y = ry0 + i * (rh + rgap)
        fill = YELLOW if i == sel else (70, 74, 92)
        tcol = INK if i == sel else PAPER
        panel(draw, (rx0, y, rx0 + rw, y + rh), fill, border=8 if i == sel else 5, skew=18)
        p = Image.open(os.path.join(REFS, f"portrait_{key}.png")).resize((int(rh * 0.95), rh - 36))
        img.paste(p, (rx0 + 18, y + 18))
        f = fit_font(draw, nm, rw - int(rh * 0.95) - 50, 30)
        draw.text((rx0 + rh * 0.95 + 26, y + rh / 2 - 42), nm, font=f, fill=tcol)
        draw.text((rx0 + rh * 0.95 + 26, y + rh / 2 + 8), f"#{i+1}", font=font(28), fill=tcol)

    # --- центр: большой портрет
    cx0, cy0, cx1, cy1 = 400, 150, 1210, 960
    panel(draw, (cx0, cy0, cx1, cy1), PAPER, border=10, skew=22)
    key = HEROES[sel][0]
    p = Image.open(os.path.join(REFS, f"portrait_{key}.png"))
    tw, th = cx1 - cx0 - 90, cy1 - cy0 - 100
    s = min(tw / p.width, th / p.height)
    p = p.resize((int(p.width * s), int(p.height * s)))
    img.paste(p, (cx0 + (cx1 - cx0 - p.width) // 2, cy0 + 40))

    # --- правая колонка
    px0, px1 = 1250, 1880
    nm = HEROES[sel][1] if lang == "ru" else HEROES[sel][3]
    tt = HEROES[sel][2] if lang == "ru" else HEROES[sel][4]
    panel(draw, (px0, 150, px1, 290), HEROES[sel][5], border=8, skew=20)
    ctext(draw, (px0 + px1) // 2, 164, nm, font(44))
    ctext(draw, (px0 + px1) // 2, 232, tt, font(28))

    # базовые характеристики M8 (компактно, 2 колонки по 3)
    stats = HEROES[sel][6]
    panel(draw, (px0, 310, px1, 470), DARKPANEL, border=6, skew=20)
    for i, (lab, val) in enumerate(zip(stats_lab, stats)):
        col = i // 3
        row = i % 3
        x = px0 + 34 + col * 300
        y = 332 + row * 46
        draw.text((x, y), lab, font=font(22), fill=PAPER)
        bx0 = x + 148
        for s_i in range(10):
            c = YELLOW if s_i < val else (70, 74, 92)
            draw.rectangle([bx0 + s_i * 13, y + 6, bx0 + s_i * 13 + 9, y + 24], fill=c)

    # специализация: строка иконок + название/эффекты выбранной снизу
    panel(draw, (px0, 490, px1, 790), DARKPANEL, border=6, skew=20)
    draw.text((px0 + 36, 502), speclab, font=font(26), fill=YELLOW)
    spec_sel = 2
    icx = [px0 + 95 + i * 155 for i in range(4)]
    for i, (sname, mods) in enumerate(specs):
        spec_icon(draw, icx[i], 590, 40, i, i == spec_sel)
    sname, mods = specs[spec_sel]
    ctext(draw, (px0 + px1) // 2, 650, sname, font(30), fill=YELLOW)
    pos = [m for m in mods if m.startswith("+")]
    neg = [m for m in mods if m.startswith("−") or m.startswith("-")]
    lines = []
    if len(pos) > 2:
        lines.append("   ".join(pos[:2]))
        lines.extend(pos[2:])
    else:
        lines.extend(pos)
    lines.append("   ".join(neg))
    for j, ln in enumerate(lines[:3]):
        mx = px0 + 55
        draw.text((mx, 694 + j * 28), ln, font=font(19), fill=BUFF if ln.lstrip().startswith("+") else DEBUFF)

    # описание героя
    desc_ru = "Скользкий охотник. Высокий шанс уворота, контратаки, клинки и паутинные раскаты."
    desc_en = "Slippery hunter. High dodge chance, counterattacks, blades and web charges."
    panel(draw, (px0, 810, px1, 950), PAPER, border=6, skew=20)
    for j, ln in enumerate(wrap(draw, desc_ru if lang == "ru" else desc_en, font(22), px1 - px0 - 90, 3)):
        draw.text((px0 + 40, 828 + j * 34), ln, font=font(22), fill=INK)

    # --- низ: кнопки (не пересекаются с панелями)
    panel(draw, (620, 976, 1060, 1044), ORANGE, border=8, skew=20)
    ctext(draw, 840, 986, fight, font(42))
    panel(draw, (1120, 976, 1380, 1044), GRAY, border=6, skew=20)
    ctext(draw, 1250, 986, back, font(34))

    out = os.path.join(ROOT, f"hero_select_{lang}.jpg")
    img.save(out, quality=92)
    print(out)


# ------------------------------------------------------------------ карточки оружия
WEAPONS_RU = [
    ("ГРОМ",         "Огнестрел · пистолет · руки"),
    ("МЯСОРУБКА",    "Огнестрел · дробовик · руки"),
    ("ЦЕПНЫЕ ДИСКИ", "Энерго · диски · руки"),
    ("ЗАЛП",         "Огнестрел · ракеты · плечи"),
]
WEAPONS_EN = [
    ("GROM",        "Gun · pistol · hands"),
    ("MEATGRINDER", "Gun · shotgun · hands"),
    ("CHAIN DISCS", "Energy · discs · hands"),
    ("ZALP",        "Gun · rockets · shoulders"),
]
WSTATS_RU = [("УРОН", "12"), ("ПЕРЕЗАРЯДКА", "0.8 с"), ("ДАЛЬНОСТЬ", "12 м"), ("КРИТ", "5 %")]
WSTATS_EN = [("DMG", "12"), ("COOLDOWN", "0.8 s"), ("RANGE", "12 m"), ("CRIT", "5 %")]


def weapon_card(draw, img, x, y, cw, ch, name, sub, art_path, lang):
    panel(draw, (x, y, x + cw, y + ch), PAPER, border=10, skew=0)
    draw.rectangle([x + 8, y + 8, x + cw - 8, y + ch - 8], outline=GRAY, width=8)
    ax0, ay0, ax1, ay1 = x + 26, y + 26, x + cw - 26, y + int(ch * 0.52)
    draw.rectangle([ax0, ay0, ax1, ay1], fill=(228, 225, 214), outline=INK, width=4)
    if art_path and os.path.exists(art_path):
        a = Image.open(art_path).convert("RGB")
        s = min((ax1 - ax0) / a.width, (ay1 - ay0) / a.height)
        a = a.resize((int(a.width * s), int(a.height * s)))
        img.paste(a, (ax0 + (ax1 - ax0 - a.width) // 2, ay0 + (ay1 - ay0 - a.height) // 2))
    else:
        ctext(draw, (ax0 + ax1) // 2, (ay0 + ay1) // 2 - 20, "3D-ART", font(34), fill=(120, 116, 105))
        ctext(draw, (ax0 + ax1) // 2, (ay0 + ay1) // 2 + 22,
              "из Tripo" if lang == "ru" else "from Tripo", font(24), fill=(120, 116, 105))
    f = fit_font(draw, name, cw - 60, 40)
    ctext(draw, x + cw // 2, y + int(ch * 0.55), name, f)
    ctext(draw, x + cw // 2, y + int(ch * 0.63), sub, font(24), fill=(90, 88, 80))
    stats = WSTATS_RU if lang == "ru" else WSTATS_EN
    for i, (k, v) in enumerate(stats):
        yy = y + int(ch * 0.71) + i * 34
        draw.text((x + 34, yy), k, font=font(22), fill=(70, 68, 62))
        b = draw.textbbox((0, 0), v, font=font(22))
        draw.text((x + cw - 44 - (b[2] - b[0]), yy), v, font=font(22), fill=INK)


def weapon_cards(lang="ru"):
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    title = "ВЫБОР ОРУЖИЯ" if lang == "ru" else "SELECT WEAPON"
    panel(draw, (W // 2 - 330, 24, W // 2 + 330, 116), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 40, title, font(52))

    data = WEAPONS_RU if lang == "ru" else WEAPONS_EN
    cw, ch = 420, 640
    gap = (W - 4 * cw) // 5
    grom = os.path.join(ROOT, "grom_cutout.png")
    for i, (name, sub) in enumerate(data):
        x = gap + i * (cw + gap)
        weapon_card(draw, img, x, 200, cw, ch, name, sub, grom if i == 0 else None, lang)

    hint = ("У каждого героя 2 руки + 2 плеча + спина — до 5 модулей. "
            "Способности Элементалиста — его «оружие» и выбираются здесь же.")
    if lang == "en":
        hint = ("Each hero: 2 hands + 2 shoulders + back — up to 5 modules. "
                "Elementalist abilities are his 'weapons' and are picked here too.")
    ctext(draw, W // 2, 900, hint, font(28), fill=PAPER)
    out = os.path.join(ROOT, f"weapon_cards_{lang}.jpg")
    img.save(out, quality=92)
    print(out)


# ------------------------------------------------------------------ сложность + старт
DIFF_RU = [
    ("НОВИЧОК", "Враги со слабым здоровьем, орд нет", GRAY),
    ("ОПЫТНЫЙ", "Стандартный баланс, как задумано", BLUE),
    ("ВЕТЕРАН", "Больше врагов, орды появляются раньше", ORANGE),
    ("ЭЛИТА", "Элиты чаще и жёстче, награды выше", (170, 110, 220)),
    ("ЛЕГЕНДА", "Всё сразу: орды, элиты, предел выживания", RED),
]
DIFF_EN = [
    ("ROOKIE",  "Weak enemies, no hordes", GRAY),
    ("SKILLED", "Standard balance, as designed", BLUE),
    ("VETERAN", "More enemies, hordes appear earlier", ORANGE),
    ("ELITE",   "Elites more often and tougher, better loot", (170, 110, 220)),
    ("LEGEND",  "Everything at once: hordes, elites, survival limit", RED),
]


def difficulty_loadout(lang="ru"):
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    halftone_bg(draw, W, H)
    title = "СЛОЖНОСТЬ И СТАРТОВОЕ ОРУЖИЕ" if lang == "ru" else "DIFFICULTY AND STARTING WEAPON"
    start = "НАЧАТЬ ЗАБЕГ" if lang == "ru" else "START RUN"
    difflab = "СЛОЖНОСТЬ" if lang == "ru" else "DIFFICULTY"
    weplab = "СТАРТОВОЕ ОРУЖИЕ" if lang == "ru" else "STARTING WEAPON"
    diffs = DIFF_RU if lang == "ru" else DIFF_EN

    panel(draw, (W // 2 - 480, 24, W // 2 + 480, 116), YELLOW, border=8, skew=24)
    ctext(draw, W // 2, 40, title, fit_font(draw, title, 920, 48))

    # левая колонка: сложность (5 уровней, Brotato-стиль: враги/орды/элиты)
    dx0, dx1 = 60, 820
    panel(draw, (dx0, 150, dx1, 220), BLUE, border=8, skew=20)
    ctext(draw, (dx0 + dx1) // 2, 158, difflab, font(40))
    sel = 1
    for i, (dname, ddesc, col) in enumerate(diffs):
        y = 244 + i * 138
        active = (i == sel)
        fill = col if active else (70, 74, 92)
        tcol = INK if active else PAPER
        panel(draw, (dx0, y, dx1, y + 120), fill, border=8 if active else 5, skew=20)
        draw.text((dx0 + 50, y + 12), dname, font=font(34), fill=tcol)
        for j, ln in enumerate(wrap(draw, ddesc, font(22), dx1 - dx0 - 110, 2)):
            draw.text((dx0 + 50, y + 62 + j * 27), ln, font=font(22), fill=tcol)

    # правая зона: строка иконок оружия + большая карточка выбранного
    wx0, wx1 = 880, 1880
    panel(draw, (wx0, 150, wx1, 220), ORANGE, border=8, skew=20)
    ctext(draw, (wx0 + wx1) // 2, 158, weplab, font(40))
    data = WEAPONS_RU if lang == "ru" else WEAPONS_EN
    grom = os.path.join(ROOT, "grom_cutout.png")
    wsel = 0
    iw, ih, igap = 150, 120, 30
    row_w = len(data) * iw + (len(data) - 1) * igap
    ix = wx0 + (wx1 - wx0 - row_w) // 2
    for i, (name, sub) in enumerate(data):
        x = ix + i * (iw + igap)
        active = (i == wsel)
        panel(draw, (x, 250, x + iw, 250 + ih), YELLOW if active else (70, 74, 92),
              border=7 if active else 4, skew=10)
        if i == 0 and os.path.exists(grom):
            a = Image.open(grom).convert("RGB")
            s = min((iw - 30) / a.width, (ih - 30) / a.height)
            a = a.resize((int(a.width * s), int(a.height * s)))
            img.paste(a, (x + (iw - a.width) // 2, 250 + (ih - a.height) // 2))
        else:
            ctext(draw, x + iw // 2, 280, "ART", font(30),
                  fill=INK if active else (120, 118, 110))
        f = fit_font(draw, name, iw - 16, 20)
        ctext(draw, x + iw // 2, 250 + ih - 34, name, f, fill=INK if active else PAPER)

    name, sub = data[wsel]
    weapon_card(draw, img, wx0 + (wx1 - wx0 - 450) // 2, 410, 450, 560, name, sub,
                grom if wsel == 0 else None, lang)

    hint = ("Модификаторы сложности — черновик (Brotato-стиль: враги, орды, элиты). "
            "Ранги левел-апа не сдвигаются (M9.1).")
    if lang == "en":
        hint = ("Difficulty modifiers are a draft (Brotato-style: enemies, hordes, elites). "
                "Level-up rarities unaffected (M9.1).")
    for j, ln in enumerate(wrap(draw, hint, font(18), dx1 - dx0 - 20, 2)):
        draw.text((dx0 + 10, 956 + j * 24), ln, font=font(18), fill=PAPER)

    panel(draw, (W // 2 - 260, 990, W // 2 + 260, 1058), ORANGE, border=8, skew=20)
    ctext(draw, W // 2, 998, start, font(42))

    out = os.path.join(ROOT, f"difficulty_loadout_{lang}.jpg")
    img.save(out, quality=92)
    print(out)


