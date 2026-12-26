// 直接运行生产 GameStore / CollectibleDatabase；随机源为可复现 System.Random，不等同 Unity 随机序列。
// 用法（在工程根目录或任意目录均可）：
//   dotnet run --project .tools/economy-tests                  # 加载 Assets/Resources/Catalog/catalog.json + 全量回归
//   dotnet run --project .tools/economy-tests -- export <path> # 从代码默认目录导出 catalog.json
//   dotnet run --project .tools/economy-tests -- economy       # 输出经济数值/形态/价格带 JSON（默认目录）
//   dotnet run --project .tools/economy-tests -- check-defaults# 校验 catalog.json 与代码默认目录逐字一致
//   dotnet run --project .tools/economy-tests -- proof-load    # 验证运行时优先采用 Resources 中的 catalog.json
//   dotnet run --project .tools/economy-tests -- proof-fallback# 验证重复 id 的 catalog.json 触发回退默认
//   dotnet run --project .tools/economy-tests -- proof-malformed# 验证坏 JSON 触发回退默认
//   dotnet run --project .tools/economy-tests -- sim <seeds> <stock> [batches]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CatchDoll.Data;
using UnityEngine;
using URandom=UnityEngine.Random;
class Program
{
    const string SaveKey="BigCatchDoll_UnitySave_v1";
    static int failures;
    static string projectRoot, catalogPath;
    static GameStore Fresh(int seed=1) { PlayerPrefs.Clear(); URandom.InitState(seed); return new GameStore(); }
    static List<StashedDoll> Dolls(int n,int tier=0)=>Enumerable.Range(0,n).Select(i=>new StashedDoll {tier=tier,name="测试娃娃"}).ToList();
    static void Test(string name,Action run)
    {
        try { run(); Console.WriteLine("通过 "+name); } catch(Exception e) { failures++;Console.WriteLine("失败 "+name+": "+e.Message); }
    }
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    static string FindRoot()
    {
        foreach (var start in new[]{ AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) && Directory.Exists(Path.Combine(dir.FullName, "ProjectSettings"))) return dir.FullName;
                dir = dir.Parent;
            }
        }
        throw new Exception("找不到工程根目录（需包含 Assets 与 ProjectSettings）");
    }
    static int Fail(string message) { Console.WriteLine("失败：" + message); return 1; }

    static void Regression()
    {
        Test("目录 48 件且完整校验通过",()=> {
            Check(CollectibleDatabase.AllItems.Count==48,"应恰好 48 件");
            string err=CollectibleDatabase.ValidateCatalog();
            Check(err=="","目录校验失败：\n"+err);
            var seen=new HashSet<string>();
            foreach(var it in CollectibleDatabase.AllItems)
            {
                Check(!string.IsNullOrWhiteSpace(it.id)&&seen.Add(it.id),it.id+" id 重复或为空");
                Check(!string.IsNullOrWhiteSpace(it.name)&&!string.IsNullOrWhiteSpace(it.category),it.id+" 缺少名称/类别");
                Check(!string.IsNullOrWhiteSpace(it.desc)&&it.desc.Trim().Length>=15&&it.desc.Trim().EndsWith("。"),it.id+" 描述应为 1–2 句完整中文");
                Check(!string.IsNullOrWhiteSpace(it.glyph),it.id+" 缺少 glyph");
                Check((int)it.rarity>=3&&(int)it.rarity<=6,it.id+" 星级越界");
                Check(it.basePrice>0,it.id+" 价格非正");
                Check(ReferenceEquals(CollectibleDatabase.GetById(it.id),it),it.id+" 索引不一致");
            }
            Check(CollectibleDatabase.Forms.Length==3,"应有 3 种形态");
            string[] names={"普通","优质","稀有"};
            for(int i=0;i<3;i++)
            {
                var f=CollectibleDatabase.Forms[i];
                Check(f.tier==i&&f.name==names[i]&&(int)f.minRarity==3+i,$"形态 {i} 定义错误");
                Check(!string.IsNullOrWhiteSpace(f.tag),$"形态 {i} 缺少 tag");
                Check(CollectibleDatabase.GetFormName(i)==f.name,$"GetFormName({i}) 不一致");
                Check(CollectibleDatabase.GetFormAccent(i).r==f.accent.r&&CollectibleDatabase.GetFormAccent(i).g==f.accent.g&&CollectibleDatabase.GetFormAccent(i).b==f.accent.b,$"GetFormAccent({i}) 不一致");
                Check((int)CollectibleDatabase.GetFormMinRarity(i)==3+i,$"GetFormMinRarity({i}) 不一致");
            }
            Check(CollectibleDatabase.GetFormName(-5)=="普通"&&CollectibleDatabase.GetFormName(99)=="稀有","形态越界应 clamp");
            Check(CollectibleDatabase.ToHex(CollectibleDatabase.Rarities[RarityTier.Rare3].primaryColor)=="#6FA8A0"&&
                  CollectibleDatabase.ToHex(CollectibleDatabase.Rarities[RarityTier.Epic4].primaryColor)=="#9A82B8"&&
                  CollectibleDatabase.ToHex(CollectibleDatabase.Rarities[RarityTier.Legend5].primaryColor)=="#D8B25C"&&
                  CollectibleDatabase.ToHex(CollectibleDatabase.Rarities[RarityTier.Mythic6].primaryColor)=="#C24C58","星级色未采用午夜玻璃珍品店色板");
            Check(CollectibleDatabase.GetById(null)==null && CollectibleDatabase.GetById("不存在")==null,"未知 id 应返回空");
        });
        Test("catalog.json 与代码默认目录一致且被运行时加载",()=> {
            Check(!string.IsNullOrEmpty(Resources.CatalogText),"回归应以 catalog.json 作为 Resources 输入");
            string exported=CollectibleDatabase.ExportCatalogJson();
            Check(Normalize(exported)==Normalize(Resources.CatalogText),"Assets/Resources/Catalog/catalog.json 与代码导出不一致");
            Check(CollectibleDatabase.ValidateCatalog()=="","catalog.json 校验失败");
        });
        Test("目录校验能发现重复 id/空描述/空 glyph/越界/价格带重叠/坏 JSON",()=> {
            string baseline=CollectibleDatabase.ExportCatalogJson();
            Check(CollectibleDatabase.ValidateCatalogJson(baseline)=="","基准 JSON 应通过校验");
            Check(CollectibleDatabase.ValidateCatalogJson(baseline.Replace("\"id\": \"i302\"","\"id\": \"i301\"")).Contains("重复 id：i301"),"未发现重复 id");
            string noDesc=new Regex("\"desc\": \"[^\"]*\"").Replace(baseline,"\"desc\": \"\"",1);
            Check(CollectibleDatabase.ValidateCatalogJson(noDesc).Contains("缺少描述 desc"),"未发现空描述");
            Check(CollectibleDatabase.ValidateCatalogJson(baseline.Replace("\"glyph\": \"cassette\"","\"glyph\": \"\"")).Contains("缺少 glyph"),"未发现缺字");
            Check(CollectibleDatabase.ValidateCatalogJson(baseline.Replace("\"rarity\": 3","\"rarity\": 7")).Contains("星级 7 越界"),"未发现星级越界");
            Check(CollectibleDatabase.ValidateCatalogJson(baseline.Replace("\"basePrice\": 4660","\"basePrice\": 25250")).Contains("价格带重叠"),"未发现价格带重叠");
            Check(CollectibleDatabase.ValidateCatalogJson(baseline.Replace("\"accent\": \"#6FA8A0\"","\"accent\": \"不是颜色\"")).Contains("无法解析"),"未发现非法颜色");
            Check(CollectibleDatabase.ValidateCatalogJson("{}").Length>0,"缺少 items 应报错");
            Check(CollectibleDatabase.ValidateCatalogJson("{bad json").Contains("解析失败"),"坏 JSON 应报错");
        });
        Test("固定价值严格星级价格带不重叠且任意售价倍率不越档",()=> {
            long[] lo=new long[7],hi=new long[7];
            long[] expectLo={0,0,0,4660,25250,141423,1049348};
            long[] expectHi={0,0,0,10204,51738,290803,2419948};
            for(int r=3;r<=6;r++)
            {
                CollectibleDatabase.GetPriceBand((RarityTier)r,out lo[r],out hi[r]);
                Check(lo[r]>0 && hi[r]>=lo[r],$"{r}★ 固定价值区间无效");
                Check(lo[r]==expectLo[r]&&hi[r]==expectHi[r],$"{r}★ 固定价值区间应为 [{expectLo[r]},{expectHi[r]}]，实际 [{lo[r]},{hi[r]}]");
                if(r<6) { CollectibleDatabase.GetPriceBand((RarityTier)(r+1),out long nlo,out _); Check(hi[r]<nlo,$"{r}★ 上限 {hi[r]} 应严格小于 {r+1}★ 下限 {nlo}"); }
            }
            double[] mults={0.01,0.5,1.0,1.26,2.0,4.9,100.0};
            foreach(double vm in mults)
                for(int r=3;r<6;r++)
                {
                    long a=(long)Math.Round(hi[r]*vm), b=(long)Math.Round(lo[r+1]*vm);
                    Check(a<b,$"valueMult={vm} 时 {r}★ 最高价 {a} 应小于 {r+1}★ 最低价 {b}");
                }
            // 固定价值语义：每个物品的旧签名 ComputeBandPrice 不再受成色/抖动影响；面价 = round(basePrice × valueMult)。
            Check(CollectibleDatabase.NeutralCondition!=null&&CollectibleDatabase.NeutralCondition.id=="fixed"&&CollectibleDatabase.NeutralCondition.label=="","成色应为中性占位（id=fixed、label 为空）");
            foreach(var it in CollectibleDatabase.AllItems)
                foreach(float j in new[]{0.92f,1.12f})
                    foreach(float vm in new[]{1f,1.26f,4.9f})
                    {
                        long expected=(long)Math.Round(it.basePrice*(double)vm);
                        double p=CollectibleDatabase.ComputeBandPrice(it,CollectibleDatabase.NeutralCondition,j,vm);
                        long roundedP=(long)Math.Round(p);
                        Check(roundedP==expected,$"{it.id} 固定价错误：{p} 应为 {expected}");
                        long loP=(long)Math.Round(lo[(int)it.rarity]*(double)vm), hiP=(long)Math.Round(hi[(int)it.rarity]*(double)vm);
                        Check(roundedP>=loP&&roundedP<=hiP,$"{it.id} 价格 {roundedP} 越出 {it.rarity} 区间 [{loP},{hiP}]");
                        Check((long)Math.Round(CollectibleDatabase.ComputeFixedPrice(it,vm))==expected,$"{it.id} ComputeFixedPrice 不一致");
                    }
        });
        Test("同物品固定价值：重复 RollItem 价格恒定（含 valueMult、形态、批次）",()=> {
            float[] mults={1f,1.26f,2.5f,4.9f};
            for(int i=0;i<60;i++)
            {
                int tier=i%3;
                URandom.InitState(700+i);
                var a=CollectibleDatabase.RollItem(0f,1f,null,tier);
                URandom.InitState(700+i);
                var b=CollectibleDatabase.RollItem(0f,1f,null,tier);
                Check(a.item.id==b.item.id&&a.baseRolledPrice==b.baseRolledPrice,"同种子重抽应完全一致");
                Check(a.condition==CollectibleDatabase.NeutralCondition&&a.critBonus==0,"RollItem 应返回中性成色占位且不预先加价");
                Check(a.finalPrice==(long)Math.Round(a.item.basePrice*(double)1f),$"{a.item.id} 面价应等于固定价值");
            }
            var seen=new Dictionary<string,HashSet<long>>();
            var condIds=new HashSet<string>();
            foreach(float vm in mults)
            {
                URandom.InitState(1000+(int)(vm*100));
                for(int i=0;i<60*400;i++)
                {
                    int tier=i%3;
                    var p=CollectibleDatabase.RollItem(0f,vm,null,tier);
                    long expected=(long)Math.Round(p.item.basePrice*(double)vm);
                    Check(p.finalPrice==expected&&p.baseRolledPrice==expected,$"{p.item.id} vm={vm} 抽卡价 {p.finalPrice} 应为固定 {expected}");
                    Check(p.critBonus==0,"RollItem 不应产生加价");
                    Check(p.condition!=null&&p.condition.id=="fixed"&&p.condition.label=="","成色应为中性占位且不随抽卡变化");
                    Check((int)p.rarity>=3+tier,$"tier {tier} 抽到低于下限的 {p.rarity}");
                    condIds.Add(p.condition.id);
                    string key=p.item.id+"@"+vm;
                    if(!seen.TryGetValue(key,out var set)){set=new HashSet<long>();seen[key]=set;}
                    set.Add(p.finalPrice);
                }
            }
            Check(condIds.Count==1&&condIds.Contains("fixed"),"成色随机已移除，应只有中性占位一种 id");
            Check(seen.Count==CollectibleDatabase.AllItems.Count*mults.Length,$"固定价值样本应覆盖全部 48 件 × 4 个倍率，实际 {seen.Count} 组");
            foreach(var kv in seen)Check(kv.Value.Count==1,$"{kv.Key} 出现多个价格：{string.Join(",",kv.Value)}");
            // 直接验证：同一物品在所有倍率下只对应唯一固定面价。
            foreach(var it in CollectibleDatabase.AllItems)
                foreach(float vm in mults)
                {
                    long expected=(long)Math.Round(it.basePrice*(double)vm);
                    string key=it.id+"@"+vm;
                    Check(seen.ContainsKey(key)&&seen[key].Contains(expected),$"{it.id}@{vm} 未观测到固定价 {expected}");
                }
        });
        Test("抽卡定价落在本档且同倍率下高星必高于低星",()=> {
            long[] minSeen=new long[7],maxSeen=new long[7];
            for(int r=3;r<=6;r++){minSeen[r]=long.MaxValue;maxSeen[r]=long.MinValue;}
            URandom.InitState(20261216);
            for(int tier=0;tier<3;tier++)
            {
                int floor=3+tier;
                for(int i=0;i<4000;i++)
                {
                    var p=CollectibleDatabase.RollItem(0f,1f,null,tier);
                    Check((int)p.rarity>=floor,$"tier {tier} 抽到低于下限的 {p.rarity}");
                    CollectibleDatabase.GetPriceBand(p.rarity,out long lo,out long hi);
                    Check(p.finalPrice>=lo&&p.finalPrice<=hi,$"抽卡价 {p.finalPrice} 越出 {p.rarity} 价格带 [{lo},{hi}]");
                    Check(p.finalPrice==p.baseRolledPrice&&p.critBonus==0,"RollItem 面价与加价字段错误");
                    minSeen[(int)p.rarity]=Math.Min(minSeen[(int)p.rarity],p.finalPrice);
                    maxSeen[(int)p.rarity]=Math.Max(maxSeen[(int)p.rarity],p.finalPrice);
                }
            }
            for(int r=3;r<6;r++)
            {
                Check(minSeen[r]!=long.MaxValue&&maxSeen[r+1]!=long.MinValue,$"{r}★ 或 {r+1}★ 没有抽到样本");
                Check(maxSeen[r]<minSeen[r+1],$"实测 {r}★ 最高 {maxSeen[r]} 应小于 {r+1}★ 最低 {minSeen[r+1]}");
            }
            // valueMult 在价格带之后整体相乘：同倍率下仍保持严格分档。
            URandom.InitState(5);
            long max3=0,min4=long.MaxValue,max5=0,min6=long.MaxValue;
            for(int i=0;i<1500;i++)
            {
                var p=CollectibleDatabase.RollItem(0f,4.9f,null,0);
                if(p.rarity==RarityTier.Rare3)max3=Math.Max(max3,p.finalPrice);
                if(p.rarity==RarityTier.Epic4)min4=Math.Min(min4,p.finalPrice);
                if(p.rarity==RarityTier.Legend5)max5=Math.Max(max5,p.finalPrice);
                if(p.rarity==RarityTier.Mythic6)min6=Math.Min(min6,p.finalPrice);
            }
            Check(max3<min4&&max5<min6,$"4.9 倍率下分档被破坏：3★max={max3},4★min={min4},5★max={max5},6★min={min6}");
        });
        Test("形态只决定星级下限，不改变固定价值/权重/成色占位",()=> {
            for(int seed=1;seed<=60;seed++)
            {
                URandom.InitState(seed); var a=CollectibleDatabase.RollItem(1.3f,1.5f,RarityTier.Legend5,0);
                URandom.InitState(seed); var b=CollectibleDatabase.RollItem(1.3f,1.5f,RarityTier.Legend5,2);
                Check(a.rarity==b.rarity&&a.item.id==b.item.id&&a.condition.id==b.condition.id&&a.baseRolledPrice==b.baseRolledPrice,$"seed {seed} 形态改变了价格/成色/物品");
                Check(a.baseRolledPrice==(long)Math.Round(a.item.basePrice*1.5),$"seed {seed} 形态影响了固定价值倍率结果");
                Check(a.condition==CollectibleDatabase.NeutralCondition&&b.condition==CollectibleDatabase.NeutralCondition,"RollItem 成色应恒为中性占位");
                Check(a.dollTier==0&&b.dollTier==2,"dollTier 未保留");
                URandom.InitState(seed); var c=CollectibleDatabase.RollItem(0.7f,1.2f,RarityTier.Epic4,0);
                URandom.InitState(seed); var d=CollectibleDatabase.RollItem(0.7f,1.2f,RarityTier.Epic4,1);
                Check(c.rarity==d.rarity&&c.item.id==d.item.id&&c.baseRolledPrice==d.baseRolledPrice,$"seed {seed} 优质形态改变了价格/物品");
            }
            URandom.InitState(11);
            for(int i=0;i<600;i++)
            {
                var r0=CollectibleDatabase.RollItem(0f,1f,null,0); Check((int)r0.rarity>=3,"普通形态星级低于 3");
                var r1=CollectibleDatabase.RollItem(0f,1f,null,1); Check((int)r1.rarity>=4,"优质形态星级低于 4");
                var r2=CollectibleDatabase.RollItem(0f,1f,null,2); Check((int)r2.rarity>=5,"稀有形态星级低于 5");
            }
        });
        Test("期望全抓完与全升级成本满足 1.15 余量（固定价值口径独立复核）",()=> {
            string err=GameStore.ValidateEconomy();
            Check(err=="",err);
            long efc=CollectibleDatabase.ExpectedFullClearBase();
            double exact=CollectibleDatabase.ExpectedFullClearValue();
            long cost=GameStore.TotalUpgradeCost();
            Check(cost==39504887L,"升级总成本固定值应为 39,504,887，实际 "+cost);
            Check(efc==161157343L,"ExpectedFullClearBase（同星价格加权 0.5）应为 161,157,343，实际 "+efc);
            Check(efc==(long)Math.Round(exact),"ExpectedFullClearBase 取整不一致");
            Check(efc>=1.15*(CollectibleDatabase.GoalMoney+cost)-1e-6,$"余量不足：{efc} < 1.15×({CollectibleDatabase.GoalMoney}+{cost})");
            Check(Math.Abs(GameStore.FullClearCoverageRatio()-1.15521)<0.00001,$"覆盖比值应约 1.15521，实际 {GameStore.FullClearCoverageRatio():F6}");
            Check(Math.Abs(GameStore.FullClearCoverageRatio()-exact/(CollectibleDatabase.GoalMoney+cost))<1e-12,"覆盖比值计算不一致");
            // 用公开数据独立重算固定价值期望，不复用 Expected* 方法：EFC = 1800 × Σ(形态占比 × 形态内星级权重池的固定价值均值)。
            double perDoll=0,formWeights=0;
            for(int f=0;f<CollectibleDatabase.Forms.Length;f++)
            {
                int floor=(int)CollectibleDatabase.Forms[f].minRarity; double fw=CollectibleDatabase.FormSpawnWeights[f];
                double num=0,den=0;
                for(int r=3;r<=6;r++)
                {
                    if(r<floor)continue;
                    double w=CollectibleDatabase.Rarities[(RarityTier)r].baseWeight;
                    var list=CollectibleDatabase.AllItems.Where(it=>(int)it.rarity==r).ToList();
                    var cfg=CollectibleDatabase.Rarities[(RarityTier)r];
                    double maxPrice=list.Max(it=>it.basePrice);
                    double weightSum=list.Sum(it=>Math.Pow(maxPrice/(double)it.basePrice,cfg.priceWeightExponent));
                    double avg=list.Sum(it=>it.basePrice*Math.Pow(maxPrice/(double)it.basePrice,cfg.priceWeightExponent))/weightSum;
                    num+=w*avg;den+=w;
                }
                perDoll+=fw*(num/den);formWeights+=fw;
            }
            double refValue=perDoll/formWeights*CollectibleDatabase.InitialDollCount;
            Check(Math.Abs(refValue-exact)<1e-6,$"EFC 与独立重算差异过大：{exact:F4} vs {refValue:F4}");
            // 每星固定价值均值（供报告与回归固定）。
            double[] meanExpect={0,0,0,7034.728431953589,37064.5290796967,208296.41777415492,1629181.6095577625};
            for(int r=3;r<=6;r++)
                Check(Math.Abs(CollectibleDatabase.ExpectedBasePriceForRarity((RarityTier)r)-meanExpect[r])<0.0001,$"{r}★ 固定价值均值应为 {meanExpect[r]}");
            Console.WriteLine($"经济数值：ExpectedFullClearBase={efc:N0}（精确 {exact:F2}）｜全升级成本={cost:N0}｜1亿+成本={CollectibleDatabase.GoalMoney+cost:N0}｜1.15×={1.15*(CollectibleDatabase.GoalMoney+cost):N2}｜比值={GameStore.FullClearCoverageRatio():F4}");
            Console.WriteLine($"固定价值区间：3★[{4660:N0},{10204:N0}] 4★[{25250:N0},{51738:N0}] 5★[{141423:N0},{290803:N0}] 6★[{1049348:N0},{2419948:N0}]；形态单件期望 普通={CollectibleDatabase.ExpectedBasePriceForForm(0):F2} 优质={CollectibleDatabase.ExpectedBasePriceForForm(1):F2} 稀有={CollectibleDatabase.ExpectedBasePriceForForm(2):F2}");
        });
        Test("暴击改为整批加价：面价不变、earned 含加价、bestPrice 记面价",()=> {
            var s=Fresh(44);s.State.money=100000000;for(int i=0;i<6;i++)Check(s.TryBuyUpgrade("critSell"),"购买竞价等级失败");
            s.AddCaughtDolls(Dolls(100));long beforeMoney=s.State.money;
            var p=s.ExecuteGachaPull(100);
            Check(p.critApplied,"样本应触发加价");
            Check(p.results.Any(r=>r.isCrit)&&!p.results.All(r=>r.isCrit),"样本应同时包含触发与未触发");
            long sumFace=0,sumBonus=0;
            foreach(var r in p.results)
            {
                Check(r.finalPrice==r.baseRolledPrice,"暴击不得改变卡片面价");
                Check(r.finalPrice==(long)Math.Round(r.item.basePrice*1f),"面价应等于物品固定价值");
                Check(r.condition!=null&&r.condition.id=="fixed"&&r.condition.label=="","结算结果成色应为中性占位");
                Check(r.critBonus==(r.isCrit?r.finalPrice:0L),"critBonus 应等于面价或 0");
                CollectibleDatabase.GetPriceBand(r.rarity,out long lo,out long hi);
                Check(r.finalPrice>=lo&&r.finalPrice<=hi,"面价越出固定价值区间");
                sumFace+=r.finalPrice;sumBonus+=r.critBonus;
            }
            foreach(var grp in p.results.GroupBy(r=>r.item.id))
                Check(grp.Select(r=>r.finalPrice).Distinct().Count()==1,$"{grp.Key} 同批多次出现时面价不一致");
            Check(sumBonus>0,"样本未产生加价金额");
            Check(p.totalEarned==sumFace+sumBonus,"totalEarned 应等于面价合计+加价合计");
            Check(p.totalEarned>sumFace,"整批加价未计入总额");
            Check(s.State.money-beforeMoney==p.totalEarned,"资金增加额应等于 earned");
            Check(s.State.totalEarned==p.totalEarned,"totalEarned 统计应含加价");
            Check(s.State.bestPullPrice==p.results.Max(r=>r.finalPrice),"bestPullPrice 应为面价最大值（不含加价）");
            foreach(var grp in p.results.GroupBy(r=>r.item.id))
            {
                var rec=s.GetCollectionRecord(grp.Key);
                Check(rec!=null&&rec.bestPrice==grp.Max(r=>r.finalPrice),"图鉴 bestPrice 应为面价");
            }
            var s2=Fresh(7);s2.AddCaughtDolls(Dolls(10));var p2=s2.ExecuteGachaPull(10);
            Check(!p2.critApplied&&p2.results.All(r=>r.critBonus==0&&r.finalPrice==r.baseRolledPrice)&&p2.totalEarned==p2.results.Sum(r=>r.finalPrice),"无竞价等级不应产生加价");
        });
        Test("同星价格权重指数：0=等概率，0.5=越贵期望越低（3★）",()=> {
            var cfg=CollectibleDatabase.Rarities[RarityTier.Rare3];
            float old=cfg.priceWeightExponent;
            try {
                cfg.priceWeightExponent=0f;
                Check(Math.Abs(CollectibleDatabase.ExpectedBasePriceForRarity(RarityTier.Rare3)-7252.333333333333)<1e-6,"指数 0 应恢复算术平均（等概率）");
                cfg.priceWeightExponent=0.5f;
                Check(Math.Abs(CollectibleDatabase.ExpectedBasePriceForRarity(RarityTier.Rare3)-7034.728431953589)<1e-6,"指数 0.5 应为价格加权期望 7034.73");
                Check(CollectibleDatabase.ExpectedBasePriceForRarity(RarityTier.Rare3)<7252.333333333333,"加权期望应低于等概率平均");
            } finally { cfg.priceWeightExponent=old; }
        });
        Test("负数拆娃请求为空且不改库存",()=> { var s=Fresh();s.AddCaughtDolls(Dolls(2)); Check(s.ConsumeDolls(-1).Count==0 && s.State.dollStash.Count==2,"负数请求应安全忽略"); });
        Test("空抽不通知不暴击",()=> { var s=Fresh();int events=0;s.OnStateChanged+=()=>events++; var p=s.ExecuteGachaPull(10);Check(events==0 && !p.critApplied && p.totalEarned==0,"空抽不应发生结算/通知"); });
        Test("一批抽卡只产生一次完整落盘通知",()=> { var s=Fresh();s.AddCaughtDolls(Dolls(10));int events=0;bool partial=false;s.OnStateChanged+=()=> {events++;if(s.State.totalOpened!=10)partial=true;};var p=s.ExecuteGachaPull(10);Check(events==1&&!partial&&s.State.totalEarned==p.totalEarned,"库存/收益/保底应原子结算"); });
        Test("一张狂热券仅影响一抽而非整批",()=> { var s=Fresh(41);s.AddCaughtDolls(Dolls(30));s.State.feverCharges=1;var batch=s.ExecuteGachaPull(30);s=Fresh(41);s.AddCaughtDolls(Dolls(30));s.State.feverCharges=1;var split=new List<PullResult>();for(int i=0;i<30;i++)split.AddRange(s.ExecuteGachaPull(1).results);Check(batch.results.Select(x=>x.baseRolledPrice).SequenceEqual(split.Select(x=>x.baseRolledPrice)),"同种子零暴击单/批抽必须一致"); });
        Test("十抽与神话保底边界",()=> {var s=Fresh();s.AddCaughtDolls(Dolls(2));s.State.pity5Counter=9;var a=s.ExecuteGachaPull(1).results[0];Check(a.rarity>=RarityTier.Legend5,"第10抽必须金或红");s.State.pity6Counter=44;var b=s.ExecuteGachaPull(1).results[0];Check(b.rarity==RarityTier.Mythic6 && s.State.pity6Counter==0 && s.State.pity5Counter==0,"第45抽神话并重置两种保底");});
        Test("任意批次划分的保底与随机结果一致",()=> {var s=Fresh(99);s.AddCaughtDolls(Dolls(100));var a=s.ExecuteGachaPull(100).results; s=Fresh(99);s.AddCaughtDolls(Dolls(100));var b=new List<PullResult>();foreach(int n in new[]{7,10,3,40,40})b.AddRange(s.ExecuteGachaPull(n).results);Check(a.Select(x=>x.baseRolledPrice).SequenceEqual(b.Select(x=>x.baseRolledPrice)),"不能给任意十连尾部额外保底或消耗不同的零概率暴击随机数");});
        Test("畸形空列表与越界存档可修复并保存",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"{\"money\":-9,\"totalOpened\":-1,\"pity5Counter\":99,\"pity6Counter\":-1,\"dollStash\":null,\"collection\":[null],\"upgrades\":[null,{\"id\":\"clawGrip\",\"level\":999}]}");var s=new GameStore();s.Save();Check(s.State.money==0 && s.State.totalOpened==0 && s.State.pity5Counter==9 && s.State.pity6Counter==0 && s.GetUpgradeLevel("clawGrip")==12,"损坏存档未正确归一化");});
        Test("坏JSON回退新档且初始不极贫",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"坏JSON");var s=new GameStore();Check(s.State.money>=30000 && s.State.money<1000000,"初始预算应足以进行几次升级但不能接近目标");});
        Test("未知收藏和负升级不能进入有效映射",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"{\"upgrades\":[{\"id\":\"valueMult\",\"level\":-2}],\"collection\":[{\"itemId\":\"not_real\",\"count\":3},{\"itemId\":\"i301\",\"count\":-3}]}");var s=new GameStore();Check(s.GetUpgradeLevel("valueMult")==0 && s.UnlockedCollectionCount==0,"无效图鉴/等级被信任");});
        Test("同个娃娃引用只入库一次且忽略空项",()=> {var s=Fresh();var d=Dolls(1)[0];s.AddCaughtDolls(new List<StashedDoll>{d,d,null});s.AddCaughtDolls(new List<StashedDoll>{d});Check(s.State.totalCaught==1&&s.State.dollStash.Count==1,"重复出口结算/空娃娃未拦截");});
        Test("存档往返保留结算且没有重复出售",()=> {var s=Fresh();s.AddCaughtDolls(Dolls(10));var p=s.ExecuteGachaPull(10);long money=s.State.money;var loaded=new GameStore();Check(loaded.State.money==money && loaded.State.totalOpened==10 && loaded.ExecuteGachaPull(10).results.Count==0,"重读存档可重复卖出");});
        Test("零资金不能标记通关",()=>{var s=Fresh();s.State.money=0;s.MarkEscaped();Check(!s.State.escaped,"通关必须检查净资金而非累计收益");});
        Test("负数/非有限游戏时间不污染存档",()=>{var s=Fresh();s.AddPlayTime(-2);s.AddPlayTime(float.NaN);Check(s.State.playTimeSeconds==0,"非法dt污染计时");});
        Test("所有最高神话单件面价也不足直接通关",()=>{
            CollectibleDatabase.GetPriceBand(RarityTier.Mythic6,out long lo,out long hi);
            Check(lo==1049348&&hi==2419948,$"6★ 固定价值区间应为 [1,049,348,2,419,948]，实际 [{lo},{hi}]");
            double maxFace=hi*(1f+15*0.26f);
            Check(maxFace<CollectibleDatabase.GoalMoney,$"最高神话面价 {maxFace} 不应直接达标");
            Check(hi*1.5*(1f+15*0.26f)<CollectibleDatabase.GoalMoney,"单件神话在高倍率下仍不应直接通关");
        });
        Test("隔离构造不读取也不写正式存档",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"正式玩家数据");var ctor=typeof(GameStore).GetConstructor(new[]{typeof(string),typeof(bool)});Check(ctor!=null,"缺少隔离构造接口");var s=(GameStore)ctor.Invoke(new object[]{"economy.isolated",false});s.AddCaughtDolls(Dolls(2));s.ExecuteGachaPull(2);s.ResetSave();Check(PlayerPrefs.GetString(SaveKey)=="正式玩家数据" && !PlayerPrefs.HasKey("economy.isolated") && PlayerPrefs.Saves==0,"隔离运行触碰PlayerPrefs");});
        Test("稳定凭据跨重载只结算一次",()=> {var s=Fresh();var field=typeof(StashedDoll).GetField("collectionId");Check(field!=null,"缺少稳定凭据接口");var d=Dolls(1)[0];field.SetValue(d,"room1:3");s.AddCaughtDolls(new List<StashedDoll>{d});s.ExecuteGachaPull(1);s=new GameStore();var another=Dolls(1)[0];field.SetValue(another,"room1:3");s.AddCaughtDolls(new List<StashedDoll>{another});Check(s.State.dollStash.Count==0 && s.State.totalCaught==1,"跨重载重入重复领娃娃");});
        Test("损坏暂存仓的重复凭据不重复出售",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"{\"dollStash\":[{\"tier\":0,\"collectionId\":\"room:1\"},{\"tier\":0,\"collectionId\":\"room:1\"}]}");var s=new GameStore();Check(s.ExecuteGachaPull(10).results.Count==1,"损坏JSON复制库存凭据");});
        Test("无效抽卡参数不产生负售价",()=> {var r=CollectibleDatabase.RollItem(float.NaN,float.PositiveInfinity,null,99);Check(r.finalPrice>0 && r.finalPrice<CollectibleDatabase.GoalMoney,"非有限参数产生非法价格");Check(CollectibleDatabase.GetById(null)==null,"空ID应返回空");});
        Test("极端计数与资金不会溢出",()=> {var s=Fresh();s.State.money=long.MaxValue;s.State.totalEarned=long.MaxValue;s.State.countR6=int.MaxValue;s.State.pity6Counter=44;s.AddCaughtDolls(Dolls(1));s.ExecuteGachaPull(1);Check(s.State.money==long.MaxValue && s.State.countR6==int.MaxValue,"计数或资金溢出");});
        Test("狂热券晚期价格不会吞掉整批基础收益",()=>{var c=GameStore.ConsumableDefs[0];Check(c.GetCost(100000000)<=500000,"十五抽券后期价格超过可持续收益预算");});
        Test("点金购买先持久化待执行凭据",()=>{var s=Fresh();s.State.money=100000;s.TryBuyConsumable("gold_bless");var loaded=new GameStore();var field=typeof(SaveData).GetField("pendingBlessings");Check(field!=null && (int)field.GetValue(loaded.State)==24,"已扣钱的点金在世界执行前退出会丢失");});
        Test("点金结果可随主存档往返",()=>{PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"{\"worldBlessings\":[{\"worldId\":5,\"tier\":2}],\"pendingBlessings\":0}");var s=new GameStore();s.Save();Check(PlayerPrefs.GetString(SaveKey).Contains("\"worldId\":5"),"点金世界结果未进入主存档");});
        Test("强化参数与真实机械域一致且爪瓣按等级 3/6（9瓣已因不稳定弃用）",()=>{
            var s=Fresh();s.State.money=100000000000;
            Check(s.GetComputedStats().fingerCount==3,"初始应为 3 瓣");
            int[] expected={3,3,3,3,6,6,6,6,6,6,6,6,6};
            for(int lv=0;lv<=12;lv++)Check(GameStore.GetFingerCount(lv)==expected[lv],$"GetFingerCount({lv}) 应为 {expected[lv]}");
            for(int i=0;i<12;i++)
            {
                Check(s.TryBuyUpgrade("clawSize"),"购买爪径失败");
                int lv=i+1;
                Check(s.GetComputedStats().fingerCount==expected[lv],$"Lv{lv} 爪瓣数应为 {expected[lv]}");
            }
            for(int i=0;i<12;i++)s.TryBuyUpgrade("clawGrip");
            for(int i=0;i<8;i++)s.TryBuyUpgrade("clawSpeed");
            for(int i=0;i<15;i++)s.TryBuyUpgrade("valueMult");
            for(int i=0;i<10;i++)s.TryBuyUpgrade("critSell");
            for(int i=0;i<12;i++)s.TryBuyUpgrade("luck");
            var p=s.GetComputedStats();
            Check(p.clawScale<=1.61f&&p.gripStrength<=1.97f&&p.speedMult<=1.73f,"商店售卖被机械端静默截断的无效升级");
            Check(p.fingerCount==6&&p.clawScale>=1.59f&&p.gripStrength>=1.95f&&p.critChance>=0.349f&&p.valueMult>=4.89f,"满级统计应达上限域");
            long spent=100000000000-s.State.money;
            Check(spent==GameStore.TotalUpgradeCost(),$"买满全部升级实际花费 {spent} 应等于 TotalUpgradeCost {GameStore.TotalUpgradeCost()}");
        });
        Test("竞价加价逐件独立而非整批同涨且文案已改整批加价",()=>{
            var critDef=GameStore.UpgradeDefs.First(d=>d.id=="critSell");
            Check(critDef.name.Contains("加价")&&critDef.desc.Contains("整批加价")&&!critDef.desc.Contains("翻倍"),"竞价升级文案未改为整批加价");
            Check(!critDef.effectText(5).Contains("2×")&&critDef.effectText(5).Contains("整批加价"),"竞价效果文案仍为单件翻倍");
            Check(critDef.effectText(5)==critDef.nextEffectText(4),"效果文案前后级不一致");
            var s=Fresh(44);s.State.money=100000000;for(int i=0;i<6;i++)s.TryBuyUpgrade("critSell");s.AddCaughtDolls(Dolls(100));var p=s.ExecuteGachaPull(100);Check(p.results.Any(r=>r.isCrit)&&!p.results.All(r=>r.isCrit),"一百件共用一个暴击硬币，违背逐件说明");
        });
        Test("带竞价等级的单抽和百连随机序列一致",()=>{var s=Fresh(87);s.State.money=100000000;for(int i=0;i<6;i++)s.TryBuyUpgrade("critSell");s.AddCaughtDolls(Dolls(100));var a=s.ExecuteGachaPull(100).results;s=Fresh(87);s.State.money=100000000;for(int i=0;i<6;i++)s.TryBuyUpgrade("critSell");s.AddCaughtDolls(Dolls(100));var b=new List<PullResult>();for(int i=0;i<100;i++)b.AddRange(s.ExecuteGachaPull(1).results);Check(a.Select(r=>(r.baseRolledPrice,r.isCrit,r.critBonus)).SequenceEqual(b.Select(r=>(r.baseRolledPrice,r.isCrit,r.critBonus))),"开卡批量改变相同随机序列的基础定价/竞价结果");});
        Environment.ExitCode=failures==0?0:1;
    }
    static string Normalize(string text) => text==null?"":text.Replace("\r\n","\n").Replace("\r","\n").TrimEnd();
    static void Buy(GameStore s,string strategy)
    {
        if(strategy=="不购买")return;
        // 简单且公开的策略：成长阶段使用45%现金预算，达到等级目标后停止花钱。
        var caps = strategy=="拍卖优先" ? new[]{3,12,3,7,3,5}:strategy=="谨慎升级"?new[]{6,9,6,4,4,3}:new[]{6,11,6,6,5,5};
        var order = strategy=="拍卖优先" ? new[]{1,3,5,0,2,4}:new[]{0,2,1,4,3,5};
        long budget=(long)(s.State.money*(strategy=="谨慎升级"?.20:.45));
        foreach(int idx in order)
        {
            var d=GameStore.UpgradeDefs[idx];int lv=s.GetUpgradeLevel(d.id);
            if(lv>=caps[idx])continue;
            long cost=d.GetCost(lv);
            if(cost<=budget && s.TryBuyUpgrade(d.id))budget-=cost;
        }
        if(strategy=="狂热消费" && s.State.feverCharges==0)
        {
            var charm=GameStore.ConsumableDefs[0];
            if(charm.GetCost(s.State.totalEarned)<=s.State.money*.20)s.TryBuyConsumable("fever_charm");
        }
    }
    static object RunOne(int seed,string strategy,int profile,int stock,int batch)
    {
        var s=Fresh(seed);var physical=new System.Random(seed+100000);int caught=0,cycles=0;double secs=0;long spent=0;
        // 预先生成有限总体，固定85%普通/12%优质/3%稀有并洗牌；抓走后不回填、不优先挑稀有娃。
        var room=new int[stock];int red=stock*3/100,gold=stock*12/100;
        for(int i=0;i<stock;i++)room[i]=i<red?2:i<red+gold?1:0;
        var layout=new System.Random(seed+200000);
        for(int i=stock-1;i>0;i--){int j=layout.Next(i+1);(room[i],room[j])=(room[j],room[i]);}
        double firstGoal=-1;int atGoal=0;long atTwoHours=0;
        while(secs<24*3600 && caught<stock && firstGoal<0)
        {
            long before=s.State.money;Buy(s,strategy);spent+=before-s.State.money;
            // 有界经验模型，不再凭空假定升级后平均抓4只、最多7只。
            // 中级仍是保守插值假设；本文件模拟不能替代真实PhysX端到端验收。
            int size=s.GetUpgradeLevel("clawSize");int stage=size<=2?0:size<=7?1:2;
            double success=stage==0?.85:stage==1?.60:7.0/12;
            success=Math.Min(.97,success*(profile==0?.8:profile==2?1.12:1));
            int count=physical.NextDouble()<success?1:0;
            if(count>0&&stage==2&&physical.NextDouble()<2.0/7)count=2;
            double cycle=stage==0?18.2:stage==1?16.5:15.86;
            // 移动瞄准+开卡购买操作，不以纯机械下探/返回时间冒充完整游玩时间。
            secs+=cycle+(profile==0?20:profile==1?13:8);cycles++;
            count=Math.Min(count,stock-caught);
            var dolls=new List<StashedDoll>();for(int i=0;i<count;i++)dolls.Add(new StashedDoll{tier=room[caught+i],name="模拟"});
            caught+=count;
            s.AddCaughtDolls(dolls);
            while(s.State.dollStash.Count>=batch) s.ExecuteGachaPull(batch);
            if(secs>=7200 && atTwoHours==0)atTwoHours=s.State.money;
            if(s.State.money>=CollectibleDatabase.GoalMoney){firstGoal=secs/60;atGoal=caught;}
        }
        // 剩余不足批次时仍允许开完，房内耗尽不意味着仓库被遗忘。
        if(firstGoal<0 && s.State.dollStash.Count>0){s.ExecuteGachaPull(s.State.dollStash.Count);if(s.State.money>=CollectibleDatabase.GoalMoney){firstGoal=secs/60;atGoal=caught;}}
        return new {seed,strategy,profile,stock,batch,goalMinutes=firstGoal,caught,atGoal,cycles,money=s.State.money,earned=s.State.totalEarned,spent,remaining=stock-caught,atTwoHours,bestPull=s.State.bestPullPrice};
    }
    static void Sim(string[] args)
    {
        JsonUtility.SuppressSerialization=true; // 只跳过模拟时无重读需求的 JSON 编码；回归测试仍真实往返。
        int n=args.Length>1?int.Parse(args[1]):200;int stock=args.Length>2?int.Parse(args[2]):1800;
        var rows=new List<object>();foreach(string strategy in new[]{"均衡升级","拍卖优先","谨慎升级","狂热消费","不购买"})foreach(int profile in new[]{0,1,2})for(int seed=1;seed<=n;seed++)rows.Add(RunOne(seed,strategy,profile,stock,1));
        if(args.Length>3 && args[3]=="batches")foreach(int batch in new[]{10,100})foreach(int profile in new[]{0,1,2})for(int seed=1;seed<=n;seed++)rows.Add(RunOne(seed,"均衡升级",profile,stock,batch));
        Console.WriteLine(JsonSerializer.Serialize(rows));
    }
    static int Main(string[] args)
    {
        try
        {
            projectRoot=FindRoot();
            catalogPath=Path.Combine(projectRoot,"Assets","Resources","Catalog","catalog.json");
            string mode=args.Length>0?args[0]:"regression";
            if(mode=="export")
            {
                string outPath=args.Length>1?args[1]:catalogPath;
                string json=CollectibleDatabase.ExportCatalogJson();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
                File.WriteAllText(outPath,json,new UTF8Encoding(false));
                Console.WriteLine($"已导出目录：{outPath}（{CollectibleDatabase.AllItems.Count} 件，{json.Length} 字符）");
                Console.WriteLine($"ExpectedFullClearBase={CollectibleDatabase.ExpectedFullClearBase()} 全升级成本={GameStore.TotalUpgradeCost()} 比值={GameStore.FullClearCoverageRatio():F4}");
                return 0;
            }
            if(mode=="economy")
            {
                var data=new {
                    expectedFullClearBase=CollectibleDatabase.ExpectedFullClearBase(),
                    expectedFullClearExact=CollectibleDatabase.ExpectedFullClearValue(),
                    goal=CollectibleDatabase.GoalMoney,
                    initialDollCount=CollectibleDatabase.InitialDollCount,
                    totalUpgradeCost=GameStore.TotalUpgradeCost(),
                    requiredBase=CollectibleDatabase.GoalMoney+GameStore.TotalUpgradeCost(),
                    required115=(CollectibleDatabase.GoalMoney+GameStore.TotalUpgradeCost())*CollectibleDatabase.FullClearMarginFactor,
                    ratio=GameStore.FullClearCoverageRatio(),
                    validateCatalog=CollectibleDatabase.ValidateCatalog(),
                    validateEconomy=GameStore.ValidateEconomy(),
                    fixedValueMode=true,
                    neutralConditionId=CollectibleDatabase.NeutralCondition.id,
                    forms=CollectibleDatabase.Forms.Select(f=>new {tier=f.tier,name=f.name,minRarity=(int)f.minRarity,tag=f.tag,accent=CollectibleDatabase.ToHex(f.accent),glow=CollectibleDatabase.ToHex(f.glow),expectedBasePrice=CollectibleDatabase.ExpectedBasePriceForForm(f.tier)}).ToArray(),
                    bands=Enumerable.Range(3,4).Select(r=>{CollectibleDatabase.GetPriceBand((RarityTier)r,out long lo,out long hi);return new {rarity=r,min=lo,max=hi};}).ToArray(),
                    upgradeDefs=GameStore.UpgradeDefs.Select(d=>new {id=d.id,name=d.name,baseCost=d.baseCost,costScale=d.costScale,maxLevel=d.maxLevel,totalCost=Enumerable.Range(0,d.maxLevel).Sum(lv=>d.GetCost(lv))}).ToArray()
                };
                Console.WriteLine(JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}));
                return 0;
            }
            if(mode=="check-defaults")
            {
                if(!File.Exists(catalogPath))return Fail("缺少 "+catalogPath);
                string expected=CollectibleDatabase.ExportCatalogJson();
                string disk=File.ReadAllText(catalogPath,Encoding.UTF8);
                bool same=Normalize(expected)==Normalize(disk);
                string validation=CollectibleDatabase.ValidateCatalog();
                Console.WriteLine((same?"通过":"失败")+"："+catalogPath+" 与代码默认目录"+(same?"逐字一致":"不一致"));
                if(validation.Length>0){Console.WriteLine("失败：默认目录校验未通过：\n"+validation);same=false;}
                return same?0:1;
            }
            if(mode=="proof-load"||mode=="proof-fallback"||mode=="proof-malformed")
            {
                if(!File.Exists(catalogPath))return Fail("缺少 "+catalogPath);
                string json=File.ReadAllText(catalogPath,Encoding.UTF8);
                if(mode=="proof-load")
                {
                    string changed=json.Replace("\"name\": \"复古游戏卡带\"","\"name\": \"复古游戏卡带·运行时加载验证\"");
                    if(changed==json)return Fail("catalog.json 中找不到可替换的 i301 名称");
                    Resources.CatalogText=changed;
                    var item=CollectibleDatabase.GetById("i301");
                    bool ok=item!=null&&item.name=="复古游戏卡带·运行时加载验证"&&CollectibleDatabase.AllItems.Count==48&&CollectibleDatabase.ValidateCatalog()=="";
                    Console.WriteLine(ok?"通过：运行时优先采用 Resources/Catalog/catalog.json（i301 名称随 JSON 变化）":"失败：运行时未采用 Resources 目录");
                    return ok?0:1;
                }
                if(mode=="proof-fallback")
                {
                    string changed=json.Replace("\"id\": \"i302\"","\"id\": \"i301\"");
                    if(changed==json)return Fail("catalog.json 中找不到可替换的 i302 id");
                    Resources.CatalogText=changed;
                    var item=CollectibleDatabase.GetById("i301");
                    bool ok=item!=null&&item.name=="复古游戏卡带"&&CollectibleDatabase.GetById("i302")!=null&&CollectibleDatabase.AllItems.Count==48&&CollectibleDatabase.ValidateCatalog()=="";
                    Console.WriteLine(ok?"通过：重复 id 的 catalog.json 被拒绝并回退内置默认目录":"失败：重复 id 未触发回退");
                    return ok?0:1;
                }
                Resources.CatalogText="{ not valid json";
                var fallback=CollectibleDatabase.GetById("i301");
                bool okMalformed=fallback!=null&&fallback.name=="复古游戏卡带"&&CollectibleDatabase.AllItems.Count==48&&CollectibleDatabase.ValidateCatalog()=="";
                Console.WriteLine(okMalformed?"通过：坏 JSON 的 catalog.json 被拒绝并回退内置默认目录":"失败：坏 JSON 未触发回退");
                return okMalformed?0:1;
            }
            if(mode=="sim"){ Sim(args); return 0; }
            if(mode!="regression")return Fail("未知模式："+mode);
            if(File.Exists(catalogPath))Resources.CatalogText=File.ReadAllText(catalogPath,Encoding.UTF8);
            Regression();
            return failures==0?0:1;
        }
        catch(Exception e)
        {
            Console.WriteLine("异常："+e);
            return 2;
        }
    }
}
