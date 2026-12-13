# 读取固定种子模拟分布，不依赖第三方包。
import json,sys,statistics
from collections import defaultdict
for path in sys.argv[1:]:
    raw=open(path,'rb').read()
    rows=json.loads(raw.decode('utf-16' if raw[:2] in [b'\xff\xfe',b'\xfe\xff'] else 'utf-8-sig')); groups=defaultdict(list)
    for row in rows: groups[row['strategy'],row['profile'],row['batch']].append(row)
    print(path)
    for key,items in groups.items():
        wins=[r for r in items if r['goalMinutes']>=0]
        def pct(xs,p):
            xs=sorted(xs)
            return round(xs[round((len(xs)-1)*p)],2) if xs else None
        print(key, '达标',len(wins),'/',len(items),'分钟P10/50/90',[pct([r['goalMinutes'] for r in wins],p) for p in [.1,.5,.9]], '消耗P50/90/最大',[pct([r['caught'] for r in wins],p) for p in [.5,.9,1]],'净金中位',round(statistics.median(r['money'] for r in items)), '耗尽',sum(r['remaining']==0 for r in items),'两小时达标',sum(0<=r['goalMinutes']<=120 for r in items),'最大单件',max(r.get('bestPull',0) for r in items))
