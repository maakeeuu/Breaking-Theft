"""Timestamp-preserving Windows Player capture. Usage: film.py RUN_DIR VIDEO_DIR."""
import argparse
import csv
import json
import os
import re
import subprocess
import tempfile
from collections import defaultdict
from decimal import Decimal
from functools import lru_cache
from pathlib import Path

import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont

BASE = Path(__file__).resolve().parents[1]
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
TEAL = '#78dfcd'
WHITE = '#f6f7ed'
GREY = '#bfd1d4'
GOLD = '#ffd487'


@lru_cache
def font(size, bold=False):
    return ImageFont.truetype(str(Path(os.environ['WINDIR']) / 'Fonts' /
                                  ('segoeuib.ttf' if bold else 'segoeui.ttf')), size)


def plate(w, h):
    img = Image.new('RGBA', (w, h))
    pen = ImageDraw.Draw(img)
    pen.rounded_rectangle((0, 0, w-1, h-1), radius=13, fill=(9, 22, 28, 232),
                          outline=(197, 212, 202, 105))
    pen.rounded_rectangle((1, 21, 5, 47), radius=2, fill=TEAL)
    return img, pen


@lru_cache
def comparison(number):
    if number == '10':
        # Text observations only. See Reports/HistoricalResearch.md, rows Z and B.
        img, d = plate(648, 151)
        d.text((24, 16), 'PIERMONT   /   ИСТОРИЧЕСКИЕ ОРИЕНТИРЫ', TEAL, font(21, True))
        d.text((24, 56), 'S2E07    Светлый фасад слева, охристый щипец справа', WHITE, font(22))
        d.text((24, 92), 'S2E13    Вход в нише, подстриженные кусты у входа', WHITE, font(22))
        return img
    # True plan view, separate from the oblique perspective of the recording.
    def data(name):
        return json.loads((BASE / 'District' / (name+'.json')).read_text('utf8'))
    houses = data('BuildingRegistry')
    x0, z0 = next(h['at'] for h in houses if h['id'] == '192924027')
    plan = Image.new('RGB', (660, 572), '#14303a')
    p = ImageDraw.Draw(plan)

    def xy(x, z):
        return round(330 + 3*(z-z0)), round(286 + 3*(x-x0))
    for road in data('Roads'):
        p.line([xy(*v) for v in road['line']], '#55717b', round(3*road['width']), joint='curve')
        p.line([xy(*v) for v in road['line']], '#97adb2', 2)
    for house in houses:
        p.polygon([xy(*v) for v in house['outline']], GOLD if house['id']=='192924027' else TEAL)
    p.line([(28,84), (28,30)], WHITE, 4)
    p.polygon([(18,42),(28,22),(38,42)], WHITE)
    p.text((48,23), 'N', WHITE, font(27, True))
    p.line([(26,533),(26,543),(176,543),(176,533)], WHITE, 4)
    p.text((70,494), '50 м', WHITE, font(30, True))
    img, d = plate(370, 445)
    d.text((20,16), 'PIERMONT   /   ПЛАН УЛИЦ', TEAL, font(21, True))
    img.paste(plan.resize((330, 286), Image.Resampling.LANCZOS), (20, 61))
    d.text((20,356), '■  Контур дома Уайтов', GOLD, font(19, True))
    d.text((20,390), '© OpenStreetMap contributors', GREY, font(17))
    d.text((20,413), 'openstreetmap.org/copyright', GREY, font(16))
    return img


def performance(rows, i):
    row = rows[i]
    img, d = plate(416, 330)
    d.text((22, 15), 'PIERMONT   /   ПРОФИЛЬ ЗАПИСИ', TEAL, font(20, True))
    ms = float(row['last_frame_ms'])
    fps = f'{1000/ms:.1f}' if ms > 0 else '—'
    d.text((22, 49), f'{fps} FPS', WHITE, font(34, True))
    d.text((230, 56), f'{ms:.1f} мс', GOLD, font(27, True))
    samples = rows[max(0, i-39):i+1]
    values = [float(r['last_frame_ms']) for r in samples]
    top = max(50, *values)
    for y in (105, 133, 161):
        d.line((24, y, 391, y), '#37515a')
    if len(values) > 1:
        d.line([(391-(len(values)-1-k)*9.4, 161-v*56/top) for k,v in enumerate(values)],
               TEAL, 3)
    for k, (label, field) in enumerate((('Unity • выделено', 'allocated_bytes'),
                                        ('Драйвер графики', 'gfx_driver_bytes'),
                                        ('Активные ячейки', 'activeCells'))):
        n = int(row[field])
        value = str(n) if k == 2 else (f'{n/2**20:.0f} МиБ' if n > 0 else 'нет данных')
        d.text((23, 170+k*30), label, GREY, font(20))
        d.text((390, 170+k*30), value, WHITE, font(20, True), anchor='ra')
    d.text((23, 268), 'FPS последнего кадра игры. Захват HDRP', GOLD, font(17))
    d.text((23, 291), 'и запись JPEG добавляют нагрузку.', GREY, font(17))
    return img


def annotate(src, dst, number, rows, i):
    if number == '12':
        row = rows[i]
        overlay, pen = plate(412, 131)
        pen.text((22, 16), 'PIERMONT   /   ДЕТАЛИЗАЦИЯ', TEAL, font(20, True))
        pen.text((22, 54), 'Активных ячеек', WHITE, font(25))
        pen.text((375, 54), row['activeCells'], GOLD, font(25, True), anchor='ra')
        pen.text((22, 96), f"X {float(row['x']):.1f} м    Z {float(row['z']):.1f} м", GREY, font(18))
    else:
        overlay = performance(rows, i) if number == '13' else comparison(number)
    with Image.open(src) as frame:
        scale = min(frame.width/1920, frame.height/1080)
        card = overlay.resize(tuple(round(x*scale) for x in overlay.size), Image.Resampling.LANCZOS)
        margin = round(36*scale)
        x = frame.width-margin-card.width if number == '09' else margin
        y = frame.height-margin-card.height if number == '10' else margin
        frame.paste(card, (x, y), card)
        frame.save(dst, compress_level=1)


def check(video, times):
    # Decode the output and compare every presentation timestamp in microseconds.
    p = subprocess.run([FFMPEG, '-nostdin', '-hide_banner', '-xerror', '-threads', '3',
                        '-i', str(video), '-vf', 'settb=1/1000000,showinfo=checksum=0',
                        '-f', 'null', '-'], capture_output=True, check=True)
    actual = [int(x) for x in re.findall(rb'\bn:\s*\d+\s+pts:\s*(-?\d+)', p.stderr)]
    if actual != [t-times[0] for t in times]:
        raise RuntimeError(f'{video}: encoded timestamps differ ({len(actual)}/{len(times)})')


def encode(name, rows, source, target):
    times = [int(Decimal(r['realtime_s'])*1000000) for r in rows]
    if len(rows) < 2 or any(a >= b for a,b in zip(times,times[1:])):
        raise ValueError(f'{name}: expected two or more strictly increasing timestamps')
    out = target/(name+'.mp4')
    if out.exists():
        raise FileExistsError(out)
    with tempfile.TemporaryDirectory(dir=target) as tmp:
        tmp = Path(tmp)
        playlist = tmp/'source.ffconcat'
        with playlist.open('w', encoding='utf8', newline='\n') as f:
            f.write('ffconcat version 1.0\n')
            for i, row in enumerate(rows):
                src = source/row['file']
                if name[:2] in ('09', '10', '12', '13'):
                    image = tmp/f'{i}.png'
                    annotate(src, image, name[:2], rows, i)
                else:
                    image = src
                path = image.resolve().as_posix().replace("'", "'\\''")
                f.write(f"file '{path}'\noption framerate 1000000\n")
                if i+1 < len(rows):
                    f.write(f'duration {(times[i+1]-times[i])/1e6:.6f}\n')
        video = tmp/'clip.mp4'
        subprocess.run([FFMPEG, '-nostdin', '-hide_banner', '-loglevel', 'error', '-xerror',
                        '-f', 'concat', '-safe', '0', '-i', str(playlist), '-an',
                        '-c:v', 'libx264', '-threads', '4', '-crf', '16', '-preset', 'veryfast',
                        '-bf', '0', '-pix_fmt', 'yuv420p', '-fps_mode', 'passthrough',
                        '-enc_time_base', '1/1000000', '-video_track_timescale', '1000000',
                        '-movflags', '+faststart', str(video)], check=True)
        check(video, times)
        video.rename(out)
    span = (times[-1]-times[0])/1e6
    return (out.name, len(times), f'{span:.6f}', f'{(len(times)-1)/span:.3f}',
            f'{max(b-a for a,b in zip(times, times[1:]))/1000:.3f}', 'exact')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('target', type=Path)
    args = parser.parse_args()
    source = args.source
    if (source/'FilmFrames').is_dir():
        source /= 'FilmFrames'
    groups = defaultdict(list)
    previous = None
    with (source/'frames.csv').open(encoding='utf-8-sig', newline='') as f:
        for row in csv.DictReader(f):
            name = row['clip']
            if not re.fullmatch(r'\d\d[a-z]?-[A-Za-z0-9_-]+',name) or not re.fullmatch(r'frame-\d+\.jpg',row['file']):
                raise ValueError(row)
            if name != previous and name in groups:
                raise ValueError(f'Interrupted clip {name}')
            groups[name].append(row)
            previous = name
    if not groups:
        raise ValueError('No Player frames')
    args.target.mkdir(parents=True, exist_ok=True)
    with (args.target/'summary.csv').open('x',encoding='utf8',newline='') as summary:
        writer = csv.writer(summary)
        writer.writerow(['file','frames','first_to_last_s','capture_fps','max_gap_ms','decoded_timestamps'])
        for name, rows in sorted(groups.items()):
            stats = encode(name, rows, source, args.target)
            writer.writerow(stats)
            summary.flush()
            print(*stats, flush=True)


if __name__ == '__main__':
    main()
