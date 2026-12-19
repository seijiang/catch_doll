# -*- coding: utf-8 -*-
"""把 check.csx / check-menu.csx / check-collect.csx / check-shop.csx / check-roam.csx / check-art.csx（可读源）压缩为同名 -run.csx（可直接 execute_code 的紧凑版，各 <=47,000 字符）。
只做机械变换，不改任何断言逻辑：
  1) 去注释/空白（等价 .tools/minify-csx.py 的规则，字符串/字符字面量原样保留）；
  2) 高频长前缀换短调用：ForceUpdateCanvases→FC()、Time.timeScale→TS()、Mathf.Min/Max/Abs/RoundToInt/Approximately→MN/MX/AB/RI/AP
     （Min/Max 的 int 结果调用点单独走 IN/IX；全部是脚本顶部 Func 委托，不改语义）；
  3) 局部变量短名化（仅重命名脚本内局部变量/委托/lambda 参数；成员访问、字符串、类型名、关键字不动）。
用法: python .tools/ui-boutique/make-check-run.py
生成物: .tools/ui-boutique/check-run.csx（基线：开盒/抽卡/商店精简/暂停+嵌套音效设置/操作说明/图鉴/圆角/进度条）
       + check-menu-run.csx（task-19 开始页/设置菜单/操作说明/音效设置/ESC 链/共用引擎/开始游戏；task-21 开盒按钮/全开；task-23 帮助 9 格+Tab/布局）
       + check-collect-run.csx（task-23 入仓品质：文案/Toast accent/token 形状·颜色·尺寸·数量/入口光晕光环外圈/脉冲/回常驻/仓库徽标）
       + check-shop-run.csx（task-22 商店原地刷新不重建/按钮不闪/连续升级/升满/买道具/滚动保持 + 提示卡结构）
       + check-roam-run.csx（task-17/21 自由区/钥匙/大门；task-23 单入口/Tab 快捷键）
       + check-art-run.csx（task-28 美术升级：资产层/开始页 v3/禁用可读/商店图标+等级点/拆封盲盒+CTA/卡面全息/5★6★专属展示/特效池化/金币飞顶栏）
修改 check.csx / check-menu.csx / check-collect.csx / check-shop.csx / check-roam.csx 后重新运行本脚本即可。
"""
import re, sys, os

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "check.csx")
DST = os.path.join(HERE, "check-run.csx")

KEYWORDS = set("""var bool string int float double long void object byte char if else for foreach in out ref new as is return true false null this base
public private protected static class struct readonly const using namespace switch case default break continue while do try catch finally throw
await async yield get set value lock checked unchecked fixed unsafe sizeof typeof nameof when where select from let orderby ascending descending
group into join on equals by partial sealed abstract virtual override internal enum interface delegate event operator explicit implicit extern volatile
params stackalloc goto add remove alias global""".split())


def minify(s):
    out = []
    pending_space = False
    i, n = 0, len(s)
    ident = lambda ch: ch.isalnum() or ch == '_' or ch == '.'

    def emit(ch):
        nonlocal pending_space
        if pending_space and out and ident(out[-1]) and ident(ch):
            out.append(' ')
        out.append(ch)
        pending_space = False

    while i < n:
        c = s[i]
        if c == '/' and i + 1 < n and s[i + 1] == '/':
            while i < n and s[i] != '\n':
                i += 1
            pending_space = True
            continue
        if c == '/' and i + 1 < n and s[i + 1] == '*':
            i += 2
            while i + 1 < n and not (s[i] == '*' and s[i + 1] == '/'):
                i += 1
            i += 2
            pending_space = True
            continue
        if c == '@' and i + 1 < n and s[i + 1] == '"':
            emit('@'); emit('"')
            i += 2
            while i < n:
                ch = s[i]; out.append(ch); i += 1
                if ch == '"':
                    if i < n and s[i] == '"':
                        out.append('"'); i += 1
                    else:
                        break
            pending_space = False
            continue
        if c == '"' or c == "'":
            quote = c
            emit(c); i += 1
            while i < n:
                ch = s[i]; out.append(ch); i += 1
                if ch == '\\' and i < n:
                    out.append(s[i]); i += 1
                elif ch == quote:
                    break
            pending_space = False
            continue
        if c.isspace():
            pending_space = True
            i += 1
            continue
        emit(c)
        i += 1
    return ''.join(out)


def mask_literals(code):
    """把字符串/字符字面量替换为同长度空格，便于用正则找代码标识符；同时返回 [($ 插值内出现的标识符)]。"""
    out = list(code)
    interp = set()
    i, n = 0, len(code)
    while i < n:
        c = code[i]
        if c == '@' and i + 1 < n and code[i + 1] == '"':
            j = i + 2
            while j < n:
                if code[j] == '"':
                    if j + 1 < n and code[j + 1] == '"':
                        j += 2; continue
                    j += 1; break
                j += 1
            for k in range(i, min(j, n)):
                out[k] = ' '
            i = j; continue
        if c == '"' or c == "'":
            is_interp = c == '"' and i > 0 and code[i - 1] == '$'
            j = i + 1
            while j < n:
                if code[j] == '\\':
                    j += 2; continue
                if code[j] == c:
                    j += 1; break
                j += 1
            if is_interp:
                body = code[i + 1:j - 1]
                for m in re.finditer(r'\{([^{}]*)\}', body):
                    for w in re.findall(r'[A-Za-z_]\w*', m.group(1)):
                        interp.add(w)
            for k in range(i, min(j, n)):
                out[k] = ' '
            i = j; continue
        i += 1
    return ''.join(out), interp


def collect_locals(masked):
    names = set()
    for m in re.finditer(r'\bvar\s+([a-z_]\w*)', masked):
        names.add(m.group(1))
    for m in re.finditer(r'\bforeach\s*\(\s*(?:[A-Za-z_][\w\.<>\[\]]*)\s+([a-z_]\w*)\s+in\b', masked):
        names.add(m.group(1))
    for m in re.finditer(r'\(([^()]*)\)\s*=>', masked):
        for p in m.group(1).split(','):
            p = p.strip().split('=')[0].strip()
            if re.fullmatch(r'[a-z_]\w*', p):
                names.add(p)
    for m in re.finditer(r'(?<![\w\.\)])([a-z_]\w*)\s*=>', masked):
        names.add(m.group(1))
    for m in re.finditer(r'(?<![.\w])([a-z_]\w*)\s*(?:\+|-|\*|/)?=(?!=)', masked):
        names.add(m.group(1))
    for m in re.finditer(r'\bout\s+(?:var|[A-Za-z_][\w\.<>\[\]]*)\s+([a-z_]\w*)', masked):
        names.add(m.group(1))
    return {w for w in names if w not in KEYWORDS}


def collect_protected(masked):
    """对象初始化器里的成员名（如 new StashedDoll { tier = 0, name = "..." }）不是局部变量，禁止重命名。"""
    prot = set()
    for m in re.finditer(r'new\s+[A-Za-z_][\w\.<>\[\]]*\s*\{([^{}]*)\}', masked):
        for a in re.finditer(r'([a-z_]\w*)\s*=', m.group(1)):
            prot.add(a.group(1))
    return prot


def rename_locals(code, masked, interp):
    candidates = collect_locals(masked)
    all_idents = set(re.findall(r'[A-Za-z_]\w*', masked))
    # 出现在插值字符串里的名字不动（z.B. origVol）；对象初始化器成员名不动。
    candidates -= interp
    candidates -= collect_protected(masked)
    counts = {}
    for w in candidates:
        if len(w) <= 2:
            continue
        counts[w] = len(re.findall(r'(?<![.\w])' + re.escape(w) + r'(?!\w)', masked))
    counts = {w: c for w, c in counts.items() if c > 0}
    kept = (all_idents - set(counts)) | KEYWORDS
    # 单字符（跳过 kept/关键字）→ 双字符池。
    pool = []
    for a in 'abcdefghijklmnopqrstuvwxyz':
        if a not in kept:
            pool.append(a)
    for a in 'abcdefghijklmnopqrstuvwxyz':
        for b in 'abcdefghijklmnopqrstuvwxyz':
            w = a + b
            if w not in kept and w not in KEYWORDS:
                pool.append(w)
    order = sorted(counts.items(), key=lambda kv: (-(len(kv[0]) - 1) * kv[1], kv[0]))
    mapping = {}
    pi = 0
    for w, c in order:
        if pi >= len(pool):
            break
        mapping[w] = pool[pi]
        pi += 1
    # token 级替换（跳过字符串/字符/数字；仅替换非成员访问的裸标识符）。
    out = []
    i, n = 0, len(code)
    while i < n:
        c = code[i]
        if c == '@' and i + 1 < n and code[i + 1] == '"':
            j = i + 2
            while j < n:
                if code[j] == '"':
                    if j + 1 < n and code[j + 1] == '"':
                        j += 2; continue
                    j += 1; break
                j += 1
            out.append(code[i:j]); i = j; continue
        if c == '"' or c == "'":
            q = c; j = i + 1
            while j < n:
                if code[j] == '\\':
                    j += 2; continue
                if code[j] == q:
                    j += 1; break
                j += 1
            out.append(code[i:j]); i = j; continue
        if c.isdigit():
            j = i + 1
            while j < n and (code[j].isalnum() or code[j] in '._'):
                j += 1
            out.append(code[i:j]); i = j; continue
        if c.isalpha() or c == '_':
            j = i
            while j < n and (code[j].isalnum() or code[j] == '_'):
                j += 1
            w = code[i:j]
            prev = code[i - 1] if i > 0 else ''
            if w in mapping and prev != '.':
                out.append(mapping[w])
            else:
                out.append(w)
            i = j; continue
        out.append(c); i += 1
    return ''.join(out), mapping


def apply_helpers(code):
    """高频长前缀换成短调用（在局部变量重命名之前执行，按原始名字匹配）：
    ForceUpdateCanvases→FC()；Time.timeScale→TS()；Mathf.Min/Max/Abs/RoundToInt/Approximately→MN/MX/AB/RI/AP。
    无重载的用本地函数；Min/Max 的 int 结果调用点单独走 IN/IX（本地函数不能在方法内重载）。
    返回 (替换后的代码, 前置声明)。"""
    body = code
    pre = []
    # 先处理需要 int 结果的 Min/Max 调用点（其余 Min/Max 均为 float 结果）。
    int_sites = [
        ('UnityEngine.Mathf.Min(10,s.Length)', 'IN(10,s.Length)'),
        ('UnityEngine.Mathf.Min(46,bannerNow.Replace("\\n"," / ").Length)', 'IN(46,bannerNow.Replace("\\n"," / ").Length)'),
        ('UnityEngine.Mathf.Min(12,text.text.Length)', 'IN(12,text.text.Length)'),
        ('UnityEngine.Mathf.Min(10,remainTen)', 'IN(10,remainTen)'),
        ('UnityEngine.Mathf.Min(10,stashBeforeTen)', 'IN(10,stashBeforeTen)'),
        ('UnityEngine.Mathf.Max(maxDescLen,tx.text.Length)', 'IX(maxDescLen,tx.text.Length)'),
    ]
    counts = {}
    for old, new in int_sites:
        c = body.count(old)
        if c == 0:
            continue
        if c != 1:
            raise SystemExit('int-site mismatch: ' + old + ' x' + str(c))
        body = body.replace(old, new)
        counts[new[:2]] = counts.get(new[:2], 0) + 1
    specs = [
        ('UnityEngine.Mathf.Min(', 'MN', ['System.Func<float,float,float> MN=(_a,_b)=>UnityEngine.Mathf.Min(_a,_b);']),
        ('UnityEngine.Mathf.Max(', 'MX', ['System.Func<float,float,float> MX=(_a,_b)=>UnityEngine.Mathf.Max(_a,_b);']),
        ('UnityEngine.Mathf.Abs(', 'AB', ['System.Func<float,float> AB=_a=>UnityEngine.Mathf.Abs(_a);']),
        ('UnityEngine.Mathf.RoundToInt(', 'RI', ['System.Func<float,int> RI=_a=>UnityEngine.Mathf.RoundToInt(_a);']),
        ('UnityEngine.Mathf.Approximately(', 'AP', ['System.Func<float,float,bool> AP=(_a,_b)=>UnityEngine.Mathf.Approximately(_a,_b);']),
        ('UnityEngine.Time.timeScale', 'TS', ['System.Func<float> TS=()=>UnityEngine.Time.timeScale;']),
    ]
    for full, short, decls in specs:
        c = body.count(full)
        if c > 0:
            counts[short] = c
            if short == 'TS':
                body = body.replace(full, 'TS()')
            else:
                body = body.replace(full, short + '(')
            pre.extend(decls)
    needle = 'UnityEngine.Canvas.ForceUpdateCanvases()'
    if body.count(needle) > 0:
        body = body.replace(needle, 'FC()')
        pre.insert(0, 'System.Action FC=()=>UnityEngine.Canvas.ForceUpdateCanvases();')
        counts['FC'] = 1
    pre.insert(0, 'System.Func<int,int,int> IN=(_a,_b)=>UnityEngine.Mathf.Min(_a,_b);System.Func<int,int,int> IX=(_a,_b)=>UnityEngine.Mathf.Max(_a,_b);')
    return body, ''.join(pre), counts


def build(src_name, dst_name):
    src = open(os.path.join(HERE, src_name), encoding='utf-8').read()
    m = minify(src)
    body, pre, helper_counts = apply_helpers(m)
    masked, interp = mask_literals(body)
    renamed, mapping = rename_locals(body, masked, interp)
    renamed = pre + renamed
    open(os.path.join(HERE, dst_name), 'w', encoding='utf-8', newline='\n').write(renamed)
    def count(pat, s): return len(re.findall(pat, s))
    print('==', src_name, '->', dst_name)
    print('  src chars:', len(src), 'minified:', len(m), 'renamed+helpers:', len(renamed), 'output bytes:', len(renamed.encode('utf-8')))
    print('  helpers:', helper_counts, 'renamed locals:', len(mapping))
    print('  .Add(:', count(r'\.Add\(', renamed), '| PASS literals:', count(r'"PASS', renamed), '| FAIL literals:', count(r'"FAIL', renamed), '| WARN literals:', count(r'"WARN', renamed))
    print('  src lines.Add:', count(r'lines\.Add\(', src), '| src PASS literals:', count(r'"PASS', src), '| src FAIL literals:', count(r'"FAIL', src))


def main():
    build('check.csx', 'check-run.csx')
    build('check-menu.csx', 'check-menu-run.csx')
    build('check-collect.csx', 'check-collect-run.csx')
    build('check-shop.csx', 'check-shop-run.csx')
    build('check-roam.csx', 'check-roam-run.csx')
    build('check-art.csx', 'check-art-run.csx')


if __name__ == '__main__':
    main()
