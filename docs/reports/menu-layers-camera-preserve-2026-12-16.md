# 设置/音效设置分层 + 操作说明入口 + 保留用户 Main Camera · 修订记录（2026-12-16）

> 追加（用户反馈「为什么开始游戏里的设置不把音效设置放上面」）：开始页 `SettingsModal` 顺序改为 **音效设置（上）→ 操作说明（中）→ 关闭（下）**，按钮位置互换，其余不变；`check-menu-run` 新增顺序断言（`音效设置.y > 操作说明.y > 关闭.y`）仍 **16 PASS / 0 FAIL**；重拍 `menu_01_settings.png`。本轮未重建场景，Main Camera 仍为用户值 `(0,4.4,-0.5)/yaw 0`（场景 mtime 19:01:27）。新压缩包 `Builds/PlushReserve-Windows-SettingsOrder-20261216.zip`（56,862,560 字节，SHA256 `197FB04FC650C2006B4F078DB4368C2E125EB609D94EFB59656FBFACC4F2B877`）；构建 0 错 0 警 112,989,564 字节；原生存活 92976 / 307.7MB / 退出 0。

## 一、用户反馈与落实

### 1）开始页「设置」里加操作说明；音效改成「音效设置」按钮并再套一层
- `SettingsModal` 改为三按钮菜单：**操作说明**（`SettingsHelp`，Sky 28）、**音效设置**（`SettingsAudio`，Mint 28）、**关闭**（`SettingsClose`，Strawberry 26）；不再有内联音量滑条/`SettingsVolume` 节点。
- 「操作说明」→ 现有 `HelpModal`（2×4 键帽/图标键位表不变）盖在设置上；关闭或 ESC **只关操作说明回设置面板**，设置仍在、开始页三按钮仍禁点、非暂停、timeScale 仍 0；再关设置才回开始页。
- 「音效设置」→ 嵌套 `AudioSettingsModal`（标题「音效设置」；仅「音效 N」Noto 粗体标签 + 0–100 整数滑条 +「返回」按钮；默认 80、奶油 Pill 底板+薄荷轨道+草莓填充+爱心圆钮、0 静音、读写引擎 `MasterVolume/SetMasterVolume`）。关闭/ESC → **回设置面板**；滑条 35/0/恢复、标签与引擎同步；与暂停音效设置共用同一模态与同一引擎值。
- 开始页 ESC 顺序：音效设置 → 操作说明 → 设置 → 开始页（开始页本身不暂停、timeScale 恒 0；开始三按钮在设置关闭后恢复可点）。

### 2）暂停菜单音效改成「音效设置」按钮再套一层
- 暂停菜单移除内联「音效 80」标签+滑条（无 `PauseVolume`）；标题下新增 **「音效设置」** 按钮（`PauseAudio`，Mint 28，`.13,.645–.87,.748`）。新顺序：标题「暂停」→ 音效设置 → 继续游戏 → [图鉴][操作说明] → 重新开始 → 退出游戏。
- 点击打开**同一个 `AudioSettingsModal`**（盖在暂停菜单上，`paused=true`、`timeScale=0`）；滑条 35/0/恢复、标签、引擎、重开读值；「返回」或 ESC → **回暂停菜单**（仍暂停、timeScale 0，不误触继续/重开）；从暂停打开的 `HelpModal` 关闭/ESC 仍回暂停。
- `HandleEscape` 顺序：`_gateSequence` 忽略 → 藏品详情 → 重开确认 → 开盒/商店 → AudioSettings → Help → 图鉴 → Settings → 胜利结算 → 暂停/继续；`IsBlockingOverlayOpen`/`LockInputs`/`PauseGame`/`SetBoxShopOpen`/`OpenGacha`/`CloseTransientOverlays`/`ShowStartScreen`/`StartGameFromMenu` 均接入 audio/help 层级；打开音频不改 `_paused`/`timeScale`/`_clawMode`。

### 3）「我刚改了 MainCamera 的设置怎么又被你改回去了？」
- **原因**：18:57 我为大门/暖光重建场景时，`GiantDollSceneBuilder.BuildMainScene()` 用默认常量覆盖了 `Main Camera` 的 `OrbitCameraController` 字段与 transform。抱歉。
- **现状**：**本轮没有重建场景、没有改 `Assets/Scenes/MainGame.unity`**（文件 mtime 仍为 19:01:27）。你当前保存的值保留并已用于本轮 Play/构建：`overviewFocus=(0,4.4,-0.5)`、`overviewYaw=0`、`overviewPitch=32`、`overviewDistance=45`、`clawFollow 48/26`、`topDown 82/31`、FOV 46；Main Camera 位置 `(0,28.25,-38.66)`，旋转 Euler(32,0,0)。本轮 Play 读回字段与相机位置一致。
- **防止再被覆盖**：`GiantDollSceneBuilder.BuildMainScene()` 清场前先 `CaptureExistingCameraPreset()`：扫描当前场景根物体 `Main Camera`（或挂 `OrbitCameraController` 的根，再按组件兜底）；读取 8 个机位字段 + `Camera` 的 `fieldOfView/nearClipPlane/farClipPlane/clearFlags/backgroundColor/allowHDR`；重建后 `ApplyCameraPreset()` 写回新相机并按字段重算 transform（字段为权威，不从旧 transform 反推）。只有当前场景没有 Main Camera 时才回退默认常量；`OrbitCameraController` 默认值与 Reset 行为未改。以后重建会沿用你在场景里的手调值；Play 时字段按现有逻辑生效。
- 用户场景里除 Main Camera 字段/transform 外，还有 Unity 保存时自动补的灯光 `UniversalAdditionalLightData` 等序列化差异；本轮一并原样保留并提交，未清理。

## 二、改动文件

- UI：`Assets/Scripts/UI/GameHUDController.cs`、`UIAcceptanceDiagnostics.cs`；`.tools/ui-boutique/check.csx`、`check-menu.csx`、`check-roam.csx`、`make-check-run.py`、三份 `*-run.csx`。
- 场景/编辑器：`Assets/Scripts/Editor/GiantDollSceneBuilder.cs`（仅相机保留 helper，未运行/未改场景）、`Assets/Scenes/MainGame.unity`（**用户自己的 Main Camera 改动 + Unity 自动灯数据，原样保留**）。
- 未改：`OrbitCameraController.cs`、`GameFlowController.cs`、`FirstPersonPlayerController.cs`、`EntranceDoorController.cs`、抓取物理/经济/固定价值/卡片/商店/自由区/钥匙/大门流程/存档键。

## 三、验收与产物

- **UI 验收**：全新 Play → `setup-100 → check-run`：**95 PASS / 0 FAIL**（`.tools/ui-base-check.txt`）；`check-menu-run`：**16 PASS / 0 FAIL**（`.tools/ui-menu-check.txt`）；`check-roam-run`：**16 PASS / 0 FAIL**（`.tools/ui-roam-check.txt`）；合计 **127 PASS / 0 FAIL**。覆盖设置三按钮/无内联滑条、设置→操作说明→回设置→ESC→设置→ESC→开始、设置→音效设置 35/0/恢复→返回/ESC 回设置、暂停无内联滑条+音效设置按钮+新顺序、暂停→音效设置→返回/ESC 回暂停且 timeScale=0、两入口共用引擎、暂停帮助回暂停、开始游戏、自由区/钥匙/大门等。
- **Play 实拍（均读图）**：`menu_01_settings.png`（设置：操作说明/音效设置/关闭）、`menu_02_settings_help.png`（设置内操作说明）、`menu_03_audio_start.png`（音效设置：音效 80+滑条+返回）、`menu_04_pause.png`（暂停：标题→音效设置→继续游戏→[图鉴][操作说明]→重新开始→退出游戏）、`menu_05_pause_audio.png`（暂停上的音效设置层）；手动验证 ESC 逐层：帮助→设置仍开、再 ESC→回开始页；开始页滑条 35/0/恢复 80 标签与引擎同步；暂停音频层打开后暂停保持、返回回设置/暂停。
- **Main Camera**：编译后/Play 前/Play 后字段与 transform 均为用户值 `(0,4.4,-0.5)/yaw 0 → cam (0,28.25,-38.66)`；场景 mtime 未变（19:01:27）。
- **物理/账本**：8/8、7/7。
- **构建**：Succeeded，**0 错误 0 警告**，**112,989,564 字节**；原生启动 1600×900、进程 88980、工作集 309.3MB、非黑 1.0、洋红 0、正常关闭退出码 0。构建直接使用当前场景（含用户相机值）。
- **交付包**：`Builds/PlushReserve-Windows-MenuLayers-20261216.zip`，**56,862,267 字节**，SHA256 `599683E8C229E97F887859ACE389B91921FE603537A3573D78C733EB1BC6022D`（含更新后的 `使用说明.md`）。
- **存档**：用户正式存档 **1,633,736 资金 / 24 抓获 / 24 开卡 / 0 仓库 / escaped=False / 世界 23 个 ID**；备份 `.tools/round7-*`，测试后恢复核对一致。

## 四、未验证 / 边界

1. **已丢失的历史机位无法恢复**：18:57 之前你改的那一版 Main Camera 值被构建器覆盖，没有版本记录；当前保留的是你 19:01 保存的 `(0,4.4,-0.5)/yaw 0`。如果还想调，直接改 `Main Camera → Orbit Camera Controller` 并 Ctrl+S；以后重建会沿用。
2. 构建器保留逻辑的“当前场景无 Main Camera 回退默认”只做了离线代码审查/离线编译，没有为了测试它而重建场景（避免再动用户场景）；`CaptureExistingCameraPreset` 的读取在当前场景已用字段/transform 核对一致，但真正再次执行重建未做。
3. 1024 本轮未单独截图；`check-menu`/`check-run` 对设置/暂停/音频布局做了全在面板内/不重叠/无溢出断言（1920 归一化）；实拍均为 1920。需要 1024 截图可补。
4. 音效无法试听；开始页设置与暂停音效设置共用同一模态/引擎值，滑条逻辑与 Play 手动 35/0/80 已验证；真实鼠标拖动仍未自动模拟（整条底板命中区）。
5. 操作说明从开始页打开时，暂停无关；从暂停打开时关闭回暂停。ESC 在开始页设置链只逐层收面板，不在开始页触发暂停。
6. 旧临时脚本 `.tools/volume-check.csx`/`settings-volume-check.csx`/旧 `ui-*-check` 镜像仍引用旧节点，未更新/未提交；当前自动验收入口为 `check-run.csx`、`check-menu-run.csx`、`check-roam-run.csx`。
7. 用户场景 diff 中包含 Unity 自动补的灯光 `UniversalAdditionalLightData` 等序列化数据（非本轮逻辑改动），随场景原样提交，避免再次丢失场景状态。
