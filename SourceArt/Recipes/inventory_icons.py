"""Original inventory illustrations. Run with Python 3, Pillow and numpy."""
from math import cos, sin, radians
from pathlib import Path
import re
import numpy as np
from PIL import Image, ImageDraw, ImageColor

DEST = Path(__file__).resolve().parents[2] / 'Albuquerque/Assets/Interface/Resources/NM'
S = 3
INK = '#201622'


class Pen:
    def __init__(self):
        self.art = Image.new('RGBA', (S*570, S*570))
        self.frame()

    def frame(self, x=0, y=0, angle=0):
        self.origin = x, y
        self.c, self.s = cos(radians(angle)), sin(radians(angle))

    def xy(self, point):
        x, y = point
        return (round((self.origin[0]+x*self.c+y*self.s)*S),
                round((self.origin[1]-x*self.s+y*self.c)*S))

    def path(self, path, color=None, stroke=None, width=0, gradient=None):
        # Absolute commands, one contour per path.
        tokens = iter(re.findall(r'[MLCQZ]|-?[0-9.]+', path))
        pts = []
        for cmd in tokens:
            def vec():
                return np.array([float(next(tokens)), float(next(tokens))])
            if cmd == 'Z':
                pts.append(pts[0])
            elif cmd in ('M','L'):
                pts.append(vec())
            else:
                start, control = pts[-1], vec()
                handle = vec() if cmd == 'C' else None
                end = vec()
                for i in range(1, 25):
                    t = i/24
                    r = 1-t
                    if cmd == 'Q':
                        pts.append(r*r*start + 2*r*t*control + t*t*end)
                    else:
                        pts.append(r**3*start + 3*r*r*t*control + 3*r*t*t*handle + t**3*end)
        self.draw([self.xy(p) for p in pts], color, stroke, width, gradient)

    def draw(self, points, color, stroke, width, gradient=None):
        if color and gradient:
            mask = Image.new('L', self.art.size)
            ImageDraw.Draw(mask).polygon(points, 255)
            left, top, right, bottom = mask.getbbox()
            x0,y0 = self.xy(gradient[:2])
            x1,y1 = self.xy(gradient[2:])
            dx,dy = x1-x0,y1-y0
            y,x = np.ogrid[top:bottom,left:right]
            t = ((x-x0)*dx+(y-y0)*dy)/(dx*dx+dy*dy)
            values = np.asarray([ImageColor.getrgb(c) for c in color])
            steps = np.linspace(0,1,len(values))
            pixels = np.stack([np.interp(t, steps, v) for v in values.T],2)
            fill = Image.fromarray(pixels.astype('uint8'))
            self.art.paste(fill, (left, top), mask.crop((left,top,right,bottom)))
        elif color:
            ImageDraw.Draw(self.art).polygon(points, color)
        if stroke:
            d = ImageDraw.Draw(self.art)
            d.line(points, stroke, round(S*width), joint='curve')
            r = width*S/2
            for x,y in points[0],points[-1]:
                d.ellipse((x-r,y-r,x+r,y+r), stroke)

    def line(self, shape, color, width):
        self.path(shape, stroke=color, width=width)

    def ring(self,x,y,rx,ry,c,edge=None,width=0):
        points = [self.xy((x+rx*cos(radians(i)),y+ry*sin(radians(i)))) for i in range(0,361,3)]
        self.draw(points, c, edge, width)

    def save(self,name):
        crop = self.art.crop(self.art.getbbox())
        crop.thumbnail((512,512), Image.Resampling.LANCZOS)
        crop.save(DEST/(name+'.png'),optimize=True)


def fist():
    a = Pen()
    p, l = a.path, a.line
    wine, chestnut = '#673038', '#984245'
    hot, pale, shine = '#f79479', '#ffc79b', '#ffedca'
    # Tucked fingers under the crossing thumb. The palm flows into the wrist.
    contour = ('M507 149 Q471 153 415 140 C351 120 334 75 295 40 '
               'Q280 24 245 22 L157 29 L83 42 Q49 47 39 69 '
               'L24 106 Q16 123 26 145 Q10 175 24 207 Q22 218 31 246 '
               'Q23 269 42 309 Q50 325 73 334 L145 353 Q166 358 195 355 '
               'Q281 355 337 336 Q393 322 433 326 L507 337 Z')
    p(contour, ['#ffe2b5','#ffbd94','#ee8a79','#d25b5c','#803740','#452433'],
      gradient=(242,42,199,357))
    # A violet reflected edge below the palm.
    p('M44 297 Q77 314 130 315 Q235 348 305 319 Q356 299 386 293 '
      'Q431 283 505 312 L505 335 Q422 319 386 328 Q355 328 302 346 '
      'Q251 357 165 354 L72 332 Q51 324 44 297Z','#864250')
    p('M87 336 Q216 358 307 331 Q385 307 436 313 L505 323 L505 335 '
      'Q415 319 362 332 Q282 353 219 355 Q153 363 87 336Z', '#4b2637')
    # Wrist highlights and tendons.
    p('M319 78 Q354 112 407 137 Q443 145 505 153 L505 211 '
      'Q449 189 417 191 L450 207 Q406 194 365 204Z', pale)
    p('M360 115 Q397 139 450 147 L500 154 L492 169 Q450 158 411 160 '
      'Q378 152 360 115Z',shine)
    p('M387 214 Q399 207 411 202 Q404 213 413 225 L479 243 Q443 235 405 240 '
      'Q366 237 363 225Z','#ed866c')
    p('M386 254 Q452 243 500 253 L503 287 Q465 265 414 268 L389 275 Z',hot)
    p('M389 277 Q400 262 453 268 Q430 276 422 282 L383 303Z','#c2615c')
    p('M369 306 Q409 286 435 294 Q417 295 389 309Z','#b15152')
    l('M425 178 Q466 183 490 196','#e38564',3)
    # Heel of hand.
    p('M132 274 Q212 207 274 210 L379 229 Q386 261 358 283 '
      'Q321 304 287 309 Q204 334 148 311Z',['#ce635e','#ffad8b','#e57765'],gradient=(214,222,239,331))
    p('M168 300 Q214 254 259 250 Q306 251 339 243 Q309 269 235 278 '
      'Q208 285 185 306Z','#ffc597')
    p('M198 239 Q209 197 213 151 L301 203 Q331 226 378 228 '
      'Q343 251 303 251 Q256 242 197 274Z','#b85550')
    p('M183 219 L203 121 L287 214 Q302 229 326 236 Q282 234 260 231 '
      'Q227 230 195 269Z',wine)
    l('M251 308 Q301 306 337 289',chestnut,4)
    l('M377 216 Q400 222 405 245',chestnut,4)
    l('M114 72 Q190 42 226 52 Q157 109 211 221 Q196 256 146 293',wine,24)

    # Index knuckle and angular middle phalanx.
    p('M25 121 Q22 100 44 65 Q56 46 92 44 L183 31 L235 32 '
      'Q178 54 166 122 Q130 165 83 165 Q28 176 25 121Z',
      [shine, '#ffb28e','#df6c61',chestnut],gradient=(86,38,95,162))
    p('M37 99 L52 70 Q60 60 81 56 L167 40 L131 60 Q92 63 77 84 L58 95Z', shine)
    p('M84 79 Q105 66 138 69 Q118 89 117 107 L89 122 L76 110Z',pale)
    p('M67 149 Q115 157 136 111 L159 79 L156 127 L127 160 L82 169Z',chestnut)
    p('M32 113 L38 133 L73 149 L49 148 L38 146Z','#f4997b')
    l('M64 107 Q75 113 76 129', '#b8574d', 4)
    l('M124 78 Q126 97 117 107',chestnut,4)
    # Folded middle finger.
    p('M24 147 Q48 160 87 147 Q127 141 167 119 L194 156 '
      'Q174 192 127 202 Q74 216 27 211 Q15 183 24 147Z',
      [pale, '#f59a81','#cd5659',wine],gradient=(60,149,72,211))
    p('M87 168 Q100 149 126 145 L148 139 L138 170 L116 180 L101 173Z',pale)
    p('M32 164 L72 162 Q86 178 63 177 L38 180Z','#ffba99')
    p('M153 122 L188 147 Q180 195 120 203 L105 199 Q148 182 153 122Z',chestnut)
    l('M26 143 Q50 155 79 149 L117 142 Q144 138 156 120',wine,6)
    l('M62 167 Q73 176 79 182','#cb6955',4)
    # Ring finger.
    p('M24 204 Q87 209 125 194 Q176 186 177 155 Q200 174 200 217 '
      'Q181 259 145 270 L63 268 L32 247Z',
      ['#f69d89','#ffb18e','#de7369','#9b414c'],gradient=(93,193,96,260))
    p('M42 216 Q81 217 107 209 L141 204 L116 224 L59 228Z',pale)
    p('M45 218 L83 217 L70 222 L49 224Z',shine)
    p('M150 190 L176 171 Q207 216 169 245 L138 253 Q166 232 150 190Z','#ad4a4b')
    l('M28 202 Q102 214 159 182 L177 164',wine,6)
    l('M80 237 Q75 232 74 226',chestnut,3)
    # Little finger curls into the palm.
    p('M34 245 Q60 255 109 247 Q172 243 194 219 Q210 258 174 291 '
      'Q159 306 133 312 Q104 319 56 313 Q29 297 34 245Z',
      ['#dc796b','#ffb596','#dd7163','#ab4c53'],gradient=(55,253,66,317))
    p('M47 264 Q104 267 137 253 L116 275 L58 279Z',pale)
    p('M129 300 Q171 284 176 242 L192 234 Q201 269 170 296 L151 304Z','#b85753')
    l('M33 245 Q69 256 128 246 Q175 241 188 214',wine,6)
    l('M64 284 Q79 288 86 302',chestnut,4)
    l('M54 313 Q115 329 167 299',wine,5)
    l('M188 168 Q217 237 177 276',wine,6)
    # Thumb, thumbnail and thenar pad.
    p('M401 225 Q370 229 337 224 Q279 217 248 179 L200 132 '
      'Q173 155 139 147 Q104 139 105 110 Q99 86 135 59 '
      'Q179 31 242 25 Q277 23 299 49 L362 118 Q394 145 401 225Z',
      [shine,'#ffb38d','#f79874','#d86962','#a74244'],gradient=(277,41,194,163))
    p('M121 85 Q133 69 159 56 Q205 35 247 33 L272 39 '
      'Q201 42 179 78 L163 89Z',shine)
    p('M180 87 Q200 70 217 69 L242 79 Q218 85 213 113 L183 120Z','#fca88a')
    p('M111 111 Q126 137 149 130 Q168 125 181 114 Q193 106 209 87 '
      'Q205 117 198 127 Q173 155 141 147 Q123 143 111 111Z','#cb6257')
    p('M115 98 Q116 88 135 78 Q148 73 162 89 Q168 100 171 108 '
      'Q162 122 131 129 Q119 125 115 98Z',['#fff2d6','#fbb9a8','#ed877e'], '#ab5951',4,(131,84,156,120))
    p('M122 95 Q128 86 139 85 L144 90 Q131 96 124 105Z',shine)
    l('M162 85 Q174 91 174 109',chestnut,3)
    p('M256 49 Q295 51 318 96 Q304 89 281 88 L242 65Z',pale)
    p('M297 108 Q328 93 359 145 Q380 156 386 177 Q322 187 306 155Z',pale)
    p('M320 122 Q350 127 366 152 L343 144Z',shine)
    p('M223 110 Q238 152 286 178 Q330 206 381 201 Q363 237 302 216 '
      'Q237 198 212 144 L201 128Z','#cd6158')
    p('M204 132 Q250 190 288 205 L257 196 Q219 182 204 132Z',chestnut)
    l('M111 120 Q117 153 158 149 Q173 149 200 132 '
      'Q212 123 220 92',wine,7)
    l('M202 130 Q238 192 277 209 Q319 229 360 222',wine,6)
    l('M238 88 Q232 93 229 109',chestnut,4)
    l('M276 160 Q284 148 304 146','#c75f4e',3)
    l('M151 213 Q155 217 164 218','#d57962',3)
    l('M179 283 L191 273',wine,3)
    l(contour, INK,14)
    a.save('WheelFist')


def keys():
    a = Pen()
    p, l, oval = a.path, a.line, a.ring
    metal = ['#586674','#effbff','#99a8af','#5d6879','#d1dce3','#ffffff','#7c8798']
    shade = '#485368'
    hi = '#fffaff'
    # Rear arc of a nickel split ring.
    oval(193,114,80,85,None,INK,40)
    oval(193,114,80,85,None,shade,24)
    oval(193,113,80,85,None,'#94a1af',16)
    oval(193,113,85,90,None,'#c7dee5',6)
    l('M111 107 C116 50 151 22 198 25 Q245 26 269 78',hi,8)
    l('M143 65 Q171 33 202 40',hi,5)
    l('M223 31 L235 39','#899399',6)
    # A motel-style enamel tag with a small house debossed into the face.
    a.frame(271,115,71)
    tag = ('M-19 -37 Q0 -47 19 -37 L82 54 Q98 76 90 104 L52 209 '
           'Q45 228 24 231 L-24 231 Q-45 228 -52 209 L-90 104 Q-98 76 -82 54Z')
    p(tag,['#a0f4e3','#42a9a8','#163249','#275664','#85e3cd'],INK,14,(-84,138,88,138))
    l('M-16 -32 L-75 56 Q-91 74 -81 102 L-44 202','#d2fff5',6)
    inner = ('M-14 -20 Q0 -32 14 -20 L72 57 Q85 74 77 99 L40 206 '
             'Q36 216 21 216 L-21 216 Q-35 216 -40 206 L-77 99 Q-85 74 -72 57Z')
    p(inner,['#73f1cf','#43c6b7','#119c9f','#077582','#0a415f'],'#113447',6,(-60,47,63,128))
    l('M-52 43 L-33 14','#bdfbeb',6)
    l('M-60 60 Q-73 77 -65 95 L-51 136','#95f3d9',5)
    l('M-24 201 L22 201 Q29 200 31 189 L44 151','#41bebe',5)
    oval(0,0,23,23,'#94f4d8')
    oval(0,0,18,18,'#1e2133')
    # House mark oriented along the tag's long axis.
    for y,c in [(107,'#0e525a'),(102,'#fff2d6')]:
        u,v = a.xy((0,y))
        a.frame(u/S,v/S,-19)
        p('M-47 -1 L0 -42 L25 -21 L25 -38 L36 -38 L36 -12 '
          'L48 -1 L42 7 L0 -27 L-41 7Z',c)
        p('M-33 4 L0 -20 L33 4 L33 39 L10 39 L10 12 L-10 12 L-10 39 L-33 39Z',c)
        a.frame(271,115,71)
    # Key blanks with visible shoulders and offset cuts. Each edge has a
    # separate cast shadow and polished chamfer for legibility when tiny.
    for bright in [False, True]:
        if bright:
            a.frame(186,187,37)
            edge, shadow, line, middle = '#faffff', '#555b6d', '#777f8d', '#c4ccd7'
            tint = metal
            teeth = ('L26 188 L8 204 L26 220 L26 232 L14 244 L25 257 '
                     'L25 273 L5 294 L10 300 L26 306 L26 319 L4 346')
            head = ('M-53 -32 Q0 -58 53 -32 L84 1 Q89 7 87 28 '
                    'L72 106 L43 134 L-42 134 L-72 106 L-87 28 Q-89 7 -84 1Z')
        else:
            a.frame(113,131,-13)
            edge, shadow, line, middle = '#fff7b2', '#7a4434', '#a86331', '#e9b955'
            tint = ['#ce8638','#fff3b1','#f8c46c','#bd7137','#ffdb84','#fffac8','#b57331']
            teeth = ('L26 179 L11 193 L11 207 L26 218 L26 237 L4 256 '
                     'L15 267 L26 278 L26 294 L15 301 L25 315 L4 346')
            head = ('M-75 -6 Q-55 -41 0 -42 Q52 -41 75 -6 Q105 37 78 85 '
                    'L42 131 L-40 131 L-78 85 Q-105 37 -75 -6Z')
        blade = ('M-42 112 L43 112 L49 153 L27 158 '+teeth+
                 ' L-12 346 L-28 325 L-28 159 L-47 158Z')
        p(blade,tint,INK,13,(-35,190,27,186))
        p('M-25 151 L-17 153 L-17 328 L-10 340 L-21 328 L-25 319Z',edge)
        p('M-12 167 L0 158 L0 333 L-11 327Z', shadow)
        l('M3 165 L3 289',edge,4)
        l('M-12 183 L-11 240',line,4)
        p('M-39 137 L42 137 L40 149 L29 149 L22 158 L-21 158 L-24 151 L-44 151Z',shadow)
        l('M-38 145 L24 145', edge,5)
        l('M9 335 L23 318', shadow,5)
        p(head,tint,INK,13,(-13,-45,60,122))
        if bright:
            p('M-75 8 L-49 -26 L-21 -31 L-50 -16 L-67 15 L-62 91 L-75 48Z',edge)
            p('M68 0 L80 12 L66 101 L39 127 L-30 127 L35 116 L57 93Z',shadow)
            p('M-54 32 L52 32 Q61 34 58 47 L45 90 L24 108 L-27 108 '
              'L-47 88 L-60 43 Q-61 36 -54 32Z',['#283348','#45505c','#17273b'],shadow,6,(-34,28,21,107))
            p('M-47 44 L47 44 L38 82 L23 95 L-20 95 L-34 83Z',
              ['#7f8e98','#34445a','#192738'],gradient=(-41,44,41,71))
            l('M-45 44 L38 44','#aebfbf',5)
            for x in (-22,-6,10,26):
                l(f'M{x} 55 L{x-5} 80','#27303d',7)
                l(f'M{x+3} 55 L{x-2} 79','#657382',3)
            l('M-48 94 L-31 111 L21 111',edge,5)
        else:
            oval(0,44,70,69,None,shadow,6)
            oval(0,44,64,62,None,edge,4)
            oval(0,44,53,52,None,line,6)
            l('M-75 32 Q-71 -26 0 -33',edge,6)
            p('M-57 105 Q18 142 64 92 L39 124 L-39 124Z',shadow)
            l('M-27 54 L0 36 L29 56 L0 72Z',shadow,6)
            l('M-19 55 L0 44 L17 55',edge,4)
        oval(0,3,28,24,edge)
        oval(0,0,27,22,shadow)
        oval(0,2,23,18,INK)
        l('M-18 17 Q0 26 19 14',middle,4)
    a.frame()
    # Segments passing through all three eyes.
    for shape,shimmer in (
        ('M113 131 Q107 104 118 80','M107 128 Q104 101 114 80'),
        ('M190 188 Q228 189 252 158 L270 114','M191 194 Q225 194 255 161 L273 116')):
        l(shape,INK,33)
        l(shape,shade,22)
        l(shape,'#a3abb4',14)
        l(shimmer,hi,6)
    l('M216 181 L223 197',shade,6)
    l('M253 139 L271 147',shade,6)
    a.save('WheelKeys')


if __name__ == '__main__':
    fist()
    keys()
