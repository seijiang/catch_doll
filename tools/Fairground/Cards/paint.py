"""晴空绒绒游园会：用 Pillow 原创票面、礼盒、星环。蓝兔由同项目主视觉提供。"""
from pathlib import Path
from math import cos, sin, pi
from uuid import uuid5, NAMESPACE_URL
from PIL import Image, ImageDraw, ImageColor, ImageFilter

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / 'Assets/Resources/FairgroundCards'
OUT.mkdir(parents=True, exist_ok=True)
ink, milk = '#343354', '#fffbed'
gold, honey = '#ffdc60', '#ec9837'
colors = [('#9ff0de','#4bc9c4','#318da7','#246380'), ('#ded8ff','#ab8df4','#7864ca','#584c98'),
          ('#fff0a4','#ffc24c','#ee9043','#ad5e36'), ('#ffb2bd','#ff5b80','#da3d67','#9b315a')]
S = 2


def make(w,h):
    global im,d
    im = Image.new('RGBA',(w*S,h*S))
    d = ImageDraw.Draw(im)


def box(x,y,r):
    return (x-r,y-r,x+r,y+r)


def pts(values):
    return tuple(round(v*S) for v in values)


def dot(x,y,r,fill,edge=None,w=1):
    d.ellipse(pts(box(x,y,r)),fill,edge,w*S)


def rect(bounds,r,fill,edge=None,w=1):
    d.rounded_rectangle(pts(bounds),r*S,fill,edge,w*S)


def path(p,fill,edge=None,width=1):
    pp=[pts(pair) for pair in p]
    d.polygon(pp,fill)
    if edge:
        d.line(pp+[pp[0]],edge,width*S,joint='curve')


def gradient(bounds,r,a,b):
    x,y,X,Y=pts(bounds)
    mask=Image.new('L',(X-x,Y-y))
    ImageDraw.Draw(mask).rounded_rectangle((0,0,X-x-1,Y-y-1),r*S,255)
    top,bot=ImageColor.getrgb(a),ImageColor.getrgb(b)
    ramp=Image.new('RGB',(1,256))
    ramp.putdata([tuple(round(j+(k-j)*i/255) for j,k in zip(top,bot)) for i in range(256)])
    im.paste(ramp.resize(mask.size),(x,y),mask)


def sparkle(x,y,r,fill=milk):
    path([(x,y-r*1.28),(x+r*.24,y-r*.27),(x+r,y),(x+r*.24,y+r*.26),
          (x,y+r*1.28),(x-r*.24,y+r*.26),(x-r,y),(x-r*.24,y-r*.27)],fill)


def star(x,y,r,a=0,w=3):
    p=[(x+r*t*sin(a+i*pi/5),y-r*t*cos(a+i*pi/5)) for i,t in enumerate([1,.60]*5)]
    path(p,gold,ink,w)
    path([p[9],p[0],p[1],(x,y-0.2*r)],'#fff6af')
    path([p[3],p[4],p[5],p[6],p[7],(x,y+.24*r)],'#ffb33d')
    d.line([pts(v) for v in p+[p[0]]],ink,w*S,joint='curve')


def save(name):
    png=OUT/(name+'.png')
    pic=im.resize((im.width//S,im.height//S),Image.Resampling.LANCZOS)
    assert pic.getchannel('A').getextrema()==(0,255)
    pic.save(png,optimize=True)
    meta=png.with_suffix('.png.meta')
    if not meta.exists():
        guid=uuid5(NAMESPACE_URL,'catch-doll/fairground/cards/'+name).hex
        meta.write_text(f'''fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 1
  spriteMeshType: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  swizzle: 50462976
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    textureFormat: -1
    textureCompression: 0
    overridden: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
''',encoding='utf8')
    return pic


def gift(tier,palette):
    light,base,shade,dark=palette
    make(640,640)
    # 双耳、翻折内耳与蓝兔领结沿用同一造型语言。
    for side in (-1,1):
        ear=Image.new('RGBA',im.size)
        pen=ImageDraw.Draw(ear)
        for bounds,col in [((253,31,387,304),ink),((262,40,378,296),'#66cbfe'),
                           ((277,62,363,280),'#c67283'),((282,67,358,275),'#ffb2a9'),((290,76,311,131),milk)]:
            pen.ellipse(pts(bounds),col)
        im.alpha_composite(ear.rotate(-side*19,center=pts((320,250)),resample=Image.Resampling.BICUBIC),(side*78*S,0))
    # 盒身有一条较厚的下沿，正面铺斜向菱纹与糖纸星点。
    rect((99,231,541,577),54,dark,ink,9)
    gradient((109,239,531,554),44,light,base)
    for y in range(350,540,59):
        for x in range(135+(y//59)%2*29,522,59):
            if x<236 or x>404: sparkle(x,y,9,light)
    rect((111,308,529,352),12,shade)
    rect((251,316,389,568),7,dark)
    gradient((258,319,382,568),5,'#ffaaaa','#ed315b')
    rect((269,330,276,559),3,'#ff9b9b')
    rect((81,207,559,336),33,shade,ink,9)
    gradient((91,217,549,313),24,milk,light)
    for x in range(115,537,33):
        rect((x,288,x+14,292),2,shade)
    rect((252,211,388,330),5,'#bc395c')
    gradient((258,212,382,311),3,'#ff9a91','#f4426c')
    # 领结的两瓣由多段平滑曲线合成。
    for s in (-1,1):
        def wing(knots,c,e=None,w=1):
            p=[]
            for i in range(0,len(knots)-3,3):
                for j in range(24):
                    u=j/24
                    k=[(1-u)**3,3*(1-u)**2*u,3*(1-u)*u*u,u**3]
                    X,Y=[sum(h*a for h,a in zip(coord,k)) for coord in zip(*knots[i:i+4])]
                    p.append((320+s*X,Y))
            path(p,c,e,w)
        wing([(0,197),(80,85),(159,81),(167,157),(181,268),(93,232),(0,219)],'#e83260',ink,8)
        wing([(25,207),(121,91),(151,125),(157,164),(141,136),(104,166),(25,207)],'#ff9797')
        wing([(10,210),(116,167),(148,183),(150,204),(135,233),(62,213),(10,210)],'#be335e')
        dot(320+s*118,146,8,milk)
    dot(320,209,58,'#df3857',ink,8)
    star(320,210,43,.1,5)
    # 奶白滚边的圆章与星数对应四档盒色。
    dot(320,436,110,ink)
    dot(320,436,103,honey)
    dot(320,431,100,gold)
    dot(320,431,88,milk,dark,4)
    star(320,433,66,-.1,7)
    sparkle(284,401,13,'white')
    for side in (-1,1):
        for i in range(tier-2):
            a=(i-(tier-3)*.5)*.24
            dot(320+side*149*cos(a),431+149*sin(a),9, milk if i%2 else gold,dark,3)
    if tier>=5:
        star(79,140,31,-.26,5)
        star(557,376,35,.24,5)
    if tier==6:
        star(571,84,26,.26,5)
        star(67,484,26,-.28,5)
    sparkle(127,238,17,'white')
    sparkle(501,505,21,'white')
    return save('Gift'+str(tier))


def ticket():
    light,base,shade,dark='#afeafb','#65b6ed','#4a86ce','#374d8e'
    make(440,620)
    rect((0,0,439,619),37,dark)
    rect((3,3,436,611),34,milk)
    gradient((12,12,428,601),28,light,base)
    rect((19,19,421,594),22,None,milk,3)
    # 票头用一段挂旗代替星数，封面不携带掉落信息。
    d.arc(pts((-34,-103,474,99)),20,160,ink,4*S)
    for k,fill in enumerate(['#fff8e2','#ff7588','#ffdc60','#f4f8ff','#7af0ce','#ff7588','#fff8e2']):
        x=220+(k-3)*48
        y=99-101*(1-(1-((x-220)/254)**2)**.5)
        delta=-(x-220)/25
        path([(x-19,y-delta),(x+19,y+delta),(x+delta,y+33)],fill,ink,3)
    for side in (-1,1):
        dot(220+side*189,66,11,gold,dark,3)
        dot(217+side*189,62,4,milk)
    for a in range(0,360,15):
        u=a*pi/180
        dot(220+162*cos(u),302+162*sin(u),12,shade)
        dot(220+162*cos(u),299+162*sin(u),11,milk)
    dot(220,299,163,milk)
    dot(220,299,154,light,shade,3)
    dot(220,299,145,None,milk,4)
    # 小云朵与星章。
    for x,y in [(48,371),(391,228)]:
        rect((x-32,y-6,x+32,y+12),9,milk)
        dot(x,y-5,15,milk)
    star(69,220,29,-.18,4)
    star(369,366,26,.22,4)
    for x,y in [(47,295),(390,285),(117,159),(310,434)]: sparkle(x,y,11)
    rect((14,477,426,600),24,milk)
    rect((14,475,426,525),3,milk)
    for x in range(49,392,24): rect((x,474,x+11,478),2,shade)
    for x in (0,440):
        dot(x,476,25,dark)
        dot(x,476,21,milk)
        dot(x,476,15,(0,0,0,0))
    for x in (67,373):
        sparkle(x,534,15,shade)
    return save('Mystery')


def orbit():
    make(1024,1024)
    for r in (445,468):
        for a in range(0,360,30):
            d.arc(pts(box(512,512,r)),a+4,a+26,milk if r==445 else gold,3*S)
    for i in range(24):
        a=i*pi/12
        x,y=512+456*cos(a),512+456*sin(a)
        if i%4==0: star(x,y,35,a,4)
        elif i%2==0: sparkle(x,y,24)
        else: dot(x,y,6,milk)
    save('Orbit')


if __name__=='__main__':
    orbit();ticket()
    for n,p in enumerate(colors,3):
        gift(n,p)
    print('已绘制蓝兔礼盒、统一游园票与金星环。')
