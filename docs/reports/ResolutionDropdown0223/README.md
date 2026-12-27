# v0.2.23：全屏开关改为「分辨率」下拉

日期：2026-12-27。QA 隔离工程 `Logs/TrialCut`（产品名 `TrialCutQA_1227`）；正式 Release `0.2.23`。

## 1. 改动

用户：把全屏开关改成下拉选择分辨率，默认还是全屏选项，其他选项是 1920×1080 等等分辨率。

- 设置页（开始页「设置」与暂停菜单「设置」共用同一个 `SettingsModal`）里：
  - 删除原 `SettingsFullscreen`「全屏：开/关」按钮；
  - 换成 **`SettingsResolution` 分辨率下拉字段**（右侧 ▼，展开后 ▲），下方弹出 **`SettingsResolutionList`** 选项列表（最后创建/展开时 `SetAsLastSibling`，盖住关闭按钮）；6 个选项按钮 `ResolutionOption0..5`。
- **选项（默认置顶「全屏」）**：`全屏`、`1920×1080`、`1600×900`、`1366×768`、`1280×720`、`1024×768`。
- 字段显示 `分辨率：<当前实际选项>`（如 `分辨率：全屏` / `分辨率：1920×1080`）；当前项薄荷绿高亮；选择后下拉自动收起、字段与偏好即时刷新；`Esc` 先收起下拉、再关设置；点字段可展开/收起；打开音效设置/操作说明/切换语言/关闭设置均会收起下拉；设置被其它流程直接隐藏时 `Update` 兜底复位；切英文后字段为 `Resolution: Fullscreen` / `Resolution: 1920×1080`，选项为 `Fullscreen` / `1920×1080` 等。
- 窗口行为（1920×1080 显示器实测）：

| 下拉选项 | 实际结果 |
|---|---|
| 全屏（默认） | `Screen=1920x1080 fullScreen=True mode=FullScreenWindow` |
| 1920×1080 | `Screen=1920x1080 fullScreen=False mode=Windowed` |
| 1600×900 | `Screen=1600x900 fullScreen=False mode=Windowed` |
| 1366×768 | `Screen=1366x768 fullScreen=False mode=Windowed` |
| 1280×720 | `Screen=1280x720 fullScreen=False mode=Windowed` |
| 1024×768 | `Screen=1024x768 fullScreen=False mode=Windowed` |
| 回全屏 | `Screen=1920x1080 fullScreen=True mode=FullScreenWindow` |

- **偏好/兼容**：
  - 新键 `CatchDoll_Resolution` = `fullscreen` / `1920x1080` / `1600x900` / `1366x768` / `1280x720` / `1024x768`；
  - 旧键 `CatchDoll_Fullscreen` 继续同步（全屏=1、窗口=0，保留兼容旧版本与删存档脚本）；
  - `GameSettings.Initialize` 启动读取并应用保存选项；全新/旧版全屏用户默认「全屏」；只有旧键「全屏：关」且没有新键的旧用户迁移成 1600×900 窗口；
  - 带 `-screen-fullscreen 0` 的 QA/快捷方式启动仍保持窗口（`Initialize` 提前返回不改模式）；下拉按真实窗口尺寸显示（例如 1600×900 / 1024×768）；
  - `CatchDoll_Resolution` 是设置项，不在删存档 4 个进度键里——删存档后仍保留分辨率。
- **截图**：`settings-default-fullscreen.png`（默认全屏设置页）、`dropdown-open-fullscreen.png`（展开 6 项）、`windowed-1920x1080-settings.png`、`windowed-1600x900-settings.png`、`windowed-1600x900-start.png`（1600×900 开始页）、`back-fullscreen-settings.png`、`dropdown-open-english.png`、`phase1-last-1600x900.png`、`restart-restored-1600x900-dropdown.png`、`phase2-back-fullscreen.png`、`settings-1024x768.png`、`dropdown-1024x768.png`、`windowed-1280x720-settings.png`、`phase4-1024x768-settings.png`；前后对比 `before-after-resolution.png`（旧「全屏：开/关」→ 新分辨率下拉）。

## 2. 代码

- `Assets/Scripts/UI/GameSettings.cs`：新增 `ResolutionOptions`（`全屏` + 5 个窗口分辨率，`1920×1080` 是首个窗口项）与 `ResolutionOption`；新增 `ResolutionPrefKey="CatchDoll_Resolution"`、`SavedResolutionIndex/CurrentResolutionIndex/CurrentResolutionLabel`、`SelectResolution(index)`；`ApplyResolution` 用 `Screen.SetResolution(w,h,Windowed)` 或 `FullScreenWindow`（当前显示器原生分辨率）；`Initialize` 迁移旧键并应用保存选项；保留 `IsFullscreen`、`DefaultFullscreen`、`FullscreenPrefKey`、`ToggleFullscreen`（旧接口，全屏↔1600×900）、`ResetInitializedForTests`。
- `Assets/Scripts/UI/GameHUDController.cs`：字段 `_settingsResolutionButton/_settingsResolutionLabel/_settingsResolutionArrow/_settingsResolutionOptions/_settingsResolutionList/_resolutionDropdownOpen`；新增 `ToggleResolutionDropdown/CloseResolutionDropdown/SelectResolutionOption/RefreshResolutionOptions`；`SyncSettingsLabels` 更新字段与高亮；`HandleEscape` 优先收下拉；`Update` 在设置被直接隐藏时兜底；`OpenAudioSettings/SetHelpOpen/SetSettingsOpen/ToggleLanguage` 收起下拉；内置自检改为要求 `SettingsResolution` + `SettingsResolutionList` + 6 项、且无 `SettingsFullscreen`。
- `Assets/Scripts/UI/GameLocalization.cs`：新增 `分辨率`/`分辨率：全屏`/`分辨率：1920×1080` 等 6 个字段条目与 `分辨率：` → `Resolution: ` 动态替换；`全屏` 已有 → `Fullscreen`。
- `Assets/Scripts/UI/UIAcceptanceDiagnostics.cs`、`Assets/Scripts/Editor/DeleteSaveMenu.cs`：把设置项文案「全屏」更新为「分辨率」。
- `ProjectSettings/ProjectSettings.asset` / TrialCut 构建器：`bundleVersion 0.2.23`。未改玩法、场景、画风、配表、经济/物理/存档键。
- 未新增 PlayerPrefs 存档/进度键；唯一新增偏好键 `CatchDoll_Resolution` 为设置项。

## 3. 验收（真实 QA 包，不碰正式存档）

新增 `.tools/cinema/ResolutionDropdownProbe.cs`，四阶段（产物 `Logs/TrialCut/res-1600`、`res2-1600`、`res3-1024`、`res4-1600`）：

- **Phase1（全屏启动，全新偏好）41 PASS / 0 FAIL**：默认 `1920x1080 fullScreen=True FullScreenWindow`、`prefRes=fullscreen`、旧键=1；旧开关节点不存在；字段默认 `分辨率：全屏`；6 选项文字=`全屏 | 1920×1080 | 1600×900 | 1366×768 | 1280×720 | 1024×768`、默认全屏高亮、列表最后 sibling；选 1920×1080→窗口 1920×1080；选 1600×900→窗口 1600×900；回全屏→1920×1080 FullScreenWindow；ESC 先收下拉再关设置；切英文/回中文；结束时留下 1600×900 偏好供 Phase2。runtimeErrors=0。
- **Phase2（无参重启，读取保存的偏好）9/0**：启动即 `1600x900 Windowed prefRes=1600x900 prefFull=0`；字段 `分辨率：1600×900`、高亮 1600×900；选全屏恢复 `1920x1080 FullScreenWindow`；旧键 `全屏=0` 迁移 `SavedResolutionIndex=2`。runtimeErrors=0。
- **Phase3（1024×768 窗口启动）10/0**：字段 `分辨率：1024×768`、当前项高亮、6 项全部可见且下拉列表完全在面板内、ESC 只收下拉。`dropdown-1024x768.png` 无文字/布局溢出。runtimeErrors=0。
- **Phase4（逐项点击全部窗口分辨率）24/0**：从全屏依次点选 **1920×1080 → 1600×900 → 1366×768 → 1280×720 → 1024×768 → 全屏**，每一项实际 `Screen.width×height` 与 `Windowed` 模式均匹配，字段/偏好/旧键/自动收起正确；最后回全屏 `1920×1080 FullScreenWindow`。runtimeErrors=0。
- 回归（1600×900 窗口启动，`-screen-fullscreen 0`）：`TrialProbe` 完整结尾 **47/0**、`gachaTrial` **59/0**。
- 未重跑物理/世界账本（本轮未改物理/存档）；未另点暂停菜单「设置」（与开始页共用同一个 `SettingsModal`/`SetSettingsOpen`，只走开始页入口实测）；UI 交互通过真实 `Button.onClick.Invoke()`（非 OS 物理鼠标）；仅在 1920×1080 显示器验证。

## 4. Release / 包 / latest / 上传

- Release：`Succeeded errors=0 warnings=0 bytes=183623550 time=00:00:09.4373346`；`Release/Assembly-CSharp.dll` 新增 `ResolutionOption` / `ToggleResolutionDropdown` / `CatchDoll_Resolution` / `SettingsResolution` / `Resolution: Fullscreen` 等，无 `ResolutionDropdownProbe`/`TrialProbe`/`FairgroundBuild`；保留 `ToggleFullscreen` 等旧接口。
- 冒烟：`title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 Player.log 无 Exception/Error`；默认全屏启动后真实注册表出现 `CatchDoll_Resolution_h2367866114 = "fullscreen\0"`、旧键 `CatchDoll_Fullscreen_h4185310675 = 1`。
- 版本包：`Builds/PlushReserve-v0.2.23-Windows-20261227.zip`，**63,065,395 字节**，161 条目，`testzip=None`，SHA256 `70cc8126907bd2409012af719a0410e0efbf0e0c65545ad3c0c1ad04ccd40e33`；无 QA/构建脚本；含 `ThirdPartyNotices`；包内 `使用说明.md` 与 `docs/晴空游园会.md` 同字节（首行 0.2.23，无占位符）。
- **latest**：`Builds/PlushReserve-latest-Windows.zip` = 同字节/同 SHA256（`tools/release/make-latest.ps1`）。
- **FileZilla**：`home.ustc.edu.cn:/public_html/PlushReserve-latest-Windows.zip` 覆盖上传成功：`文件传输成功，传输了 63,065,395 字节（用时 148 秒）`，覆盖对话框选「覆盖(O)」→ 确定，远端大小 63,065,395，队列空；旧远端 0.2.0 版本包与本地全部旧版本包保留。截图 `filezilla-upload-0223.png`。
- 公开 URL：`http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`；HTTP HEAD `200 / Content-Length 63065395 / Last-Modified Sun, 27 Dec 2026 10:57:19 GMT`；从 URL 完整下载 63,065,395 字节（50.7 秒）SHA256 与本地完全一致（`70cc8126…d40e33`）。证据 `upload-latest-0223.txt`、`latest-http-download-0223.txt`。
- 说明：旧 0.2.22 版本包保留原样（latest 已被本轮 0.2.23 覆盖）；本轮未重跑工坊 `verify`（未改配表/工坊）。
