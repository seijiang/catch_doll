// 仅复制到独立验收工程的 Assets/QA。一直使用独立产品名，防止影响玩家存档。
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CatchDoll;
using CatchDoll.Data;
using CatchDoll.UI;
using CatchDoll.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TrialProbe : MonoBehaviour
{
    string folder;
    GameBootstrap boot;
    GameHUDController hud;
    int failures;
    bool english, expectExit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-trialQA");
        if (Application.productName != "TrialCutQA_1227" || i < 0) return;
        if (!args.Contains("-resumeTrial")) PlayerPrefs.DeleteAll();
        var p = new GameObject("过场验收").AddComponent<TrialProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.folder = args[i+1]; Directory.CreateDirectory(p.folder);
        p.english = args.Contains("-enTrial");
        Application.logMessageReceived += (msg, stack, type) => {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) p.Check(false, msg+"\n"+stack);
        };
    }
    void Note(string s) => File.AppendAllText(Path.Combine(folder,"results.txt"), s+"\n");
    void Check(bool ok, string s) { if (!ok) failures++; Note((ok?"PASS ":"FAIL ")+s); }
    void Update() { if (Time.realtimeSinceStartup>100) Application.Quit(19); }
    void OnApplicationQuit() { Note("退出，错误数="+failures+" 片尾="+expectExit); }
    IEnumerator Shot(string key)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder,key+".png"),tex.EncodeToPNG()); Destroy(tex);
        var overflow = hud.GetComponentsInChildren<TMP_Text>().Where(x=>x.isTextOverflowing || x.isTextTruncated).Select(x=>x.name+" "+x.text).ToArray();
        Check(overflow.Length==0,key+" 无溢出 "+string.Join(" | ",overflow));
    }
    IEnumerator Start()
    {
        yield return null;
        while (GameObject.Find("展厅整备遮罩")) yield return null;
        boot=GameBootstrap.Instance; hud=boot.HUD;
        var args=Environment.GetCommandLineArgs();
        GameLocalization.SetLanguage(english?GameLanguage.English:GameLanguage.Chinese,false);
        yield return new WaitForSecondsRealtime(.55f);
        Note(Application.version+" "+Screen.width+"x"+Screen.height+" 目标="+CollectibleDatabase.GoalMoney);
        var start=hud.GetComponentsInChildren<Button>().First(b=>b.name=="StartGame");
        if(args.Contains("-resumeTrial")) {
            Check(boot.Store.State.escaped && boot.Store.State.freeModeInitialized && hud.IsFreeMode && start.GetComponentInChildren<TMP_Text>().text==GameLocalization.T("自由模式"),"重启仅自由模式");
            yield return Shot("free-start"); start.onClick.Invoke(); yield return new WaitForSecondsRealtime(1.2f);
            Check(!hud.IsOpeningActive && !hud.IsEndingActive && !hud.IsGoalPanelVisible && boot.firstPersonPlayer.ControlEnabled && boot.Store.State.money==50000L && boot.Store.State.collection.Count>0,"首启自由模式已清旧资金且保留图鉴，无目标、无开场和结尾，恢复控制");
            yield return Shot("free-play"); Application.Quit(failures); yield break;
        }
        if(args.Contains("-recordTrial")) { Time.captureFramerate=30; StartCoroutine(Record()); }
        start.onClick.Invoke(); yield return null;
        var intro=FindObjectOfType<OpeningSequenceUI>();
        if (intro!=null && args.Contains("-escTrial")) {
            yield return new WaitForSecondsRealtime(1.35f); hud.HandleEscape(); yield return null;
            Check(!hud.IsOpeningActive && !hud.IsPaused && boot.firstPersonPlayer.ControlEnabled,"Esc 整段跳过开场且未打开暂停");
            Application.Quit(failures);yield break;
        }
        if (intro!=null) {
            var click=typeof(OpeningSequenceUI).GetMethod("AdvanceSubtitle",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            if(args.Contains("-clickTrial")) {
                Check(click!=null,"左键有独立逐句入口"); if(click==null){Application.Quit(3);yield break;}
                yield return new WaitForSecondsRealtime(.5f);
                float t=intro.Elapsed; click.Invoke(intro,null); Check(intro.IsPlaying && t==intro.Elapsed,"无字幕点击无效");
            }
            int lines=0; string prev="";
            while(intro!=null && intro.IsPlaying){
                if(intro.CurrentSubtitle.Length>0 && prev!=intro.CurrentSubtitle){
                    lines++; prev=intro.CurrentSubtitle; yield return new WaitForSecondsRealtime(.23f);
                    var txt=intro.DisplayedSubtitle; Note("开场 "+txt);
                    Check(txt.Contains(lines<3?(english?"Me:":"我："):(english?"?:":"?：")) && txt.Contains("<color="),"署名 "+lines);
                    if (!args.Contains("-recordTrial")) yield return Shot("intro-"+lines);
                    if(args.Contains("-clickTrial")) {
                        click.Invoke(intro,null); float after=intro.Elapsed; click.Invoke(intro,null);
                        Check(hud.IsOpeningActive && intro.Elapsed==after && intro.CurrentSubtitle=="","一次一行，间隙连点不跳段 "+lines);
                    }
                }
                yield return null;
            }
            Check(lines==5 && boot.Flow.CurrentMode==GameFlowController.FlowMode.FreeRoam,"开场五句完整，交还控制");
            if(args.Contains("-clickTrial")) {Application.Quit(failures);yield break;}
        }
        yield return new WaitForSecondsRealtime(.55f);
        boot.Store.State.money=CollectibleDatabase.GoalMoney-1; hud.RefreshHUD(); yield return null;
        Check(!hud.IsEndingActive && !boot.Store.State.escaped,"未到阈值不触发");
        if(args.Contains("-gachaTrial")){
            boot.Flow.ForceStartClawForTests();
            boot.Store.State.dollStash.Add(new StashedDoll()); hud.OpenGacha(1);
            yield return new WaitForSecondsRealtime(.42f);
            var stage=hud.GachaStage;
            Check(stage.IsOpen && stage.RevealedCardCount==0 && (!stage.btnClaimClose.gameObject.activeInHierarchy || !stage.btnClaimClose.interactable) && !hud.IsEndingActive && !new GameStore().State.escaped,"开盒越线不立即结尾：停在拆封页，未写 escaped revealed="+stage.RevealedCardCount+" claimVisible="+stage.btnClaimClose.gameObject.activeInHierarchy+" claimOK="+stage.btnClaimClose.interactable+" ending="+hud.IsEndingActive);
            Check(new GameStore().State.money>=CollectibleDatabase.GoalMoney,"本批入账后金额已达目标（尚未收钱离场） "+new GameStore().State.money);
            yield return Shot("open-sealed");
            Check(stage.burstDollButton!=null && stage.burstDollButton.gameObject.activeInHierarchy,"礼盒拆封按钮可见");
            stage.burstDollButton.onClick.Invoke();
            yield return null;
            Check(stage.IsOpen && !hud.IsEndingActive,"点击拆封后仍未自动结尾");
            float wait=0; bool early=false;
            while(wait<5f && !(stage.RevealedCardCount>=stage.BatchCount && stage.btnClaimClose!=null && stage.btnClaimClose.interactable && stage.btnClaimClose.gameObject.activeInHierarchy)){
                if(hud.IsEndingActive){early=true;break;}
                wait+=Time.unscaledDeltaTime;yield return null;
            }
            Check(!early && stage.IsOpen && !hud.IsEndingActive && stage.RevealedCardCount==stage.BatchCount,"翻牌完整播完且不抢结尾 "+stage.RevealedCardCount+"/"+stage.BatchCount+" t="+wait.ToString("F2"));
            var claim=stage.btnClaimClose;
            Check(claim!=null && claim.interactable && claim.gameObject.activeInHierarchy,"收钱离场按钮可用");
            var claimTxt=claim!=null?claim.GetComponentInChildren<TMP_Text>():null;
            Check(claimTxt!=null && claimTxt.text==GameLocalization.T("收钱离场"),"收钱离场按钮文案 "+(claimTxt!=null?claimTxt.text:"null"));
            Check(stage.btnOpenAgain==null || !stage.btnOpenAgain.gameObject.activeInHierarchy,"仓库空时仅收钱离场，无再拆");
            yield return new WaitForSecondsRealtime(1.05f);
            Check(stage.IsOpen && !hud.IsEndingActive && !new GameStore().State.escaped,"结果页停留不自动触发，等待收钱离场");
            yield return Shot("receipt");
            claim.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.36f);
            Check(!stage.IsOpen && hud.IsEndingActive && new GameStore().State.escaped,"点击收钱离场后才触发结尾并写盘");
        } else { boot.Store.State.money++; hud.RefreshHUD(); yield return new WaitForSecondsRealtime(.45f); }
        var seq=FindObjectOfType<EndingSequenceUI>();
        Check(seq!=null && seq.IsPlaying && !seq.CanSkip && new GameStore().State.escaped,"结尾自动播放且不可跳过");
        if(!seq){
            var bf=BindingFlags.NonPublic|BindingFlags.Instance;
            string diag="";
            foreach(var fn in new[]{"_boxShopModal","_collectionModal","_helpModal","_victoryModal","_confirmModal","_settingsModal","_audioModal"}){
                var f=typeof(GameHUDController).GetField(fn,bf); var go=f!=null?f.GetValue(hud) as GameObject:null;
                diag+=fn+"="+(go!=null?(go.activeSelf+"/"+go.activeInHierarchy):"null")+" ";
            }
            var gs=typeof(GameHUDController).GetField("_gateSequence",bf); var st=typeof(GameHUDController).GetField("_started",bf); var pa=typeof(GameHUDController).GetField("_paused",bf); var cd=typeof(GameHUDController).GetField("_collectionDetail",bf);
            var cdv=cd!=null?cd.GetValue(hud):null; var cdo=cdv!=null?cdv.GetType().GetProperty("IsOpen"):null;
            Note("DIAG "+diag+" gachaOpen="+(hud.GachaStage!=null?hud.GachaStage.IsOpen.ToString():"null")+" started="+st.GetValue(hud)+" paused="+pa.GetValue(hud)+" gate="+gs.GetValue(hud)+" opening="+hud.IsOpeningActive+" detail="+(cdo!=null?cdo.GetValue(cdv):"n/a")+" goal="+boot.Store.State.money+" escaped="+boot.Store.State.escaped+" boxShopOpen="+hud.IsBoxShopOpen+" blocking="+hud.IsBlockingOverlayOpen);
        }
        if(!seq){Application.Quit(4);yield break;}
        var phases=new System.Collections.Generic.HashSet<string>();
        if(!args.Contains("-recordTrial")) StartCoroutine(Framing(seq));
        while(seq && seq.IsPlaying){
            hud.HandleEscape();hud.HandleTabShortcut();hud.PauseGame();
            if(hud.IsPaused || !hud.IsBlockingOverlayOpen || hud.IsBoxShopOpen || boot.firstPersonPlayer.ControlEnabled || boot.Flow.CurrentMode!=GameFlowController.FlowMode.Ending){Check(false,"输入锁失效");Application.Quit(5);yield break;}
            if(phases.Add(seq.Phase)) {
                string phase=seq.Phase; Note(phase+" t="+seq.Elapsed);
                yield return new WaitForSecondsRealtime(phase=="room"?1.95f:phase=="armed"?1.65f:phase=="gather"?1.3f:phase=="card"?.96f:.4f);
                var texts=hud.GetComponentsInChildren<TMP_Text>().Select(x=>x.text).Where(x=>!string.IsNullOrEmpty(x)).ToArray();
                if(phase=="gather"||phase=="key"||phase=="flight"||phase=="door"||phase=="room"||phase=="armed") Check(texts.Length==0,"无解说与残余 HUD "+phase+" "+string.Join("|",texts.Take(4)));
                if(phase=="room"){
                    Check(Enumerable.Range(0,4).All(i=>GameObject.Find("TrialDoor_"+i)!=null),"四面门齐全");
                    Check(string.Join(",",TrialChamber.DoorRanks)=="3,4,5,6","试炼室门号 03/04/05/06 对应 3/4/5/6 星");
                    var tints=Enumerable.Range(0,4).Select(TrialChamber.DoorTint).ToArray();
                    Check(tints.SequenceEqual(new[]{0x74D6C4,0xAA9CEC,0xF6BE4F,0xF0526B}),"门牌数字=3★薄荷/4★葡萄紫/5★奶黄金/6★草莓红 "+string.Join(",",tints.Select(x=>x.ToString("X6"))));
                    Check(new[]{0,3,4,5,6}.Select(TrialChamber.DigitMask).SequenceEqual(new[]{63,79,102,109,125}),"0/3/4/5/6 七段数字遮罩");
                }
                if(phase=="armed")Check(GameObject.Find("TrialSidearm")!=null,"第一人称持枪");
                if(phase=="welcome"||phase=="survive")Check(texts.Any(x=>x.Contains(GameLocalization.T(phase=="welcome"?"欢迎来到新的试炼":"试着活下来吧"))) && GameObject.Find("TrialNarrator").GetComponent<Image>().sprite==GachaVisualStyle.PlushDollIcon,"开场同一只兔子及对白 "+phase);
                if(phase=="card"){
                    Check(texts.Length==1 && texts[0]==GameLocalization.T("敬请期待"),"黑底仅片名 "+string.Join("|",texts));
                    Check(new[]{"gather","key","flight","door","room","armed","welcome","survive"}.All(phases.Contains),"关键段均播放且输入锁定");
                    expectExit=true;
                }
                if (!args.Contains("-recordTrial")) yield return Shot(phase);
            }
            yield return null;
        }
        yield return new WaitForSecondsRealtime(.7f);Check(false,"未正常退出");Application.Quit(6);
    }
    IEnumerator Framing(EndingSequenceUI seq){
        float[] time={2.39f,5.56f,8.34f,9.92f,11.62f,13.75f,14.68f};
        string[] labels={"key-silhouette","light","door06","door03","door04","door05","lift"};
        for(int i=0;i<time.Length;i++){
            while(seq.Elapsed<time[i])yield return null;
            if(i>=2 && i<=5){
                var door=GameObject.Find("TrialDoor_"+((i+1)%4));
                var screen=boot.firstPersonPlayer.PlayerCamera.WorldToViewportPoint(door.transform.position+Vector3.up*1.8f);
                Check(screen.z>0 && screen.x>.13f && screen.x<.87f && screen.y>.16f && screen.y<.84f,labels[i]+" 门牌入镜 "+screen);
            }
            yield return Shot(labels[i]);
        }
    }
    IEnumerator Record(){
        int frame=0;
        while(true){yield return new WaitForEndOfFrame(); var tex=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,(frame++).ToString("D5")+".jpg"),tex.EncodeToJPG(94));Destroy(tex);}
    }
}
