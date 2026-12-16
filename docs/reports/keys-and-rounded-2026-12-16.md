# 操作说明键位表 + 圆角 9-slice 防拉伸 · 修订记录（2026-12-16）

## 一、用户反馈与落实

| 反馈 | 落实 | 验证 |
|---|---|---|
| 操作说明不是成段文字，要「一个键位图标对应后面描述」 | `HelpModal` 改为 **2 列 × 4 行键位表**：每格左侧键帽/图标，右侧一句短描述。`W A S D`→移动（自由区 / 天车）；`鼠标`→环视；`F`→接管/退出操控台；`空格`→下爪/停止；`C`→切换视角；`拖拽`+`滚轮`→转动/缩放；`ESC`→暂停/继续；`开盒`/`商店`图标（带小标签）→拆娃娃/买强化。键帽为奶油白键面+底部浅阴影+可可/草莓键字（WASD 四个独立键帽，F/C/ESC/空格/鼠标/拖拽/滚轮不同键宽），键字/描述最小 20/21；无长句、无冗余小字；关闭/ESC 回暂停、timeScale=0、层级不变。 | 读图 1920 `keys_01_help_1920.png`、1024 `keys_02_help_1024.png`、1600×720 `keys_03_help_1600x720.png`、1280×1024 `keys_04_help_1280x1024.png`：2×4 对齐、无溢出、无挤压。`check`：13 个键帽/图标、8 格、8 短描述（最长 12 字）、最小字号 20/21、无溢出、关键词齐全、ESC/关闭/层级保留。 |
| 圆角矩形拉伸时很奇怪，需要圆角部分不拉伸 | 新增 `RoundedSliceFitter`：所有圆角图保持 `Image.Type.Sliced` + `fillCenter`，按当前 rect 最小边与 Sprite 最大 border 自动设置 `pixelsPerUnitMultiplier`，四边 border 等比例且始终 ≤ min(宽,高)/2；在 `OnEnable`/`OnRectTransformDimensionsChange`/`OnTransformParentChanged`/`LateUpdate` 重算。Pill（border24）用于 20px 高 Track/Fill、32–45px 徽标/药丸/滚动条时成为半径=高度一半的真胶囊；面板/按钮保持固定圆角；短条/按钮/帮助格改尺寸后 multiplier 自动更新、恢复后还原。`GalleryUI.Panel` 统一挂载覆盖所有经 Panel 创建的圆角图；slider hit 单独挂载；圆形/星形/图标仍 Simple+preserveAspect。`_escapeFill` 从 `Pill + Image.Type.Filled` 改为 `Sliced Pill + 锚点宽度`（0% 隐藏、1% 两端圆头、50%/100% 半圆端）。 | 读图：1920/1024/1600×720/1280×1024 的键位表与暂停（`keys_05_pause_1280x1024.png`、`keys_06_pause_1600x720.png`）圆角一致、无拉扁；`check` 扫描活动态圆角图：抽卡/100连 718、HUD 10、开盒 21、商店 44、暂停 11、帮助 56、图鉴 216，全部 Sliced/fillCenter、有效 border ≤ min边/2、带适配；Track/Fill(20px) 与 PauseHelp/HelpCell 改尺寸自动更新通过；目标进度 0/1/50/100% 通过。 |

## 二、改动文件

- `Assets/Scripts/UI/RoundedSliceFitter.cs`（新增；+meta）
- `Assets/Scripts/UI/GalleryUI.cs`（Panel 统一挂载 fitter；保留旧 API）
- `Assets/Scripts/UI/GachaVisualStyle.cs`（新增 Keycap 9-slice 小键帽精灵等）
- `Assets/Scripts/UI/GameHUDController.cs`（HelpModal 键位表；`_escapeFill` Sliced 锚点；slider hit 挂 fitter 等）
- `.tools/ui-boutique/check.csx`（85 项断言）
- **未改**：数据/物理/经济/存档/场景/角色/相机/音效引擎；暂停滑条/帮助行为；卡片/抽卡/商店/图鉴内容（仅圆角渲染修复）。

## 三、验收与产物

- **编译**：0 错误；构建 `Succeeded`，**0 错误 0 警告**，**112,954,076 字节**（`docs/reports/windows-build-result.txt`）。
- **UI 验收**：全新 Play → `setup-100 → check`：**85 PASS / 0 FAIL**（`.tools/ui-round-check.txt`）；旧 74 项全部保留，新增圆角/进度条/键位表/尺寸自适应断言。
- **物理/账本**：`PhysicsAcceptance.Run()` **8/8**、`RunWorldAccounting()` **7/7**。
- **原生**：1600×900、进程 20940、工作集 309.6MB、非黑 1.0、洋红 0、正常关闭退出码 0。
- **交付包**：`Builds/PlushReserve-Windows-KeysRounded-20261216.zip`，**56,844,322 字节**，SHA256 `9F3CE329A0494E6DAA699742A7553289897B29754364B3D0F9393CAD46153D34`（含更新后的 `使用说明.md`）。
- **存档**：用户正式存档仍为 **150,955 资金 / 19 抓获 / 13 开卡 / 6 仓库 / 世界 17 个 ID**；备份 `.tools/round5-*`，所有测试后恢复并核对一致。
- **截图**：`keys_01_help_1920.png`、`keys_02_help_1024.png`、`keys_03_help_1600x720.png`、`keys_04_help_1280x1024.png`、`keys_05_pause_1280x1024.png`、`keys_06_pause_1600x720.png`（`Assets/Screenshots/`）。

## 四、未验证 / 边界

1. 圆角修复的真实观感已在 1920、1024、1600×720、1280×1024 截图检查；更极端的超宽/竖屏比例未逐一实拍（fitter 逻辑按 min 边自动适配，check 有尺寸变化断言）。
2. 操作说明键帽目前是文字键帽（鼠标/空格/拖拽/滚轮为文字胶囊键帽），不是手绘鼠标图标；W/A/S/D、F、C、ESC 是独立键帽；开盒/商店用了真实礼盒/购物袋图标。若你希望鼠标/拖拽/滚轮也换成图形图标，可以再做。
3. `check.csx` 现约 59KB，超过 MCP `execute_code` 单次 50,000 字符上限；Lead 用 `.tools/minify-csx.py` 去掉注释/空白后（约 45KB）执行，结果写入 `.tools/ui-round-check.txt`。脚本本身保留完整注释，运行方式不变（直接跑原脚本会超限，需要压缩或拆分）。
4. 音效听感仍无法试听；其他上一轮边界（场景亮度、抽卡动画逐帧/100连性能、Noto 伪粗体、商店长描述已删、图鉴锁卡两行、入口仅抓取 HUD）保持不变。
5. 键帽实际字体大小/对齐已在截图确认无溢出；极长本地化/不同系统字体回退未测。
