"""Hand-drawn 160 px LCD sprites. Run with Python 3 and Pillow. No source images."""
from math import cos, sin, tau, exp
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw

SIZE = 160
DEST = Path(__file__).resolve().parents[2] / "Albuquerque/Assets/Interface/Resources/NM/Lcd.png"
APPS = ("Контакты", "Сообщения", "Вызовы", "Игры", "Интернет", "Календарь",
        "Будильник", "Калькулятор", "Настройки")
# Each glyph packs seven rows of five LCD dots.
GLYPHS = {
    "0": [14, 17, 17, 17, 17, 17, 14], "1": [4, 12, 4, 4, 4, 4, 4],
    "2": [14, 17, 1, 2, 4, 8, 31], "3": [30, 1, 1, 14, 1, 1, 30],
    "4": [2, 6, 10, 18, 31, 2, 2], "5": [31, 16, 16, 30, 1, 1, 30],
    "6": [6, 8, 16, 30, 17, 17, 14], "7": [31, 1, 2, 4, 8, 8, 8],
    "8": [14, 17, 17, 14, 17, 17, 14], "9": [14, 17, 17, 15, 1, 2, 12],
    "/": [1, 1, 2, 4, 8, 16, 16], ":": [0, 4, 4, 0, 4, 4, 0],
    "А": [14, 17, 17, 31, 17, 17, 17], "Б": [31, 16, 16, 30, 17, 17, 30],
    "В": [30, 17, 17, 30, 17, 17, 30], "Г": [31, 16, 16, 16, 16, 16, 16],
    "Д": [6, 10, 10, 10, 10, 31, 17], "Е": [31, 16, 16, 30, 16, 16, 31],
    "З": [30, 1, 1, 14, 1, 1, 30], "И": [17, 17, 19, 21, 25, 17, 17],
    "Й": [10, 4, 17, 19, 21, 25, 17], "К": [17, 18, 20, 24, 20, 18, 17],
    "Л": [7, 9, 9, 9, 9, 9, 17], "М": [17, 27, 21, 21, 17, 17, 17],
    "Н": [17, 17, 17, 31, 17, 17, 17], "О": [14, 17, 17, 17, 17, 17, 14],
    "П": [31, 17, 17, 17, 17, 17, 17], "Р": [30, 17, 17, 30, 16, 16, 16],
    "С": [15, 16, 16, 16, 16, 16, 15], "Т": [31, 4, 4, 4, 4, 4, 4],
    "У": [17, 17, 17, 15, 1, 1, 14], "Х": [17, 17, 10, 4, 10, 17, 17],
    "Щ": [21, 21, 21, 21, 21, 31, 1], "Ы": [17, 17, 17, 29, 21, 21, 29],
    "Ь": [16, 16, 16, 30, 17, 17, 30], "Ю": [18, 21, 21, 29, 21, 21, 18],
    "Я": [15, 17, 17, 15, 5, 9, 17],
}


def label(d, xy, text, color, size=(2, 2), outline=None):
    sx, sy = size
    x, y = xy
    x = x - (len(text) * 6 - 1) * sx // 2
    for margin, ink in ((1, outline), (0, color)):
        if not ink:
            continue
        for n, char in enumerate(text.upper()):
            for row, bits in enumerate(GLYPHS[char]):
                for i in range(5):
                    if bits & (16 >> i):
                        xx, yy = x + (6*n + i)*sx, y + row*sy
                        d.rectangle((xx-margin, yy-margin, xx+sx-1+margin, yy+sy-1+margin), ink)


def blend(c1, c2, amount):
    amount = max(0, min(1, amount))
    return tuple(round(x+(y-x)*amount) for x, y in zip(c1, c2))


def gradient(d, bounds, c1, c2):
    x, y, x1, y1 = bounds
    for j in range(y, y1+1):
        d.line((x, j, x1, j), blend(c1, c2, (j-y)/(y1-y)))


def beach(show_clock=True):
    img = Image.new("RGB", (SIZE, SIZE))
    rng = Random(217)
    clouds = [(35, 20, 10, 6), (50, 23, 12, 7), (69, 32, 24, 10),
              (67, 25, 11, 12), (82, 36, 24, 6), (91, 52, 14, 8),
              (107, 54, 17, 4), (118, 62, 16, 3), (12, 29, 13, 3)]
    noise = [rng.random()-.5 for _ in range(256*256)]

    def sample(x, y):
        return noise[(int(y) % 256)*256 + int(x) % 256]

    def field(x, y):
        i, j = int(x), int(y)
        a = sample(i, j)*(i+1-x) + sample(i+1, j)*(x-i)
        b = sample(i, j+1)*(i+1-x) + sample(i+1, j+1)*(x-i)
        return a*(j+1-y) + b*(y-j)

    for y in range(140):
        for x in range(SIZE):
            if y < 87:
                t = (y/87)**1.35
                sky = blend((25, 68, 127), (137, 213, 237), t)
                sky = blend(sky, (211, 235, 248), (1-x/160)**2*.32)
                billow = sum(exp(-((x-cx)/w)**2-((y-cy)/h)**2) for cx, cy, w, h in clouds)
                rough = .7*field(x/6, y/4) + .4*field(x/3, y/2) + .16*sample(x, y)
                shade = blend((141, 160, 191), (255, 255, 255),
                              .66+(31-y)*.075+rough*.5 if y < 42 else .78+rough*.6)
                pixel = blend(sky, shade, (billow + rough*.76 - .40)*2)
            else:
                depth = (y-87)/52
                pixel = blend((10, 78, 118), (26, 192, 197), depth*1.95)
                pixel = blend(pixel, (241, 238, 206), depth**2)
                glint = field(x/7, y)*.31 + sample(x, y)*.24 + field(x/24, y/3)*.33
                pixel = blend(pixel, (245, 255, 252) if glint > 0 else (7, 65, 103),
                              abs(glint)*(.5+depth))
                break_y = 130 + sin(x/21)*1.5 + 2*field(x/3, 10)
                if abs(y-break_y) < 1:
                    pixel = blend(pixel, (255, 255, 255), rng.uniform(.25, .92))
            img.putpixel((x, y), pixel)
    if not show_clock:
        return img
    d = ImageDraw.Draw(img)
    label(d, (54, 43), "09/07/08", "#091224", (2, 3), "white")
    label(d, (111, 111), "11:35", "#091224", (3, 3), "white")
    return img


def chrome(d, idle):
    # Reception mast, signal bars, ringer, segmented battery.
    d.line([(3, 3), (11, 3), (7, 7), (3, 3)], "white")
    d.line((7, 3, 7, 13), "white", 2)
    for i in range(4):
        x = i*4+10
        d.rectangle((x, 11-i*3, x+3, 14), "white")
        d.line((x+1, 12-i*3, x+1, 13), "#17c578", 2)
    d.polygon([(117, 11), (119, 8), (119, 5), (122, 2), (125, 5), (125, 8),
               (127, 11), (127, 12), (117, 12)], "#ffa81e", "white")
    d.line((121, 13, 123, 13), "white")
    d.rectangle((132, 3, 155, 13), "#134149", "white")
    d.rectangle((156, 6, 157, 10), "white")
    for x in range(134, 153, 5):
        gradient(d, (x, 5, x+3, 11), (183, 255, 146), (5, 187, 69))
    gradient(d, (0, 139, 159, 159), (127, 214, 223), (255, 255, 255))
    d.line((0, 139, 159, 139), "white")
    ink = "#031632"
    left, right = ("МЕНЮ", "ВЫХОД") if idle else ("ВЫБОР", "НАЗАД")
    label(d, (35, 143), left, ink)
    label(d, (124, 143), right, ink)
    for i in range(3):
        d.rectangle((73+i, 143+4*i, 86-i, 145+4*i), ink)


def icon(index):
    tile = Image.new("RGBA", (32, 30))
    d = ImageDraw.Draw(tile)
    white, edge = "#ffffff", "#061838"
    if index == 0:  # Leather-bound address book with gold rings
        d.rounded_rectangle((4, 1, 28, 28), 3, "#6c2412", edge)
        d.rounded_rectangle((5, 2, 26, 27), 2, "#f9e6c6")
        d.rounded_rectangle((4, 1, 25, 25), 2, "#f6b360", edge)
        gradient(d, (6, 3, 24, 23), (220, 95, 29), (136, 35, 18))
        d.line((10, 3, 10, 23), "#873218")
        for y in range(5, 23, 5):
            d.rectangle((2, y, 7, y+2), "#806022", edge)
            d.line((3, y+1, 6, y+1), "#ffe6b7")
        d.pieslice((11, 14, 23, 24), 180, 360, "#ffeacc")
        d.ellipse((13, 6, 21, 14), "#ffeacc")
        d.line((16, 7, 18, 7), white)
        d.line((12, 19, 22, 19), "#d69d7c")
    elif index == 1:  # Envelope
        d.rounded_rectangle((1, 4, 30, 25), 2, "#fee293", edge)
        gradient(d, (2, 6, 29, 24), (251, 143, 19), (255, 215, 83))
        d.polygon([(2, 24), (15, 11), (29, 24)], "#ffedb9", "#c37508")
        d.polygon([(2, 5), (15, 18), (29, 5)], "#fff2c7", "#b8660c")
        d.line([(3, 6), (28, 6)], white, 2)
        d.rounded_rectangle((13, 14, 18, 18), 1, "#e2461b", "#9e2905")
        d.line((14, 15, 17, 15), "#ff9670")
    elif index == 2:  # Receiver and incoming/outgoing call arrows
        d.polygon([(4, 6), (10, 2), (14, 9), (10, 13), (17, 20),
                   (21, 16), (28, 20), (24, 27), (18, 27), (10, 22),
                   (4, 14), (3, 9)], "#43bb37", edge)
        d.line([(4, 7), (10, 3), (12, 7)], "#bdff70", 2)
        d.line([(9, 12), (13, 18), (17, 21), (21, 17), (25, 19)], "#d1ff8a", 2)
        d.line([(5, 13), (10, 21), (18, 26), (23, 26)], "#087242", 2)
        d.polygon([(17, 5), (25, 5), (25, 2), (30, 7), (25, 11),
                   (25, 9), (17, 9)], "#fa7630", "#fff1bd")
        d.polygon([(30, 11), (23, 11), (23, 9), (17, 13), (23, 17),
                   (23, 15), (30, 15)], "#2787db", "#c4faff")
    elif index == 3:  # Handheld game pad
        d.arc((10, 0, 25, 12), 160, 340, "#c8e3ff", 2)
        d.polygon([(1, 23), (5, 9), (9, 6), (22, 6), (26, 9),
                   (30, 23), (28, 26), (25, 26), (20, 20), (11, 20),
                   (6, 26), (3, 26)], "#879eb9", edge)
        d.line([(2, 22), (6, 10), (9, 7), (22, 7), (25, 10), (28, 21)], white, 2)
        gradient(d, (7, 9, 24, 18), (248, 252, 255), (166, 188, 212))
        d.rectangle((6, 12, 14, 14), edge)
        d.rectangle((9, 9, 11, 17), edge)
        d.ellipse((18, 13, 22, 17), "#e84423", edge)
        d.ellipse((22, 9, 26, 13), "#73c832", edge)
    elif index == 4:  # Globe
        d.ellipse((2, 1, 29, 28), "#073e86", edge)
        d.ellipse((3, 2, 27, 26), "#007acf", "#83e3ff")
        d.ellipse((5, 3, 25, 20), "#12abea")
        d.polygon([(18, 3), (24, 6), (26, 9), (21, 12), (21, 16),
                   (17, 23), (15, 16), (11, 15), (12, 10), (17, 9), (15, 6)], "#a2dc42")
        d.polygon([(4, 12), (8, 7), (11, 6), (12, 8), (9, 12),
                   (7, 14), (11, 17), (8, 22), (6, 18)], "#9bd234")
        d.arc((4, 2, 25, 23), 208, 290, "#d0ffef", 2)
        d.line([(3, 17), (1, 21), (2, 23), (10, 22), (21, 17),
                (30, 10), (30, 8), (27, 8)], "#ffe260", 2)
    elif index == 5:  # Tear-off calendar
        d.rounded_rectangle((3, 3, 28, 27), 2, "#6c85a7", edge)
        gradient(d, (4, 5, 27, 25), (248, 252, 255), (199, 224, 242))
        gradient(d, (4, 4, 27, 10), (255, 136, 102), (203, 5, 5))
        for x in range(7, 28, 5):
            d.rounded_rectangle((x, 1, x+2, 7), 1, white, "#384256")
        label(d, (16, 11), "07", edge, (2, 2))
    elif index == 6:  # Alarm clock
        for x in (4, 19):
            d.ellipse((x, 1, x+8, 9), "#fac336", edge)
            d.line((x+3, 2, x+5, 2), "#ffffce")
        d.line((9, 23, 6, 28), "#d8dfe6", 3)
        d.line((21, 23, 24, 28), "#d8dfe6", 3)
        d.ellipse((3, 3, 27, 27), "#ed970d", edge)
        d.ellipse((4, 4, 25, 24), "#ffdb50")
        d.ellipse((6, 6, 24, 24), "#f3fbff", "#8e5623")
        d.line([(11, 12), (15, 15), (19, 10)], edge, 2)
        d.line((15, 15, 18, 21), "#de2f19")
    elif index == 7:  # Calculator
        d.rounded_rectangle((5, 1, 26, 28), 2, "#a9b5c6", edge)
        gradient(d, (6, 3, 25, 25), (233, 239, 249), (81, 103, 129))
        d.rectangle((7, 4, 24, 11), "#b0dc94", edge)
        d.rectangle((19, 6, 21, 9), None, "#204e37")
        for x in (8, 14, 20):
            for y in (13, 18, 23):
                d.rectangle((x, y, x+3, y+2), "#f46c2a" if x==20 else edge)
                d.line((x, y, x+3, y), "#ffb06e" if x==20 else "#e1f7ff")
    elif index == 8:  # Toothed steel wheel
        pts = []
        for i in range(8):
            for a, radius in ((-.4, 10), (-.26, 14), (.26, 14), (.4, 10)):
                t = (i+a)*tau/8
                pts.append((round(15+radius*cos(t)), round(14+radius*sin(t))))
        d.polygon([(x+1, y+1) for x, y in pts], "#546482", edge)
        d.polygon(pts, "#a9bdd5", "#e7f8ff")
        d.ellipse((6, 5, 24, 23), "#8494ac", "#5a6881")
        d.arc((6, 5, 24, 23), 20, 170, white, 2)
        d.ellipse((9, 8, 21, 20), "#d8eeff", "#e4faff")
        d.ellipse((11, 10, 19, 18), "#2c70a9", edge)
        d.arc((12, 11, 18, 17), 180, 270, "#71defe")
    return tile


ICONS = [icon(i) for i in range(len(APPS))]


def menu(selected):
    image = Image.new("RGB", (SIZE, SIZE))
    d = ImageDraw.Draw(image)
    gradient(d, (0, 0, 159, 139), (6, 26, 64), (23, 100, 160))
    gradient(d, (0, 16, 159, 34), (36, 124, 191), (3, 60, 127))
    d.line((0, 16, 159, 16), "#90d5ff")
    d.line((0, 34, 159, 34), "#508dca")
    label(d, (80, 19), APPS[selected], "white", outline="#002c62")
    for n, tile in enumerate(ICONS):
        x, y = 31 + 49*(n % 3), 52 + 34*(n//3)
        if n == selected:
            d.rounded_rectangle((x-23, y-16, x+23, y+16), 5, "#ffaf12", "white")
            d.rounded_rectangle((x-21, y-14, x+21, y+14), 3, "#ffe561")
            gradient(d, (x-20, y-12, x+20, y+12), (255, 246, 165), (255, 155, 12))
        mask = tile.getchannel("A")
        image.paste("#0b3352", (x-15, y-14, x+17, y+16), mask)
        image.paste(tile, (x-16, y-15), mask)
    return image


def build():
    atlas = Image.new("RGB", (SIZE*4, SIZE*3))
    for k in range(len(APPS)+1):
        sprite = menu(k-1) if k else beach()
        chrome(ImageDraw.Draw(sprite), k==0)
        atlas.paste(sprite, (SIZE*(k%4), SIZE*(k//4)))
    atlas.save(DEST, optimize=True)


if __name__ == "__main__":
    build()
