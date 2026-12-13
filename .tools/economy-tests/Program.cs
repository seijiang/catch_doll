// 直接运行生产 GameStore / CollectibleDatabase；随机源为可复现 System.Random，不等同 Unity 随机序列。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CatchDoll.Data;
using UnityEngine;
using URandom=UnityEngine.Random;
class Program
{
    const string SaveKey="BigCatchDoll_UnitySave_v1";
    static int failures;
    static GameStore Fresh(int seed=1) { PlayerPrefs.Clear(); URandom.InitState(seed); return new GameStore(); }
    static List<StashedDoll> Dolls(int n,int tier=0)=>Enumerable.Range(0,n).Select(i=>new StashedDoll {tier=tier,name="测试娃娃"}).ToList();
    static void Test(string name,Action run)
    {
        try { run(); Console.WriteLine("通过 "+name); } catch(Exception e) { failures++;Console.WriteLine("失败 "+name+": "+e.Message); }
    }
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    static void Regression()
    {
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
        Test("所有最高神话单件也不足直接通关",()=>{foreach(var item in CollectibleDatabase.AllItems.Where(i=>i.rarity==RarityTier.Mythic6))Check(item.basePrice*1.9*1.12*(1+15*.26)*2<CollectibleDatabase.GoalMoney,"单件神话可直接达标");});
        Test("隔离构造不读取也不写正式存档",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"正式玩家数据");var ctor=typeof(GameStore).GetConstructor(new[]{typeof(string),typeof(bool)});Check(ctor!=null,"缺少隔离构造接口");var s=(GameStore)ctor.Invoke(new object[]{"economy.isolated",false});s.AddCaughtDolls(Dolls(2));s.ExecuteGachaPull(2);s.ResetSave();Check(PlayerPrefs.GetString(SaveKey)=="正式玩家数据" && !PlayerPrefs.HasKey("economy.isolated") && PlayerPrefs.Saves==0,"隔离运行触碰PlayerPrefs");});
        Test("稳定凭据跨重载只结算一次",()=> {var s=Fresh();var field=typeof(StashedDoll).GetField("collectionId");Check(field!=null,"缺少稳定凭据接口");var d=Dolls(1)[0];field.SetValue(d,"room1:3");s.AddCaughtDolls(new List<StashedDoll>{d});s.ExecuteGachaPull(1);s=new GameStore();var another=Dolls(1)[0];field.SetValue(another,"room1:3");s.AddCaughtDolls(new List<StashedDoll>{another});Check(s.State.dollStash.Count==0 && s.State.totalCaught==1,"跨重载重入重复领娃娃");});
        Test("损坏暂存仓的重复凭据不重复出售",()=> {PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"{\"dollStash\":[{\"tier\":0,\"collectionId\":\"room:1\"},{\"tier\":0,\"collectionId\":\"room:1\"}]}");var s=new GameStore();Check(s.ExecuteGachaPull(10).results.Count==1,"损坏JSON复制库存凭据");});
        Test("无效抽卡参数不产生负售价",()=> {var r=CollectibleDatabase.RollItem(float.NaN,float.PositiveInfinity,null,99);Check(r.finalPrice>0 && r.finalPrice<CollectibleDatabase.GoalMoney,"非有限参数产生非法价格");Check(CollectibleDatabase.GetById(null)==null,"空ID应返回空");});
        Test("极端计数与资金不会溢出",()=> {var s=Fresh();s.State.money=long.MaxValue;s.State.totalEarned=long.MaxValue;s.State.countR6=int.MaxValue;s.State.pity6Counter=44;s.AddCaughtDolls(Dolls(1));s.ExecuteGachaPull(1);Check(s.State.money==long.MaxValue && s.State.countR6==int.MaxValue,"计数或资金溢出");});
        Test("狂热券晚期价格不会吞掉整批基础收益",()=>{var c=GameStore.ConsumableDefs[0];Check(c.GetCost(100000000)<=500000,"十五抽券后期价格超过可持续收益预算");});
        Test("点金购买先持久化待执行凭据",()=>{var s=Fresh();s.State.money=100000;s.TryBuyConsumable("gold_bless");var loaded=new GameStore();var field=typeof(SaveData).GetField("pendingBlessings");Check(field!=null && (int)field.GetValue(loaded.State)==24,"已扣钱的点金在世界执行前退出会丢失");});
        Test("点金结果可随主存档往返",()=>{PlayerPrefs.Clear();PlayerPrefs.SetString(SaveKey,"{\"worldBlessings\":[{\"worldId\":5,\"tier\":2}],\"pendingBlessings\":0}");var s=new GameStore();s.Save();Check(PlayerPrefs.GetString(SaveKey).Contains("\"worldId\":5"),"点金世界结果未进入主存档");});
        Test("强化参数与真实机械域一致",()=>{var s=Fresh();s.State.money=100000000000;for(int i=0;i<12;i++){s.TryBuyUpgrade("clawSize");s.TryBuyUpgrade("clawGrip");}for(int i=0;i<8;i++)s.TryBuyUpgrade("clawSpeed");var p=s.GetComputedStats();Check(p.clawScale<=1.85f&&p.gripStrength<=2.5f&&p.speedMult<=1.75f,"商店售卖被机械端静默截断的无效升级");});
        Test("竞价加成逐件独立而非整批同涨",()=>{var s=Fresh(44);s.State.money=100000000;for(int i=0;i<6;i++)s.TryBuyUpgrade("critSell");s.AddCaughtDolls(Dolls(100));var p=s.ExecuteGachaPull(100);Check(p.results.Any(r=>r.isCrit)&&!p.results.All(r=>r.isCrit),"一百件共用一个暴击硬币，违背逐件说明");});
        Test("带竞价等级的单抽和百连随机序列一致",()=>{var s=Fresh(87);s.State.money=100000000;for(int i=0;i<6;i++)s.TryBuyUpgrade("critSell");s.AddCaughtDolls(Dolls(100));var a=s.ExecuteGachaPull(100).results;s=Fresh(87);s.State.money=100000000;for(int i=0;i<6;i++)s.TryBuyUpgrade("critSell");s.AddCaughtDolls(Dolls(100));var b=new List<PullResult>();for(int i=0;i<100;i++)b.AddRange(s.ExecuteGachaPull(1).results);Check(a.Select(r=>(r.baseRolledPrice,r.isCrit)).SequenceEqual(b.Select(r=>(r.baseRolledPrice,r.isCrit))),"开卡批量改变相同随机序列的基础定价/竞价结果");});
        Environment.ExitCode=failures==0?0:1;
    }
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
        // 预先生成有限总体，固定85%普通/12%金/3%红并洗牌；抓走后不回填、不优先挑稀有娃。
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
        double catalogMultiplier=args.Length>4?double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture):1;
        if(catalogMultiplier!=1)foreach(var item in CollectibleDatabase.AllItems)item.basePrice=(long)Math.Round(item.basePrice*catalogMultiplier);
        var rows=new List<object>();foreach(string strategy in new[]{"均衡升级","拍卖优先","谨慎升级","狂热消费","不购买"})foreach(int profile in new[]{0,1,2})for(int seed=1;seed<=n;seed++)rows.Add(RunOne(seed,strategy,profile,stock,1));
        if(args.Length>3 && args[3]=="batches")foreach(int batch in new[]{10,100})foreach(int profile in new[]{0,1,2})for(int seed=1;seed<=n;seed++)rows.Add(RunOne(seed,"均衡升级",profile,stock,batch));
        Console.WriteLine(JsonSerializer.Serialize(rows));
    }
    static void Main(string[] args){if(args.Length>0 && args[0]=="sim")Sim(args);else Regression();}
}
