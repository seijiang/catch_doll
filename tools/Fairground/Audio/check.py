"""只读校验母带、循环和常见并发；从任意目录运行。"""
from pathlib import Path
import wave
import numpy as np

root = Path(__file__).resolve().parents[3]
folder = root / 'Assets/Resources/FairgroundAudio'
keys = 'click hover button_back coin coin_tick count_tick drop grab collect upgrade crit victory charge stage_rise start release latch winch_start deny rare_5 rare_6 bgm_cozy bgm_gacha'.split()
keys += [f'{k}_{r}' for r in range(3,7) for k in ('burst','flip','flip_soft')]
rate = 44100
bank = {}
assert set(keys) == {p.stem for p in folder.glob('*.wav')}, '录音库不完整'
for key in keys:
    path = folder / (key + '.wav')
    with wave.open(str(path)) as f:
        assert (f.getframerate(), f.getnchannels(), f.getsampwidth()) == (rate, 2, 2)
        x = np.frombuffer(f.readframes(f.getnframes()), '<i2').reshape(-1, 2).astype('f') / 32768
    bank[key] = x
    peak = abs(x).max()
    rms = np.sqrt(np.mean(x**2))
    edge = abs(x[-1] - x[0]).max()
    print(f'{key:14} {len(x)/rate:.3f}s  峰值 {peak:.4f}  均方根 {20*np.log10(rms):.2f} dBFS  接缝 {edge:.5f}')
    assert 0.03 < peak <= 0.90 and rms > .003 and abs(x.mean()) < .001, key
    if key.startswith('bgm'):
        assert len(x) >= 30*rate and edge < .01
        assert np.min(np.mean(x[:len(x)//rate*rate].reshape(-1, rate, 2)**2, axis=(1,2))) > .0001
    else:
        assert abs(x[[0,-1]]).max() < .0001

def mix(name, score):
    bus = bank['bgm_gacha'][:rate*4].copy()*.40
    for start, key, volume in score:
        i = round(start*rate)
        bus[i:i+len(bank[key])] += bank[key]*volume
    peak = abs(bus).max()
    print(f'{name} 限幅前 {peak:.4f}，超过软膝样本 {np.mean(abs(bus)>.82):.4%}')
    assert peak < 1

mix('下爪', [(0,'drop',.84),(0,'winch_start',.84),(.38,'grab',.86)])
mix('十连', [(0,'burst_6',.93),(.92,'rare_6',.97)] + [(.2+i*.08,'flip_soft_'+str(3+i%4),.84) for i in range(10)])
mix('结算', [(0,'crit',.92),(0,'coin',.62),(.58,'coin',.62)] + [(i*.018,'count_tick',.5) for i in range(33)] + [(i*.075,'coin_tick',.55) for i in range(8)])
