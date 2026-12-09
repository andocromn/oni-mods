"""Draws original Workshop preview images for the oni-mods repo (no game art)."""
import math
import random
import sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# Usage: python tools/make_previews.py .   (run from the repo root; needs Pillow)
OUT = sys.argv[1]  # repo root
S = 1024           # draw at 2x, save at 512
FONTS = "C:/Windows/Fonts/"


def font(name, size):
    return ImageFont.truetype(FONTS + name, size)


def gradient(top, bottom):
    img = Image.new("RGBA", (S, S))
    d = ImageDraw.Draw(img)
    for y in range(S):
        t = y / (S - 1)
        d.line([(0, y), (S, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(top, bottom)) + (255,))
    return img


def glow(img, box, color, radius):
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).ellipse(box, fill=color)
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(radius)))


def title(img, lines, accent):
    """Dark band along the bottom with the mod name."""
    band = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(band)
    top = S - 70 - 118 * len(lines)
    d.rectangle([0, top, S, S], fill=(10, 12, 20, 215))
    d.rectangle([0, top, S, top + 10], fill=accent + (255,))
    img.alpha_composite(band)
    d = ImageDraw.Draw(img)
    y = top + 42
    for text in lines:
        size = 112
        f = font("seguibl.ttf", size)
        while d.textlength(text, font=f) > S - 100:
            size -= 4
            f = font("seguibl.ttf", size)
        w = d.textlength(text, font=f)
        x = (S - w) / 2
        d.text((x + 5, y + 6), text, font=f, fill=(0, 0, 0, 200))
        d.text((x, y), text, font=f, fill=(255, 255, 255, 255))
        y += 118
    return top


def finish(img, path):
    img.convert("RGB").resize((512, 512), Image.LANCZOS).save(path, optimize=True)
    print("wrote", path)


# ---------------------------------------------------------------- Geyser Calculation
def geyser_calculation():
    rnd = random.Random(3)
    img = gradient((18, 44, 78), (8, 18, 36))
    glow(img, (40, 20, 600, 580), (90, 170, 255, 90), 90)
    d = ImageDraw.Draw(img)

    # steam plume
    plume = Image.new("RGBA", img.size, (0, 0, 0, 0))
    p = ImageDraw.Draw(plume)
    for i in range(46):
        t = i / 45
        cx = 300 + math.sin(t * 5) * 40 * t + rnd.uniform(-30, 30) * t
        cy = 520 - t * 470
        r = 40 + t * 120 + rnd.uniform(-15, 15)
        shade = int(235 - t * 40)
        p.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(shade, shade + 8, 255, int(200 - t * 110)))
    img.alpha_composite(plume.filter(ImageFilter.GaussianBlur(6)))

    # rock cone
    d.polygon([(60, 720), (230, 500), (370, 500), (540, 720)], fill=(92, 70, 58))
    d.polygon([(230, 500), (300, 500), (250, 720), (60, 720)], fill=(118, 92, 74))
    d.polygon([(250, 480), (350, 480), (370, 515), (230, 515)], fill=(66, 50, 42))

    # info panel
    panel = Image.new("RGBA", img.size, (0, 0, 0, 0))
    q = ImageDraw.Draw(panel)
    px, py, pw, ph = 530, 90, 440, 520
    q.rounded_rectangle([px, py, px + pw, py + ph], 28, fill=(14, 22, 40, 230), outline=(110, 200, 255, 255), width=5)
    img.alpha_composite(panel)
    d = ImageDraw.Draw(img)
    f_head = font("seguibl.ttf", 44)
    f_lab = font("segoeuib.ttf", 34)
    d.text((px + 30, py + 24), "kg/s", font=f_head, fill=(110, 200, 255))

    # eruption timeline: on/off blocks
    tx, ty = px + 30, py + 100
    for i, (on, off) in enumerate([(70, 40), (70, 40), (70, 40)]):
        x = tx + i * 128
        d.rectangle([x, ty, x + on, ty + 70], fill=(255, 196, 70))
        d.rectangle([x + on, ty + 50, x + on + off - 8, ty + 70], fill=(60, 80, 110))
    d.line([(tx, ty + 30), (tx + 374, ty + 30)], fill=(255, 255, 255), width=4)  # average line

    rows = [("AVG", 0.62, (110, 200, 255)), ("BUFFER", 0.84, (140, 230, 160)), ("HEAT", 0.46, (255, 120, 90))]
    y = ty + 120
    for label, frac, col in rows:
        d.text((tx, y), label, font=f_lab, fill=(220, 230, 245))
        d.rounded_rectangle([tx, y + 48, tx + 380, y + 74], 12, fill=(40, 52, 76))
        d.rounded_rectangle([tx, y + 48, tx + int(380 * frac), y + 74], 12, fill=col)
        y += 96

    title(img, ["GEYSER", "CALCULATION"], (110, 200, 255))
    finish(img, OUT + "/GeyserCalculation/preview.png")


# ---------------------------------------------------------------- Soda Fountain CO2 Input
def soda_fountain_co2_input():
    rnd = random.Random(7)
    img = gradient((70, 34, 92), (28, 14, 44))
    glow(img, (280, 0, 880, 560), (255, 120, 200, 80), 100)
    d = ImageDraw.Draw(img)

    def pipe(points, outer, inner):
        d.line(points, fill=(30, 30, 40), width=78, joint="curve")
        d.line(points, fill=outer, width=64, joint="curve")
        d.line(points, fill=inner, width=26, joint="curve")

    # water pipe (liquid) and CO2 pipe (gas) coming in from the left
    pipe([(-40, 170), (340, 170)], (70, 120, 200), (140, 210, 255))
    pipe([(-40, 330), (340, 330)], (150, 150, 120), (230, 220, 150))
    f_tag = font("segoeuib.ttf", 40)
    d.text((40, 85), "H\u2082O", font=f_tag, fill=(170, 225, 255))
    d.text((40, 375), "CO\u2082", font=f_tag, fill=(240, 230, 170))

    # dispenser body
    d.rounded_rectangle([330, 60, 760, 440], 40, fill=(220, 70, 80), outline=(255, 160, 150), width=8)
    d.rounded_rectangle([380, 105, 710, 225], 24, fill=(250, 230, 220))
    d.rectangle([505, 440, 585, 485], fill=(180, 180, 190))
    d.polygon([(495, 485), (595, 485), (565, 520), (525, 520)], fill=(150, 150, 160))
    for i, c in enumerate([(255, 200, 60), (120, 220, 140), (120, 180, 255)]):
        d.ellipse([410 + i * 100, 285, 470 + i * 100, 345], fill=c, outline=(120, 30, 40), width=5)

    # pouring stream and glass
    d.rectangle([536, 520, 554, 590], fill=(200, 110, 60))
    gx = 545
    d.polygon([(gx - 120, 570), (gx + 120, 570), (gx + 95, 705), (gx - 95, 705)], fill=(230, 240, 255, 255))
    d.polygon([(gx - 108, 605), (gx + 108, 605), (gx + 92, 697), (gx - 92, 697)], fill=(190, 100, 50))
    for _ in range(26):
        bx, by, r = gx + rnd.uniform(-85, 85), rnd.uniform(470, 690), rnd.uniform(5, 14)
        if by < 605 and abs(bx - gx) < 30:
            continue
        d.ellipse([bx - r, by - r, bx + r, by + r], outline=(255, 255, 255), width=4)

    title(img, ["SODA FOUNTAIN", "CO\u2082 INPUT"], (255, 120, 150))
    finish(img, OUT + "/SodaFountainCO2Input/preview.png")


# ---------------------------------------------------------------- Relentless Geysers
def relentless_geysers():
    rnd = random.Random(11)
    img = gradient((70, 20, 14), (20, 8, 8))
    d = ImageDraw.Draw(img)

    # brick wall
    bw, bh = 128, 64
    for row in range(14):
        off = (row % 2) * bw // 2
        for col in range(-1, 9):
            x, y = col * bw + off, row * bh
            shade = rnd.randint(-12, 12)
            d.rectangle([x + 4, y + 4, x + bw - 4, y + bh - 4], fill=(96 + shade, 84 + shade, 80 + shade))

    # blast hole with glow
    cx, cy = 512, 360
    glow(img, (cx - 380, cy - 380, cx + 380, cy + 380), (255, 120, 30, 200), 80)
    d = ImageDraw.Draw(img)
    hole = [(cx + math.cos(a) * r, cy + math.sin(a) * r)
            for a, r in ((i / 18 * 2 * math.pi, rnd.uniform(130, 200)) for i in range(18))]
    d.polygon(hole, fill=(255, 170, 50))
    inner = [(cx + (x - cx) * 0.6, cy + (y - cy) * 0.6) for x, y in hole]
    d.polygon(inner, fill=(255, 235, 150))

    # cracks radiating out
    for i in range(9):
        a = i / 9 * 2 * math.pi + rnd.uniform(-0.2, 0.2)
        x, y, r = cx + math.cos(a) * 180, cy + math.sin(a) * 180, 180
        pts = [(x, y)]
        while r < 400:
            r += rnd.uniform(40, 70)
            a += rnd.uniform(-0.12, 0.12)
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
        d.line(pts, fill=(25, 10, 8), width=7, joint="curve")
        d.line(pts, fill=(255, 140, 40), width=3, joint="curve")

    # flying debris
    for _ in range(22):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(240, 420)
        x, y, s = cx + math.cos(a) * r, cy + math.sin(a) * r, rnd.uniform(18, 40)
        rot = rnd.uniform(0, math.pi)
        poly = [(x + math.cos(rot + k * 2.1) * s, y + math.sin(rot + k * 2.1) * s) for k in range(3)]
        d.polygon(poly, fill=(120, 104, 98), outline=(30, 20, 18))

    # spray droplets
    for _ in range(60):
        a = rnd.uniform(-math.pi, 0)
        r = rnd.uniform(150, 420)
        x, y, s = cx + math.cos(a) * r, cy + math.sin(a) * r * 0.9, rnd.uniform(6, 16)
        d.ellipse([x - s, y - s, x + s, y + s], fill=(255, rnd.randint(150, 220), 60))

    title(img, ["RELENTLESS", "GEYSERS"], (255, 140, 40))
    finish(img, OUT + "/RelentlessGeysers/preview.png")


geyser_calculation()
soda_fountain_co2_input()
relentless_geysers()
