// F3/F4/F6 逐帧截图辅助（task-28）：前置 setup-100.csx（需 ≥100 只）；打开 100 连→拆封→立即全翻，制造 6★ 专属出货瞬间。
// 同一帧内落盘：RareFocus（压暗+放射星芒+专属框大卡+标题「6★ 神话出货！」+金粉雨/金币）、顶部金额弹跳(0.32s)、金币飞向顶栏(0.5–0.76s)、底栏金额滚动(0.58s)、全息箔。
// 建议连拍：+0.10s / +0.25s / +0.45s / +0.80s；RareFocus 停留约 1.36s 后自动收起；1.5s 后可见 100 张卡（含 5★金箔/6★虹彩）。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
var g = hud.GachaStage;
g.Close();
if (store.State.dollStash.Count < 100) return "仓库不足 100 只（当前 " + store.State.dollStash.Count + "）：请先运行 setup-100.csx";
bool opened = g.OpenBatch(100);
if (!opened) return "art-rare-play 打开失败";
g.TriggerDollBurst();
g.SkipPresentation();
UnityEngine.Canvas.ForceUpdateCanvases();
return "F3/F4/F6 瞬间已触发（100 连全翻）：请 0.15–0.9s 内连拍（RareFocus 停留 1.36s 自动收起；顶部金额弹跳 0.32s；金币飞顶栏 0.5–0.76s；底栏滚动 0.58s）；1.5s 后拍 5★金箔/6★虹彩卡面。再次运行本脚本可重来。\n" + g.Diagnostic();
