# 0.2.18 开盒越线不抢结尾、收钱离场后触发验收

日期：2026-12-27。隔离工程 `Logs/TrialCut`（`TrialCutQA_1227`，不碰玩家正式存档），QA 脚本 `.tools/cinema/TrialProbe.cs`、`.tools/cinema/ClaimGateProbe.cs` 复制到 `Assets/QA/` 后随 `FairgroundBuild.Test` 构建。

## 1. 问题根因

- `GameHUDController.Update()` 每帧调用 `TryStartEndingSequence()`；0.2.16/0.2.17 的守卫只有 `!_started || _paused || _gateSequence || IsOpeningActive`，**没有排除 `_gachaStage.IsOpen`** 等弹层。
- 开盒 `ExecuteGachaPull` 入账后若 `money >= GoalMoney`，下一帧就 `BeginEndingSequence()`；`PlayEnding()` 再调用 `GachaStageUI.ShowFinalReceipt()`：`SkipPresentation()`→`TriggerDollBurst()`+`RevealAllCards()`，隐藏「再拆/收钱离场」、禁用面板，等 1.65 秒后关闭舞台并开始结尾 → 拆封/逐张翻牌被跳过，也不用等玩家点「收钱离场」。

## 2. 修复

- `GachaStageUI`：删除 `_finalReceipt`、`ShowFinalReceipt()`；`Update()` 恢复 `if (!IsOpen) return;`。正常拆封、`PresentCards()` 逐张翻牌、`RefreshFooter()`、`收钱离场`/`再拆`/`全翻`/跳过按钮全部保留。
- `GameHUDController.TryStartEndingSequence()`：恢复 0.2.15 时期的弹层守卫——`IsOpeningActive`、`_gachaStage.IsOpen`、`_boxShopModal`、`_collectionModal`、`_helpModal`、`_audioModal`、`_victoryModal`、`_confirmModal`、`_settingsModal`、`_collectionDetail.IsOpen` 任一为真都不抢触发。
- `OnStageClosed()`（`CloseInternal(true)` 时由 `收钱离场`/结果页 Esc 关闭触发）末尾调用 `TryStartEndingSequence()`：此时舞台已关闭，金额达标才 `BeginEndingSequence → MarkEscaped()`。`OpenAgain()` 走 `CloseInternal(false)` 不触发回调，所以「再拆」继续下一批且不进结尾。
- `PlayEnding()` 删除 `ShowFinalReceipt` 分支；只保留隐藏安全区 + `_ending.Begin`。
- 开盒入账/写盘时机不变（`ExecuteGachaPull → Notify`）；`escaped` 仍只在真正开始结尾时写。非开盒达标路径（`Update` 时无弹层）照常自动触发；0.2.17 的首次自由模式清理、ESC 重开保图鉴/保模式逻辑未改。
- 未新增/修改文案或配表；`ProjectSettings.bundleVersion` 升到 `0.2.18`。

## 3. 最终实机验收（0.2.18，同一 QA 包）

| 场景 | 结果 | 关键校验 |
|---|---|---|
| `TrialProbe -gachaTrial` 1600×900 中文 | **59 PASS / 0 FAIL** | 越线后 `IsEndingActive=false`、`escaped=false`、停在拆封页（`open-sealed.png`）、金额已入账（¥100,007,431+）；点礼盒后才拆封；翻牌完整 `1/1`、`t≈0.35s` 自然播完；结果页 1.05 秒不自动触发；「收钱离场」按钮可用、文案正确；点击后才 `escaped=true`、关闭舞台并进结尾；随后 49 项原有断言（输入锁、无解说、四门、持枪、蓝兔、敬请期待、自动退出）全过 |
| `TrialProbe -enTrial` 1024×768 | **47 PASS / 0 FAIL** | 英文开场/结尾回归；非开盒路径达标仍自动触发 |
| `TrialProbe`（中文普通路径）1024×768 | **47 PASS / 0 FAIL** | 非开盒 `money++` 达标仍自动触发；守卫不误拦 |
| `ClaimGateProbe -claimQA … again` 1600×900 | **17 PASS / 0 FAIL** | 2 只娃 + 起始 ¥99,999,999：首抽越线→结果页不触发、有「再拆」→点再拆进第二批且不触发→第二批结果页→点「收钱离场」才写 `escaped` 进结尾 |
| `ClaimGateProbe -claimQA … below` 1600×900 | **9 PASS / 0 FAIL** | 未达标（¥0 起抽）翻牌正常；收钱离场只关闭舞台、不进结尾、仍普通模式、目标栏显示、金额保持 ¥9,588 |
| `TrialProbe -resumeTrial` 1600×900 | **4 PASS / 0 FAIL** | 接 `-gachaTrial` 结尾自动退出后的存档：首启自由模式（`freeModeInitialized=true`、金额 ¥50,000、图鉴保留、无开场/结尾、恢复控制） |

**合计 183 PASS / 0 FAIL**（59+47+47+17+9+4）。

- 截图：`open-sealed.png`（越线后停在「点击拆开」拆封页）、`receipt.png`（完整 5★ 卡片 + 收钱离场按钮）、`again-first-results.png`、`again-second-results.png`、`below-results.png`、`below-after-claim.png`、`free-start.png`、`free-play.png`、`card.png`。
- 日志：`v7-gachaTrial-results.txt`、`v7-enTrial-results.txt`、`v7-plainTrial-results.txt`、`claim02-again-results.txt`、`claim02-below-results.txt`、`v7-resumeTrial-results.txt`。
- 验收脚本：`TrialProbe.cs.txt`、`ClaimGateProbe.cs.txt`。

### 中间测试脚本修正（未改业务代码）

1. 0.2.18 首次 QA 的拆封页断言把 `btnClaimClose.interactable` 当作判据，但此时按钮在隐藏的卡片面板内、初始 interactable 未刷新；截图确认停在拆封页后，改为 `!activeInHierarchy || !interactable` + 输出明细，随后 59/0。
2. 重构 `TrialProbe` 的 gacha 分支时误删非开盒分支的 `money++`，导致 `v6-enTrial` 1 项失败并诊断出 `goal=99,999,999`；恢复 `else { boot.Store.State.money++; hud.RefreshHUD(); }` 后中/英文普通路径均 47/0。两次均只改 `.tools/cinema` 验收脚本，`Assets/Scripts` 业务代码未动。

## 4. Release / 包

- 正式 Release：`Succeeded errors=0 warnings=0 bytes=183636454 time=00:00:11.0939565`；`Assembly-CSharp.dll` 与 0.2.17 不同，`ShowFinalReceipt`/`_finalReceipt` 已不存在（0.2.17 旧包两者为 True）；`TrialProbe`/`PresentationTour`/`FairgroundBuild` 不在包内。
- 默认全屏冒烟：title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0；Player.log 无 Exception/Error。见 `release0218-smoke.txt`。
- 包：`Builds/PlushReserve-v0.2.18-Windows-20261227.zip`，**63,059,194 字节**，161 个文件，`testzip=None`，无 QA/构建脚本；SHA256 `67a3cfde9fcbcbfbd5a14e1f57230b14b5013130cb7f92301d567d55d73462da`；包内 `使用说明.md` 首行为 0.2.18 且与 `docs/晴空游园会.md` 同文。`v0.2.17` 及更早 zip 保留未动。

## 5. 边界

- QA 通过真实组件按钮回调驱动（`burstDollButton.onClick`、`btnClaimClose.onClick`、`btnOpenAgain.onClick`），**未用 OS 级物理鼠标**；未做真人长时试玩。
- 剩余 1 项已有行为未改：开盒时金额已入账并落盘，若玩家在翻牌/结果页中途直接强杀进程，下次启动会以「未通关但已达标」存档进入（无开盒舞台可收钱）；这是原入账时机使然，本轮未改。正常走到收钱离场则严格按新顺序触发。
- 结果页按 Esc 关闭舞台（全部翻开后）也会触发结尾，与旧版 `OnStageClosed` 行为一致；翻牌中第一次 Esc 仍是跳过揭晓、不会直接关舞台。
