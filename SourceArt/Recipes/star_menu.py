"""Draw the 3 x 4 Star menu. Units are pixels of the 480 x 800 display.
star_art supplies the common status strip and the three lower soft keys.
"""
from functools import lru_cache
from math import cos, sin, tau
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw, ImageFilter, ImageFont

APPS = ('Контакты', 'Сообщения', 'Вызовы', 'Интернет', 'Календарь', 'Музыка',
        'Камера', 'Галерея', 'Игры', 'Мои файлы', 'Будильник', 'Настройки')
S = 3
WHITE = '#ffffff'
DARK = '#331427'
SILVER = ('#fafcff', '#e4e6ed', '#9797a4', '#d2d3df')
STEEL = ('#e7ebff', '#827e8b', '#494654', '#a69ba9')
PINK = ('#ffcbec', '#ff6daf', '#e8277a', '#b30d59')
GOLD = ('#fffabd', '#ffdf53', '#f59316', '#cf4d0b')


def px(n):
    return round(n*S)


def point(x, y):
    return px(x), px(y)


def box(x, y, w, h):
    return (*point(x, y), *point(x+w, y+h))


def points(coords):
    return [point(*p) for p in coords]


@lru_cache(maxsize=3)
def font(size):
    path = Path('C:/Windows/Fonts/tahomabd.ttf')
    if not path.exists():
        path = Path(__file__).resolve().parents[2]/'Albuquerque/Assets/Interface/Resources/NM/Sans.ttf'
    return ImageFont.truetype(str(path), px(size))


@lru_cache(maxsize=128)
def ramp(colors, h):
    # Interpolate each interval in display space, like a small LCD palette.
    colors = [ImageColor.getcolor(c, 'RGBA') for c in colors]
    data = []
    for y in range(h):
        u = (len(colors)-1)*y/(h-1)
        i = min(len(colors)-2, int(u))
        data.append(tuple(round(a+(b-a)*(u-i)) for a,b in zip(colors[i], colors[i+1])))
    result = Image.new('RGBA', (1,h))
    result.putdata(data)
    return result


class Art:
    def __init__(self, width=120, height=104):
        self.image = Image.new('RGBA', point(width,height))
        self.d = ImageDraw.Draw(self.image, 'RGBA')

    def fill(self, mask, colors):
        bounds = mask.getbbox()
        if not bounds:
            return
        x,y,r,b = bounds
        source = ramp(colors, max(b-y, 2)).resize((r-x,b-y))
        self.image.paste(source, (x,y), mask.crop(bounds))

    def shape(self, method, xy, colors, edge=None, weight=1, **opts):
        if colors is None or isinstance(colors, str):
            getattr(self.d, method)(xy, fill=colors, outline=edge, width=px(weight), **opts)
        else:
            mask = Image.new('L', self.image.size)
            getattr(ImageDraw.Draw(mask),method)(xy, fill=255, **opts)
            self.fill(mask, colors)
            if edge:
                getattr(self.d, method)(xy, outline=edge, width=px(weight), **opts)

    def rect(self,x,y,w,h,r,c,e=None,k=1):
        self.shape('rounded_rectangle',box(x,y,w,h),c,e,k,radius=px(r))

    def oval(self,x,y,w,h,c,e=None,k=1):
        self.shape('ellipse',box(x,y,w,h),c,e,k)

    def disc(self,x,y,r,c,e=None,k=1):
        self.oval(x-r,y-r,2*r,2*r,c,e,k)

    def line(self,coords,color,width=1):
        self.d.line(points(coords),color,width=px(width),joint='curve')

    def poly(self,coords,colors,edge=None,width=1):
        self.shape('polygon',points(coords),colors,edge,width)

    def arc(self,x,y,w,h,start,end,color,width=1):
        self.d.arc(box(x,y,w,h),start,end,color,width=px(width))

    def text(self,x,y,text,size,color,shadow=None):
        f = font(size)
        if shadow:
            self.d.text(point(x,y+1.5),text,font=f,anchor='mm',fill=shadow)
        self.d.text(point(x,y),text,font=f,anchor='mm',fill=color)

    def put(self,other,x=0,y=0,angle=0):
        image = other.image
        if angle:
            image = image.rotate(angle, resample=Image.Resampling.BICUBIC)
        self.image.alpha_composite(image,point(x,y))


def book():
    a = Art()
    for i,c in enumerate((GOLD,('#c6ffff','#02b5e7'),('#d7ff99','#4abd45'))):
        a.rect(92,19+19*i,11,18,3,c,DARK,1.3)
    a.rect(23,11,74,85,8,'#951446',DARK,2)
    a.rect(26,12,68,80,5,SILVER,'#6a445c',1.5)
    a.line([(35,89),(91,89)],'#988ba1',1)
    a.rect(21,8,74,78,7,PINK,'#771039',2)
    a.rect(24,10,68,74,6,PINK,'#ffc0e4',1.5)
    a.line([(36,10),(36,84)],'#b82066',1.5)
    a.line([(38,10),(38,84)],'#ffafce',1.5)
    for y in (22,39,56,73):
        a.disc(29,y,5,'#85103b','#ffb9cf')
        a.rect(14,y-3,17,6,3,SILVER,'#492734')
    a.oval(45,49,39,26,('#d61563','#a90e54'))
    a.rect(43,63,43,12,1,('#d61563','#a90e54'))
    a.oval(45,48,39,24,SILVER,'#93325a')
    a.rect(44,61,41,11,2,('#f2f2ff','#c4c6de'))
    a.line([(49,60),(52,56),(59,54)],WHITE,2)
    a.disc(64,39,14,('#fffde5','#fff5a2','#f8ae43'),'#922851',1.3)
    a.arc(52,27,24,24,193,300,WHITE,2)
    j = Art()
    j.put(a,angle=5)
    return j


def envelope():
    a = Art()
    a.rect(10,32,100,61,6,'#a94b10',DARK,2)
    a.rect(10,28,100,61,5,GOLD,'#9b410d',2)
    a.poly([(12,32),(60,69),(108,32),(108,82),(12,82)],('#ffe585','#efa324'))
    a.poly([(12,85),(57,48),(63,48),(108,85),(103,88),(17,88)],('#fff5b4','#ffc329'),'#cd7518')
    a.poly([(11,31),(109,31),(65,66),(59,68),(52,65)],'#b24c0d')
    a.poly([(11,31),(15,29),(105,29),(109,31),(63,64),(57,64)],('#fffce7','#ffdb71','#f79d11'),'#c97a1b')
    a.line([(13,32),(59,63),(62,63),(105,33)],'#fffdd0',2)
    a.line([(17,30),(103,30)],WHITE,2)
    b = Art()
    b.put(a,angle=-6)
    b.rect(60,8,49,32,12,PINK,'#7f1946',2)
    b.poly([(67,35),(68,47),(82,36)],('#fc4993','#be0750'))
    b.arc(62,11,40,18,186,289,'#ffeaf9',2)
    for x in (74,85,96):
        b.disc(x,24,3.5,WHITE,'#c32463')
    return b


def calls():
    a = Art()
    for x,y,col,s in [(65,25,('#adfcff','#0691ec','#0255bc'),1),(62,47,GOLD,-1)]:
        a.poly([(x+s*u,y+v) for u,v in [(-14,-4),(2,-4),(2,-13),(19,0),(2,13),(2,5),(-14,5)]], col,DARK,1.5)
        a.line([(x-11*s,y-2),(x+3*s,y-2),(x+3*s,y-9)],WHITE,1.5)
    a.poly([(19,19),(31,16),(40,32),(34,48),(42,58),(51,65),(66,73),(84,65),
            (101,74),(98,88),(91,95),(77,97),(61,94),(42,85),(27,70),(17,52),(13,35)],('#dffcad','#93e43e','#34a934','#096817'), '#10432b',2)
    a.line([(20,33),(21,44),(28,60),(39,73),(52,81),(64,86),(78,88)],'#9de82f',4)
    a.line([(20,35),(22,46),(27,56),(34,65)],'#f1ffae',2)
    for x,y,w,h in [(14,9,27,34),(68,65,38,25)]:
        a.rect(x,y,w,h,7,('#ecffb2','#8ae944','#3ead25','#137427'),'#184631',2)
        a.arc(x+3,y+3,w-7,h-8,182,285,WHITE,2)
    a.line([(78,68),(99,68)],'#efffb9',1.5)
    return a


def internet():
    a = Art()
    a.disc(60,50,43,('#c1faff','#69d9ff','#038ce6','#09329e','#409cde'),'#173665',2)
    a.disc(60,50,40,None,'#aff7ff',1)
    for k in (21,34):
        a.oval(60-k,10,2*k,80,None,'#a3ebff',1.5)
    a.line([(60,10),(60,90)],'#bce7ff',1.2)
    for k,w in [(28,33),(49,40),(70,33)]:
        a.arc(60-w,k-13,w*2,22,6,174,'#aeedff',1.5)
    for p in [[(32,23),(42,17),(54,14),(53,22),(45,27),(51,33),(41,38),(39,48),(32,46),(29,38),(26,36)],
              [(39,49),(48,50),(56,55),(64,58),(58,67),(52,68),(49,81),(43,72),(44,64),(37,58)],
              [(65,26),(75,21),(88,24),(95,34),(86,38),(84,45),(77,41),(69,41),(64,36),(60,37)],
              [(71,44),(81,47),(85,56),(81,65),(76,73),(73,66),(72,57),(65,55),(65,47)]]:
        a.poly(p,('#efffd2','#8bea49','#319847'),'#247e5f',1)
    a.arc(22,12,77,77,193,280,WHITE,3)
    b = Art()
    b.put(a,angle=-15)
    c = Art()
    c.arc(3,34,114,39,-27,207,'#293254',7)
    c.arc(3,32,114,39,-25,205,'#c6daec',6)
    c.arc(6,33,108,32,-21,200,WHITE,2)
    b.put(c,angle=26)
    return b


def calendar():
    a = Art()
    a.rect(17,19,86,75,7,STEEL,DARK,2)
    a.rect(17,15,86,75,6,('#fff','#fff','#dde5ed','#acb9d1'),'#46324e',1.5)
    a.rect(17,15,86,25,5,('#ff928e','#ff4545','#b7101e'),'#781321',1.5)
    a.line([(18,36),(101,36)],'#9a0a23',4)
    for x in (35,60,85):
        a.disc(x,24,5,'#821322','#ff9697',1)
        a.rect(x-3.5,8,7,18,3,STEEL,'#523c4f',1)
        a.line([(x-1,10),(x-1,19)],WHITE,1.5)
    a.text(60,61,'9',44,'#29395b',WHITE)
    a.poly([(82,88),(100,70),(100,86),(98,88)],'#8b8b9b')
    a.poly([(82,88),(83,71),(100,70)],SILVER,'#898a93',1)
    return a


def music():
    a = Art()
    a.disc(52,52,43,('#e7fffa','#65b2df','#6072bd','#ffeaff','#9193d3'),'#283c6c',2)
    for i,c in enumerate(('#69d6fc','#80f4d0','#f4f7bd','#fff6e3','#e7c9fb')):
        for start in (108,288):
            t = start+i*9
            a.d.pieslice(box(12,12,80,80),t,t+9,c)
    for radius in (13,16,40):
        a.disc(52,52,radius,None,'#e6f4ff',1)
    a.disc(52,52,10,STEEL,'#546790',2)
    a.disc(52,52,6,DARK)
    a.arc(15,15,74,74,201,267,WHITE,3)
    a.poly([(46,76),(46,31),(102,15),(102,68),(92,68),(92,37),(56,48),(56,78)],
           ('#ffbaea','#fa3893','#b01b72','#ef2678'),'#710b46',2)
    a.line([(49,64),(49,34),(97,20)],'#ffb6df',2)
    a.line([(95,39),(95,57)],'#ff83cb',2)
    for x,y in [(39,79),(85,68)]:
        a.oval(x-16,y-12,33,23,PINK,'#710b46',1.8)
        a.arc(x-13,y-9,24,17,192,286,'#ffe7f9',2.4)
    return a


def camera():
    a = Art()
    a.rect(22,16,24,12,4,STEEL,DARK,1.5)
    a.rect(68,18,30,9,3,STEEL,DARK,1)
    a.rect(7,22,106,65,10,STEEL,DARK,1.8)
    a.rect(7,23,106,60,8,('#ffbedd','#eb5c99','#b91d5f','#ff97c3'),'#961245',1.5)
    a.rect(10,26,100,54,6,None,'#ffc4e1')
    a.rect(14,32,14,43,6,PINK,'#961245')
    a.rect(85,28,21,11,3,('#fff','#fffde7','#ffd990'),'#91274f',1.5)
    a.disc(33,34,3,'#daefe8',DARK)
    for radius,c in [(30,STEEL),(27,SILVER),(24,'#1b2434'),(21,STEEL),
                     (18,'#07132a'),(15,('#6c99ae','#140f35','#335cdb','#44cbe6'))]:
        a.disc(61,56,radius,c,'#2b2a46',1)
    a.disc(61,56,9,'#061129')
    a.disc(55,50,5,'#c9eeff')
    a.disc(54,49,3,WHITE)
    a.disc(69,64,2,WHITE)
    a.arc(35,30,52,52,195,264,WHITE,2)
    return a


def gallery():
    a = Art()
    a.rect(16,12,82,69,2,SILVER,DARK,1.5)
    a.rect(21,17,72,54,0,('#ff8643','#ffd183','#ffddea'))
    a.disc(42,32,10,WHITE)
    b = Art()
    b.put(a,angle=10)
    p = Art()
    p.rect(23,25,84,66,2,SILVER,DARK,1.5)
    p.rect(24,26,82,61,1,'#fafdfd')
    p.rect(29,31,72,50,0,('#2393f6','#78ddff','#fff'))
    p.disc(82,45,9,('#fff1aa','#f9af28'),'#fffddf',1.5)
    p.poly([(29,62),(42,49),(46,51),(57,44),(72,56),(81,55),(101,66),(101,81),(29,81)],
           ('#b9e572','#437833','#0f5030'))
    p.poly([(29,68),(43,63),(57,64),(80,70),(101,71),(101,81),(29,81)],('#d9f858','#439813'))
    p.poly([(53,81),(67,75),(66,73),(55,68),(56,66),(70,64),(61,67),(74,71),(78,75),(73,81)],
           ('#fffedb','#eda255'))
    b.put(p,angle=-9)
    return b


def games():
    a = Art()
    for x in (22,76):
        a.rect(x,16,22,15,5,STEEL,DARK,1.5)
    outline = [(9,87),(6,79),(7,62),(12,42),(17,31),(25,24),(36,22),(45,24),(75,24),
               (84,22),(95,24),(103,31),(108,42),(113,62),(114,79),(111,87),(106,90),
               (99,90),(93,84),(82,64),(38,64),(27,84),(21,90),(14,90)]
    a.poly(outline,STEEL,DARK,2)
    a.poly([(x,y-4) for x,y in outline],SILVER,'#393955',1.5)
    a.line([(13,42),(19,29),(26,24),(35,22),(46,23),(74,23),(85,22),(92,24),(99,29)],WHITE,2)
    for x in (32,88):
        a.disc(x,42,18,('#a8acba','#d1d1dc','#ededfe'),'#f7f9fe',1.5)
    a.poly([(x+32,y+42) for x,y in [(-5,-14),(5,-14),(5,-5),(14,-5),(14,5),
            (5,5),(5,14),(-5,14),(-5,5),(-14,5),(-14,-5),(-5,-5)]],('#686475','#39364b','#151527'),DARK,1.5)
    for x,y,col in [(88,33,GOLD),(97,42,PINK),(88,51,('#bafd6f','#1f9f11')),(79,42,('#31e7ff','#1763dd'))]:
        a.disc(x,y,5,col,DARK,1)
        a.disc(x-1,y-2,1.3,WHITE)
    for x in (55,65):
        a.rect(x-3,47,7,5,2,STEEL,DARK)
    b = Art()
    b.put(a,angle=8)
    return b


def files():
    a = Art()
    a.rect(12,15,42,32,5,GOLD,'#963e14',1.5)
    a.rect(12,23,90,64,6,('#ffda68','#fa9909','#d45106'),'#963e14',1.5)
    for x,y in [(21,26),(24,31)]:
        a.rect(x,y,73,53,3,SILVER,'#8e7788')
        a.line([(x+6,y+6),(x+50,y+6)],'#8d9bc0',1.5)
        a.line([(x+6,y+11),(x+44,y+11)],'#8d9bc0',1.5)
    a.poly([(14,87),(22,49),(26,46),(110,46),(113,49),(105,85),(101,88),(17,88)],
           ('#fff7b2','#ffdc56','#ffb614','#fc9611'),'#a54b13',1.8)
    a.line([(17,83),(24,51),(27,48),(109,48)],'#fff9cd',2)
    a.rect(72,73,24,7,2,('#fffeee','#ffe2a6'),'#f9a52d')
    return a


def alarm():
    a = Art()
    a.rect(54,6,12,14,3,STEEL,DARK)
    a.rect(49,4,22,6,3,SILVER,DARK)
    for s in (-1,1):
        a.line([(60+23*s,78),(60+30*s,94)],DARK,9)
        a.line([(60+23*s,78),(60+30*s,94)],'#b6acbf',5)
        x = 60+29*s
        a.disc(x,27,19,PINK,DARK,1.5)
        a.arc(x-15,12,30,30,189,274,WHITE,2)
    a.disc(60,55,40,PINK,DARK,2)
    a.disc(60,55,36,SILVER,'#971756')
    a.disc(60,55,32,('#d3d5e0','#fff','#fff5da'),'#573a46',1.5)
    for i in range(12):
        t = i*tau/12
        a.line([(60+cos(t)*r,55+sin(t)*r) for r in (24 if i%3==0 else 26,29)],DARK,2.4)
    a.line([(48,46),(60,55),(74,41)],'#2b244a',4)
    a.line([(60,55),(69,75)],'#ec2458',2)
    a.disc(60,55,4,GOLD,DARK,1.5)
    return a


def settings():
    a = Art()
    for x,y,r,n,col in [(47,46,39,10,SILVER),(86,72,25,8,GOLD)]:
        contour = [(x+cos(t)*r*size,y+sin(t)*r*size) for i in range(n)
                   for t,size in [((i+offset)*tau/n,s) for offset,s in
                                  ((-.29,.79),(-.21,1),(.21,1),(.29,.79))]]
        a.poly([(u,v+4) for u,v in contour],STEEL,DARK,2)
        a.poly(contour,col,'#544154',1.3)
        a.disc(x,y,r*.68,col,WHITE,1.5)
        a.disc(x,y,r*.48,STEEL,'#635163',1)
        a.disc(x,y,r*.35,('#252139','#70536e'),DARK,1.3)
        a.arc(x-r*.43,y-r*.43,r*.86,r*.86,38,151,WHITE,1.6)
    return a


def bow(a,x,y):
    for s in (-1,1):
        a.oval(x+11*s-11,y-13,22,26,PINK,'#761744',1.8)
        a.oval(x+9*s-5,y-4,10,9,('#991439','#fb579f'),'#841439')
        a.arc(x+11*s-8,y-10,15,20,190,292,'#ffe6f4',1.7)
    a.disc(x,y,8,PINK,'#761744',1.6)
    a.arc(x-5,y-5,10,10,186,279,WHITE,1.7)


@lru_cache(maxsize=1)
def background():
    a = Art(480,800)
    a.rect(0,0,480,800,0,('#401833','#180b1e','#110b1b','#2d0b27','#681035'))
    for i,c in enumerate(('#551439','#781445','#932253')):
        a.arc(-185,420+18*i,820,365,-2,179,c,16-5*i)
        a.arc(-170,410+18*i,820,368,-4,179,c,1)
    for x,y,r in [(13,201,4),(454,245,4),(22,398,3),(318,496,5),(456,534,6),
                  (11,626,5),(155,686,3),(314,618,5),(467,642,4)]:
        a.poly([(x,y-r),(x+1,y-1),(x+r,y),(x+1,y+1),(x,y+r),(x-1,y+1),
                (x-r,y),(x-1,y-1)],'#cc5992')
    a.rect(0,44,480,53,0,('#8f345b','#61203f','#43132f','#531931'))
    a.line([(0,44),(480,44)],'#eda0c3',1)
    a.line([(0,97),(480,97)],'#e15d90',1.5)
    a.line([(0,98),(480,98)],DARK,2)
    a.text(240,68,'Меню',31,WHITE,DARK)
    bow(a,29,71)
    return a


@lru_cache(maxsize=1)
def icons():
    arts = []
    for draw in (book,envelope,calls,internet,calendar,music,camera,gallery,games,files,alarm,settings):
        icon = draw()
        tile = Art(136,120)
        tile.image.paste('#0a0008',point(8,11),icon.image.getchannel('A').filter(ImageFilter.GaussianBlur(px(3))))
        tile.put(icon,8,8)
        arts.append(tile)
    return arts


def menu(selected):
    """Return one menu state. The cursor wraps on the game side."""
    if not 0 <= selected < len(APPS):
        raise ValueError('Star menu selection must be 0..11')
    a = Art(480,800)
    a.put(background())
    for i,(icon,name) in enumerate(zip(icons(),APPS)):
        x = (83,240,397)[i%3]
        y = 163+147*(i//3)
        if i == selected:
            a.rect(x-75,y-57,150,143,15,('#ffbadf','#fe579f','#eb1a6b','#ff68a3'),'#761441',2)
            a.rect(x-72,y-54,144,137,12,('#ea79a9','#be326e','#9b124e','#740b39','#b5225a'),'#ffddf1',1.5)
            a.line([(x-60,y-53),(x+60,y-53)],WHITE,2)
        a.put(icon,x-68,y-60)
        a.text(x,y+60,name,22,WHITE,'#0e0613')
    return a.image.convert('RGB').resize((480,800),Image.Resampling.LANCZOS)
