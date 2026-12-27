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
