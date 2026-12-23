"""Offline regression oracles for the phone LCD, clipped road markings and silent audio.

No Unity/player timing is implied. Run from anywhere with Python 3.
"""
import gzip
from pathlib import Path
import random
import struct
import unittest

ASSETS = Path(__file__).resolve().parents[1] / "Albuquerque/Assets"
UI = ASSETS / "Interface"


def font_glyphs():
    data = gzip.decompress((UI / "Resources/NM/PhoneType.bytes").read_bytes())
    pos, glyphs = 0, {}
    while pos < len(data):
        size, char, x, y, w, h, adv = struct.unpack_from("<BHbbBBB", data, pos)
        pos += 8
        glyphs[size, chr(char)] = x, y, w, h, adv, data[pos:pos + w*h]
        pos += w*h
    return glyphs


class FrameWork(unittest.TestCase):
    def test_timer_strip_matches_full_repaint_for_both_real_fonts(self):
        glyphs = font_glyphs()
        for w, h, status, top, size in [(160,160,16,38,14), (480,800,44,116,38)]:
            # Distinct surrounding pixels represent the existing status/3D LCD page.
            body = bytes(range(251)) * ((w*h)//251 + 1)
            body = body[:w*h]
            y0, y1 = (h-top)*w, (h-status)*w
            def full(seconds):
                out = bytearray(body)
                for y in range(status,top):
                    j = (h-1-y)*w
                    out[j:j+w] = bytes([y])*w
                title = 'Разговор   %02d:%02d' % divmod(seconds,60)
                text = [glyphs[size, c] for c in title]
                margin = 5 if w==160 else 18
                x = margin + (w-2*margin-sum(g[4] for g in text))//2
                baseline = (top+status)//2 + round(size*.35)
                for dx,dy,gw,gh,adv,mask in text:
                    for row in range(gh):
                        j = (h-1-baseline-dy-row)*w + x + dx
                        assert y0 <= j and j+gw <= y1
                        for i, a in enumerate(mask[row*gw:(row+1)*gw]):
                            if a:
                                out[j+i] = (out[j+i]*(255-a)+255*a)//255
                    x += adv
                return out
            image = full(0)
            for t in (1, 2, 9, 10, 11, 18, 19, 59, 60, 601):
                reference = full(t)
                image[y0:y1] = reference[y0:y1]
                self.assertEqual(image, reference)
                self.assertEqual(image[:y0], body[:y0])
                self.assertEqual(image[y1:], body[y1:])
        display = (UI/'PhoneDisplay.cs').read_text()
        self.assertIn('if (redraw)', display)
        self.assertIn('else if (second!=elapsed)', display)
        self.assertIn('h-canvas.HeaderBottom, rows=canvas.HeaderBottom-status',display)
        self.assertIn('SetPixelData(canvas.DrawTimer(elapsed),0,y*w)', display)
        self.assertIn('Graphics.CopyTexture(timerBand,0,0,0,0,w,rows,Image,0,0,0,y)', display)
        self.assertIn('if (redraw || Stamp!=now)', display)
        self.assertIn('Object.Destroy(timerBand)', display)

    def test_clipped_markings_preserve_rounded_pixels_and_order(self):
        # Surviving mark rectangles go to IMGUI unchanged. The comparison models
        # the reference composited intersections at 6 scales and fractional offsets.
        rng = random.Random(147)
        eliminated, partial = 0, 0
        for scale in (.5,.6666667,.8,1,1.33333,2):
            for _ in range(140):
                large = rng.choice((True,False))
                w,h = (1410,651) if large else (291,168)
                x,y = rng.random()*100,rng.random()*100
                size = min(w/101,h/52)*rng.uniform(1,2.4) if large else h/19
                clip = (round((x+w)*scale)-round(x*scale), round((y+h)*scale)-round(y*scale))
                ox = w*.5-rng.uniform(-65,75)*size
                sy = h*.5+(rng.uniform(-34,-8)+17.5)*size
                boxes=[(ox-55*size,sy,115*size,.19*size),
                       (ox-55*size,sy+(10.5-.19)*size,115*size,.19*size)]
                boxes.extend((ox+i*size,sy+5.12*size,2.7*size,.16*size) for i in range(-42,50,6))
                rects=[tuple(round(v*scale) for v in (a,b,a+c,b+d)) for a,b,c,d in boxes]
                def visible(r):
                    a,b,c,d = r
                    if a>=c or b>=d or a>=clip[0] or b>=clip[1] or c<=0 or d<=0:
                        return None
                    return max(a,0),max(b,0),min(c,clip[0]),min(d,clip[1])
                def compose(rs):
                    return [(i, s) for i,r in rs if (s:=visible(r)) is not None]
                retained=[(i,r) for i,r in enumerate(rects)
                          if r[2]>r[0] and r[3]>r[1] and r[0]<clip[0] and r[2]>0 and r[1]<clip[1] and r[3]>0]
                self.assertEqual(compose(enumerate(rects)),compose(retained))
                partial+=sum(visible(r)!=r for _,r in retained)
                eliminated+=len(rects)-len(retained)
        self.assertGreater(eliminated,4000)
        self.assertGreater(partial,50)
        self.assertIn('!clip.Overlaps(pixels)',(UI/'CarView.cs').read_text())

    def test_healthy_silence_reenters_through_original_fade(self):
        volumes = [0.,0.]
        playing = [False,False]
        pitches = [1.,1.]
        silent = False
        skipped = 0
        for step in range(660):
            strength = 1 if 190<=step<=267 else .47 if 530<=step<=550 else 0
            dt = (0.,1/120,1/30,1/60)[step%4]
            paused = step%199<4
            if step in (105,244,360):
                volumes=[0.,0.]; playing=[False,False]; silent=False
            for n in (0,1):
                if n and strength==0 and silent:
                    skipped+=1
                    continue
                if paused:
                    continue
                target, diff = .135*strength,.135*strength-volumes[n]
                volumes[n] = target if abs(diff)<=dt*.26 else volumes[n]+(1 if diff>0 else -1)*dt*.26
                playing[n] = volumes[n]>0
                pitches[n] = .89+.22*strength
                if n: silent=volumes[n]<=0 and strength==0
            self.assertEqual((volumes[0],playing[0],pitches[0]),(volumes[1],playing[1],pitches[1]))
        self.assertGreater(skipped,360)
        source = (ASSETS/'Game/HealthAudio.cs').read_text()
        self.assertIn('breathSilent = volume<=0 && strength==0;',source)
        self.assertLess(source.index('intensity<=0 && breathSilent'),source.index('if (!lungs || !lungs.isActiveAndEnabled'))


if __name__ == '__main__':
    unittest.main()
