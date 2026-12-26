# 0.2.6 星级表、同星价格概率与物品加行验收

日期：2026-12-26。版本 0.2.6（基于 v0.2.5 的配表工坊）。

## 1. 用户问题与结论

### accent / sub 是什么
- `CollectibleDef.accent/sub` 只在 `CollectibleIconFactory.GetIcon` **图集缺图时的程序化备用图标**里用（`def.accent` 提亮为主色、`def.sub` 为深色阴影）；本作 48 件都有 `Treasures.png` 图集图标，所以正常游戏里不显示它们。
- 实际卡面 / 星级光效 / 文字色来自 `GachaVisualStyle` 代码内置的 `StarColors / StarTextColors / StarSoftColors`，**不由 accent/sub 控制**（本次未将其改成表驱动，以免改现有视觉）。
- 同星级 12 件原本确实都是一样的 4 套色（3★ #6FA8A0/#3F6F68，4★ #9A82B8/#5E4A78，5★ #D8B25C/#8A6A2E，6★ #C24C58/#7E2A34）。已挪到「星级表」每星写一次；物品表不再有 accent/sub 输入；`catalog.json` 保留的 accent/sub 只是保存时按星级表自动派生回填（运行时也以星级表覆盖）；`game-config.json` 新增 `rarities`（4 条）。

### 原来的抽卡概率（0.2.5 及之前）
- 机制是**先按权重抽星级，再在该星级里抽物品**；不是 48 件一起按概率抽。
- 基础星级权重：3★ 64 / 4★ 25 / 5★ 9 / 6★ 2（合计 100）→ 普通形态、幸运 0、无保底时 64% / 25% / 9% / 2%。
- 抽到某星后，旧逻辑 `Random.Range(0, items.Count)` **同星等概率**（每星 12 件 → 各 1/12）；**同星越贵概率完全一样**（3★ 每件 5.3333%，4★ 2.0833%，5★ 0.75%，6★ 0.1667%）。
- 实际还受：幸运权重（`w3=max(14,64−2.2×luck)`、`w4=25+1.15×luck`、`w5=9+1.1×luck`、`w6=2+0.45×luck`；`luck=幸运等级×0.65 + 狂热券生效 +6`，狂热券每抽消耗 1 层）、娃娃形态下限（普通 3–6★ / 优质 4–6★ / 稀有 5–6★；低于下限剔除后归一）、保底（连续 9 抽未出 5★+ → 下一抽至少 5★；连续 44 抽未出 6★ → 下一抽必 6★）。

### 0.2.6 的调整
- 星级表可改 `baseWeight` 与 `priceWeightExponent`；同星内改为**价格反比加权**：
  - `w_i = (该星最高 basePrice / item.basePrice) ^ priceWeightExponent[rarity]`
  - `P(item | rarity) = w_i / Σ w_j`；`P(item) = P(rarity) × P(item | rarity)`
  - 默认 `priceWeightExponent = 0.5`：越贵概率越低但温和；`0` = 恢复旧等概率；`1` = 严格 1/价格；可 0–2。
- 星级概率与物品基础概率均在页面只读显示并随编辑实时重算；物品表新增只读「基础概率」列；星级表有「基础星级概率」「件数」。
- 默认 48 件、指数 0.5 的基础概率（幸运=0/普通形态/无保底）：
  - 3★ 64%：i301 ¥4,660 → 6.502%，i312 ¥10,204 → 4.394%（1.48×）
  - 4★ 25%：i401 ¥25,250 → 2.508%，i412 ¥51,738 → 1.752%（1.43×）
  - 5★ 9%：i501 ¥141,423 → 0.904%，i512 ¥290,803 → 0.631%（1.43×）
  - 6★ 2%：i601 ¥1,049,348 → 0.206%，i612 ¥2,419,948 → 0.136%（1.52×）
- 经济：`ExpectedFullClearBase` 166,153,129 → **161,157,343**；`1.15×(1亿+39,504,887)=160,430,620`；覆盖比 1.1552，`ValidateEconomy` 通过；指数=1 时约 156,224,629，不满足 1.15× 余量。

## 2. 运行时验证（Unity 构建 0.2.6，测试副本）

- 星级表应用：`RarityConfigApplied=4 ConfigLoaded=True`；4 星配色/权重/指数与 `game-config.json` 一致。
- 20 万次 `RollItem` 抽样（默认 48 件）与理论概率一致：最大绝对偏差 0.0669pp（i305），最大相对偏差 11.07%（6★ i605，样本约 270 次；绝对误差小）。
- 四星全部满足「越贵概率不高于便宜」：最便宜 vs 最贵命中数 3★ 12967 vs 8827、4★ 5017 vs 3502、5★ 1850 vs 1282、6★ 443 vs 247。
- 49 件动态物品测试（临时加 i313 新物品 1，3★ ¥10,205，glyph cassette）：`物品数=49`、`ValidateCatalog=通过`、`i313` accent=#6FA8A0（3★ 色板派生）、理论概率 4.1118%；20 万抽样最大绝对偏差 0.1231pp；期望全抓取=161,356,784，经济校验通过。`accent/sub` 派生与动态 3★ 池正常。
- 默认 48 件 `-full` 1600：175 PASS / 0 FAIL / 0 WARN / 0 溢出 / `结束 错误=0`。
- 纯 .NET 经济回归（`.tools/economy-tests`）：**34 通过 / 1 失败**；唯一失败为既有 `critSell` 效果文案前后级断言（本轮未改该文案），新增的星级权重/价格加权期望/指数 0 vs 0.5 断言通过。见 `economy-026.txt`。
- 日志：`rarity-48-1600-log.txt`、`rarity-49-1600-log.txt`、`regression-1600-log.txt`。

## 3. 网页配表工坊

- **星级表页签**（物品表 / 强化表 / 道具表 / **星级表 4** / 本地化文本 145）：4 行固定 rarity 3–6（只读），列 `主色 accent | 深色 sub | 基础权重 baseWeight | 价格权重指数 priceWeightExponent | 基础星级概率（只读）| 件数（只读）`；校验 `#RRGGBB`、`baseWeight>0`、指数 0–2、4 行齐全唯一；改星级 accent 后 catalog 全部同星物品自动派生同步（异星不变）；改 baseWeight/指数/价格时基础概率列与物品表概率实时刷新（不重建表格、不丢焦点）。`catalog.json` 保存时由星级表自动回填 accent/sub（大写，9 字段顺序不变）。
- **物品表**：去掉 accent/sub 输入；13 列（新增只读「基础概率」与「操作」）；`基础概率 = P(星级)×P(物品|星级)` 3 位小数，tooltip 明确“基础概率（幸运=0/普通形态/无保底），实际还受幸运、形态下限、5★/6★ 保底影响”；初始 i301 6.502%、i612 0.136%。提示/脚注写明 accent/sub 由星级表派生、同星越贵越难、指数含义。
- **物品加行/删行**：`＋ 新增物品` 生成 3★ i313、¥10,205（3★ 最高+1）、glyph cassette + 3 条绑定自定义本地化（名称/类别/描述；zh 唯一、en 非空），按钮/hint/脚注说明内置 48 id 保护（`builtin-item-ids.json`）；新增行可删并清理独占的 3 条词条；校验 1–200 条、每星至少 1 件、价格带不重叠、id 唯一；原 48 件内置删除按钮禁用。物品数/页签/摘要动态（48→49、本地化 304→307、绑定 159→162、通用 145）。实测加行 → 保存 catalog 49 条（accent/sub 派生）→ 重载保留 → 删除回 48/304。
- **强化表/道具表**：不提供加行按钮；hint/脚注说明运行时按固定 id 生效（`clawSize/valueMult/…`、`fever_charm/gold_bless`），不可新增/删除；本地化页仍可新增通用词条。
- **验证**：`tools/config-editor/verify-report.json`（2026-12-26T09:22:17Z）**760 passed / 0 failed / 0 skipped**，Chrome 实跑 11 张截图（未 --no-browser）：`browser-rarity-table.png`、`browser-items-added.png`、`browser-items-sidebar.png`、`browser-glyph-sidebar.png`、`browser-context-menu.png`、`browser-shared-category.png`、`browser-localization.png`、`browser-localization-custom.png`、`browser-after-save.png`、`browser-committed.png`、`browser-items-final.png`。原有侧栏/Git/单一入口/中文可编辑/按中文同步/未提交高亮回归全部保留。验证时真实数据哈希未变、真实 HEAD 仍 `43a4a4d`。
- **真实 61918 页面复核**（重启新 serve.py、提交后 HEAD `cca4c7b`）：校验=通过、Git 已连接且 **本地修改 0 / 与 HEAD 一致**、5 个页签（物品表 48 / 强化表 6 / 道具表 2 / 星级表 4 / 本地化文本 145）、已加载=`物品 48 · 强化 6 · 道具 2 · 星级 4 · 本地化 304（表内 159 / 通用 145）`、物品表 13 列含基础概率（i301 6.502%、i612 0.136%）、星级表 4 行权重 64/25/9/2、指数 0.5、概率 64/25/9/2%、件数 12×4、`pageErrors=[]`；截图 `real-page-items-026.png`、`real-page-rarity-026.png`（已更新为提交后干净页面）。

## 4. 其他

- **最终运行时验收**（默认 48 件、`game-config.json` 含 rarities、Test021 重建）：
  - 中文 1024/1600/1920 全量各 **175 PASS / 0 FAIL / 0 WARN / 0 溢出 / `结束 错误=0`**；英文 1024/1600 全界面 0 溢出；
  - `-endingpreview`：PASS（触发/立即写盘/ESC+Tab+暂停失效/结束切 10 亿目标）；`-freemode`：PASS（按钮=自由模式、无目标仅金额、不重播结尾）；
  - 日志：`final-cn-1024/1600/1920-log.txt`、`final-en-1024/1600-log.txt`、`ending-1600-log.txt`、`freemode-1600-log.txt`。
- **正式 Release**：`Succeeded errors=0 warnings=0 bytes=183279958 time=10.26s`；`Assembly-CSharp.dll` 含 BrandRuntime / EndingSequenceUI / GameConfig / RarityConfigRecord / ApplyRarityConfig / priceWeightExponent，不含 PresentationTour / FairgroundBuild；`app.info = Plush Reserve / 亿万娃娃屋`；启动冒烟：标题「亿万娃娃屋」、responding=True、窗口 `0,0,1920,1080`（默认全屏）、关闭正常 exit=0、Player.log 无 error/exception。见 `release-026.txt`、`Logs/FinalRelease026.log`。
- **最终包**：`PlushReserve-v0.2.6-Windows-20261226.zip`，62,781,382 字节，SHA256 `8f0d7a620f2d2486af171f005600869c4985e4a12bcc1336575d879b38e3a5e5`；161 entries、testzip 无错、使用说明首行 0.2.6、无 QA。
- 说明：`tools/catalog-editor` 仍为旧藏品工具（其 EFC 等仍按旧均匀概率展示）；新配表以 `tools/config-editor` 为准。`accent/sub` 不驱动实际卡面/星级光效（GachaVisualStyle 代码色板），本次未改 UI 颜色系统。
