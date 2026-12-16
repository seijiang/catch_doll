// ui-gacha 提供的可选验收脚本（Lead 可直接 execute_code；不改正式存档）。
// 创建/复用隔离测试 HUD「UI最终验收」，保证至少 140 只混合形态娃娃，打开 100 连并全部揭晓，供截图与后续检查。
var go = UnityEngine.GameObject.Find("UI最终验收");
CatchDoll.UI.GameHUDController hud;
CatchDoll.Data.GameStore store;
if (go == null)
{
    var b = CatchDoll.GameBootstrap.Instance;
    if (b != null && b.HUD != null) b.HUD.gameObject.SetActive(false);
    go = new UnityEngine.GameObject("UI最终验收");
    hud = go.AddComponent<CatchDoll.UI.GameHUDController>();
    store = new CatchDoll.Data.GameStore("UIBoutique_NoSave", false);
    hud.Initialize(store, null, null, null);
}
else
{
    hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
    store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
}
// 复用旧隔离 HUD 时：恢复暂停、关闭面板、补足娃娃，保证脚本可重复运行。
if (hud.IsPaused) hud.ResumeGame();
foreach (var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true))
    if (b.name == "BoxShopClose" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); break; }
if (store.State.dollStash.Count < 100)
{
    var more = new System.Collections.Generic.List<CatchDoll.Data.StashedDoll>();
    for (int i = store.State.dollStash.Count; i < 140; i++)
    {
        int t = i % 20 == 0 ? 2 : (i % 5 == 0 ? 1 : 0);
        more.Add(new CatchDoll.Data.StashedDoll { tier = t, name = "午夜验收娃娃" + i });
    }
    store.AddCaughtDolls(more);
}
var g = hud.GachaStage;
g.Close();
bool opened = g.OpenBatch(100);
g.TriggerDollBurst();
g.SkipPresentation();
UnityEngine.Canvas.ForceUpdateCanvases();
var tiers = new int[3];
foreach (var r in g.Batch) tiers[UnityEngine.Mathf.Clamp(r.dollTier, 0, 2)]++;
return "setup100 opened=" + opened + " 卡片=" + g.Cards.Count + " 批次=" + g.BatchCount + " 揭晓=" + g.RevealedCardCount
    + " 形态(普通/优质/稀有)=" + tiers[0] + "/" + tiers[1] + "/" + tiers[2] + " 整批加价=" + g.CritBonusTotal + "\n" + g.Diagnostic();
