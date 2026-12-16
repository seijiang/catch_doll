# ESC 操作说明 + 音量滑条 + 去横梁/相机下移 · 修订记录（2026-12-16）

## 一、用户反馈与落实

| 反馈 | 落实 | 验证 |
|---|---|---|
| ESC 菜单里加一个操作说明 | 暂停菜单新增 `PauseHelp`（天蓝「操作说明」）→ `HelpModal` 六行操作：自由区 WASD/鼠标/F 接管；抓取 WASD/摇杆/空格/下爪/停止；C 切换视角、鼠标拖拽、滚轮；抓取中 F 退出需等结算；ESC 暂停/继续；右下角开盒/商店与待开启娃娃。字号 ≥20、无小字；关闭或 ESC 回暂停，暂停保持 `timeScale=0`；图鉴层级不变。 | 真实 VK_ESC：帮助→暂停（`paused=True, timeScale=0`）→再按 ESC 继续（`paused=False, timeScale=1`）；`check` 74 PASS / 0 FAIL 含帮助开关、ESC、层级、最小字号、关键词、无溢出。 |
| 音效给 0–100 滑条，默认 80，放最上面、不和图鉴挤 | 暂停面板标题下最上方：「音效 80」标签 + `PauseVolume` 滑条（奶油底板、薄荷轨道、草莓填充、爱心圆钮）；移除 `PauseSound` 开关；顺序：标题→音效标签→滑条→继续游戏→[图鉴][操作说明]→重新开始→退出游戏。`ProceduralAudioEngine` 新增 `DefaultMasterVolume=80`、`MasterVolume`、`SetMasterVolume(int)`、`IsMuted`（≤0）；`AudioListener.volume` 即时生效并保存 `CatchDoll_SfxVolume`；0=静音；旧 `CatchDoll_Muted` 不再使用。 | 实测滑条 min0/max100/旧值80；设 35→引擎35、标签「音效 35」；设 0→引擎0、标签「音效 0」；恢复 80→标签「音效 80」、`AudioListener.volume=0.8`；`check` 排布断言（标题→标签→滑条→继续→[图鉴][操作说明]→重开→退出）通过、无文字溢出。 |
| 抓娃娃夹子挂在长条上，把长条去掉直接挂着 | 删除 `移动横梁` 主结构/饰带/灯带与 `轨道电动小车` 机身/金边/格栅/编号/车灯共 9 个可见物体；保留空 Transform `移动横梁`/`轨道电动小车` 引用（CraneController 不空引用）；保留 `卷扬钢索`，吊索顶 `RailY-0.08≈19.52` 贴近玻璃顶，夹爪与吊索直接悬挂；侧墙蓝轨/玻璃竖梃/细边保留；物理/坐标/路径/Chute 不变。 | 重建后读图 `esc_02_claw.png`：无长横梁/小车，夹爪+吊索直接悬于上方；对象名构建已验证；物理红线 8/8、世界账本 7/7。 |
| 抓娃娃摄像头默认视角往下移一点 | `OrbitCameraController.Overview`：focusY 4.8→4.4、pitch 35→32、distance 47→45（相机高度约 31.8→28.3，更平视）；拖拽 pitch 下限 32→28；C 切换视角/ClawFollow/TopDown/输入锁定不动；场景初始 Main Camera 同步。 | 读图 `esc_02_claw.png`：机位更低更平视，招牌/金额/娃娃堆/传送门/左下操作员与操控台仍可见；1024 暂停/帮助正常。 |

## 二、未改与边界

- **未改**：抓取物理（铰链/接触/摩擦/无吸附/方形收集/出口禁夹/提前收爪）、价格/概率/经济、存档键、卡片/抽卡流程（除暂停/帮助/音量）、场景布局/碰撞/坐标/Chute、第一人称 F 流程、自由区不显示开盒/商店入口。
- **键盘调音量**：uGUI `Slider` 用 `wholeNumbers=true`，键盘←→未做自定义步长；鼠标点击/拖动整条可用（滑块命中区=奶油底板整条）。本轮未验证真实鼠标拖拽，只验证了 `slider.value` 与引擎/标签联动及真实 ESC。
- **音效听感**：仍无法试听；0=静音、35/80 音量与持久化已用数值验证，实际听感需你实机确认。旧 `CatchDoll_Muted` 偏好不再生效（首次走默认 80 或已存 `CatchDoll_SfxVolume`）。
- **吊索**：`SyncCarriage` 电缆粗细仍 0.06，俯瞰中较细；如觉得太细可改 0.085–0.10；顶端 19.52 已贴近玻璃顶 19.55，部分进入顶栏下沿。
- **机位**：当前是「相机整体下移/更平视」一版（pitch 32、focusY 4.4、distance 45）；若你指的是「视图中心往下平移」（更多看底部、少看顶部），可再调 focusY/pitch，或给第二档 pitch 30–31/focusY 4.0–4.2。读图未出现招牌被顶栏遮挡或操作员被按钮挡。
- **建筑/场景**：`龙门侧轨` 蓝色侧轨仍在两侧上方（不是横跨长条）；如也想去掉可再提。
- **存档**：本轮开始前用户已继续游玩，最新正式存档为 **150,955 资金 / 19 抓获 / 13 开卡 / 6 仓库 / 世界 17 个 ID**（含 1782、1783、1557、1723、1546、1051、1736、1545、1327、1547）；已备份 `.tools/round5-*`，所有测试后恢复并核对一致。新的音量偏好 `CatchDoll_SfxVolume=80` 为本轮首次写入。
- **临时锁**：本轮 `StartWindows` 预约后 `SessionState` 构建锁曾卡住（构建未真正开始），Lead 清掉 `CatchDoll_WindowsBuildRunning` 后直接反射调用私有 `Build()` 成功；不影响交付包内容。

## 三、验收与产物

- **UI 验收**：全新 Play → `setup-100 → check`：**74 PASS / 0 FAIL**（`.tools/ui-esc-check.txt`）。
- **真实按键**：全新 Play 真实 VK_ESC：操作说明打开时第一次 ESC→关帮助回暂停（timeScale 0）；第二次 ESC→继续（paused=False, timeScale=1）；帮助面板/暂停菜单实拍 1920 与 1024。
- **物理/账本**：`PhysicsAcceptance.Run()` **8/8**、`RunWorldAccounting()` **7/7**。
- **构建**：`Succeeded`，**0 错误 0 警告**，**112,951,004 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 56484、工作集 304.6MB、非黑 1.0、洋红 0、正常关闭退出码 0。
- **截图**：`esc_02_claw.png`（无横梁/新机位/抓取 HUD）、`esc_03_pause.png`（1920 暂停：音效滑条置顶+图鉴/操作说明）、`esc_04_help.png`（1920 操作说明）、`esc_05_pause_1024.png`、`esc_06_help_1024.png`；开始页/自由区/操控台沿用 `cute_01_start`、`cute_02_birth`、`cute_03_console`。
- **交付包**：`Builds/PlushReserve-Windows-ESCVolume-20261216.zip`，**56,841,296 字节**，SHA256 `D3C947CD9F5A0354448CFE0A11A85B8FA2C7EE3C0B0C0A5BC65E65A64F5B9CB3`（含更新后的 `使用说明.md`）。
