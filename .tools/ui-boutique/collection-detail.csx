// 在图鉴里点击第一张已解锁藏品，打开详情浮层，供截图。前置：collection.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/collection.csx";
bool clicked = false; string name = "";
foreach (var t in go.GetComponentsInChildren<UnityEngine.Transform>(true))
{
    if (!t.name.StartsWith("Collection_") || !t.gameObject.activeInHierarchy) continue;
    var btn = t.GetComponent<UnityEngine.UI.Button>();
    var rec = t.Find("Record");
    var txt = rec != null ? rec.GetComponent<TMPro.TMP_Text>() : null;
    if (btn == null || txt == null || !txt.text.Contains("最高")) continue;
    btn.onClick.Invoke(); clicked = true; name = t.name; break;
}
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
return "点击=" + clicked + " 卡片=" + name + " 详情打开=" + (detail != null);
