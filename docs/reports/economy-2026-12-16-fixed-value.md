# 固定物品价值改版 · 数据 / 经济 / 配表验证记录（2026-12-16 晚）

## 一、用户反馈与本轮结论

用户反馈：开卡时出现「普通形态 / 稀有形态」是什么？不同娃娃只影响物品等级范围，其他不变；简单点，**相同物品的价值一样**即可，别花里胡哨。

本轮按 Lead 已定方向落地（task-13）：

1. **同一物品固定价值**：同一物品在任何形态、星级下限、批次、开卡下价值固定（相同 `valueMult` 下相同）。移除成色（condition）与行情抖动（jitter）的随机抽取与定价；`PullResult.condition` 保留为中性占位（`id="fixed"`、空 `label`，不参与定价/显示），`finalPrice = round(固定价值 × valueMult)`。
2. **48 件 `basePrice` 重算为固定价值**：通过旧随机定价的期望折算，保留旧 EFC≈1.66 亿与 3★<4★<5★<6★ 严格区间；目标 1 亿、全部升级成本 **39,504,887** 不变，覆盖比 **1.1910**（≥1.15）。
3. **形态逻辑不变**：`dollTier` 与 `Forms[].minRarity` 只决定星级下限（普通 3–6★ / 优质 4–6★ / 稀有 5–6★），不改变价格、权重、暴击或展示逻辑；形态不再是价格差异的来源。
4. **暴击整批加价保留**：`isCrit` 仍逐件按原概率判定；触发时 `critBonus = finalPrice` 计入本批总额，`finalPrice` 保持面价；`bestPullPrice`/图鉴 `bestPrice` 记面价。
5. 抽卡顺序、十抽/四十五抽保底、狂热券、存档键与 `SaveData` 字段、升级成本/效果、抓取物理、场景/UI 布局均未改。

> 说明：task-13 文案中的「180 件 basePrice」应为笔误——当前目录固定为 **48 件**（12/12/12/12），本次重算覆盖全部 48 件。

## 二、固定价值重算公式（一次性离线折算，已固化进目录）

对旧目录（随机定价版）每个物品：

```
oldBandMin[r], oldBandMax[r] = 旧目录该星级 basePrice 最小 / 最大值
oldPos = (oldBasePrice - oldBandMin[r]) / (oldBandMax[r] - oldBandMin[r])
newBase = round( oldBandMin[r] + (oldBandMax[r] - oldBandMin[r]) × (0.55 × oldPos + 0.35 × E[成色归一] + 0.10 × 0.5) )
```

- `E[成色归一] = 0.22557692307692306`（旧成色：微瑕品 0.86×16 / 良品 1.00×46 / 全新品 1.18×25 / 完美十品 1.45×10 / 初版编号 1.90×3，按 `(multiplier - 0.86)/(1.90 - 0.86)` 归一加权）。
- 四舍五入与 `Math.Round` 一致（银行家舍入；本次 48 件均未落在 .5 上）。
- 该式即「物品档内位置 0.55 + 平均成色 0.35 + 平均抖动 0.10」的期望值；重算后 `newBase` 直接成为物品固定价值/卡片面价（`valueMult=1`），同一物品多次开卡恒价。
- 旧随机定价的四种随机来源中，星级与物品的抽取保留（受形态下限/保底/幸运影响），成色与行情抖动抽取彻底移除。

## 三、最终数值（C# 与网站逐位一致）

| 项目 | 数值 |
|---|---|
| 3★ 固定价值区间 | **4,660 – 10,204**（12 件，均值 7,252.33，合计 87,028） |
| 4★ 固定价值区间 | **25,250 – 51,738**（12 件，均值 38,019.17，合计 456,230） |
| 5★ 固定价值区间 | **141,423 – 290,803**（12 件，均值 213,674.67，合计 2,564,096） |
| 6★ 固定价值区间 | **1,049,348 – 2,419,948**（12 件，均值 1,686,523.00，合计 20,238,276） |
| 区间缝隙 | 10,204 < 25,250；51,738 < 141,423；290,803 < 1,049,348（严格不重叠） |
| 形态单件期望（普通 / 优质 / 稀有） | 67,107.47 / 173,516.59 / 481,465.27 |
| `ExpectedFullClearBase()` | **166,153,129**（精确 166,153,129.18） |
| 全部升级总成本（未改） | **39,504,887** |
| 1 亿 + 全部升级成本 | **139,504,887** |
| 1.15× 需求 | **160,430,620.05** |
| 余量 | **+5,722,509.13** |
| 覆盖比值 | **1.19102**（≥1.15，满足） |

对比改版前：EFC 166,153,232 → 166,153,129（按物品逐一取整造成的约 103 元差异，0.00006%）；升级成本、目标、覆盖比 1.1910 基本不变。

### 48 件固定价值清单

- **3★**：i301 4,660｜i302 5,045｜i303 5,430｜i304 5,892｜i305 6,354｜i306 6,893｜i307 7,432｜i308 7,971｜i309 8,510｜i310 9,049｜i311 9,588｜i312 10,204
- **4★**：i401 25,250｜i402 27,098｜i403 29,254｜i404 31,718｜i405 34,182｜i406 36,646｜i407 39,110｜i408 41,574｜i409 44,038｜i410 46,502｜i411 49,120｜i412 51,738
- **5★**：i501 141,423｜i502 152,203｜i503 164,523｜i504 178,383｜i505 192,243｜i506 206,103｜i507 219,963｜i508 233,823｜i509 247,683｜i510 261,543｜i511 275,403｜i512 290,803
- **6★**：i601 1,049,348｜i602 1,141,748｜i603 1,241,848｜i604 1,349,648｜i605 1,465,248｜i606 1,588,348｜i607 1,719,248｜i608 1,857,848｜i609 1,996,448｜i610 2,135,048｜i611 2,273,648｜i612 2,419,948

## 四、行为契约

- **固定价值**：`CollectibleDef.basePrice` 即固定价值；`ComputeFixedPrice(item, valueMult)` 返回 `basePrice × valueMult`（非有限/非正倍率按 1 处理）；`RollItem` 使用 `(long)Math.Round(ComputeFixedPrice(...))` 得到 `baseRolledPrice = finalPrice`。
- **兼容签名**：保留 `ComputeBandPrice(item, cond, jitter, valueMult)`，内部直接等价于 `ComputeFixedPrice(item, valueMult)`（成色/抖动参数被忽略）；新增 `ComputeFixedPrice`，`RollItem` 内部走新方法。
- **成色占位**：`CollectibleDatabase.NeutralCondition = { id = "fixed", label = "", multiplier = 1.0, weight = 1, color = 透明 }`；`RollItem` 恒返回该占位；旧 `Conditions` 数组、`ExpectedConditionNorm`、`ExpectedItemPosition`、位置/抖动归一与权重常量已移除。旧 UI 读取 `result.condition.label` 时会得到空串，自然回退为只显示类别；UI 的品相展示与诊断已由 ui-gacha 侧移除。
- **期望公式**：`ExpectedBasePriceForRarity(r)` = 该星所有物品固定价值 `basePrice` 的算术平均值；`ExpectedBasePriceForForm(f)` = 该形态星数池（基础权重 3★64/4★25/5★9/6★2）内各星均值的加权平均；`ExpectedFullClearValue` = 1800 × 形态占比（85/12/3%）加权；`ExpectedFullClearBase()` = `Math.Round`。`GameStore.ValidateEconomy()` 要求 `EFC ≥ 1.15 × (1 亿 + 全部升级成本)`。
- **暴击/结算**：未改。`ExecuteGachaPull` 仍返回 `(results, totalEarned, critApplied)`；`finalPrice = baseRolledPrice`；`critBonus = isCrit ? finalPrice : 0`；`totalEarned = Σ(finalPrice + critBonus)`；`bestPullPrice`/`CollectionRecord.bestPrice` 记面价；随机序列只少抽了「成色 + 抖动」两次，仍单/多批一致。
- **形态与下限**：`RollItem` 池过滤 = `max(Forms[dollTier].minRarity, minRarity)`；`dollTier` clamp 0..2；同种子同下限下不同形态得到相同物品与价格。

## 五、改动文件

- `Assets/Scripts/Data/CollectibleDatabase.cs`：固定价值定价与 EFC 公式；`NeutralCondition`；移除成色/抖动随机与旧归一/期望函数；`ComputeFixedPrice` + 兼容 `ComputeBandPrice`；默认目录 48 件 `basePrice` 重算与注释更新。
- `Assets/Scripts/Data/GameStore.cs`：仅更新结算注释为固定价值口径（逻辑未改）。
- `Assets/Resources/Catalog/catalog.json`：48 件固定价值（规范 JSON，UTF-8 无 BOM）；SHA256 `6014ACE83D13ED64D8909A7F8A3B392C4B72D1961CD838E460623485B3E21929`。
- `tools/catalog-editor/catalog-core.js`：固定价值经济核心（EFC = 固定价值均值加权）；移除成色/抖动/档内位置权重与函数。
- `tools/catalog-editor/editor.js` / `index.html` / `editor.css`：移除「档内位置」列与相关逻辑；区间/期望/说明改为固定价值口径；仍保持 10 列表格与离线/服务器双模式。
- `tools/catalog-editor/verify-logic.cjs`、`verify-browser.cjs`、`README.md`：更新断言、固定价值区间/EFC/说明与文档。
- `.tools/economy-tests/Program.cs`：新增 1 项固定价值专项测试（同物品重复 RollItem 恒价 × 多种 valueMult/形态/批次），改写/加强 4 项既有断言（固定价值区间与兼容签名、形态只改星级下限、中性成色占位与同批同物品同价、EFC 固定价值独立复核），并更新旧断言中的区间/价格/EFC 数值；`economy` 输出增加 `fixedValueMode` 与 `neutralConditionId`。
- `docs/交付说明.md`、`docs/reports/midnight-glass-boutique-2026-12-16.md`：补充固定价值修订与口径提示；本报告为新经济口径记录。

## 六、验证（不运行 Unity/Play/构建/git）

复跑入口：`.\.tools\catalog-run.ps1`（或 `-SkipBrowser` 跳过无头浏览器）。

| 验证 | 结果 | 证据 |
|---|---|---|
| C# 纯逻辑回归（`dotnet run --project .tools/economy-tests`） | **34 / 34 通过** | `.tools/catalog-editor-evidence/economy-regression.txt`、`.tools/economy-regression-v2.txt` |
| 目录默认一致 + 运行时加载/回退证明（`check-defaults`/`proof-load`/`proof-fallback`/`proof-malformed`） | **4 / 4 通过** | `.tools/catalog-editor-evidence/catalog-runtime-proofs.txt` |
| 网站纯逻辑（含与 C# 输出交叉比对） | **99 / 99 通过** | `.tools/catalog-editor-evidence/logic-verify.txt`、`csharp-economy.json` |
| 无头 Chrome（file:// 离线 + 本地服务器临时副本写回） | **58 / 58 通过** | `.tools/catalog-editor-evidence/browser-verify-log.txt`、`browser-verify-summary.json`、`screenshots/` |
| 离线 C# 编译检查（`.tools/scene-compile-check`，全部 `Assets/Scripts/**/*.cs` + Unity 程序集） | **0 错误 0 警告** | `.tools/catalog-editor-evidence/script-compile-check.txt` |

关键断言（C#）：

- **固定价值区间**：3★[4,660,10,204]、4★[25,250,51,738]、5★[141,423,290,803]、6★[1,049,348,2,419,948] 精确匹配，任意 `valueMult`（0.01/0.5/1/1.26/2/4.9/100）下相邻星区间不越档；每件物品旧签名 `ComputeBandPrice` 在抖动 0.92/1.12 两端、`valueMult` 1/1.26/4.9 下都等于 `round(basePrice × valueMult)` 且在本档区间内。
- **同物品恒价**：6 个种子 × 3 形态 × 60 次重复抽取一致；4 个 `valueMult`（1/1.26/2.5/4.9）× 24,000 次 `RollItem` 覆盖全部 **48 件 × 4 倍率 = 192 组**，每组价格集合大小均为 1 且等于 `round(basePrice × valueMult)`；`condition.id` 仅出现 `fixed`，`condition.label` 为空，`critBonus=0`。
- **形态只改下限**：同种子下 tier 0 vs tier 2（保底 Legend5）、tier 0 vs tier 1（保底 Epic4）得到相同物品/价格/中性占位；普通/优质/稀有分别不低于 3/4/5★。
- **暴击**：100 抽样本包含触发/未触发；`finalPrice = round(basePrice)`、`critBonus = isCrit ? finalPrice : 0`、`totalEarned = 面价合计 + 加价合计`、`bestPullPrice`/图鉴记面价；同批同一物品多次出现面价一致。
- **EFC**：独立重算（不复用 `Expected*`）与 `ExpectedFullClearValue()` 差 < 1e-6；`ExpectedFullClearBase()==166,153,129`；覆盖比 ≈ 1.19102；全升级成本 39,504,887 与买满实际花费一致。
- **网站**：EFC 显示 ¥166,153,129、余量 +¥5,722,509、比值 1.1910；区间表显示 4 档新区间与缝隙 ✓；表头 10 列且无「档内位置」；说明文字不含成色/抖动；导出 JSON 与工程 `catalog.json` SHA256 相同（`6014ACE8…`，镜像与导出副本同哈希）；导出 CSV 首行 i301=4660；保留搜索/筛选/实时校验/导入还原/服务器写回全部通过。

## 七、未验证项 / 边界

- 本任务未运行 Unity Editor/Play/构建/git（按分工）；Unity 侧编译、Play、回归与构建由 Lead 统一执行。`.tools/scene-compile-check` 的 .NET 编译检查只证明 C# 语法/类型可编译，不等同 Unity 编译。
- 卡片/详情「不再显示品相」由 ui-gacha 负责（Data 侧已返回空 label 的中性占位）；我未改 UI 文件。
- 旧档兼容：`PullResult.condition` 字段保留；`CollectionRecord.bestCond` 旧值保留在存档中但不再更新为成色文案（新记录为空串）；`ComputeBandPrice` 旧签名保留但忽略成色/抖动。
- 期望全抓完为固定价值口径的期望值，不含售价升级/幸运升级/暴击；实际单局仍受形态/星级抽取随机影响；仍不构成人工通关时长承诺。
