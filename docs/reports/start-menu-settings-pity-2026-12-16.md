# 开始页三按钮 + 设置面板 + 去保底提示 · 修订记录（2026-12-16）

## 一、用户反馈与落实

| 反馈 | 落实 | 验证 |
|---|---|---|
| 离 5★ 保底还有几抽、6★ 保底还有几抽的提示去掉 | 开盒 Tab `StashTicket` 删除 `_pityText`/`Pity` 与 `_pityText` 刷新赋值、`TicketRule` 分隔线；整个 UI 不再有显示「保底」的 TMP（仅代码注释/诊断文本提及）；票面重排：`StashKicker` .06,.79–.50,.91、`StashCount` 大数字区 .05,.11–.66,.79、`StashEmpty` .05,.10–.68,.80、右侧徽章组居中放大（EmblemGlow .69,.11–.97,.89、EmblemDisc .72,.16–.94,.84、EmblemPlush .758,.26–.902,.74、小爱心同步）。**保底机制保留**：`GameStore.pity5Counter/pity6Counter`、10 抽 5★/45 抽 6★ 规则不变。 | `start_05_open_tab.png` 已读图：待开启娃娃 2只 + 右侧小熊徽章，无保底行/无分隔线、无空洞；`check` 断言无 `Pity`/`TicketRule` 节点、TMP 无「保底」；保底计数 9/19→0/0 仍推进（仅数值、不显示）。 |
| 开始游戏界面的 WASD 移动什么的去掉，改成开始游戏、设置、退出游戏三个按钮，可以改一下排版 | 删除 `ControlsBar`/`Controls` 整条（WASD 移动/鼠标环视/F 接管）及开始页任何操作提示；保留品牌「亿万娃娃屋」+ tagline。开始卡片三按钮：`StartGame`「开始游戏」主按钮（KuaiLe 40，锚点 .25,.245–.75,.365）、`StartSettings`「设置」（Butter/28，.25,.095–.48,.205）、`StartQuit`「退出游戏」（PinkSoft/28，.52,.095–.75,.205）。 | 读图 `start_01.png`（1920）、`start_03_start_1024.png`（1024）：三按钮在卡片内、不重叠、无底部提示条；原生 `docs/reports/windows-player-startup.png` 为同一排版；`check` 断言无 ControlsBar/Controls/WASD/鼠标/接管/保底/环视、三按钮字号 40/28/28≥26、无溢出、卡片内、不重叠。 |
| 设置按钮 | `SettingsModal`（`MenuRoot` 最后一个子节点，盖在开始页上）标题「设置」，内容仅 **音效 0–100 滑条**（默认 80；奶油 Pill 底板+薄荷轨道+草莓填充+爱心圆钮；标签 `SettingsVolumeLabel`「音效 N」Noto 粗体；0=静音；读写 `ProceduralAudioEngine.MasterVolume/SetMasterVolume`，与暂停滑条共用引擎值）+ 底部「关闭」。打开时开始页三按钮 `interactable=false` 且全屏遮罩拦截；ESC 优先关设置回开始页；非暂停态、timeScale 保持开始页的 0；关闭后恢复按钮。 | 读图 `start_02_settings.png`（1920）、`start_04_settings_1024.png`；Play 实测滑条 min0/max100/旧值80：设 35→引擎 35/标签「音效 35」；设 0→引擎 0/标签「音效 0」/静音；恢复 80→`AudioListener.volume=0.8`；真实 VK_ESC 关设置回开始页（设置=False、开始页=True、开始按钮可点、暂停=False、timeScale=0）。 |
| 退出游戏按钮 | 开始页 `StartQuit` 调用现有 `QuitGame()`（不额外确认）。 | 编辑器 Play 中点击 `StartQuit`：Play 变为 False；构建的原生退出由 `verify-player.ps1` 正常关闭退出码 0 验证（未用原生窗口点该按钮）。 |

## 二、改动文件

- `Assets/Scripts/UI/GameHUDController.cs`（删 ControlsBar、开始页三按钮、SettingsModal、去 Pity/票面重排、ESC/Lock/Blocking 接线）
- `Assets/Scripts/UI/UIAcceptanceDiagnostics.cs`（开始页/设置/开盒断言更新）
- `.tools/ui-boutique/check.csx`、`check-run.csx`、`make-check-run.py`（101 项）
- 保底/经济/场景/相机/物理/数据未改；`GameStore` 未动。

## 三、验收与产物

- **UI 验收**：全新 Play → `setup-100 → check-run.csx`：**101 PASS / 0 FAIL**（`.tools/ui-start-check.txt`）；旧 89 项 − 1 条旧开始页底部提示断言 + 新增 12 项（无保底展示、保底计数仍推进、开始页无提示/三按钮布局、设置开关/滑条/联动/关闭/ESC/重开读值/点击开始游戏进入等）。
- **真实操作**：开始页点击设置 → 滑条 35/0/80 联动 → 真实 VK_ESC 回开始页；开始页点击退出游戏停止编辑器 Play；设置打开时开始页按钮禁点。
- **物理/账本**：8/8、7/7。
- **构建**：首次构建因资产刷新未完成出现 1 条“uncompiled code changes”警告；刷新/编译后重建 **Succeeded，0 错误 0 警告**，**112,867,968 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 42644、工作集 310.2MB、非黑 1.0、洋红 0、正常关闭退出码 0。
- **截图（均读图）**：`start_01.png`、`start_02_settings.png`、`start_03_start_1024.png`、`start_04_settings_1024.png`、`start_05_open_tab.png`；原生 `docs/reports/windows-player-startup.png`。
- **交付包**：`Builds/PlushReserve-Windows-StartMenu-20261216.zip`，**56,787,811 字节**，SHA256 `F4E8B02AC8C0AD0A34DA426682DA51EF4FD82281D22A9FF0C7C233AF0F06ECCC`（含更新后的 `使用说明.md`）。
- **存档**：本轮开始前用户已继续游玩，最新正式存档 **1,633,736 资金 / 24 抓获 / 24 开卡 / 0 仓库 / 世界 23 个 ID**；已备份 `.tools/round6-*`，所有测试后恢复核对一致（临时加的 2 只验收娃娃已移除）。

## 四、未验证 / 边界

1. 设置滑条鼠标拖拽依赖整条奶油底板命中区（逻辑/`slider.value`/引擎/标签已验证），真实指针拖动未自动模拟；键盘←→因 uGUI `wholeNumbers` 不保证可用。
2. 音效听感仍无法试听；设置与暂停共用同一 `CatchDoll_SfxVolume`（默认 80）。
3. 退出游戏：编辑器 Play 点击已验证会停止；原生构建里该按钮未人工点击，只验证了进程正常启动/关闭。
4. 开始页不再有任何操作提示；操作说明仍在 ESC 暂停菜单（8 格键位图标表，含 ESC 说明；UIAcceptanceDiagnostics 的 ESC 豁免范围不变）。
5. 保底机制内部仍生效，只是不显示剩余抽数；`check` 用 9/19→0/0 验证计数继续推进。
6. 本轮未改相机/场景/定价/卡面/固定价值逻辑；此前边界（旧 `bestCond` 不展示、`check.csx` 超长需跑 `check-run.csx`、音效无法试听等）保持。
