# 编辑器 Tools/删除存档 验收

日期：2026-12-27。新增 `Assets/Scripts/Editor/DeleteSaveMenu.cs`（+ `.meta`），仅在 Unity Editor 程序集，不进玩家包。

## 行为

- 菜单：Unity 顶部 **`Tools → 删除存档`**（`[MenuItem("Tools/删除存档", false, 1)]`）。点击先弹确认框，取消不删。
- 删除键（顺序）：`BigCatchDoll_UnitySave_v1`（资金/仓库/强化/图鉴/保底）、`BigCatchDoll_PhysicalWorld_v2`（世界账本已移除 ID）、`BigCatchDoll_PhysicalWorld_v3_generated`（补货累计生成计数）、`CatchDoll_OpeningSeen_v1`（开场已看标记）。
- 保留：`CatchDoll_Language`、`CatchDoll_Fullscreen`、`CatchDoll_SfxVolume`、`CatchDoll_Muted` 等设置。
- Play 模式中点击：提示先退出 Play 再删除（运行中内存进度会自动写回，直接删键无效）。
- 确认后 `PlayerPrefs.DeleteKey` 各键 + `PlayerPrefs.Save()`，并弹结果框/写 `Debug.Log`。
- 影响范围：Unity Editor 与同机、同产品名（`亿万娃娃屋`）独立版共用本机 PlayerPrefs，因此会清到该本机正式版进度；QA 产品名存档不受影响。仅编辑器工具新增，**不重打 0.2.16 玩家包**。
- 复用常量：`GameStore.PrefKey`、`GiantDollRoom.WorldSaveKey` 改为 public；`GiantDollRoom.GeneratedCountSaveKey`、`OpeningSequenceUI.OpeningSeenPrefKey` 原本已 public。

## 隔离验收（不触碰正式存档）

在 `Logs/TrialCut` 副本里把产品名临时改为 `DeleteSaveQA_1227`，放入 `Assets/Editor/DeleteSaveProbe.cs`，`-executeMethod DeleteSaveProbe.Run -quit` 编译并实跑；`probe.txt` 为原件：

```
PASS
product=DeleteSaveQA_1227 company=Plush Reserve
PASS MenuItem=Tools/删除存档
PASS 非 Play 模式允许删除
PASS 删除4个进度键 removed=4 saveGone=True
PASS 保留语言/全屏/音量设置
PASS 空存档再次删除 removed=0
正式产品注册表属性名未变: True
```

- 正式产品 `HKCU\Software\Plush Reserve\亿万娃娃屋` 的属性名集合删除前后完全一致（测试只读写 `Plush Reserve\DeleteSaveQA_1227`）。
- 测试结束后已清掉 QA 产品名的 lang/fullscreen/volume 测试值；`TrialCut` 只是 `Logs/` 下的隔离副本，ProductName 的临时变更未进入主工程。
- 备注：因为只新增 Editor 菜单并改了 2 个常量访问级别，`0.2.16` zip 的玩家二进制无需变更，包内使用说明也不涉及此菜单。
