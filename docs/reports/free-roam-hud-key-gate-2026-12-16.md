# 自由区 HUD + 商店购物车 + 1亿钥匙飞入 + 大门开门结算 · 修订记录（2026-12-16）

## 一、用户反馈与落实

| 反馈 | 落实 | 验证 |
|---|---|---|
| 没进操控台时也要有上方资金/进度、右下角商店和开盒；只是没有 WASD/空格下爪 UI | `EnterFreeRoam` 保持 `_safeRoot` 激活：显示 TopHUD（资金/目标进度/幸运徽标）、EntryDock（开盒/商店）、FlyTokens、KeyBadge；只隐藏 `MovementDock`（WASD 摇杆）与 `DropDock`（下爪/空格键帽/状态）；仍显示 RoamRoot 准星与 ConsolePrompt。`EnterClawMode` 反向；`PauseGame`/`ResumeGame` 按 `_clawMode` 恢复；`ShowStartScreen` 隐藏。自由区可直接点开盒/商店（`SetBoxShopOpen` 去掉 `!_clawMode`）、在开盒 Tab 单开/十连/百开（`OpenGacha` 放开、按钮可点），关闭回自由区；`IsBlockingOverlayOpen` 阻塞玩家输入；`RoamRoot` 移到 SafeArea 之下避免准星盖弹层。 | 读图 `exit_01_roam.png`（1920）、`exit_08_roam_1024.png`（1024）：顶栏资金/进度+右下购物车/礼盒+准星/双臂；无摇杆/下爪。`check-roam` 16 项：自由区可见/隐藏、自由区开盒/商店/抽卡开合、暂停恢复、切区、开始页。 |
| 商店图标像锁，改一下 | `GachaVisualStyle.ShopIcon` 重画为**薄荷购物车**：斜把手+奶黄握把、上宽下窄薄荷车篮+奶油网格+奶黄篮口+爱心、连接杆+两轮（草莓轮毂）+星屑；节点名/精灵名不变，标签仍「商店」。 | `exit_01_roam.png`/`exit_08_roam_1024.png` 读图：明显是购物车；check 断言 ShopIcon 节点/精灵/82px 保比例。 |
| 获得1亿元时从「1亿元 UI」飞到我手里变成钥匙 | 删除顶栏 `Escape` 按钮（TopHUD 无按钮）。新增 `KeyIcon`（奶黄金钥匙、爱心柄环、草莓小丝带）与 `KeyBadge`（左下，150px 奶油贴纸+钥匙+「大门钥匙」）。达到 1 亿且未 escaped：金色星币从顶栏 Goal 文本中心沿弧线飞向 KeyBadge（1.2s unscaled），t≥0.5 变 `KeyIcon`；落点弹出/光环/脉冲、`PlayUpgrade`、一次性 Toast「1亿到手！大门钥匙已到手」；KeyBadge 在自由区/抓取区显示（左下摇杆右侧/下爪左侧/入口左侧，不重叠）；`escaped`/money<goal/重开隐藏；开卡舞台打开时延后到关闭；读档达标补播一次。 | 读图 `exit_02_keyflight.png`（飞行中：顶栏 1 亿 100%，token 在娃娃堆上方）、`exit_03_key.png`（KeyBadge+提示）、`exit_09_key_1024.png`；`check-roam`：飞行 token/KeyFlightKey=KeyIcon、Skip 后 KeyBadge、位置不挡摇杆/下爪/入口、钱<1亿隐藏并可重新达标飞入。 |
| 有钥匙时走到大门处可以交互打开 | **入口大门**改为可开：新增 `EntranceDoorController`（挂 `EntranceDoor`），门扇根 `门扇根L/R` 各带原门板/嵌板/铜框/踢脚/把手/把手珠/门缝线，`Open()` 左右各滑开 1.18m（0.9s SmoothStep），门外有 `门外暖光` 发光面（z=-30.12）与暖光点光源（渐亮 1.6）；`IsOpen/IsOpening/OpenProgress/SetOpenImmediate`。第一人称增加 `IsNearGate`（交互点 (0,0,-29.4)，半径 1.55m；出生点 1.90m 不触发，转身向门走约 0.35m 进入）。GameFlow 自由区：有钥匙且近门 → 提示「F  用钥匙打开大门」；按 F → `BeginGateOpenSequence()` 阻塞/隐藏入口与钥匙/忽略 ESC/不暂停 → `door.Open()` → 等 `IsOpen` → `ShowEscapeVictory()`。重开/清档门恢复关闭；通关存档门保持打开；`入口墙` 保留碰撞但外观拆为左右上段+门洞（关门时被门扇完全盖住）。 | 真实 VK_F 在门前：0.4s 时 `OpenProgress=0.64, IsOpen=False, escaped=False, 结算=False`；约 1.4s 后 `IsOpen=True, escaped=True, 结算=True, KeyBadge=False`；`Continue` 关闭后玩家控制恢复、KeyBadge 隐藏、门保持打开、自由区 HUD 仍在（`exit_04_gate.png` 提示、`exit_05_door.png` 开门暖光、`exit_06_victory.png` 结算、`exit_07_after.png` 继续收集后）；`Exit`/继续收集/阻塞由 `check-roam` 覆盖（BeginGateOpenSequence 忽略 ESC、ShowEscapeVictory、通关后自由区）。 |
| 打开后出结算画面 | 沿用现有 `VictoryModal`「成功逃离娃娃屋！」+ 累计成交/收藏旅程/抓获/开启/最高单件 +「继续收集」「重新开始」；`ShowEscapeVictory` 公开化，`MarkEscaped` 保存 `escaped`，`PlayVictory`；`escaped` 后 KeyBadge/开门提示消失；继续收集关闭后回自由区。 | `exit_06_victory.png` 已读图（标题、统计、按钮）；`check-roam` 断言结算标题/继续收集/ESC 可关/escaped/钥匙隐藏/入口恢复/通关后自由区。 |

## 二、改动文件

- UI：`Assets/Scripts/UI/GameHUDController.cs`、`GachaVisualStyle.cs`、`UIAcceptanceDiagnostics.cs`、`.tools/ui-boutique/check.csx`、`check-roam.csx`、`make-check-run.py`、`check-run.csx`、`check-roam-run.csx`。
- 场景/世界：新增 `Assets/Scripts/World/EntranceDoorController.cs`（+meta）；`Assets/Scripts/World/FirstPersonPlayerController.cs`（大门邻近；Lead 将 gateInteractRadius 默认 1.85→1.55）；`Assets/Scripts/Editor/GiantDollSceneBuilder.cs`（门扇根、门外暖光、入口墙门洞/分段外观）；`Assets/Scenes/MainGame.unity`、`Assets/Materials/Generated/Cream_OutsideGlow.mat` 等生成材质。
- 流程：`Assets/Scripts/GameFlowController.cs`（自由区有钥匙/近门提示、F 开门协程、门状态恢复/重开、通关结算衔接）；`CraneController.cs` 未改。
- 未改：抓取物理/经济/固定价值/卡片/商店内容/相机/操作说明/开始页/暂停滑条/存档键（`escaped` 沿用）。

## 三、验收与产物

- **UI 验收**：全新 Play → `setup-100 → check-run`：**102 PASS / 0 FAIL**（`.tools/ui-base-check.txt`）；`check-roam-run`：**16 PASS / 0 FAIL**（`.tools/ui-roam-check.txt`）；合计 **118 PASS / 0 FAIL**。两份 run 均 ≤47K 字符（46,551 / 13,757），需先 setup-100 再按顺序执行。
- **真实按键**：主存档 Play 中把 money 设为 1 亿（测试后恢复）→ 顶栏飞入 + KeyBadge；传送到门前（yaw 180）→ 提示「F  用钥匙打开大门」；真实 VK_F → 门滑开进度 0.64（0.4s）→ 门开 + 结算；Continue → 回自由区、控制恢复、门开、钥匙隐藏；开始页「退出游戏」本轮未重测（上轮已验证）。
- **物理/账本**：`PhysicsAcceptance.Run()` 8/8、`RunWorldAccounting()` 7/7。
- **构建**：首次构建出现 1 条“uncompiled code changes”警告；刷新/编译后重建 **Succeeded，0 错误 0 警告**，**112,985,480 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 63372、工作集 312.3MB、非黑 1.0、洋红 0、正常关闭退出码 0。
- **截图（均读图）**：`exit_01_roam.png`、`exit_02_keyflight.png`、`exit_03_key.png`、`exit_04_gate.png`、`exit_05_door.png`、`exit_06_victory.png`、`exit_07_after.png`、`exit_08_roam_1024.png`、`exit_09_key_1024.png`。
- **交付包**：`Builds/PlushReserve-Windows-KeyGate-20261216.zip`，**56,859,773 字节**，SHA256 `A6D235A0917F9D4A139A6A0ECF97807E0DFCF4EDB026204042C76A51406036AB`（含更新后的 `使用说明.md`）。
- **存档**：本轮开始前用户最新正式存档 **1,633,736 资金 / 24 抓获 / 24 开卡 / 0 仓库 / 世界 23 个 ID**；已备份 `.tools/round6-*`；测试中临时设置 money=1亿 / 门开 / escaped 后已整体恢复并核对一致（`escaped=False`、仓库 0、23 个世界 ID）。

## 四、未验证 / 边界

1. **读档时 money≥1亿 补播**：逻辑上进入游戏/关闭开卡舞台后会补播一次 key 飞入（`TryStartKeyPresentation`）；本轮用测试入口与实时达标验证，未单独用“1亿存档重进”实拍；`escaped=True` 读档时门由 GameFlow.Initialize 直接 `SetOpenImmediate(true)`，未实拍重进。
2. **门后不可穿行**：`入口墙` 碰撞体保留（仅外观拆门洞），开门即进入结算，不需要穿门；继续收集后门保持打开但玩家仍不能走出门外（可再调碰撞，如需要可另开需求）。
3. **结算数值**：Play 测试中直接把 money 设为 1 亿，`totalEarned`/最高单件仍是原存档数据（结算统计按实际记录显示）；真实游玩到 1 亿时按实际累计。
4. 音效仍无法试听；钥匙落点 `PlayUpgrade`/结算 `PlayVictory` 只触发未听；真实鼠标点击入口/门（本轮入口开合由 check-roam 的按钮点击 + 真实 F 覆盖，没逐个用鼠标点）。
5. 门开动画受 `Time.deltaTime`；`_gateSequence` 期间 ESC 无效（check 覆盖）；暂停/继续收集后钥匙/提示显隐已核对。
6. `入口墙` Renderer 被禁用（保留碰撞与名字），外观为 `入口墙段_左/右/上`；旧场景检查如按 `入口墙` Renderer 断言需同步。
7. 自由区可开盒/商店/抽卡后，`GachaStage` 的“再拆”等仍按原逻辑；入口/顶栏在开卡舞台时被其全屏遮罩覆盖（属正常层级）。
