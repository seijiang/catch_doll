# 0.2.16 开场与新版结局验收

日期：2026-12-27。隔离工程 `Logs/TrialCut`，测试产品名 `TrialCutQA_1227`，**不读写玩家存档**。主工程未运行 Unity MCP（已断开），编译统一走隔离工程的 `FairgroundBuild.Refresh/Test/Release`。

## 1. 本轮实现

- `Assets/Scripts/UI/OpeningSequenceUI.cs`：左键 `AdvanceSubtitle()` 只推进当前对白到句末（独立 `_skippedTime` 推进醒来/起身镜头，跳句不会让视角瞬移）；无字幕/字幕间隙点击无效，连点不跳段；Esc/空格/回车整段跳过保持不变。5 句对白保留原句，增加不同色署名 `我：`（暖金）/`?：`（清蓝），英文 `Me:` / `?:`；蓝兔仍用原 `PlushDollIcon`。
- `Assets/Scripts/UI/EndingSequenceUI.cs`：全部重写为约 25.6 秒的分镜时间轴（无解说字幕）：
  - 金币从屏幕四周旋入，逐枚落在圆环/柄/两枚齿上 → 拼出钥匙轮廓 → 实心金钥匙；钥匙沿弧线飞到大门；镜头从玩家当前位置转向并推近入口门；
  - 门打开时暖白光照亮门缝并向两侧扩散、镜头穿入白光；白光最亮时切入独立试炼室 `(0,-150,0)`；
  - `TrialChamber`（`Assets/Scripts/World/TrialChamber.cs` + `Assets/Resources/TrialChamber.shader`）：冷青灰金属试炼室，四面铁门 `TrialDoor_0..3`（牌号 01–04）、红色警示灯、黄黑警示条、通风栅、管线、顶灯与地面警戒环/反射；镜头依次带出 04→01→02→03 四门，落锁声配合；
  - `TrialSidearm`（`Assets/Scripts/World/TrialSidearm.cs`）：奶油手套+粉色罗纹袖口，原创低多边形手枪（暗蓝、橙黄、青色瞄点）；举枪、翻腕检查、持稳、抬头；
  - 原蓝兔 `TrialNarrator` 再次弹出说两句：`欢迎来到新的试炼`、`试着活下来吧`（青蓝 `?：` 署名）；
  - 硬切黑屏 → `敬请期待` 淡入 → 到 `Total` 通过 `GameHUDController.QuitGame()` 自动 `Application.Quit()`；`GameFlowController` 在 `FlowMode.Ending` 不再回自由区/旧目标。
  - `TrialFoley`（`Assets/Scripts/Audio/TrialFoley.cs`）：金币落点/钥匙靠拢轻响、穿门气流、重门落锁、举枪/翻腕金属声、切黑屏重响（程序合成）。
- `Assets/Scripts/UI/GameHUDController.cs`：达标优先接管（不再要求手动关结果页）；开盒越线时先展示最后一批奖励（`GachaStageUI.ShowFinalReceipt()`，约 1.65s）再收 HUD 并播片尾；立即写盘 `MarkEscaped()`；`_gateSequence` 锁住 ESC/Tab/暂停/点击/开盒；`_safeRoot` 延后到自动揭晓结束再隐藏（修复初版 `Coroutine couldn't be started because GachaOverlay is inactive`）。
- `Assets/Scripts/UI/GachaStageUI.cs`：`ShowFinalReceipt()` 自动全翻、禁用再拆/领奖按钮，等待动画接管；`_finalReceipt` 时 Update 不再响应 ESC 等输入。
- `Assets/Scripts/World/FirstPersonPlayerController.cs`：`BeginEndingPose()` 只交出相机控制权，删除旧“自动走向门”的 lerp；`GameFlowController.cs` 在 `FlowMode.Ending` 直接 return，不再触发旧 F 开门或回自由区。
- 配表：新增 `我：`、`欢迎来到新的试炼`、`试着活下来吧`、`敬请期待` 4 条双语词条（`Assets/Resources/Config/localization.json`、`GameLocalization.cs`、`builtin-keys.json`、`translation-memory.json`）。当前真实数据 52 件 / 49 类别 / 269 本地化（表内 120 + 通用 149）/ expectedAmount=1；`serve.py --check` 通过。0.2.15 预期金额功能保留。

## 2. 验证结果（全部为最终代码）

| 项目 | 结果 |
|---|---|
| 旧版对照（改前，`Logs/TrialCut/Red`） | `FAIL 左键有独立逐句入口`，exit 3（复现旧版单点整段跳过） |
| 1600×900 中文 | **49 PASS / 0 FAIL**：逐句点击、署名、空档连点、开盒越线自动演出、四门、持枪、两句对白、黑屏、自动退出 |
| 1920×1080 中文 | **49 PASS / 0 FAIL**（无溢出） |
| 1024×768 中文 | **49 PASS / 0 FAIL**（无溢出） |
| 1024×768 英文 | **47 PASS / 0 FAIL**（`Me:` / `?:` / 两句英文 / `Coming Soon`，无溢出） |
| 逐句点击专项 1600 / 1024 | 各 **18 PASS / 0 FAIL**（无字幕点击无效、连点不跳段、五句后交还控制） |
| Esc 整段跳过 | **1 PASS / 0 FAIL**（跳过且不打开暂停） |
| 独立进程重启 | **4 PASS / 0 FAIL**（开始按钮=自由模式、无目标栏、金额保留、不再播开场/结尾、恢复控制） |
| 正式 Release | `Succeeded errors=0 warnings=0 bytes=183633654 time=00:00:10.11` |
| Release 冒烟 | title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0；Player.log 无 Exception/NullReference/Error |
| 物理 / 世界账本 | 26/26、7/7（`physics.txt`） |
| 配表 | `serve.py --check` 通过（52/49/4/6/2/269 + expectedAmount 1 亿）；`extract-localization.py --check` 通过（308 精确词条、260 匹配 + 48 翻译记忆旧词条、表内 120、内置通用 149）；工坊 `--no-browser` 740 通过/0 失败/3 跳过（跳过浏览器项） |

合计本轮演出专项：**235 PASS / 0 FAIL**（49+49+49+47+18+18+1+4）。

- 预览视频：`Builds/TrialCut-Preview-20261227.mp4`（1280×720，H.264，30fps，2230 帧，74.33 秒实时录制；从开场点击推进、自由区、到大奖触发→片尾→退出；抽帧总览见 `preview-sheet.png`）。
- 工程内 `Assets/Scripts/World/TrialChamber.cs`、`TrialSidearm.cs` 由独立子任务完成后在隔离工程实装；`TrialProbe.cs` 仅复制进 `Logs/TrialCut/Assets/QA`，不进正式包。

## 3. 证据文件

- `v2-gachaTrial-results.txt`（1600 中文）、`v3-1920-results.txt`、`v3-1024-results.txt`、`v2-enTrial-results.txt`、`v2-resumeTrial-results.txt`、`v2-clickTrial-results.txt`、`v2-escTrial-results.txt`、`v3-click1024-results.txt`。
- 关键实拍（1600）：`intro-1.png`（我：这是哪？/暖金）、`intro-3.png`（?：欢迎来到巨型娃娃屋/清蓝+蓝兔）、`receipt.png`（开盒最后一批奖励）、`gather.png`、`key-silhouette.png`（金币正在拼钥匙轮廓）、`key.png`、`flight.png`、`door.png`（暖白光从门缝溢出）、`white.png`、`door04.png`、`door01.png`、`door02.png`、`door03.png`、`room.png`、`lift.png`（翻腕）、`armed.png`（持稳后 03 门前）、`welcome.png`、`survive.png`、`cut.png`、`card.png`（敬请期待）。
- 其它分辨率：`en-welcome.png`、`en-survive.png`、`en-card.png`、`en-intro-1.png`（1024 英文）；`1920-room.png`、`1024-room.png`。
- 重启自由模式：`free-start.png`（按钮=自由模式）、`free-play.png`（无目标，仅金额）。
- `preview-sheet.png`、`release-smoke.txt`。

## 4. 已知边界 / 未做

- 新试炼室与手枪**仅是结尾一次性演出**，不支持走动/开枪/交互，也不提供探索；不新增 FPS 玩法。
- 没有做真人长时间试玩；程序化音效未做主观混音审听（受自动验收环境限制，仅验证不报错/流程时间点）。
- 0.2.15 的 5 亿模式仅在 0.2.15 旧结尾构建里做过 goalprobe（`docs/reports/ExpectedAmount0215/goalprobe-5yi-log.txt`）；新结尾实测默认 1 亿（共用动态 `GoalMoney`，未单独在 5 亿下实跑新结尾）。
- 0.2.15 的配表工坊浏览器全量回归在本次收尾时间内未跑完（`--no-browser` 740/0/3 通过；上一版 0.2.14 全量 997/0/0 通过）；本轮 4 条词条的 `serve.py --check` / `extract --check` 通过，运行时不改工坊数据流。
