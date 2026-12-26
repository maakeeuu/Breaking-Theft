"""Bake per-glyph coverage for the two phone LCDs from the project's Golos subset."""
from pathlib import Path
from struct import pack
from gzip import GzipFile
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / "Albuquerque/Assets/Interface/Resources/NM"
letters = ''.join(chr(c) for c in range(32, 127)) + ''.join(chr(c) for c in range(1040, 1104)) + 'Ёё…—–«»№'
with GzipFile(root / "PhoneType.bytes", "wb", mtime=0) as out:
    for size in (11, 12, 13, 14, 15, 16, 25, 28, 30, 32, 35, 38, 42):
        font = ImageFont.truetype(root / "Sans.ttf", size)
        for char in letters:
            x, y, r, b = font.getbbox(char, anchor="ls")
            w, h = r-x, b-y
            # Pixel offsets are relative to the baseline. Unity reads rows top first.
            out.write(pack("<BHbbBBB", size, ord(char), x, y, w, h, round(font.getlength(char))))
            if w and h:
                glyph = Image.new("L", (w, h))
                ImageDraw.Draw(glyph).text((-x, -y), char, 255, font, anchor="ls")
                out.write(glyph.tobytes())
