# 0.2.15/0.2.16 验收：全局配置「预期金额（亿）」表项

日期：2026-12-27。最终 HEAD **9f85c78**（用户并行提交 `6a20d17 feat(v0.2.16): …并入预期金额配置` 把本功能并入 0.2.16；`9f85c78` 为后续 Tools 菜单提交）。真实数据 **52 件 / 49 类别 / 269 本地化（表内 120 + 通用 149）/ expectedAmount=1**；`builtin-keys` 149、`translation-memory` 309。

## 1. 需求与语义

用户要“再加一个表项，预期金额，单位还是亿，现在 1 亿，之后可能改 5 亿”。

- **表单位置**：工坊新页签「全局配置」（`settings`，星级表之后、本地化文本之前）；单个表项 **预期金额（亿）**。数值为**正整数、单位亿**（1–1000000）：`1` 表示 1 亿 → 目标金额 **¥100,000,000**；`5` → **¥500,000,000**。旁边只读「目标金额」随输入实时换算；非法（0/负/小数/空/文本/超上限）显示 `—` 并校验报错定位 `settings[0].expectedAmount`（不保存不写盘）。
- **数据**：`game-config.json` 顶层第一项 `"expectedAmount": 1`（integer；顺序 `expectedAmount, categories, rarities, upgrades, consumables`）；缺省或 <1 在运行时默认 1 亿；旧 fixture 无字段兼容。不是物品字段，不影响单件价格/估值。
- **工坊接入**：state.settings=[{expectedAmount:1}]；校验、diff（settings 1 行 1 列 / 侧栏全局配置 1）、DT 提交弹窗、单格回退、整表回退、只选 settings 部分提交（只改 config，其他未选表保留）、未选 settings 提交其他表时 expectedAmount 保持基线、自动 push、保存/重载/恢复。原 994 回归适配 149/309 后全部通过。
- **运行时**（C#，已含于用户提交 6a20d17）：
  - `GameConfigFile.expectedAmount` → `GameConfig.Apply` 调 `CollectibleDatabase.SetExpectedAmount(yi)`（夹 1..1,000,000 亿，默认1亿）；`GoalMoney` 改动态属性、`NextGoalMoney=GoalMoney×10`。
  - 目标阈值/进度条/钥匙阈值/自动结尾/商店与经济校验都用 `GoalMoney`；`GameHUDController` 顶栏 `逃离目标 {FormatMoney(goalMoney)} · x%` 动态；开始 tagline `GoalTagline`（1亿保留原「一亿」，5亿为「5亿」）；`BrandRuntime.ApplyGoalTexts` 启动及热重载更新场景 `目标金额`、`圆点灯牌字1`；钥匙/重开 toast 动态；`GameLocalization` 增加动态英文匹配（5亿：`Clear the dolls. Make ¥500M. Escape!` / `New goal: ¥5 billion` / `¥500M reached! The gate key is yours.` / `Restarted! A fresh ¥500 million challenge awaits.`）；`UIAcceptanceDiagnostics` 用 `GoalTagline`。
  - 0.2.16 用户并行重做结尾后不再切换“新目标/10亿”，所以 **NextGoal 相关旧行为已不属于 0.2.16**；预期金额仍驱动结尾触发、HUD、tagline、世界标牌、toast。0.2.15 的 5亿 probe 是在旧结尾构建上执行的；0.2.16 新结尾只实测默认 1 亿（用户并行 TrialCut 235 PASS，详见 `docs/reports/TrialCut0216/README.md`）。

## 2. 运行时探针（0.2.15 构建，Test021 临时 expectedAmount=5 → 再设回 1）

`goalprobe-5yi-log.txt`、`goal-5yi-start.png`、`goal-1yi-start.png`：

```
目标探针 loaded=5亿 GoalMoney=500000000 Layout=抓空娃娃山，凑齐5亿就逃跑 HUD=¥500,000,000 Next=新目标：50 亿 Sign=5亿
目标探针 en: Clear the dolls. Make ¥500M. Escape! | New goal: ¥5 billion | ¥500M reached! The gate key is yours. | Restarted! A fresh ¥500 million challenge awaits.
目标探针 5亿: loaded=True ui=True en=True goalTxt=逃离目标 ¥500,000,000  ·  0.00% tag=抓空娃娃山，凑齐5亿就逃跑 world=¥500,000,000 sign=5亿
目标探针 1亿: True goalTxt=逃离目标 ¥100,000,000  ·  0.00% tag=抓空娃娃山，凑齐一亿就逃跑 world=¥100,000,000 sign=一亿
PASS 预期金额运行时：配置5亿→目标阈值/HUD/开始tagline/世界标牌/新目标/英文；回到1亿全部恢复
```

真实主数据始终 `expectedAmount=1`；探针只在测试拷贝/内存修改。默认 1 亿时 HUD/tagline/世界标牌全部与旧版逐字相同（1亿的「一亿」tagline、¥100,000,000、目标金额）。

## 3. 真实 61918 页面（不保存；数据 52/49/269，expectedAmount=1）

`real-page-goal-probe-0216.json`、`real-page-goal-setting-1yi-0216.png`、`real-page-goal-setting-5yi-0216.png`（截图时 HEAD 6a20d17；之后用户提交 9f85c78 不影响数据）：

- `已加载：物品 52 · 类别 49 · 强化 6 · 道具 2 · 星级 4 · 全局配置 预期金额 1 亿 · 本地化 269（表内 120 / 通用 149）`；`#count-settings = 1`，`gitChange=0`。
- 点「全局配置」→ input 值 `1`，表格只读目标金额 `¥100,000,000`。
- input 改为 `5`（input 事件，不保存）→ `gitChange=1`、侧栏「全局配置 1」、校验通过、目标金额即时 **¥500,000,000**；右键修改格 → `#cell-revert-menu`：`预期金额 · 预期金额（亿） · 旧：1 → 当前：5 / ↩ 一键回退该单元格到 HEAD`；点击回退 → input `1`、`gitChange=0`、侧栏「与 HEAD 一致」、toast `已回退「预期金额（亿）」到 HEAD`；`pageErrors=[]`。
- 未点保存，真实数据/HEAD 未改。server 0.2.16 pid 60640（本轮重启）。

## 4. 工坊最终验证（用户并行提交并入 0.2.16 后，在冻结 HEAD 9f85c78 上）

- **Chrome 全量：1055 通过 / 0 失败 / 0 跳过 / 总 1055**；**`--no-browser`：740 通过 / 0 失败 / 3 跳过 / 总 743**。
- `verify-report-0216.json`：version **0.2.16**，`generatedAt 2026-12-27T04:39:35.808Z`，`browserEvidence` **18** 张（新增 `browser-goal-setting.png`，18 张全部刷新），report HEAD before/after=`9f85c78…`。
- 覆盖（64 项 settings 相关断言 + 回归）：默认/hydrate `expectedAmount=1`；非法 0/-1/1.5/abc/空/1000001 全校验失败并定位 `settings[0].expectedAmount`、POST /api/save 400 不写盘；边界1/1000000、数字串 `"5"` 合法规范化 int；改1→5 diff1/settings 1行1列/DT 预览/侧栏；buildPayload/serializeConfig 顶层第一项 expectedAmount(number)=5；只选 settings 提交→HEAD config=5、只改 config、未选 items/upgrades/loc 保留；未选 settings 只提交其他表→HEAD expectedAmount=1、当前设置修改保留；自动 push、保存/重载5/回1、单格回退、整表回退、非法预览 `—`（1.5/abc/空）全部 Chrome 通过；fixture 261 loc（112+149）同步 4 个新通用词；真实 `serve.py --check` 通过。
- 中途两次 Chrome 全量的唯一失败是 HEAD guard（用户并行 session 在验证中提交 6a20d17→9f85c78），代码断言 1054 全绿；在用户提交稳定后重跑冻结 HEAD 9f85c78 得到 **1055/0/0**，未弱化 guard。真实数据哈希 guard 通过。
- 最终 README v0.2.16、verify.cjs/report/18 张截图；未改真实数据/C#/docs/服务。

## 5. Release / 包

- 用户并行 session 已生成最终 `Builds/PlushReserve-v0.2.16-Windows-20261227.zip`（含本预期金额配置 + 0.2.16 新开场/结尾）：**63,056,721 字节**，SHA256 `fc58eb3d7ba75ecb3fab9dbd2b5c7c577aebd43ba87511ee7e41a4fd0bf5eff9`，161 entries、testzip=None；`Builds/Windows/使用说明.md` 首行 0.2.16。0.2.15 单独 clean Release（旧结尾）曾构建 0 错 0 警 183,626,454 bytes，不单独发 zip；预期金额功能随 0.2.16 正式包交付。
- 本轮 C# 已含于用户提交 6a20d17；后续 9f85c78 是 Tools 菜单，不影响预期金额。真实数据 52/49/269、expectedAmount=1 保持。
- 限制：只读目标金额不能编辑；`settings` 只有一项、不允许增删行；整数亿、不接受小数；5亿仅旧结尾 probe/工坊保存测试，0.2.16 新结尾未跑5亿全流程（默认1亿 TrialCut 235 PASS）；未重跑旧完整运行时 Regression（历史 18 条旧 UI 用例不匹配，0.2.16 TrialCut 为本轮运行时专项）。
