# 开场演出与本地化 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task.

**Goal:** 为亿万娃娃屋加入可跳过的第一人称开场、可靠全屏设置、中文/英文切换和 Steam 语言回退。

**Architecture:** `GameLocalization` 作为无依赖的本地化服务，使用 PlayerPrefs 保存语言和全屏模式。`OpeningSequenceUI` 是挂在 HUD Canvas 上的可跳过协程层，只处理字幕、淡入淡出和蓝兔视觉，不修改 GameFlow 的抓取状态。GameHUDController 继续作为设置栈的唯一入口。

**Tech Stack:** Unity 2022.3.62f3c1, uGUI, TextMeshPro, PlayerPrefs, Unity C#。

---

### Task 1: 本地化与设置状态

**Files:**
- Create: `Assets/Scripts/UI/GameLocalization.cs`
- Modify: `Assets/Scripts/UI/GameHUDController.cs`
- Modify: `ProjectSettings/ProjectSettings.asset`

- [ ] 创建 `GameLanguage` 枚举、PlayerPrefs 键、中文/英文字符串表，公开 `Current`、`SetLanguage`、`Text`、`DetectDefaultLanguage`。
- [ ] Steam 读取只用反射查找 `Steamworks.SteamApps.GetCurrentGameLanguage`。不存在或调用失败时读取系统 UI 语言，系统语言不是中文时使用 English。
- [ ] 用 `Screen.fullScreenMode = FullScreenMode.FullScreenWindow` 作为默认值，设置按钮刷新时读取 `Screen.fullScreenMode` 和 `Screen.fullScreen`，显示真实结果。
- [ ] 开始页和暂停菜单的设置共用一个 `BuildSettings` 入口，移除动效按钮并加入语言按钮。

### Task 2: 第一人称开场层

**Files:**
- Create: `Assets/Scripts/UI/OpeningSequenceUI.cs`
- Modify: `Assets/Scripts/GameBootstrap.cs`
- Modify: `Assets/Scripts/GameFlowController.cs`
- Modify: `Assets/Scripts/UI/GameHUDController.cs`

- [ ] 创建 Canvas 覆盖层，按 0.8/1.4/1.6/2.2/1.8/1.8 秒阶段播放眼睑、失焦、蓝兔弹入、字幕、星屑和消失。
- [ ] Esc、空格、Enter、鼠标左键在协程中调用 `Skip`，恢复输入和 UI。
- [ ] 新存档由 `PlayerPrefs` 新键判断，已有存档直接进入 FreeRoam。演出结束调用现有 `EnterFreeRoamInternal`。
- [ ] 蓝兔使用 `GachaVisualStyle.PlushDollIcon`，不创建碰撞体，不改变相机和角色位置。

### Task 3: 回归与交付

**Files:**
- Modify: `docs/晴空游园会.md`
- Create: `tools/Opening/check_opening.py`

- [ ] 编译并读取 Console error。
- [ ] 跑旧 UI 171 项、物理 26/26、世界 7/7。
- [ ] 运行新存档和已有存档的开场截图，验证跳过和设置状态。
- [ ] 构建 Windows 包、CRC 校验、原生启动和退出码检查。
- [ ] 提交 main 并推送。
