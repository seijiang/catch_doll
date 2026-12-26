"""游园会分层原画。Pillow 与 NumPy 离线制作，运行时只移动独立图层。"""
import math as m
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageColor, ImageFilter, ImageOps, ImageChops
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Resources/FairgroundUI'
OUT.mkdir(parents=True, exist_ok=True)
S = 2
INK = '#38375e'
WHITE = '#fffdf5'
SEED = 117

def pts(seq): return [tuple(round(t*S) for t in p) for p in seq]
def box(coords): return tuple(round(t*S) for t in coords)
def rgb(c): return np.array(ImageColor.getrgb(c), dtype='float32')
def blank(w,h): return Image.new('RGBA',(int(w*S),int(h*S)))
def save(pic,name):
    pic.resize((pic.width//S,pic.height//S),Image.Resampling.LANCZOS).save(OUT/(name+'.png'),optimize=True)

def curve(*points):
    result=[points[0]]
    for i in range(1,len(points),3):
        a,b,c,d = points[i-1:i+3]
        for j in range(1,29):
            t=j/28; s=1-t
            result.append(tuple(s**3*a[k]+3*s*s*t*b[k]+3*s*t*t*c[k]+t**3*d[k] for k in (0,1)))
    return result

def shade(mask,colors,kind='down'):
    w,h=mask.size
    yy,xx=np.ogrid[0:h,0:w]; x=(xx+.5)/w; y=(yy+.5)/h
    if kind=='ball': z=np.minimum(1, np.sqrt(((x-.37)*1.08)**2+((y-.23)*.99)**2)*1.15)
    elif kind=='metal': z=x+0*y
    else: z=y+0*x
    arr=np.stack([np.interp(z,np.linspace(0,1,len(colors)),v) for v in zip(*map(rgb,colors))],axis=2).astype('uint8')
    texture=Image.fromarray(arr);texture.putalpha(mask)
    return texture

class Painting:
    def __init__(self,w,h): self.im=blank(w,h);self.d=ImageDraw.Draw(self.im)
    def line(self,seq,c=INK,width=5):
        path=pts(seq); k=max(1,round(width*S));self.d.line(path,fill=c,width=k,joint='curve')
        for x,y in (path[0],path[-1]): self.d.ellipse((x-k//2,y-k//2,x+k//2,y+k//2),c)
    def shape(self,path,colors,outline=INK,width=6,kind='down'):
        points=pts(path)
        if isinstance(colors,str): self.d.polygon(points,fill=colors)
        else:
            xs,ys=zip(*points);l,t=min(xs),min(ys);w,h=max(xs)-l+1,max(ys)-t+1
            mask=Image.new('L',(w,h));ImageDraw.Draw(mask).polygon([(x-l,y-t) for x,y in points],255)
            self.im.alpha_composite(shade(mask,colors,kind),(l,t))
        if outline and width: self.line([*path,path[0]],outline,width)
    def ellipse(self,x,y,rx,ry,c,outline=None,width=5,angle=0):
        co=m.cos(m.radians(angle));si=m.sin(m.radians(angle))
        self.shape([(x+rx*co*m.cos(a)-ry*si*m.sin(a),y+rx*si*m.cos(a)+ry*co*m.sin(a)) for a in np.linspace(0,m.tau,120)],c,outline,width,'ball')
    def pill(self,x0,y0,x1,y1,r,c,outline=INK,width=5,kind='down'):
        r=min(r,(x1-x0)/2,(y1-y0)/2)
        self.shape([(x+r*m.cos(a),y+r*m.sin(a)) for k,(x,y) in enumerate([(x1-r,y1-r),(x0+r,y1-r),(x0+r,y0+r),(x1-r,y0+r)]) for a in np.linspace(k*m.pi/2,(k+1)*m.pi/2,18)],c,outline,width,kind)
    def dot(self,x,y,r,c,edge=None,w=3): self.ellipse(x,y,r,r,c,edge,w)
    def star(self,x,y,r,c='#ffdc57',edge=INK,w=5,n=5,angle=-90):
        a=m.radians(angle); p=[(x+r*(1 if i%2==0 else .59)*m.cos(i*m.pi/n+a), y+r*(1 if i%2==0 else .59)*m.sin(i*m.pi/n+a)) for i in range(2*n)]
        for _ in range(3): p=[(px*(1-t)+qx*t,py*(1-t)+qy*t) for (px,py),(qx,qy) in zip(p,p[1:]+p[:1]) for t in (.18,.82)]
        self.shape(p,c,edge,w)
    def shine(self,x,y,r,c=WHITE):
        self.shape([(x+r*m.copysign(abs(m.cos(a))**3,m.cos(a)),y+1.22*r*m.sin(a)**3) for a in np.linspace(0,m.tau,60)],c,None)
    def stamp(self,other,x,y,width,angle=0):
        source=other.im if isinstance(other,Painting) else other
        pic=source.resize((round(width*S),round(width*S*source.height/source.width)),Image.Resampling.LANCZOS)
        if angle:pic=pic.rotate(angle,Image.Resampling.BICUBIC,expand=True)
        self.im.alpha_composite(pic,(int(x*S-pic.width/2),int(y*S-pic.height/2)))

def eye(p,x,y,r):
    p.ellipse(x,y,r,r*1.19,['#302849','#392d4d','#805174'], '#302947',r*.105)
    p.ellipse(x+.06*r,y+.68*r,.59*r,.24*r,'#a86c80')
    p.dot(x-.29*r,y-.47*r,.34*r,'white');p.dot(x+.45*r,y+.06*r,.14*r,'white')

def ribbon(p,x,y,s):
    for sign in [-1,1]:
        def path(*ps):return [(x+a*s*sign,y+b*s) for a,b in curve(*ps)]
        p.shape(path((0,5),(31,4),(51,32),(63,72),(43,65),(40,65),(34,66),(29,74),(26,78),(19,83),(16,44),(1,32),(0,5)),['#c83260','#ff526b','#fa8a7e'],INK,6*s)
        p.shape(path((0,-6),(53,-55),(89,-64),(93,-20),(116,57),(74,66),(0,11)),['#ffae99','#ff6875','#f54164','#ba305b'],INK,7*s)
        p.line(path((21,-3),(38,-8),(44,-9),(57,-7)),'#b7315a',6*s)
        p.ellipse(x+68*sign*s,y-27*s,12*s,5*s,WHITE,None,0,-20*sign)
    p.ellipse(x,y,28*s,27*s,['#fff697','#ffcf43','#f58a3c'],INK,6*s);p.shine(x-6*s,y-7*s,s*9)

FUR = {'blue':['#b6faff','#78d9fa','#45b0ef','#4384cc'], 'pink':['#fff3e6','#ffb7ba','#ff7e99','#cf5780'], 'honey':['#fff1a2','#ffcc62','#faa050','#d77255'], 'mint':['#d6ffec','#8ee5c4','#4fc8b1','#469eb2'], 'lilac':['#f7e9ff','#e1cfff','#bf9cf0','#9471c0'], 'milk':['#fffffc','#fff5dc','#ffdfb3','#e9af97']}
def plush(animal='rabbit',color='blue',mood=0):
    p=Painting(670,800); f=FUR[color];face=['#fffef8','#fff9e7','#ffeace','#efc0b0'];edge=INK
    # 短腿与掌垫
    p.ellipse(338,614,157,140,f,edge,9);p.ellipse(338,636,107,97,face,None)
    for s in (-1,1):
        x=338+117*s
        p.ellipse(x,713,75,66,f,edge,9,-19*s);p.ellipse(x,714,50,43,face,None,0,-19*s)
        p.ellipse(x+s*3,726,22,15,'#f69a9f',None,0,-21*s)
        for k in range(-1,2):p.dot(x+20*k,698+6*abs(k)-s*7*k,7,'#ffa4a9')
    # 耳朵
    for s in (-1,1):
        if animal=='rabbit':
            x=338+s*117; rot=17*s
            p.ellipse(x,195,80,171,f,edge,9,rot)
            p.ellipse(x+3*s,184,49,122,['#ffd1c7','#ffaaa9','#f28d9c'],'#976383',4,rot)
            p.ellipse(x+34*s-14,98,14,30,'#fff1da',None,0,rot)
        elif animal=='cat':
            p.shape([(338+s*a,b) for a,b in curve((84,258),(99,201),(193,124),(226,130),(253,136),(269,230),(268,357))],f,edge,10)
            p.shape([(338+s*a,b) for a,b in [(148,246),(216,180),(238,292)]],'#ffaba3',None)
        elif animal=='bear':
            p.dot(338+190*s,262,90,f,edge,9);p.dot(338+190*s,258,56,['#fb9c85','#ffb4a6','#ffe5b4'],'#915a66',5)
        elif animal=='pig':p.ellipse(338+202*s,280,84,65,f,edge,9,27*s)
    if animal=='chick':
        p.ellipse(322,223,45,73,f,edge,9,-44);p.ellipse(368,232,40,69,f,edge,8,30)
    # 不对称软垫头型与拼色脸颊
    p.shape(curve((338,207),(489,207),(602,279),(609,409),(616,541),(500,590),(338,590),(176,590),(55,538),(67,409),(80,281),(171,207),(338,207)),f,edge,10,'ball')
    p.shape(curve((338,305),(437,247),(555,322),(565,429),(573,518),(466,560),(338,560),(209,561),(106,517),(113,429),(120,330),(235,250),(338,305)),face,'#ad7180',3.5,'ball')
    for side in (-1,1):
        x=338+159*side
        p.ellipse(x,453,40,24,['#ffb6a5','#ff9f9b','#f18a92'])
        for k in [-1,0,1]:p.line([(x+14*k-4,456),(x+14*k+3,446)],'#ffe3c7',4)
        if mood==1 or (mood==2 and side==1):
            x=338+107*side;p.line(curve((x-29,416),(x-19,382),(x+19,382),(x+29,416)),INK,12)
        else:eye(p,338+109*side,402,31)
        if animal=='cat':
            for i in range(2):p.line([(338+side*199,437+i*21),(338+side*249,432+i*39)],INK,6)
    if animal=='pig':
        p.ellipse(338,449,58,40,'#ffb5aa',INK,7)
        for s in [-1,1]:p.ellipse(338+s*21,448,9,16,INK)
    elif animal=='chick':p.ellipse(338,452,48,27,'#ff9b43',INK,7)
    else:
        if mood!=2:
            p.shape(curve((314,462),(327,454),(348,449),(364,462),(365,518),(315,517),(314,462)),['#7a3d58','#ff6a80'],INK,6)
            p.ellipse(339,488,14,8,'#ffb698')
        p.line(curve((291,449),(294,473),(326,480),(338,447),(346,478),(378,476),(384,449)),INK,8)
        p.ellipse(338,436,15,10,INK);p.dot(333,432,3,WHITE)
    for s in (-1,1):
        p.ellipse(338+190*s,580,57,97,f,edge,8,57*s)
        p.ellipse(338+226*s,554,29,39,face,None,0,54*s)
        p.ellipse(338+190*s,597,8,15,'#ffffff',None,0,50*s)
    ribbon(p,339,586,1)
    p.star(519,295,59,['#fff6b3','#ffdb4b','#ffa244'],INK,7,5,-83);p.shine(507,282,14)
    p.line(curve((159,306),(180,277),(203,267),(235,257)),WHITE,9);p.dot(141,329,6,WHITE)
    for x in range(-3,4):p.line([(333+x*13,220+.1*x*x*5),(338+x*13,231+.1*x*x*5)],'#5483ab' if color=='blue' else '#9c6880',3)
    return p

def hero():
    p=Painting(900,1080); blue=['#e6ffff','#68dafa','#368ed9','#496fb0']; chrome=['#8a98c7','#f2ffff','#edfaff','#a6b7dd','#6876a5'];red=['#ffaaa0','#ff6371','#dc335c']
    # 伸缩缆绳、吊钩与压铸爪臂
    p.pill(416,-90,484,126,21,chrome,INK,10,'metal')
    for i in range(4):p.pill(410,19*i-10,490,19*i+3,6,'#606090',INK,4)
    for s in [-1,1]:
        def pt(x,y): return (450+s*x,y)
        joint=pt(246,249);finger=pt(243,413)
        for c,w in [(INK,56),('#8a8fb1',38),('#f3fffb',24)]: p.line([pt(72,145),joint,finger,pt(175,453)],c,w)
        p.ellipse(*joint,42,47,red,INK,9);p.dot(*joint,17,'#fff9d1',INK,6)
        p.ellipse(*pt(170,450),27,41,blue,INK,8,56*s)
    p.pill(347,45,553,141,38,red,INK,9);p.pill(308,75,592,213,60,blue,INK,10)
    p.pill(329,96,571,187,42,['#fffef8','#fff0c6'],INK,6)
    for x in [369,395,505,531]:p.dot(x,142,8,'#fa7584')
    p.star(450,141,46,['#ffe99f','#ffbf29'],INK,5)
    bunny=plush();p.stamp(bunny,449,583,693,-9)
    for x,y,r,rot in [(802,460,54,-74),(111,732,42,-118),(732,866,33,-70)]:
        p.star(x,y,r,['#fff1a0','#ffd14d','#fb8b46'],INK,6,5,rot);p.shine(x-7,y-10,9)
    for x,y,r in [(116,652,20),(829,401,16),(120,407,12),(731,786,16),(728,248,18),(241,918,16),(182,808,12),(793,676,12)]:p.shine(x,y,r)
    save(p.im,'StarBunny')
    icon=Painting(384,384);icon.stamp(bunny,192,193,313,5); save(icon.im,'Rabbit')
    f=Painting(1200,560)
    for x,y,w,rot,a,c,mode in [(240,345,382,18,'bear','honey',2),(946,350,446,-19,'rabbit','pink',0),(593,385,467,-7,'cat','mint',1),(382,465,440,9,'pig','lilac',0),(828,484,400,-10,'chick','honey',2),(1070,557,255,-23,'bear','milk',1),(159,570,279,15,'cat','pink',0)]:
        f.stamp(plush(a,c,mode),x,y,w,rot)
    save(f.im,'Friends')

def sky():
    p=Painting(1920,1080)
    for y in range(p.im.height):
        t=y/p.im.height
        a=[rgb(c) for c in ['#62c7f2','#a5eaff','#fcf6d7','#ffe4cc']]
        p.d.line((0,y,p.im.width,y),fill=tuple(int(np.interp(t,[0,.37,.76,1],v)) for v in zip(*a)))
    def cloud(x,y,w,c):
        for a,b,r in [(-.34,-.1,.145),(-.14,-.23,.18),(.04,-.25,.24),(.27,-.15,.17),(.43,-.05,.10)]:
            p.dot(x+a*w,y+b*w,r*w,c)
        p.pill(x-.47*w,y-.15*w,x+.50*w,y+.048*w,.1*w,c,None)
    for x,y,w in [(950,291,256),(78,385,448),(1879,282,390),(703,155,162),(315,240,140),(1290,552,400),(780,700,741),(1704,855,848),(-15,855,760)]:
        cloud(x,y,w,'#c6f0ff');cloud(x,y-.02*w,w,'#effdfb')
    # 右后方乐园的彩虹与摩天轮
    for i,c in enumerate(['#ffa3a9','#ffbc90','#ffe897','#baf5cc','#8cdaff','#b4beee']):
        r=614-31*i
        p.d.arc(box((1508-r,731-r,1508+r,731+r)),178,356,c,32*S)
    for x,y,w in [(969,812,567),(1801,604,580),(1964,525,332)]:cloud(x,y,w,'#f5fcff')
    def wheel(x,y,r):
        for s in (-1,1):p.line([(x,y),(x+s*r*.60,y+r*1.5)],'#8db9d9',19)
        for factor in (1,.91,.6):
            p.d.ellipse(box((x-r*factor,y-r*factor,x+r*factor,y+r*factor)),outline='#8dbedb',width=7*S)
        for i in range(12):
            a=i/12*m.tau; xx=x+r*m.cos(a); yy=y+r*m.sin(a)
            p.line([(x,y),(xx,yy)],'#93c4dc',4)
            p.dot(xx,yy,27,['#ffadb3','#d7ace8','#96d5cd','#ffd886'][i%4],'#fffaf3',4)
            p.pill(xx-19,yy-11,xx+19,yy+5,7,'#fffdf2',None)
        p.dot(x,y,45,'#ffdea1','#fff9ed',7);p.star(x,y,30,'#ff939d',None)
    wheel(120,912,214)
    for i in range(10):cloud(i*245-80,1144+(i%2)*18,485+(i%3)*48,'#c8eafa')
    for i in range(10):cloud(i*224-80,1155+(i%2)*42,438+(i%3)*44,WHITE)
    def garland(x0,y0,dx,dy):
        def g(t):return (x0+dx*t,y0+dy*t+125*4*t*(1-t))
        p.line([g(t) for t in np.linspace(0,1,120)],'#536997',5)
        for i in range(11):
            a=(i+.13)/11;b=(i+.93)/11
            x,y=g((a+b)*.5);p.shape([g(a),g(b),(x+9,y+73)],['#ff738a','#ffda62','#fcfaf2','#6cdcc7'][i%4],'#fff9e7',4)
    garland(-51,42,1005,-175);garland(1396,-166,840,194)
    rng=random.Random(SEED)
    for _ in range(117):
        x=rng.uniform(0,1920);y=rng.uniform(0,980);r=rng.uniform(2,6)
        if rng.random()<.21:p.shine(x,y,r*2.1)
        else:p.dot(x,y,r,'#f6fffa')
    save(p.im,'Sky')

def marquee():
    import json
    # 字标文字的唯一来源：localization.json 的品牌稳定键「亿万娃娃屋」的 zh（当前=巨型娃娃屋）。
    # 改品牌文字后重新运行 marquee 即可生成同风格新字标，并写入 brand-logo.txt 告诉运行时
    # 这张烘焙图对应哪个品牌文字（匹配时直接显示图片，不再退回文字）。
    loc_path = ROOT / 'Assets/Resources/Config/localization.json'
    brand = '亿万娃娃屋'
    try:
        loc = json.loads(loc_path.read_text(encoding='utf-8'))
        brand = next((str(e.get('zh', '')).strip() for e in loc.get('entries', []) if e.get('key') == '亿万娃娃屋'), brand) or brand
    except Exception as exc:
        print('marquee: 读取 localization.json 失败，沿用默认品牌：', exc)
    n = len(brand)
    if n == 5:
        centers_x = [185, 392, 599, 806, 1013]
        centers_y = [201, 164, 152, 164, 201]
        rotations = [8, 4, 0, -4, -8]
        color_ids = [0, 1, 2, 3, 4]
    else:
        # 居中均匀排字；当前品牌为 4 字（巨型娃娃屋），沿用同样的高-低-低-高节奏与微旋转。
        step = 236
        centers_x = [round(600 + (i - (n - 1) / 2.0) * step) for i in range(n)]
        centers_y = [round(158 + 32 * abs((i - (n - 1) / 2.0) / max(1.0, (n - 1) / 2.0))) for i in range(n)]
        rotations = [round(8 * ((n - 1) / 2.0 - i) / max(1.0, (n - 1) / 2.0)) for i in range(n)]
        color_ids = [0, 1, 2, 4] if n == 4 else [i % 5 for i in range(n)]
    palette = [
        ['#ffab93', '#ff676c', '#f34670'], ['#ffeb90', '#ffca45', '#ff8e35'],
        ['#95f3ef', '#50d7d3', '#27abbf'], ['#a0e9ff', '#58c9ff', '#4888ed'],
        ['#ffa5b0', '#ff657e', '#e93e67']
    ]
    p=Painting(1200,420); font=ImageFont.truetype(str(ROOT/'Assets/Fonts/Licensed/ZCOOLKuaiLe-Regular.ttf'),219*S)
    # 独立排字，交叠的奶白描边和深靛色挤出边将字标连成一张模切贴纸。
    letters=[]
    for i,char in enumerate(brand):
        mask=Image.new('L',(320*S,320*S)); ImageDraw.Draw(mask).text((160*S,166*S),char,font=font,anchor='mm',fill=255,stroke_width=4*S,stroke_fill=255)
        mask=mask.crop(mask.getbbox());mask=mask.resize((202*S,213*S),Image.Resampling.LANCZOS)
        mask=mask.rotate(rotations[i],Image.Resampling.BICUBIC,expand=True)
        letters.append((mask,round(centers_x[i]*S-mask.width/2),round(centers_y[i]*S-mask.height/2)))
    group=Image.new('L',p.im.size)
    for mask,x,y in letters:group.paste(255,(x,y,x+mask.width,y+mask.height),mask)
    def dilate(mask,amount):
        small=mask.resize((600,210),Image.Resampling.LANCZOS)
        return small.filter(ImageFilter.MaxFilter(int(amount/2)*2+1)).filter(ImageFilter.GaussianBlur(2.4)).point(lambda v:max(0,min(255,12*(v-115)))).resize(mask.size,Image.Resampling.BICUBIC)
    for w,dy,col in [(29,34,'#6db4cc'),(29,25,INK),(27,20,INK),(24,15,WHITE),(23,-2,WHITE),(13,10,INK),(13,0,INK)]:
        p.im.paste(col,(0,dy*S,p.im.width,p.im.height+dy*S),dilate(group,w))
    for i,(mask,x,y) in enumerate(letters):
        colors=palette[color_ids[i]]
        layer=shade(mask,colors);p.im.alpha_composite(layer,(x,y))
        lip=ImageChops.subtract(mask,ImageChops.offset(mask,1*S,6*S)).point(lambda a:round(a*.73));p.im.paste(WHITE,(x,y,x+mask.width,y+mask.height),lip)
    for x,y,r,a in [(76,125,55,10),(1099,64,48,26),(935,334,33,-10)]:
        p.star(x,y,r,['#fff9a5','#ffd454','#ffa547'],INK,7,5,a-90);p.shine(x-6,y-10,r*.25)
    p.shine(140,52,21);p.shine(1157,142,26);p.shine(837,37,17);p.shine(338,321,14)
    save(p.im,'Marquee')
    (ROOT / 'Assets/Resources/Config/brand-logo.txt').write_text(brand + '\n', encoding='utf-8')

def goods():
    sheet=Painting(1024,512)
    blue=['#b5f9ff','#59cdf8','#3e8be1']; pink=['#ffbda9','#ff6678','#df325e']; gold=['#fff8bc','#ffda51','#f89132'];chrome=['#ffffff','#c9e5ff','#879bc5']
    for i in range(8):
        p=Painting(256,256);p.dot(128,128,113,['#ffffff','#fff2d8','#f5d2c4'],INK,7)
        if i==0:
            for s in [-1,1]:
                path=[(128+33*s,95),(128+73*s,148),(128+58*s,192),(128+35*s,198)]
                for c,w in [(INK,27),('#b7d8f5',13)]:p.line(path,c,w)
            p.pill(113,33,143,93,10,chrome,INK,7);p.pill(74,62,182,121,26,pink,INK,8);p.star(128,161,35,gold,INK,7)
        if i==1:
            p.pill(67,185,197,207,12,blue,INK,8)
            p.line([(137,109),(66,180)],INK,30);p.line([(137,109),(66,180)],'#cc7754',14)
            p.shape([(81,85),(122,44),(208,126),(164,172)],gold,INK,8)
            for j in [0,65]:p.line([(76+j,90+j),(124+j,40+j)],INK,24);p.line([(76+j,90+j),(124+j,40+j)],'#ffac37',10)
        if i==2:
            for r,c in [(49,INK),(39,'#c4e7ff'),(27,INK),(20,WHITE)]:p.dot(128,104,r,c)
            p.pill(59,99,197,202,20,blue,INK,9);p.dot(128,140,17,INK);p.line([(128,153),(128,173)],INK,16)
        if i==3:
            p.dot(128,128,82,blue,INK,8);p.dot(128,128,58,'#51478c',WHITE,5)
            for a in range(0,360,90):p.ellipse(128+m.cos(m.radians(a))*25,128+m.sin(m.radians(a))*25,19,23,'#6ce8af',INK,5,a+90)
            p.dot(128,128,12,gold,INK,4);p.shine(147,83,11)
        if i==4:
            p.dot(128,128,83,chrome,INK,8);p.dot(128,128,64,'#4766a0',INK,6)
            for k in range(6):
                a=k*m.pi/3;p.shape([(128+r*m.cos(a+da),128+r*m.sin(a+da)) for r,da in [(8,0),(58,.5),(57,1.21),(9,.6)]],blue,INK,4)
            p.dot(128,128,23,gold,INK,6)
        if i==5:
            for j in range(2):p.dot(93+43*j,127+9*j,56,gold,INK,7)
            p.dot(140,136,41,'#ffaf3d','#fff079',5);p.star(142,136,37,'#fff392',INK,5);p.shine(87,68,21)
        if i==6:
            p.pill(41,72,215,184,19,pink,INK,8);p.pill(56,88,200,168,9,'#ff8094',WHITE,4)
            for x in [74,182]:
                for y in range(94,170,17):p.dot(x,y,4,INK)
            p.star(128,128,50,gold,INK,7)
        if i==7:
            p.line([(63,199),(147,116)],INK,34);p.line([(63,199),(147,116)],'#8065ce',18)
            p.star(150,105,71,gold,INK,8);p.shine(148,104,20);p.shine(181,179,20,'#ed5c79');p.shine(65,84,14,'#ed5c79')
        p.shine(67,52,10);p.dot(205,89,5,WHITE)
        sheet.stamp(p,128+256*(i%4),128+256*(i//4),248,[-4,0,7,0,-5,2,13,0][i])
    save(sheet.im,'Shop')

def buttons():
    # 九宫按键只在边缘塑形，避免亮斑横穿文字。
    p=Painting(104,104)
    for b,c in [((1,1,103,103,40),'#a2a8c9'),((2,1,102,96,39),'#fffefd'),((5,4,99,94,36),'#edf2fb'),((6,6,98,88,35),'#ffffff')]:
        p.pill(*b,c,None)
    save(p.im,'Key')
    p=Painting(128,128)
    p.shape(curve((38,32),(38,18),(44,15),(56,22),(73,32),(90,43),(104,54),(113,60),(113,69),(104,75),(88,87),(72,96),(56,106),(44,113),(38,108),(38,96)),WHITE,None)
    save(p.im,'Play')

def gate_key():
    # 大开口、粗柄和高低齿，保证缩到三十多像素时仍能一眼看出钥匙。
    p=Painting(320,320)
    gold=['#fff3a1','#ffcd41','#f48934']
    p.shape([(105,136),(280,136),(287,143),(287,197),(259,197),(259,174),
             (245,174),(245,188),(221,188),(221,169),(105,169)],gold,INK,9)
    p.line([(158,145),(275,145)],WHITE,5)
    p.pill(142,128,163,178,7,gold,INK,7)
    p.dot(85,152,63,gold,INK,9)
    p.dot(85,152,41,'#ffad35','#d87933',5)
    p.dot(85,152,30,'#ffffff',INK,8)
    p.d.ellipse(box((59,126,111,178)),(0,0,0,0))
    p.line(curve((40,132),(45,119),(54,112),(68,106)),WHITE,6)
    p.star(123,114,30,['#ff9c8d','#ff4a69','#c72457'],INK,6)
    p.shine(117,108,7); picture=Painting(256,256)
    picture.stamp(p,134,119,302,-39)
    picture.shine(57,166,15,'#ffab2e');picture.shine(186,71,12,'#ffbc36')
    save(picture.im,'GateKey')

def imports():
    from uuid import uuid5,NAMESPACE_URL
    base=(ROOT/'Assets/Resources/FairgroundCards/Gift3.png.meta').read_text('utf-8')
    for img in OUT.glob('*.png'):
        meta=base.replace('83674098c1de5d79bb74ca5c465212b1',uuid5(NAMESPACE_URL,'PlushReserve/FairgroundUI/'+img.name).hex).replace('maxTextureSize: 1024','maxTextureSize: 2048')
        if img.stem=='Key':meta=meta.replace('spriteBorder: {x: 0, y: 0, z: 0, w: 0}','spriteBorder: {x: 44, y: 44, z: 44, w: 44}')
        if img.stem=='Shop':meta=meta.replace('textureType: 8','textureType: 0').replace('spriteMode: 1','spriteMode: 0')
        img.with_suffix('.png.meta').write_text(meta,encoding='utf-8')

if __name__=='__main__':
    import sys
    if '--marquee' in sys.argv:
        # 只按当前 localization.json 的品牌文字重生成开始/结尾字标与 brand-logo.txt，不动其它美术。
        marquee()
    else:
        hero();sky();marquee();goods();buttons();gate_key();imports()
