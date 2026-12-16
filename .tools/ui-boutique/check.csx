// 抽卡 UI 逻辑检查（隔离 HUD，不改正式存档）。前置：setup-100.csx。
// 覆盖：100连开卡顺序/描述/形态/诊断/文字溢出/滚到底、单开居中与完整描述、详情浮层、重复开卡与关闭不重付。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/setup-100.csx";
var hud = go.GetComponent<CatchDoll.UI.GameHUDController>();
var g = hud.GachaStage;
var store = (CatchDoll.Data.GameStore)typeof(CatchDoll.UI.GameHUDController).GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
var lines = new System.Collections.Generic.List<string>();
UnityEngine.Canvas.ForceUpdateCanvases();

// 1) 100 连：开卡顺序、描述、形态、诊断、文字溢出
bool orderOk = g.Cards.Count == g.Batch.Count && g.Cards.Count > 0;
for (int i = 0; i < g.Cards.Count && orderOk; i++)
    if (!object.ReferenceEquals(g.Cards[i].Result, g.Batch[i])) orderOk = false;
lines.Add((orderOk ? "PASS" : "FAIL") + " 100连卡片顺序==ExecuteGachaPull开卡顺序（非价值排序）");
bool descOk = true, formOk = true;
for (int i = 0; i < g.Cards.Count; i++)
{
    var c = g.Cards[i];
    if (c.Result.item == null || string.IsNullOrEmpty(c.Result.item.desc) || c.descText == null || c.descText.text != c.Result.item.desc) descOk = false;
    if (c.formText == null || string.IsNullOrEmpty(c.formText.text)) formOk = false;
}
lines.Add((descOk ? "PASS" : "FAIL") + " 100张卡片描述与 item.desc 一致");
lines.Add((formOk ? "PASS" : "FAIL") + " 100张卡片均有形态标签");
lines.Add(g.Diagnostic());
int overflow = 0; string overflowSample = "";
foreach (var text in g.cardsPanel.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    if (!text.gameObject.activeInHierarchy) continue;
    text.ForceMeshUpdate();
    if (text.isTextOverflowing)
    {
        overflow++;
        if (overflow <= 6) overflowSample += " [" + text.name + ":" + text.text.Substring(0, UnityEngine.Mathf.Min(12, text.text.Length)) + "]";
    }
}
lines.Add((overflow == 0 ? "PASS" : "WARN") + " 100连可见文字溢出=" + overflow + overflowSample);
if (g.cardsScrollRect != null && g.Cards.Count > 0)
{
    g.DiagnosticScrollToEnd();
    UnityEngine.Canvas.ForceUpdateCanvases();
    var last = g.Cards[g.Cards.Count - 1].transform as UnityEngine.RectTransform;
    var corners = new UnityEngine.Vector3[4]; last.GetWorldCorners(corners);
    float lastBottom = g.cardsScrollRect.viewport.InverseTransformPoint(corners[0]).y;
    float lastTop = g.cardsScrollRect.viewport.InverseTransformPoint(corners[2]).y;
    var view = g.cardsScrollRect.viewport.rect;
    bool visible = lastBottom >= view.yMin - 2 && lastTop <= view.yMax + 2;
    lines.Add((visible ? "PASS" : "FAIL") + " 百连滚到底最后一张完整可见 bottom=" + lastBottom.ToString("F1") + " top=" + lastTop.ToString("F1") + " view=" + view);
    g.cardsScrollRect.StopMovement(); g.cardsScrollRect.verticalNormalizedPosition = 1;
}

// 2) 单开：一次结算、重复打开被拒、关闭两次不重付
g.Close();
int beforeOpened = store.State.totalOpened;
bool o1 = g.OpenBatch(1);
long moneyAfterOpen = store.State.money;
bool doubleOpen = g.OpenBatch(1);
g.TriggerDollBurst();
g.SkipPresentation();
g.Close(); g.Close();
bool once = o1 && !doubleOpen && store.State.money == moneyAfterOpen && store.State.totalOpened == beforeOpened + 1;
lines.Add((once ? "PASS" : "FAIL") + " 单开一次结算/重复OpenBatch被拒/关闭两次不重付 spentOpened=" + (store.State.totalOpened - beforeOpened));
lines.Add((g.Cards.Count == 0 ? "PASS" : "FAIL") + " 关闭后旧卡片已清理");

// 3) 单开居中 + 完整描述 + 点击详情
g.OpenBatch(1); g.TriggerDollBurst(); g.SkipPresentation(); UnityEngine.Canvas.ForceUpdateCanvases();
var single = g.Cards[0];
var srt = single.transform as UnityEngine.RectTransform;
var center = g.cardsScrollRect.viewport.InverseTransformPoint(srt.TransformPoint(srt.rect.center));
lines.Add((UnityEngine.Mathf.Abs(center.y) < 1f ? "PASS" : "FAIL") + " 单开卡在视口垂直居中 偏移=" + center.y.ToString("F2"));
lines.Add((single.descText != null && single.descText.text == single.Result.item.desc ? "PASS" : "FAIL") + " 单开卡描述完整=" + single.descText.text.Length + "字");
if (single.onDetailsRequested != null) single.onDetailsRequested(single);
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
lines.Add((detail != null ? "PASS" : "FAIL") + " 点击已翻开卡片打开详情浮层");
if (detail != null)
{
    var close = detail.GetComponentInChildren<UnityEngine.UI.Button>();
    lines.Add((close != null ? "PASS" : "FAIL") + " 详情有关闭按钮");
    if (close != null) close.onClick.Invoke();
    lines.Add((UnityEngine.GameObject.Find("CardDetailOverlay") == null ? "PASS" : "FAIL") + " 详情关闭后收起");
}
lines.Add(g.Diagnostic());
return string.Join("\n", lines);
