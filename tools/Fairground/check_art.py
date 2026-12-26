"""验证首屏的独立图层、边缘留白和分辨率。"""
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[2] / 'Assets/Resources/FairgroundUI'
errors = []
for name, size in [('Sky', (1920,1080)), ('Friends', (1200,560)), ('StarBunny', (900,1080)),
                   ('Marquee', (1200,420)), ('Rabbit', (384,384)), ('Shop', (1024,512))]:
    src = root / (name + '.png')
    if not src.exists():
        errors.append('缺图 ' + name)
        continue
    with Image.open(src) as image:
        if image.size != size:
            errors.append(f'{name} 尺寸 {image.size} 应为 {size}')
        alpha = image.convert('RGBA').getchannel('A')
        if name == 'Sky':
            if alpha.getextrema() != (255,255): errors.append('远景底色不完整')
        elif alpha.getextrema() != (0,255):
            errors.append(name+' 透明通道不完整')
        if name in ('Rabbit','Marquee','StarBunny'):
            left, top, right, bottom = alpha.point(lambda x: 255 if x > 32 else 0).getbbox()
            if left <= 0 or right >= size[0] or bottom >= size[1]: errors.append(name+' 图案贴边')
        if name == 'Shop':
            for i in range(8):
                x, y = (i%4)*256, (i//4)*256
                area = alpha.crop((x, y, x+256, y+256)).histogram()[255]
                if area < 3250: errors.append(f'第{i+1}件道具轮廓过小')
if errors: raise SystemExit(' / '.join(errors))
print('主视觉图层尺寸、透明、边缘与 8 个商品格均通过')
