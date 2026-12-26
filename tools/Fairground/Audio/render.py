"""晴空绒绒游园会。只用 NumPy 合成，不读取任何音源。"""
from pathlib import Path
import uuid
import wave
import numpy as np

folder = Path(__file__).resolve().parents[3] / 'Assets/Resources/FairgroundAudio'
folder.mkdir(parents=True, exist_ok=True)
sr = 44100
tau = np.pi * 2
rng = np.random.default_rng(120612)

def hz(m):
    return 440 * 2**((m-69)/12)

def begin(seconds):
    global bus
    bus = np.zeros((round(seconds*sr),2),'f')

def put(at,x,pan):
    start = round(at*sr) % len(bus)
    n = min(len(bus)-start,len(x))
    gains = np.sqrt([1-pan,1+pan])
    bus[start:start+n] += x[:n,None]*gains
    if n < len(x) and len(bus)>sr*10:
        bus[:len(x)-n] += x[n:,None]*gains

def sound(at,dur,f,vol,pan=0,kind='felt',end=None):
    t = np.arange(round(dur*sr))/sr
    u = t/dur
    phase = tau*f*t
    if end is not None:
        phase += tau*(end-f)*t*u*.5
    # 泛音频比、振幅、阻尼。毡锤钢琴、拨弦与玻璃片的高频比基音更早消失。
    modes = {
        'felt':[(1,1,3),(2.002,.26,6),(3.009,.11,11),(4.021,.05,17),(1.003,.27,3.8)],
        'pluck':[(1,1,4),(2,.46,7),(3,.22,10),(4,.07,16),(5,.05,18)],
        'glass':[(1,1,4),(2.007,.24,8),(3.12,.1,11),(4.86,.03,24)],
        'wood':[(1,1,5),(2.74,.35,10),(4.28,.25,16),(6.3,.08,23)],
        'metal':[(1,.75,5),(1.47,.44,9),(2.39,.3,8),(3.18,.18,11),(5.27,.12,15)],
        'bass':[(1,1,2.6),(2,.42,5),(3,.19,7),(4,.07,12)],
        'puff':[(1,1,5),(2,.17,8)],
    }
    attack = {'felt':.008,'bass':.01,'glass':.003,'puff':.003}.get(kind,.0012)
    if kind == 'flute':
        phase += .07*np.sin(tau*5.2*t)*np.minimum(1,t*4) - .43*(1-np.exp(-35*t))
        x = (np.sin(phase)+.125*np.sin(phase*2)+.06*np.sin(phase*3))*np.sin(np.pi*u)**.72
    else:
        x = sum(a*np.sin(r*phase)*np.exp(-k*u) for r,a,k in modes[kind])
    put(at,vol*x*np.minimum(1,t/attack)*np.minimum(1,(1-u)*7),pan)

def rub(at,dur,low,high,vol,pan=0,peak=.12):
    n = round(sr*dur)
    freq = np.fft.rfftfreq(n,1/sr)
    band = (1-np.exp(-(freq/low)**4))*np.exp(-(freq/high)**2)
    x = np.fft.irfft(np.fft.rfft(rng.normal(size=n))*band,n=n)
    u = np.arange(n)/n
    env = np.minimum(1,u/peak)*np.exp(-5*np.maximum(0,u-peak)/(1-peak))
    put(at,vol*x/x.std()*env*np.minimum(1,(1-u)*8),pan)

def finish(key,peak,room=.06):
    loop = key.startswith('bgm')
    x = bus.copy()
    # 交叉早反射和扩散尾音；循环采用周期卷绕，避免首尾静音。
    for i,delay in enumerate((.019,.031,.043,.062,.089,.137,.194,.257,.311,.435,.566)):
        n = round(delay*sr)
        if n >= len(x): break
        wet = bus[:,::-1] if i%2 else bus
        gain = room*np.exp(-delay*5)*np.array([1,.54][::(-1 if i%2 else 1)])
        x[n:] += wet[:-n]*gain
        if loop: x[:n] += wet[-n:]*gain
    if not loop:
        x[:30] *= np.linspace(0,1,30)[:,None]
        n = min(len(x)//4,round(sr*.025))
        x[-n:] *= np.linspace(1,0,n)[:,None]
    x = np.tanh(x*(1.25/abs(x).max()))
    if not loop:
        # 保持首尾为零，同时移除极短敲击和软饱和造成的直流偏置。
        x -= (1-np.cos(tau*np.linspace(0,1,len(x))))[:,None]*x.mean(axis=0)
    data = np.rint(x*(peak*32767/abs(x).max())).astype('<i2')
    path = folder/(key+'.wav')
    meta = path.with_suffix('.wav.meta')
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL,'catch-doll/fairground/'+key).hex
        meta.write_text(f'''fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 7
  defaultSettings:
    serializedVersion: 2
    loadType: {1 if loop else 0}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: {1 if loop else 0}
    quality: 0.85
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
''',encoding='utf-8')
    with wave.open(str(path),'wb') as w:
        w.setparams((2,2,sr,0,'NONE','NONE'))
        w.writeframes(data.tobytes())

# 主歌的跳进像兔耳向上弹两下，后半句回落。每小节八格，空格留给呼吸和应答。
theme = [
 (48,[55,59,62,64],[0,67,72,0,76,0,74,72]), (47,[55,59,62,67],[71,0,67,0,0,62,67,0]),
 (45,[55,60,64,69],[69,0,72,0,76,79,0,76]), (43,[55,59,64,67],[74,0,71,0,0,0,67,0]),
 (41,[53,57,60,64],[69,72,0,0,76,0,72,0]), (40,[55,60,62,64],[67,0,64,67,0,0,64,0]),
 (38,[53,57,60,64],[65,0,69,0,72,74,0,72]), (43,[53,57,59,62],[71,0,0,69,67,0,0,0]),
 (48,[55,57,60,64],[0,67,72,0,76,0,79,76]), (52,[55,59,62,67],[74,0,71,0,67,0,0,0]),
 (45,[55,60,64,69],[0,69,72,0,76,79,0,81]), (43,[55,60,64,67],[79,0,76,0,0,0,72,0]),
 (41,[53,57,60,64],[74,0,72,69,0,0,67,0]), (38,[53,57,60,64],[65,0,69,72,0,0,74,0]),
 (43,[55,59,62,65],[71,0,74,0,67,0,69,71]), (48,[55,57,62,64],[72,0,0,0,0,0,0,0])]
bridge = [
 (41,[53,57,60,64],[76,0,72,0,69,0,0,67]), (43,[55,59,62,69],[71,0,74,0,0,0,0,0]),
 (40,[55,59,62,67],[74,0,71,0,67,0,0,64]), (45,[55,60,64,69],[69,0,72,0,0,0,0,0]),
 (38,[53,57,60,64],[69,0,65,0,64,65,0,69]), (40,[52,56,59,62],[68,0,71,0,76,0,0,0]),
 (45,[55,60,64,69],[72,0,0,71,69,0,64,0]), (43,[53,57,59,62],[67,0,0,0,0,0,0,0])]

def music(box):
    beat = .55 if box else .625
    bars = bridge+theme[8:] if box else theme+bridge+theme[8:]
    begin(len(bars)*4*beat)
    for i,(bass,chord,melody) in enumerate(bars):
        at = i*beat*4
        airy = (16 <= i < 24) or (box and i < 8)
        for b,n,v in [(0,bass,.32),(2,bass+7 if i%2==0 else bass,.21)]:
            sound(at+b*beat,beat*1.8,hz(n),v,0,'bass')
        for j,n in enumerate(chord):
            sound(at+.012*j,beat*3.2,hz(n),.111,-.31+j*.09)
        for j,k in enumerate(([0,2,1,3] if airy else [2,1,3,2])):
            sound(at+(j+.55)*beat,.44,hz(chord[k]+(12 if box else 0)),.063,.42,'pluck')
        for j,n in enumerate(melody):
            if not n: continue
            t = at+(j*.5+.045*(j%2))*beat + rng.uniform(-.008,.008)
            length = next((k-j for k in range(j+1,8) if melody[k]),8-j)
            amp = (.21 if j%2 else .245)*rng.uniform(.91,1.05)
            if airy:
                sound(t,beat*min(length*.48,1.54),hz(n-12),amp*.84,.08,'flute')
                sound(t,.63,hz(n),amp*.47,-.15,'glass')
            else:
                sound(t,.63+.19*length,hz(n),amp,.09,'felt')
                sound(t+.008,.34,hz(n-12),amp*.45,-.22,'wood')
                if j==0 or (i%4==0 and j==4): sound(t+.016,.9,hz(n+12),.039,.34,'glass')
        if i%8==7:
            for j,k in enumerate([0,1,2,3]):
                sound(at+(2+j*.43)*beat,.95,hz(chord[k]+12),.092,-.4+.21*j,'glass')
        if i%8!=7 and (not airy or box):
            for j in [1,3]:
                rub(at+j*beat,.132,730,4600,.019,.29)
                sound(at+j*beat,.085,440,.041,-.39,'wood')
            for j in range(4): rub(at+(j+.55)*beat,.084,3100,7900,.007,-.28,.32)
        if i>=8 and not airy:
            for j in (0,2): sound(at+j*beat,.18,128,.122,0,'puff',60)
    finish('bgm_gacha' if box else 'bgm_cozy',.47 if box else .54,.146)

music(False)
music(True)

def knock(at,f,amp,pan=0,kind='wood'):
    sound(at,.104,f,amp,pan,kind)
    rub(at,.029,700,5200,.13*amp,pan,.054)
    sound(at,.086,195,.51*amp,pan,'puff',83)

def chime(at,notes,gap,tail,amp):
    for i,n in enumerate(notes):
        t = at+gap*i
        pan = (i%3-1)*.19
        sound(t,tail,hz(n),amp,pan,'glass')
        sound(t+.006,tail*.66,hz(n-12),amp*.56,-pan,'felt')

for key,f,peak,dur in [('hover',708,.125,.062),('click',504,.325,.11),('button_back',390,.29,.15),('deny',252,.32,.214),('count_tick',446,.125,.042)]:
    begin(dur)
    knock(0,f,.42)
    sound(.003,dur*.82,f*1.36,.55,0,'puff',f*.72)
    if dur>.14: knock(.075,f*.72,.35)
    finish(key,peak,.023)

for key,dur,p in [('coin_tick',.079,.205),('coin',.33,.45),('collect',.78,.53)]:
    begin(dur)
    for i,(t,f,a) in enumerate([(0,1088,.5),(.043,1450,.34),(.118,1293,.23),(.161,1582,.14),(.196,1244,.09)]):
        if t>dur: break
        sound(t,.142,f,a,.23*(-1)**i,'metal')
        rub(t,.022,900,6700,a*.15)
    if key!='coin_tick':
        knock(.072,341,.48)
        rub(.042,.19,260,2130,.091,.18,.33)
        chime(.014,[79,84,88] if key=='collect' else [79,84],.081,.425,.26)
    finish(key,p)

for key,dur,f,end,p in [('winch_start',.24,124,262,.34),('drop',.56,268,91,.37),('grab',.48,194,376,.52),('release',.34,359,130,.4),('latch',.19,258,163,.4)]:
    begin(dur)
    sound(0,dur*.77,f,.31,0,'puff',end)
    rub(.002,dur*.71,310,2140,.082,.13,.32)
    if key=='drop':
        for j,t in enumerate((.048,.126,.194,.251,.3,.34,.372,.4)):
            knock(t,525-22*j,.17,-.16,'metal')
    else:
        knock(0,462,.48,-.14,'metal')
        knock(dur*.29,327,.65,.12)
        knock(dur*.43,693,.37,.08,'metal')
        if key=='grab':
            rub(.08,.273,132,1174,.134,-.12,.28)
            sound(.172,.23,177,.56,0,'puff',64)
    finish(key,p,.093)

for r in range(4):
    for soft in (False,True):
        duration = ([.155,.185,.225,.27] if soft else [.29,.37,.47,.59])[r]
        begin(duration)
        # 拇指掠过纸边、两侧交替的纸面气流、弯曲回弹、落桌。
        k = .61 if soft else 1
        knock(0,599,.28,-.17)
        rub(0,.105*k,720,5000,.138,-.35,.29)
        rub(.031*k,.117*k,1220,6770,.115,.38,.28)
        sound(.009,.094*k,325,.35,0,'puff',536)
        knock(.083*k,273+r*27,.52,.07)
        chime(.086*k,[[72],[76,79],[79,84,88],[79,84,88,91]][r],.034*k,duration*.69,.23 if soft else .39)
        finish(('flip_soft_' if soft else 'flip_')+str(r+3),(.235 if soft else .403)+.035*r)
    begin(.64+r*.165)
    knock(0,362,.71,0,'metal')
    knock(.04,523,.45,.15)
    rub(.005,.36,220,3910,.136,0,.18)
    sound(.041,.37,179,.82,0,'puff',45)
    for j in range(7+3*r):
        rub(.078+j*.022,.086,1470,6100,rng.uniform(.017,.063),rng.uniform(-.64,.64))
    chime(.074,[60,67,72,76,79,84,88][:4+r],.049,.41+.08*r,.36)
    finish('burst_'+str(r+3),.48+r*.045,.13)

for key,dur,p,notes,gap in [
    ('upgrade',.86,.45,[67,72,76,74,79],.087),('start',.82,.44,[67,72,76,74,72],.093),
    ('crit',.94,.51,[67,72,76,79,84,88],.06),('rare_5',1.15,.57,[72,76,79,84,83,79],.107),
    ('rare_6',1.8,.625,[67,72,76,79,84,88,86,84],.12),('victory',2,.62,[67,72,76,74,72,79,81,84],.14)]:
    begin(dur)
    sound(0,.3,147,.62,0,'puff',62)
    rub(0,dur*.45,1520,5340,.046,0,.13)
    chime(.018,notes,gap,dur*.56,.46)
    t = .018+gap*(len(notes)-1)
    for n in [48,55,64,72]: sound(t,dur-t,hz(n),.23,(n-60)*.024)
    if dur>1:
        chime(t+.076,[79,84,88],.076,.46,.151)
        rub(t,dur-t,1800,7040,.029,.24,.22)
    finish(key,p,.146)

for key,dur,p in [('charge',.41,.27),('stage_rise',.66,.31)]:
    begin(dur)
    rub(0,dur,400,3300,.135,0,.68)
    if key=='charge': sound(0,dur,261,.29,0,'puff',659)
    else: chime(.04,[60,67,72,76,79],.083,.287,.32)
    finish(key,p)
