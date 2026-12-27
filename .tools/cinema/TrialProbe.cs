// 仅复制到独立验收工程的 Assets/QA。一直使用独立产品名，防止影响玩家存档。
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CatchDoll;
using CatchDoll.Data;
using CatchDoll.UI;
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
            Check(boot.Store.State.escaped && hud.IsFreeMode && start.GetComponentInChildren<TMP_Text>().text==GameLocalization.T("自由模式"),"重启仅自由模式");
            yield return Shot("free-start"); start.onClick.Invoke(); yield return new WaitForSecondsRealtime(1.2f);
            Check(!hud.IsOpeningActive && !hud.IsEndingActive && !hud.IsGoalPanelVisible && boot.firstPersonPlayer.ControlEnabled && boot.Store.State.money>=CollectibleDatabase.GoalMoney,"金额保存，无目标、无开场和结尾，恢复控制");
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
        } else {boot.Store.State.money++;hud.RefreshHUD();}
        if(args.Contains("-gachaTrial")) {
            yield return new WaitForSecondsRealtime(.38f);
            Check(hud.IsEndingActive && new GameStore().State.escaped && hud.GachaStage.isActiveAndEnabled && hud.GachaStage.RevealedCardCount>0,"开盒越线立即写盘，奖励短暂停留");
            yield return Shot("receipt");
            hud.HandleEscape();hud.HandleTabShortcut();hud.PauseGame();
            yield return new WaitForSecondsRealtime(1.7f);
        } else yield return new WaitForSecondsRealtime(.45f);
        var seq=FindObjectOfType<EndingSequenceUI>();
        Check(seq!=null && seq.IsPlaying && !seq.CanSkip && new GameStore().State.escaped,"自动触发并立即写盘");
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
                if(phase=="room")Check(Enumerable.Range(0,4).All(i=>GameObject.Find("TrialDoor_"+i)!=null),"四面门齐全");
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
        string[] labels={"key-silhouette","light","door04","door01","door02","door03","lift"};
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
