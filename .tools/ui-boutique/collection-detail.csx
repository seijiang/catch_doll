// 在图鉴里点击第一张已解锁藏品，打开详情浮层，供截图。前置：collection.csx。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "先运行 ui-boutique/collection.csx";
System.Func<UnityEngine.Transform, string, TMPro.TMP_Text> findText = null;
findText = (root, name) =>
{
    for (int i = 0; i < root.childCount; i++)
    {
        var c = root.GetChild(i);
        if (c.name == name) { var t = c.GetComponent<TMPro.TMP_Text>(); if (t != null) return t; }
        var deep = findText(c, name);
        if (deep != null) return deep;
    }
    return null;
};
bool clicked = false; string name = "";
foreach (var t in go.GetComponentsInChildren<UnityEngine.Transform>(true))
{
    if (!t.name.StartsWith("Collection_") || !t.gameObject.activeInHierarchy) continue;
    var btn = t.GetComponent<UnityEngine.UI.Button>();
    var rec = findText(t, "Record");
    if (btn == null || rec == null || !rec.text.Contains("最高")) continue;
    btn.onClick.Invoke(); clicked = true; name = t.name; break;
}
var detail = UnityEngine.GameObject.Find("CardDetailOverlay");
return "点击=" + clicked + " 卡片=" + name + " 详情打开=" + (detail != null);
