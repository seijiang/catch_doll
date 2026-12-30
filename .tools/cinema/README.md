# 开场 / 结尾演出验收（0.2.18）

`TrialProbe.cs` 是 0.2.16 隔离验收脚本，复制到测试工程 `Assets/QA/TrialProbe.cs` 后由 `FairgroundBuild.Test` 构建；正常工程不包含它。脚本通过 `-trialQA <结果目录>` 写入 `results.txt` 和逐阶段截图；只在产品名 `TrialCutQA_1227` 下启动，并使用独立的 PlayerPrefs，不碰玩家正式存档。

```powershell
# 在隔离工程（如 Logs/TrialCut）执行；先放好 Assets/QA/TrialProbe.cs
Unity.exe -batchmode -projectPath <隔离工程> -executeMethod FairgroundBuild.Test -quit
.\PlayerQA\PlushReserve.exe -trialQA <结果目录> -gachaTrial -screen-width 1600 -screen-height 900 -screen-fullscreen 0
.\PlayerQA\PlushReserve.exe -trialQA <结果目录2> -clickTrial -screen-width 1600 -screen-height 900 -screen-fullscreen 0
.\PlayerQA\PlushReserve.exe -trialQA <结果目录3> -resumeTrial -screen-width 1600 -screen-height 900 -screen-fullscreen 0
```

- `-clickTrial`：开场逐句左键/空档连点/五句署名；结束时退出。
- `-escTrial`：Esc 整段跳过开场且不打开暂停。
- `-gachaTrial`（0.2.18 起）：把资金设为 1 亿−1，真实加入 1 只娃并 `OpenGacha(1)` 越线；校验**开盒越线不立即结尾、停在拆封页**；点礼盒（`burstDollButton.onClick`）后逐张翻牌播完、结果页不自动触发；等「收钱离场」按钮可用并停留 1 秒后仍不结尾；点击 `btnClaimClose.onClick` 后才关闭舞台、`MarkEscaped` 并进结尾；再继续断言禁用 ESC/Tab/暂停、无解说、四门入镜、蓝兔两句、黑屏片尾与自动退出。
- `-resumeTrial`：跟随 `-gachaTrial` 的下一进程；0.2.17 起校验开始按钮=自由模式、`freeModeInitialized=true`、金额已清回 ¥50,000、图鉴保留、无目标栏、不重播开场/结尾、恢复控制。
- `-enTrial`：英文分支（开场 `Me:` / `?:`、两句英文、`Coming Soon`）。
- `-recordTrial`：`Time.captureFramerate=30` 连续存 JPG，配合 `ffmpeg` 合成 `Builds/TrialCut-Preview-20261227.mp4`。
- `-screen-width` / `-screen-height` 控制画幅（1024×768 4:3、1600×900、1920×1080）。

0.2.16 结果与截图见 `docs/reports/TrialCut0216/README.md`；0.2.18 收钱离场触发验收见 `docs/reports/ClaimEnding0218/README.md`。

## 0.2.18 收钱离场触发验收

`ClaimGateProbe.cs` 复制到 `Assets/QA/`，用 `-claimQA <结果目录> again|below` 运行（`TrialCutQA_1227`）：

- `again`：种子普通模式 `money=1亿−1` + 2 只仓库娃；首抽越线后停在拆封→翻牌→结果页，校验「再拆」可见；点「再拆」继续第二批（仍不触发结尾）；第二批结果页点「收钱离场」后才进入结尾并写 `escaped`（17 项）。
- `below`：种子普通模式 `money=0` + 1 只仓库娃；未达标时正常拆封/翻牌，点「收钱离场」只关闭舞台、不进结尾、仍普通模式、金额与目标栏保持（9 项）。

截图/结果见 `docs/reports/ClaimEnding0218/README.md`。

## 0.2.17 存档/自由模式验收

`SaveModeProbe.cs` 复制到测试工程 `Assets/QA/SaveModeProbe.cs`，用 `-saveQA <结果目录> <mode>` 运行；同样只在产品名 `TrialCutQA_1227` 下启动：

- `firstFree`：种子为旧版通关存档（`escaped=true`、无 `freeModeInitialized`、含旧钱/强化/仓库/统计 + 世界账本）；验证首次启动清理 4 项、保留图鉴、房间 1800、无目标栏；随后在自由模式内买强化供 `persistFree` 验证。
- `restartFree` / `restartNormal`：通过真实 `PauseGame()` → `Restart` 按钮 → `ConfirmReset` 按钮重开；验证只保留图鉴、其余清空、模式不变（自由仍无目标栏/大门开；普通目标栏在）、金库/世界重置、落盘读回；`restartFree` 接着买强化供 `persistFree`。
- `persistFree`：依赖上一进程同产品名存档，验证自由模式内赚的钱/强化再次启动保留、不重复清理、图鉴仍在。
- `postEndingFree`：依赖 `TrialProbe -gachaTrial` 完整结尾退出后的真实存档；验证首次进自由模式清旧资金（¥100M+→¥50,000）且图鉴数量保留，并写回一笔强化供 `persistFree`。
- `endingFlag`：普通模式把资金设到目标，验证自动结尾 + 落盘 `escaped=true, freeModeInitialized=false`（下次启动清理），图鉴未被提前清。

结果见 `docs/reports/FreeModeRestart0217/README.md`。

## 0.2.19 物品完整价格 / price_unchanged 验收

`PriceProbe.cs` 复制到 `Assets/QA/`，用 `-priceQA <结果目录>` 运行（可选 `-enTrial`，产品名 `TrialCutQA_1227`）。一次运行覆盖：

- 数据：全 52 件仅 `i613 折扇` 的 `price_unchanged=true`，其余默认 false；`ComputeFixedPrice` 在 1/1.5/4.9/0.01 倍率下折扇恒为 `basePrice`（普通物品照常乘倍率）；`RollItem` 4000 次抽样对比折扇/其它 6★ 的 `finalPrice`。
- UI：种子图鉴含折扇记录，验证图鉴 `Record`、图鉴详情最高成交、`HoloCardItem` 三档卡宽（157/246/330px）卡面价、`CardHoverTip` 成交价、`CardDetailOverlay.ShowPull` 成交价：均恰为完整数字 `¥19,371,213`，无万/亿、无 overflow/truncation，并保存截图。
- 实际消费：将 `valueMult` Lv15（×4.90）/`critSell` Lv12（critChance 0.35）/`luck` 拉满，`ExecuteGachaPull` 抽到折扇时 `finalPrice=basePrice`、`isCrit=false`、`critBonus=0`；同批普通物品照常按倍率且可暴击。期间 `SuppressEndingAutoStartForTests=true` 避免触发结尾。

结果与截图见 `docs/reports/PriceUnchanged0219/README.md`。

## 0.2.20 首次 F 进操控台三步娃娃教学验收

`TutorialProbe.cs` 复制到 `Assets/QA/`，用 `-tutorialQA <结果目录>` 运行（可选 `-enTrial`）。会先清空 PlayerPrefs、种子 `OpeningSeen=1` + 新档（`clawTutorialSeen=false`），从开始页点开始进入自由区，再验证：

- 自由区不弹；`ForceStartClawForTests()` 不弹；首次 `Flow.EnterClawMode()`（GameFlow F 分支同一入口）弹第 1 步。
- 第 1/2/3 步文案（中/英）、`1/3` 计数、目标名 `MovementDock → Drop → BoxEntry`、按钮（前两步仅 `TutorialNext`；末步 `TutorialDone` + `TutorialReplay`）与按钮文案、无 TMP 溢出、娃娃到目标局部距离、高亮圈。
- 教学期间 `IsBlockingOverlayOpen`、`PauseGame`/`HandleEscape`/`OpenGacha` 无效、`TryStartDrop()` 被 `_inputLocked` 拒绝。
- 「再看一遍」回第 1 步且未写已看；「知道了」关闭并写 `clawTutorialSeen`、解锁 Crane/下爪；第二次 F 不弹；`RestartProgress(false)` 保留标记。
- 四档：1024×768 / 1600×900 / 1920×1080 / 1024 英文；每档 57 项。

截图与结果见 `docs/reports/ClawTutorial0220/README.md`。

## 0.2.21 结尾推拉门验收

`DoorProbe.cs` 复制到 `Assets/QA/`，用 `-doorQA <结果目录>` 运行（1600×900 / 1024×768 均可；`-enTrial` 可选但无文案变化）。`TrialProbe.cs` 同目录，普通模式（不带 `-gachaTrial`）自动走到 1 亿触发完整结尾；`-gachaTrial` 回归翻牌→收钱离场→结尾。

- `DoorProbe`：种子 `OpeningSeen=1`、money=Goal-1；开始→自由区；验证门参数 `hingeInset=.57/openAngle=102/openDuration=.9`、初始关闭；`SetOpenImmediate(true/false)`（临时置 escaped 防止自由区兜底关门）绕轴全开/复位；触发真实结尾，在 4.82s～6.43s 采样 `OpenProgress/左右转角/铰链误差/门扇中心 dz/自由边 dz` 并截图。
- 期望：左 +102° / 右 −102°；铰链误差 <0.003m（全程实际 0.0000）；中心 dz ≈ −0.56m、自由边 dz ≈ −1.12m（朝门外 −Z）；中心 dx ≈ ∓0.69m（旧滑门是 ∓1.18m 且 dz 0）；门把手随门外转。1600/1024 各 24 项。
- 完整结尾回归：`trialQA` 1600 47 项；`gachaTrial` 1600 59 项。证据 `docs/reports/DoorSwing0221/README.md`。

## 0.2.22 移除目标金库验收

`VaultRemovalProbe.cs` 复制到 `Assets/QA/`，用 `-vaultQA <结果目录>` 运行（1600×900 / 1920×1080）：

- 场景里 18 个金库专属名称无残留、`GameObject.Find("目标金库")==null`；`GiantDollRoom` 已无 `vaultDoorLeft/Right/vaultGlowLight` 字段与 `OpenVaultDoor/RestoreVaultState/ApplyVaultPose` 方法；`门缝铜线` 仅入口门 1 条；圆点灯牌「一亿/抓空」、门头品牌字、后墙、操控台、轮盘/下爪仍在。
- 进入自由区 + `ForceStartClawForTests` 俯瞰截图（`free-no-vault.png`、`claw-no-vault.png`），世界文字无 `目标金额/目标前缀/招牌主标题`；`ShowEscapeVictory`（原 `OpenVaultDoor` 调用点）正常且无空引用；runtimeErrors=0。1600/1920 各 23 项。
- 回归：`TrialProbe` 完整结尾 47 项、`-gachaTrial` 59 项；`PhysicsAcceptance.RunWorldAccounting` 5/5（原 7 项含 2 项金库门，已随金库移除；未跑 `PhysicsAcceptance.Run()` 全量）。证据 `docs/reports/NoVault0222/README.md`。

## 0.2.23 分辨率下拉验收

`ResolutionDropdownProbe.cs` 复制到 `Assets/QA/`，用 `-resQA <结果目录> -resPhase 1|2|3|4` 运行；QA 产品名 `TrialCutQA_1227`，不碰正式存档：

- **Phase1**（无参全屏启动，全新偏好）：默认全屏、旧 `SettingsFullscreen` 不存在、`SettingsResolution` 默认 `分辨率：全屏`、6 选项（全屏 / 1920×1080 / 1600×900 / 1366×768 / 1280×720 / 1024×768）、选 1920×1080 与 1600×900 窗口、回全屏、ESC 分层、英文、高亮/自动收起；**41 PASS / 0 FAIL**。
- **Phase2**（无参重启；沿用 Phase1 留下的 1600×900）：自动 `1600x900 Windowed`、字段/高亮正确、选全屏恢复 1920×1080 FullScreenWindow、旧键迁移断言；**9/0**。
- **Phase3**（`-screen-width 1024 -screen-height 768 -screen-fullscreen 0`）：字段 1024×768、高亮、6 项在面板内、ESC 只收下拉；**10/0**。
- **Phase4**（无参全屏启动）：逐项点击 1920×1080/1600×900/1366×768/1280×720/1024×768 每个窗口选项，核对实际 `Screen.width×height`/Windowed/字段/偏好/旧键/自动收起，再回全屏；**24/0**。
- 回归：`TrialProbe` 完整结尾 47/0、`gachaTrial` 59/0。证据 `docs/reports/ResolutionDropdown0223/README.md`。

## 0.2.24 全翻弹出面价最贵卡验收

`GachaShowcaseProbe.cs` 复制到 `Assets/QA/`，用 `-showcaseQA <结果目录>` 运行（QA 产品名 `TrialCutQA_1227`，1600×900 窗口；真实开卡舞台/按钮，种子可控）：

- **PhaseA 拆开同帧→一键全翻（10 连 tier2 全 5★，seed=1）**：最贵 `#7 金龙盘玉传国印 ¥275,403` vs 旧逻辑第一张 `#0 百克拉艳彩黄钻 ¥261,543` → 现在弹 ¥275,403；对照前提 `mi != oldIdx`。
- **PhaseB 逐张已弹出第一张高星后再全翻（同批）**：强制切到最贵 `#7 ¥275,403`（同星旧逻辑会被 `_bannerRank` 跳过）；验证 `force`。
- **PhaseC 无 5★/6★ 的 2 连（tier0，避开 10 连第 10 张 5★ 保底）**：不弹 RareFocus、横幅不显示出货。
- **PhaseD 多张 6★ 的 10 连（seed=1）**：旧逻辑第一张 6★ `#0 绯红星核红宝石 ¥1,049,348`，后段 `#5 亿万密室逃生钥 ¥2,419,948` 最贵 → 现在弹 `#5 ¥2,419,948`。
- 总共 **44 PASS / 0 FAIL**（`docs/reports/RevealAllMostValuable0224/showcase-results.txt`）；回归完整结尾 47/0、gachaTrial 59/0。注意 10 连第 10 张有 5★ 保底（所以无高星回退用 2 连）。改动的选卡逻辑在 `GachaStageUI.BestShowcaseCard/PreferShowcase/CelebrateRare(force)`；逐张翻牌规则未改。

## 0.2.25 试炼室门号 03–06 / 星级数字色验收

`TrialProbe.cs` 更新（复制到 `Assets/QA/` 后用 `FairgroundBuild.Test` 构建；`-trialQA <目录>` 完整结尾 1600×900）：
- `phase=="room"` 新增 3 项断言：`TrialChamber.DoorRanks==3,4,5,6`、`DoorTint(0..3)==#74D6C4,#AA9CEC,#F6BE4F,#F0526B`、`DigitMask(0/3/4/5/6)==63/79/102/109/125`。
- `Framing` 的四个门截图名更新为 `door06→door03→door04→door05`（与前缀 `TrialDoor_` 的墙顺序 `(i+1)%4` 对应；旧为 door04/door01/door02/door03）。
- 0.2.25 结果：完整结尾 **50 PASS / 0 FAIL**（旧 47 + 3），`gachaTrial` **62/0**（旧 59 + 3），`GachaShowcaseProbe` **44/0**；截图/报告见 `docs/reports/TrialDoorRanks0225/`。1600×900 实拍数字：03 薄荷 #74D6C4、04 葡萄紫 #AA9CEC、05 奶黄金 #F6BE4F、06 草莓红 #F0526B。
