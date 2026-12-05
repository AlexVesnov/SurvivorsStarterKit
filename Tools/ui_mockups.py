# Мокапы UI: 3 варианта карточки оружия + заголовок меню (стиль «комикс»).
import math
import os

from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = r"C:\Users\Alex Vesnov\Documents\Kimi\Workspaces\Superhero survivors"
OUT = os.path.join(ROOT, "документы", "ui-мокапы")
os.makedirs(OUT, exist_ok=True)
F_IMPACT = r"C:\Windows\Fonts\impact.ttf"
F_COMIC = r"C:\Windows\Fonts\comicbd.ttf"
F_ARIAL = r"C:\Windows\Fonts\arialbd.ttf"

GROM_SRC = r"C:\Users\Alex Vesnov\Desktop\multiview_1_9ad9d32b-af1a-443c-a289-a1c39866188a.png"


def font(path, size):
    return ImageFont.truetype(path, size)


def cutout(src_path, thresh=236):
    im = Image.open(src_path).convert("RGBA")
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            m = max(r, g, b)
            if m > thresh:
                px[x, y] = (r, g, b, 0)
            elif m > thresh - 24:
                px[x, y] = (r, g, b, int(255 * (thresh - m) / 24))
    bbox = im.getbbox()
    return im.crop(bbox)


def halftone_dots(draw, box, color, step=14, rmax=3.2, fade=None):
    x0, y0, x1, y1 = box
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    maxd = math.hypot((x1 - x0) / 2, (y1 - y0) / 2)
    for yy in range(int(y0), int(y1), step):
        for xx in range(int(x0), int(x1), step):
            d = math.hypot(xx - cx, yy - cy) / maxd
            r = rmax * (1.0 - d) if fade else rmax
            if r > 0.4:
                draw.ellipse([xx - r, yy - r, xx + r, yy + r], fill=color)


def starburst(draw, cx, cy, r_out, r_in, n, fill, rot=0.0):
    pts = []
    for i in range(n * 2):
        ang = math.pi * i / n + rot
        r = r_out if i % 2 == 0 else r_in
        pts.append((cx + r * math.cos(ang), cy + r * math.sin(ang)))
    draw.polygon(pts, fill=fill)


def text_center(draw, cx, y, s, f, fill, stroke=0, scolor=(0, 0, 0)):
    bb = draw.textbbox((0, 0), s, font=f, stroke_width=stroke)
    draw.text((cx - (bb[2] - bb[0]) / 2 - bb[0], y), s, font=f, fill=fill,
              stroke_width=stroke, stroke_fill=scolor)


def paste_fit(base, art, box, pad=18):
    x0, y0, x1, y1 = box
    w, h = x1 - x0 - 2 * pad, y1 - y0 - 2 * pad
    scale = min(w / art.width, h / art.height)
    art2 = art.resize((int(art.width * scale), int(art.height * scale)), Image.LANCZOS)
    base.alpha_composite(art2, (int(x0 + (x1 - x0 - art2.width) / 2),
                                int(y0 + (y1 - y0 - art2.height) / 2)))


STATS = [("DMG", "12"), ("RPM", "300"), ("RANGE", "18 m"), ("CRIT", "5%")]
DESC = "Reliable twin-barrel sidearm.\nThe hero's trusty first tool."


def draw_stats_block(d, x, y, ink, accent, body_f):
    for name, val in STATS:
        d.text((x, y), name, font=body_f, fill=accent)
        d.text((x + 118, y), val, font=body_f, fill=ink)
        y += 34
    return y


# ---------- Вариант A: классический комикс (бумага + жёлтый баннер) ----------
def card_a(art):
    W, H = 380, 540
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    paper, ink, yellow, red = (255, 247, 230), (24, 22, 20), (255, 204, 41), (214, 48, 49)
    d.rounded_rectangle([4, 4, W - 4, H - 4], 18, fill=paper, outline=ink, width=7)
    halftone_dots(d, (16, 16, W - 16, H - 16), (24, 22, 20, 26), step=15, rmax=2.6, fade=True)
    # окно арта
    d.rounded_rectangle([24, 22, W - 24, 252], 10, fill=(255, 255, 255), outline=ink, width=5)
    d.rectangle([24, 22, 74, 252], fill=(233, 240, 247))
    paste_fit(im, art, (24, 22, W - 24, 252))
    d.rounded_rectangle([24, 22, W - 24, 252], 10, outline=ink, width=5)
    # баннер названия (скошенный)
    d.polygon([(20, 272), (W - 20, 262), (W - 20, 302), (20, 312)], fill=yellow, outline=ink, width=4)
    text_center(d, W / 2, 266, "GROM", font(F_IMPACT, 34), ink)
    d.text((30, 324), "STARTER PISTOL  ·  RANK 1", font=font(F_ARIAL, 13), fill=red)
    y = draw_stats_block(d, 30, 354, ink, red, font(F_ARIAL, 15))
    for i, line in enumerate(DESC.split("\n")):
        d.text((30, y + 6 + i * 22), line, font=font(F_COMIC, 15), fill=ink)
    return im


# ---------- Вариант B: тёмный «экшн» (неон, скоростные линии) ----------
def card_b(art):
    W, H = 380, 540
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    bg, cyan, red, white = (18, 22, 34), (66, 230, 255), (255, 70, 70), (240, 244, 250)
    d.rounded_rectangle([4, 4, W - 4, H - 4], 10, fill=bg, outline=cyan, width=4)
    for i in range(7):  # скоростные линии сверху
        y = 30 + i * 9
        d.line([(30, y), (30 + 90 - i * 11, y)], fill=(66, 230, 255, 130 - i * 16), width=3)
    d.rectangle([24, 22, W - 24, 252], outline=(255, 255, 255, 60), width=1)
    paste_fit(im, art, (24, 22, W - 24, 252))
    d.line([(0, 274), (W, 274)], fill=red, width=5)
    d.text((28, 288), "GROM", font=font(F_IMPACT, 38), fill=white)
    d.text((30, 340), "STARTER PISTOL  ·  RANK 1", font=font(F_ARIAL, 13), fill=cyan)
    y = 370
    for name, val in STATS:
        d.text((30, y), name, font=font(F_ARIAL, 15), fill=cyan)
        d.text((150, y), val, font=font(F_ARIAL, 15), fill=white)
        y += 32
    for i, line in enumerate(DESC.split("\n")):
        d.text((30, y + 4 + i * 21), line, font=font(F_COMIC, 14), fill=(200, 208, 220))
    return im


# ---------- Вариант C: поп-арт (бёрст за артом, красный/синий) ----------
def card_c(art):
    W, H = 380, 540
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    white, ink, red, blue = (255, 255, 255), (20, 20, 24), (228, 40, 55), (36, 84, 200)
    d.rounded_rectangle([4, 4, W - 4, H - 4], 18, fill=white, outline=ink, width=7)
    halftone_dots(d, (10, 10, W - 10, 130), (36, 84, 200, 40), step=12, rmax=3.0, fade=True)
    starburst(d, W / 2, 138, 172, 126, 14, (255, 214, 66), rot=0.12)
    starburst(d, W / 2, 138, 172, 126, 14, red, rot=0.12 + math.pi / 14)  # половинки лучей
    d.pieslice([W / 2 - 172, 138 - 172, W / 2 + 172, 138 + 172], -90, 90, fill=(255, 214, 66))
    paste_fit(im, art, (24, 22, W - 24, 254), pad=26)
    d.rounded_rectangle([24, 22, W - 24, 254], 14, outline=ink, width=5)
    d.rectangle([24, 272, W - 24, 322], fill=blue, outline=ink, width=4)
    text_center(d, W / 2, 277, "GROM", font(F_IMPACT, 33), white)
    d.text((30, 336), "STARTER PISTOL  ·  RANK 1", font=font(F_ARIAL, 13), fill=red)
    y = draw_stats_block(d, 30, 366, ink, blue, font(F_ARIAL, 15))
    for i, line in enumerate(DESC.split("\n")):
        d.text((30, y + 6 + i * 22), line, font=font(F_COMIC, 15), fill=ink)
    return im


# ---------- Заголовок меню ----------
def menu_title():
    W, H = 1280, 720
    im = Image.new("RGBA", (W, H), (16, 18, 30, 255))
    d = ImageDraw.Draw(im)
    halftone_dots(d, (0, 0, W, H), (255, 255, 255, 14), step=18, rmax=2.2, fade=True)
    cx, cy = W / 2, 250
    starburst(d, cx + 10, cy + 12, 300, 210, 12, (0, 0, 0, 160))  # тень
    starburst(d, cx, cy, 300, 210, 12, (255, 204, 41))
    starburst(d, cx, cy, 300, 210, 12, (228, 40, 55), rot=math.pi / 12)  # контрастные лучи
    # маска: красные лучи только частично — рисуем повторно жёлтый поверх левой половины
    d.pieslice([cx - 300, cy - 300, cx + 300, cy + 300], 90, 270, fill=(255, 204, 41))
    text_center(d, cx, 190, "SUPERHERO", font(F_IMPACT, 96), (255, 255, 255),
                stroke=6, scolor=(20, 20, 24))
    text_center(d, cx, 296, "SURVIVORS", font(F_IMPACT, 96), (255, 255, 255),
                stroke=6, scolor=(20, 20, 24))
    for i, (label, _) in enumerate([("NEW RUN", None), ("CONTINUE", None),
                                    ("SETTINGS", None), ("QUIT", None)]):
        bx0, by0 = W / 2 - 190, 470 + i * 0  # вертикальный стек ниже
    y = 480
    for label in ["NEW RUN", "CONTINUE", "SETTINGS"]:
        d.rounded_rectangle([W / 2 - 200, y, W / 2 + 200, y + 54], 10,
                            fill=(255, 255, 255), outline=(20, 20, 24), width=5)
        text_center(d, W / 2, y + 8, label, font(F_IMPACT, 30), (20, 20, 24))
        y += 70
    return im


art = cutout(GROM_SRC)
art.save(os.path.join(OUT, "grom_cutout.png"))
cards = [("A_classic", card_a), ("B_dark", card_b), ("C_popart", card_c)]
sheet = Image.new("RGBA", (380 * 3 + 80, 600), (60, 60, 66, 255))
for i, (name, fn) in enumerate(cards):
    c = fn(art)
    c.save(os.path.join(OUT, f"card_{name}.png"))
    sheet.alpha_composite(c, (30 + i * 400, 30))
sheet.convert("RGB").save(os.path.join(OUT, "cards_overview.jpg"), quality=92)
menu_title().convert("RGB").save(os.path.join(OUT, "menu_title.jpg"), quality=92)
print("saved to", OUT)
for f in sorted(os.listdir(OUT)):
    print(" ", f)
