# 0.2.4 结尾演出、自由模式、入口 hover 与配表验收

日期：2026-12-26。版本 0.2.4。全部使用 QA 产品 `FairgroundCheck20261225` 与独立测试存档，不写正式玩家存档。

## 结果总览

- 中文三档（1024×768 / 1600×900 / 1920×1080）各 **175 PASS、0 FAIL、0 WARN、0 文字溢出、`结束 错误=0`**。
- 英文 1024/1600 全界面（开始页/设置/操作说明/抓取/图鉴/十连/单抽/商店/暂停/暂停设置）无文字溢出。
- 入口 hover：三档均 `PASS 入口 hover：scale 1.000→1.065→1.000`。
- 1 亿结尾专项（1600）：自动触发、立即写盘、ESC/Tab/暂停失效、新目标 10 亿全部 PASS；结尾各阶段无 TMP 文字溢出。
- 自由模式（结尾后第二进程）：开始按钮=「自由模式」、进入后无目标栏仅当前金额、不重播结尾，全部 PASS。
- 物理 26/26、世界账本 7/7；正式 Release 0 错误 0 警告，启动稳定，退出码 0。

## 证据索引

- `cn-1024-log.txt`、`cn-1600-log.txt`、`cn-1920-log.txt`：全量回归日志（含 `配置加载 loaded=True …` 与入口 hover 断言）。
- `english-1024-log.txt`、`english-1600-log.txt`：英文全界面实拍日志。
- `ending-1600-log.txt`：`-endingpreview` 开头为 `结尾触发=True … escaped=True 重读=True mode=Ending`、`结尾锁定 ESC/Tab/暂停=True`，结尾为 `goal=新目标 ¥1,000,000,000  ·  10.00%`、`mode=FreeRoam control=True`、`PASS 结尾…`。
- `freemode-1600-log.txt`：第二进程 `存档escaped=True money=100000000 按钮=自由模式`，进入后 `goalVisible=False money=¥100,000,000 control=True`、`noEnding=True`、`PASS 自由模式…`。
- `entry-hover-1600.png`：入口 hover 实拍。
- `ending-1-gather.png` … `ending-9-newhouse.png`：结尾各阶段（汇聚金币 → 钥匙成型 → 钥匙飞向门 → 开门 → 白光束 → 全白 → 更大的娃娃屋 → 新目标）。
- `freemode-start.png`、`freemode-roam.png`：自由模式开始页与进入后 HUD。

## 结尾流程说明

- 达 1 亿后 `HUD.Update` 在无弹层时调用 `BeginEndingSequence`；`MarkEscaped` 立即保存（`PlayerPrefs.Save`），`_gateSequence=true` 锁死 ESC/Tab/暂停/开盒/输入。
- `EndingSequenceUI` 用 11 秒 unscaled 时间线：30 枚金币汇聚 0.25–2.9s → 钥匙弹出 2.75–3.15s → 飞向大门 3.15–4.05s → 门在 3.95s 开始滑开 → 白光束 4.2–6.0s → 白屏 → 6.2–7.4s 更大的娃娃屋淡入 → 10.1–10.85s 淡出 → `OnEndingFinished` 切 `_nextGoalActive` 并回自由区。
- 镜头：`FirstPersonPlayerController.BeginEndingPose` 从玩家当前点转向大门（前 2.8 次方快速转向）并在整段中推近到门前 1.05m 处；画面由真实第一人称相机产出。
- 下一进程：`_freeModeAtStart = store.State.escaped`；开始按钮 `自由模式`，目标栏 `Target` 与 `GoalShadow` 隐藏，只保留左侧当前金额。清档后恢复 1 亿目标与「开始游戏」。
- 旧钥匙/大门/胜利结算代码与回归保留（`SuppressEndingAutoStartForTests=true` 用于旧流程回归）；正常流程在 1 亿时优先进入新结尾，不会触发旧 F 开门提示。

## 配表工坊

- 页面：`tools/config-editor/`，`打开配表工坊.cmd` 启动；四张表（物品 48、强化 6、道具 2、本地化 304 条精确词条）。
- 运行时：`CollectibleDatabase` 读 `catalog.json`；`GameConfig` 读 `Config/game-config.json` 覆盖强化/道具字段与每级步进，`GameLocalization` 读 `Config/localization.json` 覆盖精确词条。QA 日志 `配置加载 loaded=True … 强化=巨型钛金爪/lv12/cost4000/x1.8/step0.05` 证明加载器执行。
- **HTTP 临时副本闭环**（`config-editor-http-proof.txt`）：GET 48/6/2/304；保存修改（强化名→巨型钛金爪·测试改、baseCost→4321、step→0.07、开始游戏→Start Game [edited]）成功，旧中文键自动迁移；非法 `baseCost=-1` 返回 400 且磁盘未变；真实工程三份数据哈希未变。
- **运行时生效闭环**（`config-probe-runtime-log.txt`）：用上述临时副本配置重建 QA 包后 `-configprobe`：`配置加载 loaded=True … 强化=巨型钛金爪·测试改/lv12/cost4321/x1.8/step0.07 本地化覆盖=2`，英文下 `locStart=Start Game [edited]`、`locUpgrade=Giant Titanium Claw`。证明网页改值确实进入游戏运行时。
- 页面/服务端/校验的完整验证见 `tools/config-editor/README.md` 与 `tools/config-editor/verify-report.json`（`verify.cjs` 共 317 项通过 / 0 失败 / 0 跳过，含 HTTP 保存、非法 400、改名迁移、内置键保护与无头 Chrome 四表 48/6/2/304 渲染/编辑/保存/重载，3 张截图）。

## 最终包

`PlushReserve-v0.2.4-Windows-20261226.zip`，SHA256 `1AE3371C585C7EF772A6592B6272E0A9E81909283CCC6CF544E0277CE7E814FC`。
