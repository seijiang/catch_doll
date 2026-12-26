"""晴空绒绒游园会：原创矢量形状与渐变，通过 Pillow 二倍采样生成，无外部素材或字体。"""
from pathlib import Path
from math import pi, sin, cos
import random
from PIL import Image, ImageDraw, ImageColor

out = Path(__file__).resolve().parents[3] / 'Assets/Resources/FairgroundRoom'
out.mkdir(exist_ok=True, parents=True)
milk, cream, coral, pink, yellow, blue, jade = '#fffaf0','#fff0c6','#ff5967','#ffadb0','#ffce54','#62bce8','#71d8b4'
ink = '#4a4161'


def start(w, h, top, bottom):
    global pic, d
    ramp = Image.new('RGB', (1,2))
    ramp.putdata([ImageColor.getrgb(top), ImageColor.getrgb(bottom)])
    pic = ramp.resize((w*2,h*2), Image.Resampling.BILINEAR)
    d = ImageDraw.Draw(pic)


def save(name):
    pic.resize((pic.width//2,pic.height//2),Image.Resampling.LANCZOS).save(out/(name+'.png'))


def oval(x,y,a,b,c):
    d.ellipse(((x-a)*2,(y-b)*2,(x+a)*2,(y+b)*2),c)


def dot(x,y,r,c):
    oval(x,y,r,r,c)


def rect(x,y,w,h,r,c):
    d.rounded_rectangle((2*x,2*y,2*(x+w),2*(y+h)),2*r,c)


def line(points,c,w):
    d.line([(2*x,2*y) for x,y in points],c,max(1,round(2*w)),joint='curve')


def poly(points,c):
    d.polygon([(2*x,2*y) for x,y in points],c)


def star(x,y,r,c=yellow,n=5):
    vertices=[]
    for j in range(2*n):
        a = pi*j/n
        length = r if j%2==0 else r*(.55 if n==5 else .33)
        vertices.append((x+length*sin(a), y-length*cos(a)))
    poly(vertices,c)
    for px,py in vertices[::2]:
        dot(px,py,r*.068,c)


def cloud(x,y,r):
    for k,c in [(r*.065,'#c3e7f6'),(0,'#fffdf3')]:
        for a,b,z in [(-.72,0,.29),(-.45,-.12,.37),(0,-.3,.54),(.46,-.06,.34),(.76,.04,.24)]:
            dot(x+r*a,y+r*b+k,r*z,c)
        rect(x-.7*r,y-.05*r+k,1.48*r,.33*r,.15*r,c)


def bunny(x,y,r):
    def o(i,j,a,b,c): oval(x+i*r,y+j*r,a*r,b*r,c)
    for s in (-1,1):
        o(s*.43,-.99,.281,.762,milk)
        o(s*.43,-.99,.237,.72,blue)
        o(s*.43,-1.02,.125,.53,pink)
    o(0,0,1,.79,milk)
    o(0,0,.95,.74,blue)
    o(0,.104,.786,.551,milk)
    for s in (-1,1):
        o(s*.328,.035,.071,.093,ink)
        o(s*.34,.005,.024,.03,milk)
        o(s*.5,.221,.106,.063,pink)
        o(s*.18,.762,.167,.143,coral)
        points=[(x+r*s*.09*(1+cos(i*pi/20)), y+r*(.14+.085*sin(i*pi/20))) for i in range(21)]
        line(points,ink,r*.03)
    o(0,.126,.054,.039,ink)
    o(0,.76,.1,.1,'#e94a62')
    star(x,y+.765*r,r*.099)
    star(x+r*.65,y-r*.52,r*.192)


def wheel(x,y,r):
    for t in (1,.88):
        d.ellipse((2*(x-t*r),2*(y-t*r),2*(x+t*r),2*(y+t*r)),outline=milk,width=int(r*.085))
    for j in range(14):
        a = j*pi/7
        u,v=x+r*sin(a),y-r*cos(a)
        line([(x,y),(u,v)],milk,r*.022)
        col = [coral,yellow,blue,jade,pink][j%5]
        rect(u-r*.13,v-r*.031,.26*r,r*.25,r*.093,col)
        rect(u-r*.095,v,.19*r,r*.117,r*.05,milk)
        line([(u,v),(u,v+r*.126)],col,r*.017)
        oval(u,v-r*.028,r*.136,r*.043,col)
    for s in (-1,1):
        line([(x,y),(x+s*r*.68,y+r*1.59)],milk,r*.098)
        line([(x,y),(x+s*r*.68,y+r*1.59)],'#e4b996',r*.025)
    dot(x,y,r*.246,milk)
    dot(x,y,r*.2,yellow)
    star(x,y,r*.147,milk)


def balloon(x,y,r,c):
    for s in (-1,1):
        line([(x+s*.64*r,y+.66*r),(x+s*.226*r,y+1.69*r)],'#a48783',.045*r)
    rect(x-.27*r,y+1.49*r,.54*r,.4*r,.13*r,'#e99759')
    rect(x-.32*r,y+1.49*r,.64*r,.11*r,.04*r,yellow)
    for scale,col in [(1,c),(.73,milk),(.33,c)]:
        oval(x,y,scale*r,1.08*r,col)
    oval(x-.55*r,y-.5*r,r*.09,r*.15,'#fff8e0')
    star(x,y+.14*r,.252*r,yellow)


def landscape(side):
    random.seed(20+side)
    start(2048,1024,'#65b9ef','#fef9ce')
    for i in range(58):
        x,y=random.randint(12,2036),random.randint(20,582)
        star(x,y,random.uniform(4,14),milk,4)
    cx,cy=(475,576) if side else (1010,586)
    for i,color in enumerate(['#ff979c','#ffbf88','#ffe58e','#a2e4ba','#89cdf6','#c5b1e6']):
        radius = 455-26*i
        d.arc(((cx-radius)*2,(cy-radius)*2,(cx+radius)*2,(cy+radius)*2),180,360,color,56)
    for x,y,r in [(72,261,148),(497,360,138),(721,187,112),(1325,313,177),(1859,447,235),(2035,202,131),(124,587,222),(666,619,295)]:
        cloud(x,y,r)
    if side:
        wheel(1386,492,309)
        balloon(820,252,96,coral)
        balloon(1860,318,75,yellow)
        balloon(1060,465,45,jade)
    else:
        wheel(360,380,246)
        balloon(1645,259,125,coral)
        balloon(1902,410,73,yellow)
        cloud(1000,415,278)
        bunny(1012,354,124)
        for s in (-1,1):
            oval(1012+91*s,416,31,28,milk)
            star(1012+169*s,316,39)
    for x in range(-32,2100,91):
        h=random.randint(55,172)
        rect(x,738-h,96,h+40,13,random.choice(['#9bd6ed','#a8dae1','#c3e2e2']))
    for i in range(19):
        x = 116*i+random.randint(-15,15)
        y = random.randint(615,708)
        color = random.choice([blue,'#fc9998','#ffc579','#afaddb'])
        rect(x,y,101,153,15,milk)
        poly([(x-13,y+7),(x+50,y-82),(x+114,y+7)],color)
        for u in [x+26,x+70]: rect(u,y+22,14,29,7,'#87b9d2')
        line([(x+50,y-82),(x+50,y-124)],'#b6a195',5)
        poly([(x+50,y-125),(x+96,y-110),(x+50,y-94)],color)
    for i,color in enumerate(['#8edac1','#61c7b9','#a9e3ae']):
        for x in range(-100,2250,153):
            oval(x,900+i*89,226,random.randint(155,255),color)
    for i in range(135):
        x,y=random.randint(0,2048),random.randint(820,1024)
        for j in range(5): dot(x+8*sin(2*pi*j/5),y-8*cos(2*pi*j/5),5,milk)
        dot(x,y,5,yellow)
    save('Meadow' if side else 'Panorama')


landscape(False)
landscape(True)
start(1024,256,'#53c3e6','#379dc9')
for k,c in [(6,milk),(13,coral),(23,'#ff8492')]:
    rect(k,k,1024-k*2,256-k*2,114-k,c)
for i in range(22):
    for y in (37,219): dot(111+i*38,y,6,milk)
rect(223,54,578,148,72,cream)
rect(231,62,562,132,68,milk)
for x in (129,895):
    bunny(x,146,64)
    star(x-65,115,16)
    star(x+63,169,15)
save('Badge')
for s in [-1,1]:
    for i in range(3):
        x=512+s*(123+i*47)
        line([(x+16*s,95),(x-10*s,128),(x+16*s,161)],blue if i==1 else yellow,14)
    oval(512+s*19,98,20,14,coral)
    oval(512+s*19,98,11,6,milk)
rect(466,117,92,54,7,yellow)
rect(460,108,104,18,5,coral)
rect(502,108,20,64,3,coral)
star(512,135,15,milk)
save('Prize')
start(1024,256,'#62c4e9','#a5eada')
for k,c in [(0,cream),(5,blue),(11,'#8de0dd')]: rect(k,k,1024-2*k,256-2*k,31-k,c)
for x,r in [(335,90),(512,62),(689,96)]:
    dot(x,134,r+3,milk)
    dot(x,134,r,'#4da5c6')
    for i in range(24):
        a=i*pi/12
        dot(x+(r-7)*sin(a),134+(r-7)*cos(a),3 if i%3 else 5,yellow if i%3==0 else milk)
for x in (113,911):
    cloud(x,154,92)
    bunny(x,139,51)
    for i in (-1,1): star(x+i*71,92,17)
for s in (-1,1):
    for i in range(3):
        x=512+s*(60-20*i)
        line([(x+10*s,205),(x,217),(x-10*s,205)],milk,5)
save('Deck')
start(512,1024,'#fc818a','#ed647e')
for k,c in [(4,milk),(11,'#ff98a1'),(27,milk),(32,'#fc8495')]:
    rect(k,k,512-2*k,1024-2*k,44,c)
for i in range(45):
    for x in (19,493): dot(x,52+21*i,4,cream)
for x in (78,434):
    for y in range(72,1010,102): star(x,y,15,cream,4)
for y in (85,526,897):
    for i in (0,28):
        line([(213,y+i+19),(256,y+i),(299,y+i+19)],milk,10)
dot(256,308,154,milk)
dot(256,308,146,blue)
dot(256,308,139,'#a6e5fa')
cloud(256,358,119)
bunny(256,333,80)
for y in (640,761):
    for x in (195,317):
        sx,sy=x,y+(52 if x==195 else 0)
        oval(sx,sy,22,18,cream)
        for i in (-1,0,1): dot(sx+i*19,sy-28+abs(i)*7,8,cream)
save('Carpet')
