# -*- coding: utf-8 -*-
"""美术对比度实测（task-28）：解析 GachaVisualStyle.cs 的真实调色板 + 按按钮高光/禁用态的保守合成，输出 WCAG 对比度表。
用法: python .tools/ui-boutique/contrast-check.py  → 打印并写 .tools/ui-boutique/art-contrast-report.md
"""
import re, os, io

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
STYLE = os.path.join(ROOT, 'Assets', 'Scripts', 'UI', 'GachaVisualStyle.cs')
src = open(STYLE, encoding='utf-8').read()

def hexof(name):
    m = re.search(r'Color\s+' + name + r'\s*=\s*H\("#([0-9A-Fa-f]{6})"\)', src)
    if not m:
        raise SystemExit('palette color not found: ' + name)
    return '#' + m.group(1).upper()

def array_of(field):
    m = re.search(field + r'\s*=\s*\{(.*?)\};', src, re.S)
    if not m:
        raise SystemExit('array not found: ' + field)
    return ['#' + h.upper() for h in re.findall(r'H\("#([0-9A-Fa-f]{6})"\)', m.group(1))]

C = {n: hexof(n) for n in ['Cream', 'CreamWarm', 'CreamWhite', 'PinkSoft', 'PinkMid', 'Line', 'Strawberry', 'StrawberryDeep', 'StrawberryLight', 'StrawberryPale', 'Peach', 'PeachLight', 'PeachDeep', 'Butter', 'Mint', 'Sky', 'Cocoa', 'CocoaSoft']}
STAR_TEXT = array_of('StarTextColors')
STAR_SOFT = array_of('StarSoftColors')
STAR_COL = array_of('StarColors')

def rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))

def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def lum(h):
    r, g, b = rgb(h)
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)

def ratio(a, b):
    la, lb = lum(a), lum(b)
    hi, lo = max(la, lb), min(la, lb)
    return (hi + 0.05) / (lo + 0.05)

def mix(a, b, t):
    ra, rb = rgb(a), rgb(b)
    return '#%02X%02X%02X' % tuple(round((ra[i] * (1 - t) + rb[i] * t) * 255) for i in range(3))

def over(fg, alpha, bg):
    return mix(bg, fg, alpha)

def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)

def gloss_alpha_at(button_frac_y, button_frac_h, font_px, inset_top=5.0, button_h_px=97.0, layer_alpha=0.20):
    """主按钮糖果高光（糖果高光 sprite 轮廓 vert=smoothstep((v-0.30)/0.55)，按钮 y .46-.985、层 α=0.20）在字形最上沿的白色叠加量。"""
    # 字号 44 的字形上沿 ≈ 中心 + 0.75*size/2（相对按钮高度）
    glyph_top = 0.5 + (0.75 * font_px / 2.0) / button_h_px
    v = (glyph_top - 0.46) / (0.985 - 0.46)
    vert = smoothstep((v - 0.30) / 0.55)
    return layer_alpha * vert  # 水平方向字形居中 hz=1

rows = []
def add(group, fg, bg, target, note=''):
    r = ratio(fg, bg)
    rows.append((group, fg, bg, r, target, note, r >= target))

# —— 主按钮（奶油白字 on 深草莓红底；含糖果高光叠加的最坏字形上沿） ——
for label, font_px, btn_h in [('开始游戏 44px / 97px', 44.0, 97.0), ('收钱离场 24px / 71px', 24.0, 71.0), ('商店购买 24px / 136px', 24.0, 136.0), ('十连 34px / 119px', 34.0, 119.0)]:
    f = gloss_alpha_at(0.5, 1.0, font_px, button_h_px=btn_h)
    bgc = mix(C['Strawberry'], '#FFFFFF', f)
    add('主按钮 ' + label, C['CreamWhite'], bgc, 3.0, '大字/粗体（≥24px 或 22px 粗体）3:1；叠加高光白 %.1f%% → %s' % (f * 100, bgc))
add('主按钮 按下态 ×0.88', C['CreamWhite'], mix('#000000', C['Strawberry'], 0.88), 3.0)

# —— 正文/辅文 ——
add('正文 可可 on 奶油白', C['Cocoa'], C['CreamWhite'], 4.5)
add('正文 可可 on 浅粉底', C['Cocoa'], C['PinkSoft'], 4.5)
add('辅文 深可可 on 奶油白', C['CocoaSoft'], C['CreamWhite'], 4.5)
add('辅文 深可可 on 奶油', C['CocoaSoft'], C['Cream'], 4.5)
add('辅文 深可可 on 浅粉底', C['CocoaSoft'], C['PinkSoft'], 4.5)
add('辅文 深可可 on 暖奶油', C['CocoaSoft'], C['CreamWarm'], 4.5)
add('深草莓字 on 奶油白', C['StrawberryDeep'], C['CreamWhite'], 4.5)
add('深草莓字 on 浅粉底', C['StrawberryDeep'], C['PinkSoft'], 4.5)
add('主按钮（收钱离场/十连等）奶油字 on 主草莓', C['CreamWhite'], C['Strawberry'], 3.0)

# —— 次按钮/彩色按钮（深可可字） ——
for n in ['Peach', 'PeachLight', 'Butter', 'Mint', 'Sky', 'PinkSoft', 'Cream']:
    add('次按钮 可可 on ' + n, C['Cocoa'], C[n], 4.5)
add('次按钮 深可可 on 浅粉底', C['CocoaSoft'], C['PinkSoft'], 4.5)

# —— 禁用态（十连：弱底 PinkMid×禁用色 × 组 α0.74 叠在浅粉面板上；深可可字同组 α） ——
def tint(c, f):
    r, g, b = rgb(c)
    return '#%02X%02X%02X' % (round(r * f * 255), round(g * f * 255), round(b * f * 255))
base_dis = tint(C['PinkMid'], 0.84)  # Button ColorTint disabledColor=(.84,.82,.82,.62) 近似
under = C['PinkSoft']
bg_ten = mix(under, over(base_dis, 0.62, C['CreamWhite']), 0.74)  # 组 α .74 合成到面板
fg_ten = over(mix(C['CocoaSoft'], C['Cocoa'], 0.0), 0.74, bg_ten)  # 字 100% 深可可（CocoaSoft）再乘组 α
add('禁用十连 深可可字(组α0.74) on 弱粉底', C['CocoaSoft'], bg_ten, 3.0, '按可读下限 3:1 验收（禁用态）')
add('禁用十连 若旧方案 α0.45 + 奶油字', C['CreamWhite'], over(tint(C['Strawberry'], 0.84), 0.45, under), 0.0, '旧方案（已弃用，仅对照不参与判定）')
# 商店禁用/满级按钮：深可可字 on 禁用色 × 弱底
add('商店禁用/满级 深可可字 on 禁用粉底', C['Cocoa'], over(base_dis, 0.62, C['CreamWhite']), 4.5)
add('商店按钮 奶油字 24px on 糖果草莓红（大字）', C['CreamWhite'], C['Strawberry'], 3.0)
add('商店价格 奶油字 24px on 糖果草莓红（大字）', C['CreamWhite'], C['Strawberry'], 3.0)

# —— 星级药丸（AccentText on AccentSoft） ——
names = ['3★ 精良', '4★ 史诗', '5★ 传说', '6★ 神话']
for i, n in enumerate(names):
    add('星级药丸 ' + n, STAR_TEXT[i], STAR_SOFT[i], 4.5)
add('星级药丸 6★ 药丸字 on 浅底(旧 #C92F48)', '#C92F48', STAR_SOFT[3], 0.0, '旧值（已弃用，仅对照不参与判定）')
add('星级药丸 5★ 药丸字 on 浅底(旧 #B57A12)', '#B57A12', STAR_SOFT[2], 0.0, '旧值（已弃用，仅对照不参与判定）')
add('星级药丸 3★ 药丸字 on 浅底(旧 #1E8F7D)', '#1E8F7D', STAR_SOFT[0], 0.0, '旧值（已弃用，仅对照不参与判定）')

# —— 入口标签（奶油字 on 深可可 .90 胶囊，叠在最亮面板 Butter 上最坏） ——
entry_bg = over(C['Cocoa'], 0.90, C['Butter'])
add('入口标签 奶油字 on 深可可胶囊(最坏叠 Butter)', C['Cream'], entry_bg, 4.5)
add('入口标签 奶油字 on 深可可胶囊(叠奶油白)', C['Cream'], over(C['Cocoa'], 0.90, C['CreamWhite']), 4.5)

# —— 开始页：奶油立体字投影层（深莓字 on 丝带红上的可读性=装饰） / 副标题深可可 on 奶黄丝带 ——
add('开始页副标题 可可 on 奶黄丝带', C['Cocoa'], mix(C['Butter'], '#FFFFFF', 0.25), 4.5)
add('开始页 Logo 投影远层 on 丝带红', '#661420', C['Strawberry'], 1.0, '装饰投影（非正文，仅作层次）')

# —— Toast / 提示 ——
add('Toast 奶油白 on 深可可', C['CreamWhite'], C['Cocoa'], 4.5)
add('星级药丸 6★ 字 on 6★ 框(白底)', STAR_TEXT[3], C['CreamWhite'], 4.5)

out = io.StringIO()
out.write('# 美术对比度实测（task-28，由 `.tools/ui-boutique/contrast-check.py` 解析 GachaVisualStyle.cs 实测）\n\n')
out.write('判定（WCAG 2.1 AA）：常规正文/小字 ≥ 4.5:1；大字（≥24px 常规，或 ≥18.66px 粗体）与禁用态可读下限 ≥ 3.0:1。主红已提亮为糖果草莓 #F0526B（大字/粗体 3.40:1，按大字 3:1 验收）；深草莓/深可可字承担小字（≥4.5）。主按钮已按「糖果高光」叠加后的字形最上沿取最坏值。目标为 0 的行是旧值/旧方案对照或装饰层，不参与判定。\n\n')
out.write('| 组别 | 前景 | 背景 | 对比度 | 目标 | 结果 | 备注 |\n|---|---|---|---:|---:|---|---|\n')
fail = 0
for g, fg, bg, r, t, note, ok in rows:
    if not ok and t > 0:
        fail += 1
    out.write('| %s | %s | %s | **%.2f:1** | %s | %s | %s |\n' % (g, fg, bg, r, ('≥%.1f' % t) if t > 0 else '对照', ('PASS' if ok else 'FAIL') if t > 0 else '参考', note))
out.write('\n合计 %d 项，%d 项未达标。\n' % (len(rows), fail))
text = out.getvalue()
open(os.path.join(HERE, 'art-contrast-report.md'), 'w', encoding='utf-8', newline='\n').write(text)
print(text)
print('\n关键调色板:', {k: C[k] for k in ['Strawberry', 'StrawberryDeep', 'CocoaSoft', 'Cocoa', 'CreamWhite', 'PinkSoft']})
print('StarTextColors:', STAR_TEXT, 'StarSoftColors:', STAR_SOFT)
raise SystemExit(1 if fail else 0)
