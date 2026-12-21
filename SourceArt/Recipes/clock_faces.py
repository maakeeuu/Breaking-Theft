"""Bake small opaque LCD regions for PhoneDisplay.cs. Run with python -B.
All coordinates count from the top left. The original screens stay intact.
"""
from PIL import Image, ImageDraw
from lcd import beach, label as dots, menu
from star_art import nm, Art, S, label, facefont, point, px

atlas = Image.new("RGB", (1024, 1792))
used = 0


def strip(top, count, make):
    global used
    assert top >= used, (top, used)
    for i in range(count):
        pic = make(i)
        w, h = pic.size
        cols = atlas.width // w
        y = top + i // cols * h
        atlas.paste(pic, (i % cols * w, y))
        used = y + h
    assert used <= atlas.height, used


def small(a):
    return a.image.convert('RGB').resize(tuple(n // S for n in a.image.size), Image.Resampling.LANCZOS)


def flip(i):
    # The inset 120 x 111 pixels of a TouchWiz split-flap card.
    a = Art(135, 125)
    a.rect(0, 0, 135, 125, 11, ('#843459', '#360f28', '#621f47'), '#ffdee6', 2)
    label(a, 68, 59, f'{i:02}', 106)
    a.line([(1, 62), (134, 62)], '#632046', 2)
    return small(a).crop((8, 7, 128, 118))


def status(i):
    a = Art(92, 33)
    a.rect(0, 0, 92, 33, 0, '#291724')
    label(a, 25, 15, f'{i:02}', 32, '#f9fc7e')
    label(a, 46, 15, ':', 32, '#f9fc7e')
    label(a, 67, 15, f'{i:02}', 32, '#f9fc7e')
    return small(a)


def date_piece(text, width, align):
    a = Art(width, 54)
    a.rect(0, 0, width, 54, 0, ('#9e3b68', '#491331'))
    size = 29
    while facefont(px(size), 'arialnb').getlength(text) > px(width - 3):
        size -= 1
    x = {'l': 2, 'm': width / 2, 'r': width - 2}[align]
    for dy, ink in [(2, '#280f20'), (0, '#ffffff')]:
        a.d.text(point(x, 25 + dy), text, ink, facefont(px(size), 'arialnb'),
                 anchor=align + 'm')
    return small(a).crop((0, 4, width, 50))


def calendar(i):
    a = Art(66, 42)
    a.rect(0, 0, 66, 42, 0, ('#fffffe', '#d2dae6'))
    a.text(33, 19, str(i + 1), 36, '#29395b', '#ffffff')
    a.poly([(55, 42), (65, 32), (65, 42)], '#adb2bf')
    return small(a)


strip(0, 60, flip)  # 120 x 111
strip(888, 60, status)  # 92 x 33
week = ('Воскресенье', 'Понедельник', 'Вторник', 'Среда', 'Четверг', 'Пятница', 'Суббота')
months = 'января февраля марта апреля мая июня июля августа сентября октября ноября декабря'.split()
strip(1086, 7, lambda i: date_piece(week[i] + ',', 130, 'r'))
strip(1132, 31, lambda i: date_piece(str(i + 1), 35, 'm'))
strip(1224, 12, lambda i: date_piece(months[i], 110, 'l'))
strip(1316, 31, calendar)  # 66 x 42
strip(1442, 31, lambda i: calendar(i).resize((38, 24), Image.Resampling.LANCZOS))

# Reproduce the Vela pixel font over the actual wallpaper, including outlines.
sky = beach(show_clock=False)
bar = menu(0)


def pair(origin, size, base, scale):
    def draw(n):
        x, y = origin
        w, h = size
        tile = base.crop((x, y, x + w, y + h))
        d = ImageDraw.Draw(tile)
        dots(d, (w // 2, 1), f'{n:02}', '#091224', scale, 'white')
        return tile
    return draw


strip(1490, 24, pair((67, 110), (35, 23), sky, (3, 3)))
strip(1513, 60, pair((121, 110), (35, 23), sky, (3, 3)))
strip(1582, 32, pair((6, 42), (24, 23), sky, (2, 3)))
strip(1605, 13, pair((42, 42), (24, 23), sky, (2, 3)))
strip(1628, 100, pair((78, 42), (24, 23), sky, (2, 3)))


def header(i):
    tile = bar.crop((51, 1, 109, 15))
    dots(ImageDraw.Draw(tile), (29, 0), f'{i:02}:{i:02}', 'white', (2, 2))
    return tile


def day(i):
    tile = Image.new('RGB', (22, 14), '#e2eafa')
    dots(ImageDraw.Draw(tile), (11, 0), f'{i+1:02}', '#061838')
    return tile


strip(1697, 60, header)
strip(1753, 31, day)
atlas.save(nm / 'ClockFaces.png', optimize=True)
