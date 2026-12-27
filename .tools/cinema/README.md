# 开场 / 结尾演出验收（0.2.16）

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
- `-gachaTrial`：把资金设为 1 亿−1，真实加入 1 只娃并 `OpenGacha(1)` 越线；校验自动展示奖励、写盘、禁用 ESC/Tab/暂停、无解说、四门入镜、蓝兔两句、黑屏片尾，最后程序自动退出。
- `-resumeTrial`：上一进程退出后的新进程；校验开始按钮=自由模式、无目标栏、金额保留、不重播开场/结尾、恢复控制。
- `-enTrial`：英文分支（开场 `Me:` / `?:`、两句英文、`Coming Soon`）。
- `-recordTrial`：`Time.captureFramerate=30` 连续存 JPG，配合 `ffmpeg` 合成 `Builds/TrialCut-Preview-20261227.mp4`。
- `-screen-width` / `-screen-height` 控制画幅（1024×768 4:3、1600×900、1920×1080）。

结果与截图见 `docs/reports/TrialCut0216/README.md`。

## 0.2.17 存档/自由模式验收

`SaveModeProbe.cs` 复制到测试工程 `Assets/QA/SaveModeProbe.cs`，用 `-saveQA <结果目录> <mode>` 运行；同样只在产品名 `TrialCutQA_1227` 下启动：

- `firstFree`：种子为旧版通关存档（`escaped=true`、无 `freeModeInitialized`、含旧钱/强化/仓库/统计 + 世界账本）；验证首次启动清理 4 项、保留图鉴、房间 1800、无目标栏；随后在自由模式内买强化供 `persistFree` 验证。
- `restartFree` / `restartNormal`：通过真实 `PauseGame()` → `Restart` 按钮 → `ConfirmReset` 按钮重开；验证只保留图鉴、其余清空、模式不变（自由仍无目标栏/大门开；普通目标栏在）、金库/世界重置、落盘读回；`restartFree` 接着买强化供 `persistFree`。
- `persistFree`：依赖上一进程同产品名存档，验证自由模式内赚的钱/强化再次启动保留、不重复清理、图鉴仍在。
- `postEndingFree`：依赖 `TrialProbe -gachaTrial` 完整结尾退出后的真实存档；验证首次进自由模式清旧资金（¥100M+→¥50,000）且图鉴数量保留，并写回一笔强化供 `persistFree`。
- `endingFlag`：普通模式把资金设到目标，验证自动结尾 + 落盘 `escaped=true, freeModeInitialized=false`（下次启动清理），图鉴未被提前清。

结果见 `docs/reports/FreeModeRestart0217/README.md`。
