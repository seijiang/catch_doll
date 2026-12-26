"""晴空绒绒游园会藏品。使用 Python 3.10+、Pillow、NumPy 在本地绘制。

所有轮廓、装饰和配色均为本项目原创程序插画，没有外部素材、字体或联网步骤。
运行 python Tools/Fairground/Icons/draw.py 重建图集和 112 像素浅色预览。
每格 384×384，左上角起从左至右排列。物件向左上受光，瓷釉亮边、右下反光。
"""
import json
import math
from pathlib import Path
from functools import lru_cache

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageColor

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
TARGET = ROOT / 'Assets/Resources/FairgroundIcons/Treasures.png'
S = 6
SIDE = 384
INK = '#343354'
WHITE = '#fffefa'
SUN = '#fff6b0'
GOLD, RED, PINK, BLUE, MINT, VIOLET, MILK, NIGHT, SILVER, GRAPE = (
    'gold', 'red', 'pink', 'blue', 'mint', 'violet', 'milk', 'night', 'silver', 'grape')
PALETTE = {
    GOLD: 'fff4a3 ffd54c ffad25 e16b28', RED: 'ffa09a ff5360 f32a54 b61b59',
    PINK: 'ffe0d8 ffacca ff76a4 db4f98', BLUE: 'a4fbff 50d5ff 3e9fff 4b59d7',
    MINT: 'c9ffef 60f0ce 25d4bc 108799', VIOLET: 'e4ccff bb95ff 9267ed 6335b1',
    MILK: 'ffffff fffcf1 ffeccb eab698', NIGHT: '606598 373a64 2d2950 20193e',
    SILVER: 'ffffff e2f6ff b4cfeb 8191c1', GRAPE: 'aea9ff 766fe2 4e42b8 282367',
    'jade': 'b8ffe8 42cebc 0e9b9e 156283', 'amber': 'ffdc78 ff9b34 f25224 ac1b45',
    'sky': 'f0ffff b6fcff 82e6ff 53a8ed', 'wine': 'ff7f9d d42965 9b1148 531848',
}


@lru_cache(None)
def ramp(color):
    values = np.array([ImageColor.getrgb('#' + x) for x in PALETTE[color].split()])
    y, x = np.mgrid[:256, :256] / 255
    u = .8*y + .2*x - .11*np.exp(-12*((x-.3)**2 + (y-.25)**2))
    rgb = np.stack([np.interp(u, [0, .33, .68, .96], c) for c in values.T], axis=-1)
    return Image.fromarray(rgb.astype('uint8'))


def xy(x,y):
    return (round((x+10)*S), round((y+10)*S))


def shape(points, color, w=2, edge=INK, closed=True):
    pts = [xy(*p) for p in points]
    if color:
        if color in PALETTE:
            x,y = map(min,zip(*pts))
            r,b = map(max,zip(*pts))
            size = (r-x+1,b-y+1)
            mask = Image.new('L',size)
            ImageDraw.Draw(mask).polygon([(a-x,c-y) for a,c in pts],255)
            fill = ramp(color).resize(size, Image.Resampling.BILINEAR)
            if min(size) > 13*S:
                # 宽暗部与窄亮边沿物体自身轮廓转折。
                for dx, dy, tone, power in [(-2,-5,'#4b2777',38),(1,2.9,WHITE,120)]:
                    shift = Image.new('L',size)
                    shift.paste(mask,(int(S*dx),int(S*dy)))
                    fill.paste(tone,(0,0,*size),ImageChops.subtract(mask,shift,scale=255/power))
            canvas.paste(fill,(x,y),mask)
        else:
            pen.polygon(pts,fill=color)
    if w:
        line = pts+[pts[0]] if closed else pts
        width = max(1,round(w*S))
        pen.line(line,edge,width,joint='curve')
        rad = width//2
        for a,b in (pts[0],pts[-1]):
            pen.ellipse((a-rad,b-rad,a+rad,b+rad),edge)


def path(*coords):
    # 两元点为直线终点，四元和六元组分别代表二次及三次贝塞尔曲线。
    out = [coords[0]]
    for c in coords[1:]:
        if len(c)==2:
            out.append(c)
        else:
            x,y = out[-1]
            for n in range(1,25):
                t=n/24
                u=1-t
                if len(c)==4:
                    out.append((u*u*x+2*u*t*c[0]+t*t*c[2],u*u*y+2*u*t*c[1]+t*t*c[3]))
                else:
                    out.append((u**3*x+3*t*u*u*c[0]+3*t*t*u*c[2]+t**3*c[4],
                                u**3*y+3*t*u*u*c[1]+3*t*t*u*c[3]+t**3*c[5]))
    return out


def p(c,*pts,w=2,e=INK):
    shape(path(*pts),c,w,e)


def l(c,w,*pts):
    shape(path(*pts),None,w,c,False)


def arc(x,y,a,b,start=0,end=360,tilt=0):
    q = math.radians(tilt)
    u,v = math.cos(q),math.sin(q)
    points=[]
    for i in range(1+int(abs(end-start)/5)):
        t=math.radians(start+i*5*(1 if end>start else -1))
        dx,dy=a*math.cos(t),b*math.sin(t)
        points.append((x+u*dx-v*dy,y+v*dx+u*dy))
    return points


def oval(x,y,a,b,c,w=2,e=INK,t=0):
    shape(arc(x,y,a,b,tilt=t),c,w,e)


def dot(x,y,r,c=WHITE,w=0,e=INK):
    oval(x,y,r,r,c,w,e)


def rect(x,y,a,b,r,c,w=2,e=INK):
    pts=[]
    for i,(u,v) in enumerate([(a-r,b-r),(r,b-r),(r,r),(a-r,r)]):
        pts+=arc(x+u,y+v,r,r,i*90,i*90+90)
    shape(pts,c,w,e)


def star(x,y,r,c=GOLD,n=5,w=1.3,k=.52,phase=-90,e=INK):
    pts=[]
    for i in range(n*2):
        t = math.radians(phase+i*180/n)
        a = r if i%2==0 else r*k
        pts.append((x+a*math.cos(t),y+a*math.sin(t)))
    shape(pts,c,w,e)


def spark(x,y,r,c=WHITE):
    star(x,y,r,c,4,0,.32)


def shine(x,y,a):
    oval(x,y,a,a*.45,WHITE,0,t=-35)
    dot(x+a*1.4,y-a*.7,a*.32)


def jewel(x,y,r,c=RED):
    dot(x,y,r+1.5,GOLD,1.5)
    dot(x,y,r,c,1,'#9e5348')
    shine(x-.32*r,y-.35*r,.36*r)


def eye(x,y,r=3):
    oval(x,y,r,1.22*r,NIGHT,.8)
    dot(x-.33*r,y-.49*r,.41*r)


def face(x,y,d):
    for s in [-1,1]:
        eye(x+d*s,y,d*.244)
        oval(x+d*1.36*s,y+.55*d,d*.35,d*.2,'#ff919c',0)
    oval(x,y+.23*d,.22*d,.16*d,INK,0)
    l(INK,1.65,(x-.36*d,y+.45*d),(x-.17*d,y+.7*d,x,y+.36*d),(x+.17*d,y+.7*d,x+.36*d,y+.45*d))


def cat():
    oval(51,75,30,23,BLUE,2.6)
    oval(50,77,23,20,MILK,1.6)
    for x in [30,69]:
        oval(x,92,12,7,'sky')
    p(BLUE,(19,35),(17,13,21,7,24,8),(31,8,40,16,42,19),(52,16,61,19),
      (73,8,77,7,80,10),(84,15,82,30,80,36),(92,60,71,68,51,68),(23,68,7,55,19,35),w=2.6)
    for s in [-1,1]:
        p(PINK,(50+s*25,16),(50+s*26,29),(50+s*16,24),w=1.4)
    p(MILK,(19,48),(19,31,37,41,45,31),(51,24,52,35,60,35),(80,34,84,49,74,56),(58,70,20,64,19,48),w=0)
    face(49,44,14)
    for s in [-1,1]:
        for y in [46,51]:
            l(INK,1.3,(49+s*24,y),(49+s*33,y+(y-48)*.75))
    rect(25,61,47,8,4,RED)
    jewel(51,69,5,GOLD)
    dot(51,71,1.8,INK)
    oval(28,74,10,15,'sky',2,t=-32)
    oval(43,81,12,15,GOLD,2,t=-25)
    l('#ac552b',2,(37,78),(44,75)); l('#ac552b',2,(40,83),(47,80)); l('#ac552b',2,(43,88),(50,85))
    p(BLUE,(70,74),(78,58,69,39,77,34),(92,25,97,56,91,71),(87,87,68,88,70,74))
    oval(82,41,11,10,'sky')
    for x in [78,84]: l(INK,1.4,(x,44),(x+1,50))
    l(INK,2,(74,53),(91,50)); l('#ff6178',3,(76,55),(90,53))
    shine(30,27,4)
    star(88,17,8,GOLD,4,1.3,.4)


def cassette():
    rect(5,15,90,73,7,'amber',2.6)
    rect(5,12,90,70,7,GOLD)
    rect(15,11,70,46,4,NIGHT)
    rect(18,14,64,40,3,BLUE,0)
    dot(63,33,16,GOLD)
    p(GRAPE,(18,33),(30,24),(46,39),(57,29),(77,45),(82,41),(82,53),(18,53),w=0)
    rect(18,43,64,11,1,RED,0)
    for j,row in enumerate(['0011001100','0111111110','1101111011','1111111111','0011111100','0001111000','0000110000']):
        for i,ch in enumerate(row):
            if ch=='1': rect(34+i*3,20+j*3,3,3,0,WHITE if j<2 else '#ff3651',0)
    for y in [24,30,36,42]:
        for x in [7,85]: l('#be5828',2,(x,y),(x+7,y))
    rect(20,70,60,15,2,NIGHT)
    for x in range(24,79,5): rect(x,74,3,10,0,GOLD,0)
    for x in [12,88]: dot(x,63,3,SILVER,1.3)
    p(RED,(43,60),(57,60),(50,67),w=1.3)
    spark(68,25,6); spark(25,21,3)


def bottle():
    p('sky',(35,14),(65,14),(65,31),(65,35,81,38,81,54),(81,85),(81,97,69,97),(31,97),
      (19,97,19,85),(19,54),(19,39,35,35,35,31))
    p(BLUE,(24,53),(40,61,60,42,76,53),(76,83),(76,92,66,92),(34,92),(24,92,24,83),w=0)
    p(MILK,(21,56),(46,60,55,50,79,52),(79,74),(53,70,44,81,21,74),w=1.4)
    dot(52,64,15,GOLD,1.8)
    p(MINT,(37,65),(48,68,48,51,63,59),(57,58,57,68,66,66),(62,82,39,83,37,65),w=1.5)
    l(WHITE,2,(43,71),(51,72,53,65))
    rect(31,7,38,14,4,RED)
    for x in range(37,67,7): l('#b62452',1.6,(x,14),(x,20))
    l(WHITE,3,(29,52),(29,44,40,38)); l(WHITE,2,(29,61),(29,70))
    for x,y,r in [(43,33,4),(57,42,3),(42,86,2),(65,82,4),(14,32,5),(87,19,6),(95,35,3)]:
        dot(x,y,r,'sky',1.4); dot(x-r*.3,y-r*.3,r*.35)


def robot():
    for x in [24,56]:
        rect(x+2,70,16,21,4,SILVER)
        rect(x-3,81,25,14,6,RED)
    l(INK,5,(48,8),(48,21));dot(48,8,6,RED,1.8);shine(46,6,2)
    for x in [15,76]: rect(x,27,11,20,5,GOLD)
    rect(20,16,61,38,10,MINT,2.5)
    rect(25,23,51,25,11,NIGHT)
    for x in [38,62]:
        oval(x,34,4,6,'#7cfff1',0);dot(x-1,32,1.5)
    l(WHITE,1.8,(46,39),(50,43,54,39))
    for x in [12,76]:
        rect(x,55,12,19,5,SILVER);dot(x+6,73,8,RED,2)
    rect(25,53,50,29,7,BLUE)
    rect(30,58,40,18,4,MILK,1.6)
    for x in [37,63]:
        for y in [62,67,72]: l(INK,1.4,(x-2,y),(x+2,y))
    star(50,67,9,GOLD)
    for y in [30,43]: dot(93,y,6,GOLD,2);dot(93,y,2,INK)
    l(INK,3,(84,37),(93,37))


def orb():
    dot(50,50,44,BLUE,2.6);dot(50,50,39,GRAPE)
    p(MINT,(11,50),(22,65,36,65,45,46),(55,20,74,18,88,43),(66,29,71,73,46,78),(24,81,16,68,11,50),w=0)
    p(PINK,(18,28),(47,9,49,70,87,50),(82,69,66,79,50,59),(34,35,36,27,18,28),w=0)
    l('#cefffc',1.6,(19,66),(51,82,59,23,79,35));shine(29,25,12)
    for x,y,r in [(53,21,4),(64,47,7),(26,48,4),(54,80,3),(76,65,3)]: spark(x,y,r)
    l('#adeaff',3,*arc(50,50,37,37,35,75))


def vinyl():
    rect(3,12,76,75,4,RED,2.6);rect(9,18,64,62,2,VIOLET,1.6)
    dot(38,48,23,GOLD,1.3)
    for i in range(5): rect(10,48+i*6,60,2+i*.62,0,'#d453ab',0)
    p(NIGHT,(10,68),(21,56),(31,68),(53,53),(70,72),(70,79),(10,79),w=0)
    dot(61,53,39,NIGHT,2.6)
    for r in range(21,38,4):
        for a in [205,25]: l('#8d9cee',1.4,*arc(61,53,r,r,a,a+48))
    for a in [115,295]:
        shape([(61,53)]+arc(61,53,36,36,a,a+22),'#826ebe',0)
        l('#ecc6ff',1.8,*arc(61,53,35,35,a+2,a+17))
    dot(61,53,18,PINK,2);dot(61,53,11,GOLD,1.5);dot(61,53,5,INK)
    spark(18,27,6);spark(87,38,5)


def camera():
    rect(16,16,22,13,4,RED);rect(52,11,31,15,5,SILVER);rect(5,22,90,62,10,NIGHT,2.6)
    rect(5,22,90,42,9,SILVER);rect(11,32,19,10,3,GOLD,1.7)
    for i,c in enumerate([RED,GOLD,MINT,BLUE]): rect(77+i*4,47,4,24,0,c,0)
    rect(74,29,14,11,3,NIGHT);spark(81,34,4);dot(20,53,6,RED,1.5)
    for r,c in [(25,MILK),(21,NIGHT),(16,BLUE),(12,GRAPE),(8,NIGHT)]: dot(50,49,r,c,1.8)
    shine(43,42,6);dot(57,56,3,'#71fdf5')
    rect(17,75,66,6,3,INK,0);rect(25,78,50,19,1,MILK,1.5);rect(29,78,42,12,1,PINK,0)
    p(VIOLET,(29,89),(44,79),(54,87),(62,80),(71,89),w=0)


def musicbox():
    dot(48,41,36,'sky',2.4);dot(48,41,31,BLUE,1.3)
    for a in range(-90,270,60):
        t=math.radians(a)
        def twig(u,v=0): return (48+math.cos(t)*u-math.sin(t)*v,41+math.sin(t)*u+math.cos(t)*v)
        l(WHITE,4,(48,41),twig(24));l(WHITE,3,twig(22,-6),twig(15),twig(22,6))
    jewel(48,41,5,VIOLET);shine(26,21,6)
    l(INK,5,(77,82),(91,82),(91,70));dot(91,69,6,GOLD,2)
    rect(15,70,66,24,5,VIOLET);rect(12,65,72,8,4,GOLD);rect(12,88,72,8,4,GOLD)
    for x in [24,35,61,72]: dot(x,81,2.5,SUN)
    star(48,81,10,GOLD)
    for x,y in [(9,34),(88,24)]:
        l(INK,3,(x,y),(x,y-13),(x+6,y-11));oval(x-4,y,5,3.5,PINK,1.6,t=-28)


def vase():
    # 盘尾小狮，青花云纹随弧度包裹肚腹。
    oval(53,78,40,15,BLUE);oval(53,74,39,12,MILK)
    oval(60,60,30,24,MILK)
    p(BLUE,(78,37),(85,16,106,32,93,51),(86,62,61,53,78,37))
    l(WHITE,2.6,(85,37),(92,40,81,51,78,41))
    for x in [28,56]: oval(x,77,12,8,MILK)
    for x,y in [(18,32),(30,22),(46,19),(62,24),(68,39),(65,54),(19,51)]:
        dot(x,y,13,BLUE,1.9);l('#c3ffff',2,*arc(x,y,7,7,130,295))
    oval(42,46,28,23,MILK,2);face(42,46,12)
    p(BLUE,(32,29),(42,25),(52,29),(42,40),w=1.3);dot(42,30,2.5)
    for i in range(3): l('#3982dc',2.4,*arc(72,55,9+i*4,8+i*4,5,109))
    jewel(43,69,4,RED)


def facet(x,y,a,b,colors,n):
    pts = [(x+a*math.cos(2*i*math.pi/n),y+b*math.sin(2*i*math.pi/n)) for i in range(n)]
    inner=[(x+(u-x)*.63,y+(v-y)*.63) for u,v in pts]
    shape(pts,colors[0],2.8)
    for i in range(n):
        shape([pts[i-1],pts[i],inner[i]],colors[i%len(colors)],.6,INK)
        shape([pts[i-1],inner[i-1],inner[i]],colors[(i+2)%len(colors)],.6,INK)
    shape(inner,colors[0],1.4,WHITE);spark(x-a*.48,y-b*.46,a*.27);spark(x+a*.45,y+b*.34,a*.15)


def gem():
    facet(50,50,40,46,[BLUE,'sky',GRAPE,'#6cffff','#177bc7',WHITE],6)
    p('sky',(25,50),(42,29),(68,29),(48,53),(35,67),w=0)
    l('#86fcff',1.8,(46,73),(63,63),(72,44));spark(33,41,11);spark(58,34,4)


def badge():
    for x,c in [(24,RED),(77,MINT)]:
        dot(x,64,23,SILVER,2.5);dot(x,64,18,c,1.6)
    star(23,66,12,GOLD);dot(77,66,10,VIOLET,1.5);oval(77,66,16,4,None,2,SUN,-25)
    dot(50,38,31,SILVER,2.4);dot(50,38,27,GRAPE,1.6)
    rect(35,42,30,18,7,MILK);rect(42,48,16,7,2,RED,1.4)
    rect(26,28,48,15,6,RED);oval(50,34,21,18,MILK);oval(50,34,16,13,NIGHT)
    shine(43,30,5);spark(57,38,5,'#81ffff')


def headset():
    for c,w in [(INK,17),(SILVER,12),(WHITE,3)]: l(c if c!=SILVER else '#93b9ec',w,*arc(50,51,37,38,165,375))
    for s in [-1,1]:
        x=50+s*31
        rect(x-12,42,24,40,10,NIGHT)
        oval(x+s*4,61,13,20,SILVER,2.3,t=-s*9)
        oval(x+s*6,61,10,15,GRAPE,1.6,t=-s*9)
        p(MINT,(x+8*s,50),(x-1*s,63),(x+5*s,63),(x+3*s,72),(x+13*s,59),(x+7*s,59),w=0)
    l(INK,5,(85,78),(82,91,60,91));rect(47,85,20,10,5,PINK)
    for y,h in [(38,6),(46,13),(54,9),(62,5)]: l('#1fcbbf',4,(y,54-h),(y,54+h))


def dial(x,y,r):
    for i in range(12):
        a = math.pi*i/6
        def tick(k): return (x+math.cos(a)*k,y+math.sin(a)*k)
        l(SUN,2.8 if i%3==0 else 1.7,tick(r),tick(r-(5 if i%3==0 else 2)))
    for color,w in [(INK,5),(WHITE,2.6)]: l(color,w,(x-10,y-8),(x,y),(x+10,y-14))
    jewel(x,y,3)


def watch():
    dot(50,11,11,GOLD,2);dot(50,11,6,INK)
    rect(40,16,20,10,3,GOLD)
    dot(50,58,39,GOLD,2.4);dot(50,58,32,VIOLET,1.8);dot(50,58,29,NIGHT,1.4)
    dot(44,62,18,GOLD);dot(51,56,17,'#343354');star(60,69,8,VIOLET)
    for x,y in [(55,45),(42,49),(63,58),(49,71)]: spark(x,y,3)
    dial(50,58,26);shine(23,33,6);jewel(50,22,4,VIOLET)


def mecha():
    for s in [-1,1]:
        x=50+s*16
        rect(x-9,70,17,21,3,NIGHT)
        rect(x-11,82,22,13,4,VIOLET)
        rect(40+s*31,60,19,20,5,NIGHT)
        p(GRAPE,(50+s*16,49),(50+s*38,44),(50+s*48,64),(50+s*23,67))
    p(GRAPE,(23,44),(77,44),(68,75),(50,83),(32,75))
    p(RED,(35,63),(65,63),(50,77));p(GOLD,(41,65),(59,65),(50,71),w=0)
    p(VIOLET,(50,7),(75,10,79,24),(82,48),(66,56),(50,63),(34,56),(18,48),(21,24),(25,10,50,7),w=2.6)
    p(NIGHT,(25,28),(50,32),(75,28),(70,49),(50,60),(30,49))
    for s in [-1,1]:
        p(MINT,(50+s*20,34),(50+s*3,40),(50+s*7,45),(50+s*18,43),w=1.3)
        p(GOLD,(50+s*5,35),(50+s*22,25),(50+s*39,4),(50+s*32,26),(50+s*6,40))
    p(SILVER,(41,47),(50,40),(59,47),(55,58),(45,58));l(INK,2,(50,48),(50,56))
    p(GRAPE,(42,12),(58,12),(55,31),(50,38),(45,31));jewel(50,24,4,RED)


def perfume():
    oval(50,16,15,12,VIOLET,2.4);shine(44,11,5)
    rect(39,24,22,13,3,GOLD)
    p(VIOLET,(41,33),(59,33),(69,33,89,48,87,62),(85,82,66,93,62,93),(38,93),
      (34,93,15,82,13,62),(11,48,31,33,41,33),w=2.4)
    p(GOLD,(20,60),(36,48,62,70,80,56),(80,70,69,86,62,86),(38,86),(28,86,20,70,20,60),w=1.5,e='#793d8f')
    p('#ffe4ff',(27,60),(34,43),(31,66),(39,84),(27,70),w=0)
    p('#eb8b7c',(69,56),(78,66),(63,86),w=0)
    for s in [-1,1]:
        p(PINK,(50,33),(50+s*30,16,50+s*27,48,50,37),w=1.7)
    jewel(50,34,5,VIOLET)
    dot(50,64,16,MILK,1.6)
    for i in range(5):
        a=i*math.pi*.4
        dot(50+7*math.sin(a),64+7*math.cos(a),4.8,VIOLET,1.1)
    dot(50,64,4,GOLD,1);shine(26,46,5);spark(78,53,6)


def synth():
    rect(3,25,94,64,7,GRAPE,2.6);rect(3,22,94,59,6,VIOLET)
    rect(9,30,40,16,4,NIGHT)
    l('#79ffff',2.5,(13,38),(18,38),(22,33),(26,43),(30,35),(35,41),(39,37),(45,37))
    for x,c in [(59,RED),(73,GOLD),(87,MINT)]:
        dot(x,38,6,c,1.6);l(INK,1.2,(x,33),(x,37))
    for i in range(10): rect(10+i*8,54,8,22,1.3,MILK,1.2)
    for i in [1,2,4,5,6,8,9]: rect(7+i*8,53,6,14,1,NIGHT,1)
    for i,h in enumerate([4,8,4,11,7,4,7,15,11,6,9,5,7,4]):
        rect(16+i*5,20-h,4,h,2,MINT if i%3 else PINK,1.1)


def cube():
    faces=[((50,3),(46,23),(-46,23),VIOLET),((4,26),(46,23),(0,47),GRAPE),((50,49),(46,-23),(0,47),NIGHT)]
    for j,((x,y),(a,b),(c,d),color) in enumerate(faces):
        def pt(m,n): return (x+(m*a+n*c)/3,y+(m*b+n*d)/3)
        for m in range(3):
            for n in range(3):
                f = [MINT,BLUE,PINK][j] if (m,n) in [(0,2),(2,1)] else color
                p(f,pt(m,n),pt(m+1,n),pt(m+1,n+1),pt(m,n+1),w=1.8)
        l('#ffeb9e',1.3,pt(.5,1.5),pt(1.5,.5),pt(1.5,1.5),pt(2.5,2.5))
        for m,n in [(.5,1.5),(1.5,.5),(1.5,1.5),(2.5,2.5)]: dot(*pt(m,n),2,SUN)
    jewel(50,49,8,GOLD);dot(50,47,3,INK);l(INK,3,(50,48),(50,53));spark(29,17,6)


def butterfly():
    rect(5,6,90,90,8,'amber',2.5);rect(7,4,86,87,6,GOLD)
    rect(13,10,74,75,3,NIGHT);rect(16,13,68,68,2,GRAPE,1.3,SUN)
    for s in [-1,1]:
        for y in [10,85]: jewel(50+38*s,y,3,VIOLET)
        l(SUN,1.8,(50,40),(50+4*s,31,50+9*s,29))
        p(VIOLET,(50,50),(50+s*27,39,50+s*32,63,50+s*17,71),(50+s*4,79,50+s*1,59,50,50))
        p(BLUE,(50,49),(50+s*10,24,50+s*33,17,50+s*32,27),(50+s*31,46,50+s*26,58,50,52))
        p(MINT,(50+s*3,48),(50+s*16,34,50+s*25,31),(50+s*20,48,50+s*3,48),w=1.2)
        dot(50+s*15,61,6,NIGHT,1);dot(50+s*15,61,3,PINK)
        spark(50+s*24,38,5)
    oval(50,51,4,15,GOLD,1.4);jewel(50,40,3,PINK)


def ring():
    # 留空内孔，大弧面紫玉配一圈镶金包边。
    outer=arc(50,56,43,33)
    inner=arc(50,48,22,13,360,0)
    shape(outer+inner,VIOLET,0);shape(outer,None,2.6);shape(inner,None,2)
    shape(arc(50,44,43,29)+arc(50,48,22,13,360,0),'#dab6ff',0)
    oval(50,44,43,29,None,2);oval(50,48,22,13,None,2)
    l('#744bc5',5,*arc(50,48,25,16,185,350));l(WHITE,3,*arc(50,45,38,25,205,269))
    l(SUN,2,*arc(50,55,40,30,30,150));l(WHITE,3,*arc(50,44,38,25,115,155))
    for x,y in [(25,70),(40,75),(56,76)]: spark(x,y,4)
    p(GOLD,(68,54),(82,62),(78,80),(61,87),(55,65));jewel(69,69,7,MINT);spark(85,30,8)


def globe():
    oval(51,93,30,6,GOLD);rect(42,79,18,13,4,GOLD)
    for c,w in [(INK,9),('#ffb835',5),(SUN,1.2)]: l(c,w,*arc(50,44,41,41,34,219))
    dot(50,44,34,BLUE,2.6)
    oval(50,44,17,34,None,1.3,'#ceffff',-20);oval(50,44,34,13,None,1.3,'#ceffff',-20)
    p(MINT,(18,37),(28,26),(42,22),(51,28),(45,36),(37,38),(37,47),(48,50),(49,59),(42,70),(36,52),(27,47),w=1.5)
    p(MINT,(58,28),(71,23),(81,37),(74,43),(68,42),(64,53),(55,46),(60,39),(54,36),w=1.5)
    oval(70,59,7,4,MINT,1.4,t=-34);shine(32,23,8);spark(56,65,6);star(88,15,9)


def mask():
    p(NIGHT,(11,32),(50,9),(89,32),(82,70),(65,90),(50,96),(35,90),(18,70),w=2.6)
    for s in [-1,1]:
        p(GOLD,(50+s*7,37),(50+s*31,19,50+s*43,5),(50+s*42,31,50+s*18,43))
        p(GRAPE,(50+s*3,40),(50+s*34,26),(50+s*39,45),(50+s*29,62),(50+s*20,56))
        p(PINK,(50+s*7,50),(50+s*31,41),(50+s*24,55),(50+s*14,56))
        p(MILK,(50+s*11,75),(50+s*28,61),(50+s*18,85))
        l('#fbc569',2,(50+s*29,61),(50+s*43,59,50+s*43,73,50+s*36,71),(50+s*33,70,50+s*37,67))
    p(VIOLET,(50,44),(62,65),(50,71),(38,65));jewel(50,29,6,RED)
    l(SUN,2,(42,81),(50,77),(58,81))


def gem2():
    oval(50,51,45,38,GOLD,2.5);oval(50,50,40,33,NIGHT)
    oval(50,49,37,30,VIOLET,1.6);oval(50,49,30,24,GRAPE,0)
    oval(50,50,25,20,'#8646db',0);oval(50,48,15,13,PINK,0)
    star(50,48,32,'#ffe2ff',6,0,.22);star(50,48,23,WHITE,6,0,.38)
    shine(29,32,9);spark(71,63,6);l('#d4a4ff',2,*arc(50,48,32,27,40,115))
    for x,y in [(11,51),(89,51),(50,16),(50,85)]: jewel(x,y,3,GOLD)


def sneaker():
    p(VIOLET,(5,70),(15,27),(40,27),(54,43),(69,53),(92,57,96,65,95,75),(95,84,7,85,5,70),w=2.6)
    p(MILK,(21,45),(26,35),(37,35),(52,47),(68,49),(75,58),(93,61),(94,72),(36,75))
    p(MINT,(6,69),(14,44),(24,41),(37,74),(9,75));p(PINK,(41,75),(61,54),(71,56),(63,65),(92,66),(94,76))
    rect(12,23,31,13,5,GRAPE);rect(32,18,14,18,3,PINK)
    for i in range(3):
        for c,w in [(INK,6),(WHITE,3)]:l(c,w,(35+i*7,42+i*5),(48+i*7,35+i*5))
    p(MILK,(5,69),(56,73,95,67),(100,75,94,82),(62,89,8,84),(3,83,5,69))
    l('#8461dc',3,(8,80),(74,83,93,77));star(25,55,12,GOLD);rect(13,73,25,5,2,VIOLET,1.3)


def scale():
    rect(41,37,18,54,6,SILVER);rect(29,85,42,10,5,GRAPE);rect(23,91,54,6,3,GOLD)
    for w,c in [(9,INK),(5,'#ffbd35'),(1.7,SUN)]: l(c,w,(15,31),(50,23),(85,31))
    for x in [16,84]:
        l(INK,2.6,(x-15,62),(x,31),(x+15,62));dot(x,31,4,GOLD,1.6)
        c=VIOLET if x==16 else MINT
        p(c,(x-10,60),(x,46),(x+10,60),(x,70));spark(x,55,4)
        p(GOLD,(x-16,62),(x+16,62),(x+12,80,x-12,80,x-16,62))
        l('#fcf8cb',1.7,(x-10,66),(x+10,66))
    p(GRAPE,(44,32),(50,4),(56,32),(50,63));jewel(50,29,8,VIOLET);star(50,7,7,GOLD,4)
    star(50,67,10,VIOLET,4)


def bear():
    oval(50,72,28,24,GOLD)
    for x in [22,78]:
        dot(x,24,13,GOLD,2);dot(x,24,7,'amber',1.3)
        oval(x+ (4 if x<50 else -4),84,15,13,GOLD,2);dot(x+(4 if x<50 else -4),85,7,MILK)
    rect(30,57,40,9,4,RED)
    oval(50,39,34,25,GOLD,2.5);oval(50,47,15,11,MILK,0);face(50,42,14)
    dot(50,79,17,'jade',2);dot(50,79,12,MINT,1.4);dot(50,79,6,GOLD,2);spark(56,70,5)
    for s in [-1,1]: oval(50+s*23,70,10,14,GOLD,2,t=s*32)
    p(RED,(35,21),(32,5),(42,13),(50,2),(58,13),(68,5),(65,21))
    rect(33,17,34,6,3,GOLD,1.5);jewel(50,17,4,MINT);shine(28,28,6)


def gear(x,y,r,c=GOLD):
    star(x,y,r,c,11,1.3,.73);dot(x,y,r*.55,NIGHT,1.4);dot(x,y,r*.25,c,1)


def tourbillon():
    rect(29,2,42,96,6,'amber')
    for y in [3,12,79,88]:
        rect(31,y,38,9,2,GOLD,1.4);rect(40,y,20,9,1,'amber',1.3)
    rect(84,42,10,16,3,GOLD);dot(50,50,38,'amber',2.5);dot(50,50,35,GOLD,1.5);dot(50,50,30,NIGHT,2)
    gear(38,44,13,GOLD);gear(62,47,12,'amber');gear(50,63,13,SILVER)
    dial(50,50,28);spark(25,28,7);spark(76,68,4)


def scarab():
    for s in [-1,1]:
        p(GOLD,(50,55),(50+s*34,41,50+s*48,16),(50+s*50,79,50+s*18,84),(50,73))
        for i in range(4):
            p([MINT,BLUE,GRAPE,MINT][i],(50+s*14,53+i*6),(50+s*(44-3*i),31+i*12),
              (50+s*(43-3*i),40+i*12),(50+s*14,57+i*6),w=1.2)
        l(INK,6,(50+s*10,44),(50+s*26,27,50+s*10,13));l('#ffca50',3,(50+s*10,44),(50+s*26,27,50+s*10,13))
    jewel(50,15,10,RED);dot(50,41,13,GOLD,2);oval(50,63,20,27,GOLD,2)
    oval(50,63,15,22,'jade',1.5);l('#ffde6d',3,(50,42),(50,84))
    p(BLUE,(33,48),(50,38),(67,48),(50,61));jewel(50,47,5,MINT);star(50,70,6,GOLD,4,1)


def stand(c=GOLD):
    oval(50,92,28,6,c);rect(28,84,44,10,4,c);oval(50,84,26,5,GOLD)


def egg():
    stand();jewel(50,8,6,RED)
    p('wine',(50,10),(18,10,-3,86,50,88),(103,86,82,10,50,10),w=2.6)
    for s in [-1,1]:
        for compare in [0,1]:
            y = 49 if compare==0 else 79
            l('#ffd555',2,(50,y),(50+s*26,y-2,50+s*27,y-17,50+s*17,y-17),(50+s*11,y-16,50+s*16,y-10))
            dot(50+s*16,y-10,2,SUN)
    p(GOLD,(50,11),(69,48),(50,85),(31,48));p(RED,(50,19),(63,48),(50,77),(37,48),w=1)
    rect(19,45,62,10,4,GOLD);jewel(50,50,10,MINT)
    for x in [26,35,65,74]: dot(x,50,2.6,MILK,1.2)
    shine(36,24,6);spark(67,65,6)


def console():
    p('amber',(4,30),(13,13),(86,13),(96,30),(96,63),(4,63),w=2.5)
    rect(4,27,92,31,4,GOLD);rect(21,16,58,6,2,NIGHT)
    rect(11,32,54,12,2,NIGHT);rect(16,36,44,4,1,GOLD,0);dot(81,39,6,RED,1.6)
    for i in range(5): l('#9b542c',2,(14+5*i,49),(14+5*i,54))
    l(INK,4,(79,53),(96,56,106,84,82,81));l(INK,4,(64,54),(58,62,37,52,38,74))
    rect(15,65,70,29,9,'amber');rect(15,62,70,27,9,GOLD)
    rect(20,66,60,19,7,NIGHT,1.3);l(WHITE,5,(25,75),(38,75));l(WHITE,5,(32,69),(32,81))
    for x in [46,53]: rect(x,76,4,3,1,SILVER,0)
    dot(64,78,4.5,RED);dot(73,73,4.5,RED);spark(68,24,6)


def sunmask():
    star(50,50,50,GOLD,16,2,.74,phase=-90)
    dot(50,50,38,'amber',2);dot(50,50,34,NIGHT,1.8)
    for i in range(12):
        t=math.pi*i/6
        dot(50+30*math.cos(t),50+30*math.sin(t),3.3,RED if i%2 else MINT,1)
    p(GOLD,(21,35),(50,22),(79,35),(72,65),(55,83),(45,83),(28,65))
    for s in [-1,1]:
        p(NIGHT,(50+s*5,46),(50+s*23,41),(50+s*19,53),(50+s*11,53))
        l('#35ffdf',2,(50+s*10,48),(50+s*18,46));l('#c06427',2,(50+s*17,56),(50+s*10,63))
    p('amber',(50,42),(56,62),(44,62),w=1.4);l(INK,3,(43,68),(57,68));jewel(50,31,8,RED);spark(27,26,7)


def meteor():
    p('amber',(5,53),(18,23),(23,31),(60,5),(51,23),(95,3),(78,39),(94,30),(74,71),(50,92))
    p(GOLD,(18,62),(36,27),(34,50),(78,18),(65,48),(78,45),(56,79),w=0)
    p(NIGHT,(6,61),(22,41),(48,37),(70,50),(72,76),(50,95),(24,94),(9,83),w=2.6)
    p(SILVER,(8,61),(23,42),(46,39),(37,51),(25,61),(17,80),w=1.3)
    p(GRAPE,(47,39),(69,51),(57,74),(34,86),(23,63),w=1.6)
    for x,y,r in [(40,58,10),(21,79,6),(50,79,6),(60,54,4)]:
        oval(x,y,r,r*.68,NIGHT,2,'#a1c7f7',-32)
    for i in range(3): l('#9387f5',1,(33+i*4,70),(41+i*4,76))
    spark(27,48,6);l(SUN,2,(61,36),(73,24))


def pegasus():
    stand('jade')
    p(GOLD,(35,47),(23,34,5,39,4,58),(5,71,22,63,17,54),(12,66,9,55,15,52),(20,45,28,61,35,47))
    p('jade',(34,60),(24,57),(23,69),(35,83),(40,80),(33,66),(45,64));p('jade',(50,55),(65,61),(78,56),(87,68),(81,72),(75,65),(62,72),(52,68))
    p(MINT,(25,58),(25,39,44,45,51,43),(60,39,47,21,69,17),(64,5),(77,10),(91,25),(97,31,92,40,82,36),
      (75,33),(74,70,56,72,41,67),(32,65),(26,79),(20,78),(21,62))
    p(GOLD,(66,17),(52,16,55,42,45,43),(38,20,47,11,66,17))
    eye(77,23,2.8);l(INK,1.6,(86,24),(82,34));dot(90,31,1.7,INK)
    p(GOLD,(55,52),(33,55,16,31,14,9),(29,20,45,17,55,52))
    for i in range(3): l('#a34d27',1.6,(46-i*5,46),(33-i*5,37,28-i*4,25+i*2))
    p(MINT,(59,56),(67,46),(80,45),(91,53),(88,60),(78,54),(70,56),(66,63))
    jewel(55,51,4,RED);spark(32,30,6)


def scepter():
    for c,w in [(INK,14),('#eda031',9),(SUN,3)]: l(c,w,(13,89),(66,36))
    for i in range(4): l(INK,2,(23+7*i,71-7*i),(31+7*i,79-7*i))
    jewel(12,90,6,RED);oval(51,51,15,6,GOLD,2,t=45)
    p(GOLD,(42,36),(42,8),(59,25),(70,2),(80,23),(97,12),(95,37),(77,54),(57,47))
    p('wine',(51,35),(52,27),(61,34),(70,18),(79,34),(89,27),(88,37),(73,48),(62,44))
    star(70,34,19,GOLD,6,1.4,.65);jewel(70,34,10,GOLD);spark(69,33,9)
    for x,y in [(43,9),(70,4),(95,12)]: dot(x,y,4,MILK,1.6)


def diamond():
    p('amber',(4,40),(23,16),(76,16),(96,40),(50,88),w=2.6)
    for pts,c in [(((4,40),(23,16),(34,40)),MILK),(((23,16),(50,16),(34,40)),GOLD),
                  (((34,40),(50,16),(66,40)),'#fff79f'),(((76,16),(66,40),(96,40)),GOLD),
                  (((4,40),(34,40),(50,88)),GOLD),(((34,40),(66,40),(50,88)),'#fff37e')]:
        shape(pts,c,1.4,'#b7552a')
    l(WHITE,2,(5,40),(95,40));l(WHITE,2,(50,86),(36,41),(51,17))
    spark(27,32,13);spark(72,49,8);spark(79,27,5)


def seal():
    rect(12,58,76,34,5,MINT,2.4);rect(12,59,53,30,4,MILK)
    rect(10,86,80,9,3,RED);rect(9,54,82,9,3,GOLD)
    for x in [23,39]:
        l('#dd6032',2.8,(x,80),(x,69),(x+11,69),(x+11,80),(x+6,80),(x+6,74))
    l('#178290',2.2,(74,70),(81,70),(81,79),(74,79),(74,75))
    oval(47,49,31,7,GOLD)
    for c,w in [(INK,17),('#ffab29',12),(SUN,3)]: l(c,w,(33,49),(9,28,46,23,57,39),(71,54,75,37,66,29))
    p(GOLD,(55,33),(46,12),(58,17),(63,4),(71,16),(84,16),(80,24),(90,28),(87,36),(72,36),(65,42))
    eye(71,24,3);dot(84,29,1.8,INK);jewel(41,44,6,MINT);spark(26,33,6)


def car():
    p(NIGHT,(10,53),(6,35),(24,35),(29,40),(17,41),(18,53))
    p(GOLD,(4,55),(17,46),(28,34,41,26,60,33),(75,44),(92,48),(97,55),(97,69),(7,69),w=2.4)
    p(NIGHT,(27,47),(34,37),(46,34),(58,35),(72,46));p(BLUE,(31,45),(38,38),(47,36),(44,45),w=0)
    l('#b4ffff',2,(51,37),(58,43));p('amber',(30,52),(61,52),(44,64),(38,64))
    l(INK,2.4,(39,55),(48,55));p(MILK,(79,49),(93,52),(96,57),(85,57),w=1.5);rect(4,53,10,6,2,RED,1.4)
    rect(4,65,94,6,2,NIGHT,1.4)
    for x in [23,76]:
        dot(x,67,13,NIGHT,2);dot(x,67,9,GOLD,1.6);star(x,67,8,NIGHT,5,0,.43);dot(x,67,2.7,SILVER)
    spark(58,49,5);spark(23,44,6)


def ruby():
    facet(50,50,42,47,[RED,'wine','#ff9d6e','#ffdee1','#972058',PINK],8)
    star(50,50,26,'#ac103a',6,0,.57);star(50,50,18,'#ff7742',6,0,.42)
    star(50,50,13,SUN,6,0,.33);dot(50,50,5,WHITE)
    l('#ffdbab',2,(25,40),(36,22),(53,22));spark(30,32,10);spark(65,60,5)


def dragon():
    for i in range(6):
        t=(i-2.2)*math.pi/7
        star(59+31*math.cos(t),57+31*math.sin(t),12,GOLD,3,1.8,.62,i*25)
    for c,w in [(INK,28),('#ff562d',23),('#ffb729',12)]:
        l(c,w,(33,77),(58,97,95,80,78,47),(73,37,57,31,44,42))
    l('#fff7ad',2,(40,81),(68,94,88,67,70,47))
    for i in range(5):
        t=(i-1.5)*.47
        l('#c22a38',2,*arc(59+24*math.cos(t),59+24*math.sin(t),6,6,0,115,math.degrees(t)))
    p(RED,(19,39),(8,20),(26,23),(32,15),(53,18),(74,10),(66,28),(76,31),(56,40),(47,52),(32,52),(23,61),(7,54),(6,42))
    for x in [28,47]: p(GOLD,(x,23),(x-2,3),(x+4,11),(x+11,6),(x+7,22))
    p(GOLD,(12,40),(29,42),(38,49),(28,56),(14,53));dot(17,46,2,INK)
    eye(35,33,5);l(INK,2.6,(25,25),(39,29));spark(53,29,6)
    for c,w in [(INK,4),(SUN,2)]: l(c,w,(26,51),(47,57,48,42,58,46),(68,49,54,57,56,51))
    jewel(25,77,13,GOLD);star(25,77,9,RED,4,1)


def crown():
    oval(50,76,39,13,'wine',2.5)
    p('wine',(11,71),(5,28,25,21,39,28),(47,19,55,19,61,28),(75,21,95,28,89,71))
    p(GOLD,(13,76),(4,32),(28,51),(24,23),(42,48),(50,12),(58,48),(76,23),(72,51),(96,32),(87,76),w=2.3)
    for x,y in [(6,31),(25,25),(50,13),(75,25),(94,31)]: jewel(x,y,4,RED)
    p(RED,(15,52),(33,64),(33,48),(50,65),(67,48),(67,64),(85,52),(81,72),(19,72),w=1.8)
    rect(11,67,78,14,5,GOLD)
    for x in [20,32,68,80]: jewel(x,74,3.6)
    p(GOLD,(50,34),(67,55),(50,81),(33,55));p(RED,(50,40),(61,55),(50,74),(39,55),w=1.4)
    p('#ffaaaa',(40,55),(50,42),(47,55),(50,67),w=0);spark(46,52,6);spark(74,43,5)


def phoenix():
    stand('wine');oval(50,73,10,14,GOLD)
    for s in [-1,1]:
        p(RED,(50,77),(50+s*39,73,50+s*47,48,50+s*45,10),(50+s*34,34),
          (50+s*29,6),(50+s*19,28,50+s*8,37,50,58))
        p('amber',(50,75),(50+s*33,66,50+s*38,38),(50+s*24,45),(50+s*25,27),(50+s*8,43),(50,58),w=1.4)
        p(GOLD,(50,73),(50+s*24,63,50+s*29,48),(50+s*12,54),(50+s*19,41),(50,58),w=1.3)
        l(SUN,2,(50+s*28,41),(50+s*38,30))
    p(GOLD,(50,73),(32,64,36,44,47,35),(56,27,39,31,42,13),(47,21),(51,6),(55,19),(64,11),(60,25),
      (67,29),(61,32),(45,36,62,49,62,57),(62,68,50,73))
    dot(55,26,2,INK);p(RED,(50,46),(60,63),(50,79),(40,63));spark(50,63,8,SUN);spark(19,43,5)


def key():
    p(GOLD,(41,51),(59,51),(59,95),(42,95),(42,88),(36,88),(36,81),(42,81),(42,76),(36,76),(36,69),(41,69))
    l('#b46025',2,(52,63),(52,90));l(SUN,2,(47,63),(47,90))
    rect(21,5,58,59,18,NIGHT,2.6);rect(26,8,48,53,15,RED,1.6)
    rect(32,13,36,31,10,'wine',1.4);p(GOLD,(37,20),(63,20),(60,32),(50,40),(40,32))
    p(RED,(50,21),(55,28),(50,36),(45,28),w=1);rect(38,49,24,7,3,NIGHT,1.3)
    l(SUN,2,(41,52),(59,52));shine(31,14,6)
    for s in [-1,1]:
        p(GOLD,(50+s*25,26),(50+s*42,19),(50+s*36,35),(50+s*25,41))
        l(INK,1.4,(50+s*27,33),(50+s*35,29))


def orrery():
    stand('wine');rect(44,61,12,25,4,GOLD)
    for ang in [-50,50,0]:
        oval(50,44,46,18,None,7,INK,ang);oval(50,44,46,18,None,4,'#ffa636',ang)
    gear(50,44,28,'amber');jewel(50,44,16,RED);star(50,44,12,SUN,4,0,.31)
    for ang in [-50,50,0]:
        l(INK,6,*arc(50,44,46,18,4,175,ang));l('#ffbb38',3.5,*arc(50,44,46,18,4,175,ang))
    for x,y,c in [(23,13,MINT),(76,15,RED),(6,48,VIOLET),(84,56,BLUE)]: jewel(x,y,5,c)
    spark(65,25,6)


def god_doll():
    # 头戴小熊兜帽的初代娃娃，背后是带金色拉花的盲盒。
    rect(7,20,86,72,6,RED);rect(7,27,86,12,2,GOLD);rect(14,22,8,69,2,GOLD)
    for x in [18,82]: star(x,74,11,GOLD)
    for x in [39,61]:
        rect(x-8,72,16,20,5,MILK);oval(x,91,10,6,RED,1.6)
    p(RED,(35,57),(65,57),(73,80),(27,80));p(MILK,(36,62),(50,73),(64,62),(59,78),(41,78),w=1.5)
    for s in [-1,1]:
        x=50+s*25
        oval(x,66,8,12,MILK,1.8,t=-s*36)
        dot(x,17,12,MILK,2.1);dot(x,17,7,PINK,1.4)
    oval(50,36,35,30,MILK,2.4);oval(50,42,28,20,'#ffd4b2',1.8)
    p('#874454',(24,40),(27,15,73,16,76,40),(64,38,57,29),(53,37),(50,31),(37,39,24,40),w=1.6)
    for x in [39,61]: eye(x,45,3.8);oval(x+(-5 if x<50 else 5),51,4.5,2.6,'#ff8584',0)
    l(INK,1.7,(46,51),(50,56,54,51));oval(50,17,4,2.5,INK,0)
    for x in [40,60]: dot(x,14,2.2,INK)
    star(50,69,10,GOLD);star(73,26,9,RED)


def starcore():
    rect(23,12,54,74,9,NIGHT);rect(29,5,42,13,4,RED);rect(25,14,50,8,3,GOLD)
    dot(50,51,39,BLUE,2.5);dot(50,51,34,'sky',1.6);dot(50,51,29,NIGHT,2)
    star(50,51,28,'wine',9,1,.65);star(50,51,24,RED,7,0,.66)
    dot(50,51,17,RED,1.5);dot(50,51,11,'amber');spark(50,51,13,SUN)
    l('#fff7bf',3,*arc(50,51,31,10,-30,210,-20));shine(23,34,8);spark(70,57,6)
    rect(20,82,60,14,5,RED);rect(23,78,54,7,3,GOLD);rect(38,87,24,5,2,NIGHT,1.2)
    for x in [43,50,57]: dot(x,89,1.4,'#72ffdd')


def sword():
    for c,w in [(INK,14),('#a61e45',10)]: l(c,w,(15,86),(39,62))
    for i in range(3): l('#ffbd32',2,(18+6*i,76-6*i),(25+6*i,83-6*i))
    jewel(12,90,7,RED)
    p(SILVER,(24,54),(70,9),(97,3),(90,31),(45,76),w=2.6)
    p(RED,(34,64),(95,5),(89,30),(45,74),w=1.5)
    p('wine',(47,65),(61,43),(63,48),(84,24),(78,39),(69,49),(69,43),w=0)
    l(WHITE,2,(38,56),(80,15));spark(72,25,7)
    p(GOLD,(10,39),(36,50),(49,49),(50,62),(63,90),(40,77),(32,67),(23,61))
    jewel(35,65,9,RED);spark(34,65,5)
    for c,w in [(INK,6),('#fc3f55',3)]: l(c,w,(54,77),(71,77,61,94,83,87),(91,84,92,76,88,72))


def blackcard():
    rect(4,17,92,66,7,GOLD,2.5);rect(7,20,86,60,5,NIGHT,1.6)
    rect(11,24,78,52,3,None,1.2,'#e9c16c')
    p('#535880',(12,40),(28,25),(39,25),(12,51),w=0);p('#464672',(12,60),(47,25),(52,25),(12,66),w=0)
    rect(17,37,21,15,3,GOLD,1.5);l(INK,1.4,(17,44),(38,44))
    for x in [24,31]: l(INK,1.4,(x,37),(x,52))
    rect(23,41,9,7,1,GOLD,1)
    for i in range(4): l('#ffce67',2.6,(18+i*17,65),(28+i*17,65))
    l(SUN,1.3,(18,70),(41,70))
    for x in [60,74]: dot(x,44,10,None,2.6,'#ffbc39')
    p(GOLD,(67,25),(79,43),(67,60),(55,43));p(NIGHT,(67,30),(75,43),(67,55),(59,43));spark(67,43,7,SUN);spark(82,32,4)


def chalice():
    stand('wine');rect(43,54,14,31,4,GOLD)
    for s in [-1,1]:
        for c,w in [(INK,10),('#ffbe28',6)]:l(c,w,(50+s*25,29),(50+s*52,13,50+s*51,50,50+s*22,54),(50+s*16,55))
    p('wine',(20,17),(80,17),(79,46,67,65,50,65),(33,65,21,46,20,17),w=2.5)
    p(RED,(28,26),(71,26),(66,57,50,61),(33,57,28,26),w=0)
    oval(50,17,32,10,GOLD,2.4);oval(50,17,26,6,'wine',1.4)
    l(SUN,2.6,(25,30),(50,42,75,30));l(SUN,2,(30,48),(50,58,70,48))
    star(50,43,17,GOLD,8,1.3,.69);jewel(50,43,8,RED);jewel(50,72,6,RED);spark(30,21,7)


def escape_key():
    p(GOLD,(36,49),(48,37),(70,59),(79,50),(87,58),(78,67),(83,72),(93,62),(99,69),(89,79),(95,85),(84,96))
    l('#c96021',3,(45,46),(90,89));l(SUN,2,(45,51),(84,90))
    oval(54,55,15,6,RED,2,t=-45)
    star(31,32,33,GOLD,8,2,.84);dot(31,32,26,'wine',2);dot(31,32,22,RED,1.6,'#ffa83a')
    rect(19,30,24,16,2,MILK,1.5);p(GOLD,(14,30),(31,15),(48,30));rect(26,33,10,13,4,NIGHT,1.4)
    dot(31,37,2,GOLD);l(SUN,1.5,(31,37),(31,42));spark(16,20,6)
    for x,y in [(32,4),(4,32),(59,31),(31,60)]: jewel(x,y,4,RED)


def render(draw,angle=0):
    global canvas,pen
    canvas=Image.new('RGBA',(120*S,120*S))
    pen=ImageDraw.Draw(canvas)
    draw()
    if angle:
        canvas=canvas.rotate(angle,Image.Resampling.BICUBIC,expand=True)
    box=canvas.getbbox()
    assert min(box[:2])>0 and max(box[2:])<canvas.width, draw.__name__
    art=canvas.crop(box)
    # 预留切边、偏移阴影与重采样占用的像素，避免相邻切片串色。
    k=520/max(art.size)
    art=art.resize(tuple(round(a*k) for a in art.size),Image.Resampling.LANCZOS)
    tile=Image.new('RGBA',(600,600))
    tile.paste(art,((600-art.width)//2,(586-art.height)//2))
    mask=tile.getchannel('A')
    # 深色贴边和奶油色切边，给浅色卡片保留小而柔的接触阴影。
    rim=mask.filter(ImageFilter.MaxFilter(9))
    paper=rim.filter(ImageFilter.MaxFilter(17))
    result=Image.new('RGBA',tile.size)
    shadow=Image.new('RGBA',tile.size,'#492c63')
    shadow.putalpha(paper.filter(ImageFilter.GaussianBlur(7)).point(lambda a:a*.24))
    result.alpha_composite(shadow,(1,9))
    result.paste(WHITE,(0,0,*tile.size),paper)
    result.paste(INK,(0,0,*tile.size),rim)
    result.alpha_composite(tile)
    return result.resize((SIDE,SIDE),Image.Resampling.LANCZOS)


# 图集按画稿名称固定排列，目录内调整展示顺序不影响对应关系。
ART = [
    (cassette,9),(cat,0),(bottle,-8),(robot,4),(orb,0),(vinyl,8),
    (camera,-6),(musicbox,0),(vase,3),(gem,-10),(badge,0),(headset,-8),
    (watch,15),(mecha,0),(perfume,-8),(synth,8),(cube,0),(butterfly,5),
    (ring,20),(globe,0),(mask,0),(gem2,-15),(sneaker,9),(scale,0),
    (bear,0),(tourbillon,-16),(scarab,0),(egg,0),(console,5),(sunmask,0),
    (meteor,0),(pegasus,0),(scepter,-6),(diamond,-6),(seal,0),(car,4),
    (ruby,-9),(dragon,0),(crown,5),(phoenix,0),(key,-20),(orrery,0),
    (god_doll,0),(starcore,-7),(sword,0),(blackcard,12),(chalice,0),(escape_key,0),
]


def build():
    catalog = json.loads((ROOT / 'Assets/Resources/Catalog/catalog.json').read_text(encoding='utf-8-sig'))
    assert len(ART)==len(catalog['items'])==48
    assert {f.__name__ for f,_ in ART} == {item['glyph'] for item in catalog['items']}
    atlas=Image.new('RGBA',(SIDE*8,SIDE*6))
    preview=Image.new('RGB',(6*128,8*128))
    backgrounds=['#e6fbf7','#f3edff','#fff4d8','#ffe9eb']
    for i,(draw,angle) in enumerate(ART):
        tile=render(draw,angle)
        alpha=tile.getchannel('A')
        assert alpha.getextrema()==(0,255)
        x,y,r,b=alpha.getbbox()
        assert min(x,y,SIDE-r,SIDE-b)>=2, (draw.__name__,alpha.getbbox())
        atlas.paste(tile,(i%8*SIDE,i//8*SIDE))
        swatch=Image.new('RGB',(128,128),backgrounds[i//12])
        thumb=tile.resize((112,112),Image.Resampling.LANCZOS)
        swatch.paste(thumb,(8,8),thumb)
        preview.paste(swatch,(i%6*128,i//6*128))
    preview.save(HERE / 'preview.png')
    TARGET.parent.mkdir(exist_ok=True)
    atlas.save(TARGET)
    print(f'已绘制 {len(ART)} 件藏品，图集大小 {atlas.size}，每格 {SIDE} 像素。')


if __name__=='__main__':
    build()
