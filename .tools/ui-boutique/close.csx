// 销毁隔离测试 HUD「UI最终验收」，恢复正式 HUD 显示。
var go = UnityEngine.GameObject.Find("UI最终验收");
if (go == null) return "没有隔离HUD";
UnityEngine.Object.Destroy(go);
var b = CatchDoll.GameBootstrap.Instance;
if (b != null && b.HUD != null) b.HUD.gameObject.SetActive(true);
return "已销毁隔离HUD，正式HUD恢复；当前模式=" + (b != null && b.Flow != null ? b.Flow.CurrentMode.ToString() : "?");
