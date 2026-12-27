# 0.2.17 首次自由模式清理 + ESC 重新开始修复验收

日期：2026-12-27。隔离工程 `Logs/TrialCut`（`TrialCutQA_1227`，不碰玩家正式存档）；QA 脚本 `.tools/cinema/SaveModeProbe.cs` 复制到 `Assets/QA/SaveModeProbe.cs` 后随 `FairgroundBuild.Test` 构建。

## 1. 用户问题与修复

1. **「刚到自由模式，之前攒的钱、强化的存档应该清掉」**
   - 看完一亿结尾、退出后，下次启动是自由模式；此前存档仍是通关时的资金（实测约 ¥100,006,353）与强化。现改为：**首次进入自由模式时自动清理一次**，保留图鉴，清掉上一轮资金、六项强化、娃娃仓库、保底/累计统计/最高单件/游玩时间、已用祝福、世界账本、补货累计数以及已移除娃娃 ID；资金回到新档初始 ¥50,000，房间恢复 1,800 只。
   - 加入 `SaveData.freeModeInitialized`：`MarkEscaped()` 时置 `escaped=true, freeModeInitialized=false`；`GameStore.PrepareFreeModeOnLaunch()` 在 `GameBootstrap.Awake`（HUD 初始化之前）发现 `escaped && !freeModeInitialized` 时调用 `RestartProgress(true)` 并清 `BigCatchDoll_PhysicalWorld_v2` / `_v3_generated`。旧版本已通关存档缺少该字段（默认 false）也自动补清理一次。清理后置 true 并落盘；之后自由模式里赚的钱/强化正常保存，不会每次启动都清。
2. **「ESC 菜单里的重新开始：不应该清图鉴，其他都清」**
   - `GameStore.RestartProgress(bool keepFreeMode)`：深拷贝保留 `_collectionMap`（每件藏品的 `count`/`bestPrice`/`bestCond`），其余用 `new SaveData()`；保留的图鉴在 `Save()` 后再读回逐字段一致。
   - 确认框分别显示：自由模式「…图鉴会保留，并继续留在自由模式」；普通模式「…图鉴会保留，将从新档继续游戏」。取消不删。
3. **「不应该改变模式：自由模式重新开始不应该变普通模式」**
   - `GameHUDController.RequestReset` 不再写 `_freeModeAtStart=false`；`keepFreeMode = IsFreeMode`；`RestartProgress(keepFreeMode)` 保持 `escaped`/`freeModeInitialized`。自由模式重开后仍无目标栏、开始按钮仍「自由模式」、不触发一亿结尾，大门保持打开、金库状态 `RestoreVaultState(escaped)` 恢复开放。
   - 普通模式重开仍 `escaped=false`、目标栏显示、大门关闭。
   - `GameFlowController` 入口大门关闭条件从「非 escaped 或 money<目标」改为「非 escaped」：自由模式即使资金清零到 ¥50,000，通关后打开的大门也不会被意外关上。
4. **配表/文案**：新增 3 条双语文案（两种确认框、自由模式重开提示）；本地化 272（表内 120/通用 152）、builtin 152、翻译记忆 312；`serve.py --check`、`extract-localization.py --check` 通过。
5. 未改动 0.2.16 的结尾演出/开场逻辑与 `Tools/删除存档`（该菜单仍是全量删档，包含图鉴和开场已看标记；本版 ESC 重新开始与首次自由模式仅保留图鉴）。

## 2. 实机验收（最终源码）

| 场景（`-saveQA <dir> <mode>`） | 结果 | 关键结果 |
|---|---|---|
| `firstFree`（旧通关存档，无 `freeModeInitialized`） | **9 PASS / 0 FAIL** | 资金 100,012,345→¥50,000；强化/仓库/统计清 0；图鉴 2 条数量/最高价/最佳品相完整；World/Generated 已清；房间 1800；开始按钮=自由模式；进入后无目标、金额 ¥50,000；随后自由模式内购买钛金爪 Lv1（¥1,000,000→¥996,000） |
| `persistFree`（接 firstFree） | **4 PASS / 0 FAIL** | 钱 ¥996,000、钛金爪 Lv1 保留，不重复清理；仍自由模式、无开场/结尾；图鉴 2 条仍在 |
| `restartFree`（ESC 暂停→Restart→ConfirmReset） | **15 PASS / 0 FAIL** | 确认框含「图鉴会保留/继续留在自由模式」；重开后 money=¥50,000、6 项强化 0、仓库 0、统计/祝福/账本清 0、图鉴 2 条原样；`escaped=true, freeModeInitialized=true, IsFreeMode=true`、目标栏隐藏、开始按钮=自由模式；房间 1800；大门保持打开；Resume 后仍 `FreeRoam`；落盘重读一致；之后买强化供下一进程验证 |
| `persistFree`（接 restartFree） | **4 PASS / 0 FAIL** | 重开后再赚 ¥996,000/钛金爪 Lv1 保留；仍自由模式；无开场/结尾；图鉴仍在 |
| `restartNormal`（普通模式 ESC 重开） | **15 PASS / 0 FAIL** | 起始 `escaped=false`、目标栏显示、money=¥12,345,678；确认框含「图鉴会保留/将从新档继续游戏」；重开后 money=¥50,000、强化/仓库等清 0、图鉴 2 条保留；`escaped=false, freeModeInitialized=false, IsFreeMode=false`、目标栏仍显示（逃离目标 ¥100,000,000）、大门关闭；房间 1800；Resume 后仍普通 `FreeRoam`；落盘重读一致 |
| `endingFlag` | **4 PASS / 0 FAIL** | 普通模式达标自动进入结尾；落盘 `escaped=true, freeModeInitialized=false`；图鉴 2 条未被提前清 |
| 真实结尾 `TrialProbe -gachaTrial`（1600×900） | **49 PASS / 0 FAIL** | 开盒越线→自动结尾→四门/持枪/兔子→敬请期待→退出，与 0.2.16 一致（日志首行版本为升版前的 `0.2.16` QA 构建，功能源码同最终版） |
| `postEndingFree`（接真实结尾退出） | **7 PASS / 0 FAIL** | 前一态 money=¥100,006,353、collection=1、escaped=true、freeInit=false → 启动后 money=¥50,000、totalCaught=0、升级 0、图鉴 1 条保留、`escaped=true/freeInit=true`、World/Generated 已清、开始按钮=自由模式、无开场/结尾、无目标、金额 ¥50,000；自由模式内购买钛金爪 Lv1（→¥996,000） |
| `persistFree`（接 postEndingFree） | **4 PASS / 0 FAIL** | ¥996,000/钛金爪 Lv1 保留；仍自由模式；图鉴 1 条仍在 |

合计新增场景 **62 PASS / 0 FAIL**；加完整结尾回归 **49 PASS / 0 FAIL**，共 **111 PASS / 0 FAIL**。中间过程有 2 次验收脚本自身断言错误（普通模式种子金额设成 1.23 亿导致提前达标进结尾；落盘后 0 级强化条目被误当未清），修正为普通模式种子 ¥12,345,678 与按等级检查后全过，功能代码未因此改动。

## 3. Release / 包

- 主工程 `ProjectSettings.asset` `bundleVersion: 0.2.17`；`FairgroundBuild.Release` 使用 `亿万娃娃屋`。
- `- Release：`Succeeded errors=0 warnings=0 bytes=183636454 time=00:00:10.32`；`Assembly-CSharp.dll` 含 `PrepareFreeModeOnLaunch` / `RestartProgress` / `freeModeInitialized` 与新增中英文案（UTF-16），不含 `TrialProbe` / `PresentationTour` / `FairgroundBuild`。`
- `- 冒烟：title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0；Player.log 无 Exception/Error。详见 `release0217-smoke.txt`。`
- `- 包：`Builds/PlushReserve-v0.2.17-Windows-20261227.zip`，**63,058,396 字节**，161 个文件，`testzip=None`，无 QA/构建脚本；SHA256 `549b150954ec29e81a9d1e4d754433382b7cfcc94c9fd9b06ecca7ca5d802a4e`；包内 `使用说明.md` 首行为 0.2.17 且与 `docs/晴空游园会.md` 同文。`
- 上一版 `PlushReserve-v0.2.16-Windows-20261227.zip` 保留不动；本版包使用单独文件名。

## 4. 证据与边界

- 逐场景日志：`save-firstFree-results.txt`、`save-persist1-results.txt`、`save-restartFree2-results.txt`、`save-persist2b-results.txt`、`save-restartNormal2-results.txt`、`save-endingFlag-results.txt`、`save-postEndingFree-results.txt`、`save-persistEnding-results.txt`、`v4-gachaTrial-results.txt`。
- 验收脚本副本：`SaveModeProbe.cs.txt`（源在 `.tools/cinema/SaveModeProbe.cs`，说明在 `.tools/cinema/README.md`）。
- 边界：本轮用隔离 QA 产品名与真实 UI 按钮（`PauseGame` → `Restart` → `ConfirmReset`）验收，未用 OS 级鼠标点击；未做真人长时试玩。图鉴定义=已解锁藏品及其数量/最高价/最佳品相；其余全部回到新档（资金初始 ¥50,000）。首次自动清理只发生一次；旧版已通关存档首次进入本版时补做一次。`Tools/删除存档` 仍为全量删除（含图鉴），与 ESC 重开不同。
