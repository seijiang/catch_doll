# 0.2.19 物品成交价完整数字 + price_unchanged（仅折扇固定成交价）验收

日期：2026-12-27。隔离工程 `Logs/TrialCut`（`TrialCutQA_1227`，不碰玩家正式存档）；QA 脚本 `.tools/cinema/PriceProbe.cs` 复制到 `Assets/QA/` 后随 `FairgroundBuild.Test` 构建。

## 1. 用户要求与范围

1. **显示物品价格时不用「万」**：只改物品成交价相关显示，其它金额（商店强化/道具价格、余额、目标、整批加价等）不动。
   - 改完整数字的位置：开盒卡面价格 `HoloCardItem.priceText`；卡面悬停「成交价」`CardHoverTip`；点击详情「成交价」/「最高成交」`CardDetailOverlay`；5★/6★ 聚光近景价 `GachaStageUI.rareFocusPriceText`；图鉴格「最高 ¥… · ×N」`GameHUDController.Record`。
   - 例：`¥17.84万` → `¥178,383`；折扇 `¥1,937.12万` → `¥19,371,213`。
   - 保留 `FormatMoney(amount, compact=true)` 原文给商店价格（4 处）等；`GameLocalization.ShortenMoneyUnits` 只处理含万/亿的文本，完整数字不再命中。
   - **窄卡适配**：`HoloCardItem` 价格格 0.062–0.938 加宽到 0.042–0.958；`SizeLabel(priceText, …)` 最小字号比例由 0.66 降到 0.38（仅价格，需要缩小才生效）。1024 十连最窄 157×218 卡面自动缩到 22.1px，`¥19,371,213` 完整显示不省略；246 卡 35.2px、330 卡 47.5px。
2. **物品加一列 `price_unchanged`，默认 false；true 则成交价格永远不变、不受强化影响；只给折扇设为 true；不改任何游戏内解释，只改代码/数据。**
   - `catalog.json` 52 件全部在 `basePrice` 后加入 `"price_unchanged": false/true`；**仅 `i613` 折扇为 true**，其余 51 件 false。
   - 运行时：`CollectibleDef` / `CatalogItemRecord` 加 `public bool price_unchanged`；`ParseCatalogJson` 读入；`ExportCatalogJson` 按同顺序写出。
   - 定价：`CollectibleDatabase.ComputeFixedPrice(item, valueMult)` 在 `price_unchanged` 时直接返回 `Math.Max(0, basePrice)`（忽略售价倍率）；`ComputeBandPrice` 兼容入口同路；`RollItem` 经它得到 `finalPrice/baseRolledPrice`。
   - **「永远不变」包括暴击**：`GameStore.ExecuteGachaPull` 对 `price_unchanged` 物品不再滚 `isCrit`（`critBonus=0`），所以「富豪竞价」强化也不会给折扇多加一份面价；`valueMult` Lv15（×4.90）同样无效。普通物品的售价倍率/暴击逻辑不变。
   - 未改任何本地化、物品描述、游戏内解释文案或 UI 提示；只在开发文档/报告中记录规则。
   - 配表工坊「物品表」新增同名列（`basePrice` 后，true/false 下拉，默认 false，可 diff/回退/新增行默认 false）；`serve.py`、`config-core.js`、`editor.js` 同步；`catalog.json` 字段顺序 `id,rarity,name,category,basePrice,price_unchanged,desc,glyph,accent,sub[,icon]`。

## 2. 实机验收（`PriceProbe`，最终源码）

| 运行 | 结果 | 关键结果 |
|---|---|---|
| 1024×768 中文 | **24 PASS / 0 FAIL** | 见下 |
| 1600×900 中文 | **24 PASS / 0 FAIL** | 同上 |
| 1920×1080 中文 | **24 PASS / 0 FAIL** | 同上 |
| 1024×768 英文 | **24 PASS / 0 FAIL** | 完整数字 `¥19,371,213`，英文文案 `Best … / Best sale … / Sale price …` 同样不溢出 |
| `TrialProbe -gachaTrial` 1600×900（结尾回归） | **59 PASS / 0 FAIL** | 翻牌→收钱离场→结尾 25.6s→退出照常；`receipt` 等全阶段文字无溢出 |

每次 `PriceProbe` 覆盖（四档均通过，共 **96 PASS**）：

- 数据：折扇 `i613.price_unchanged=true`，全部 52 件中仅它为 true，其余 51 件 false。
- `ComputeFixedPrice`：折扇在 1 / 1.5 / 4.9 / 0.01 倍率下均 = ¥19,371,213；`ComputeBandPrice` 同；普通 i504 仍 = `basePrice × 3`。
- `RollItem` 真实抽样（`valueMult=3.7`、必出 6★、稀有形态）：4000 次中折扇 89 次（每次 `finalPrice=baseRolledPrice=¥19,371,213`，bad=0），其它 3911 次按 `round(base×3.7)`，bad=0。
- 图鉴记录 `最高 ¥19,371,213 · ×12`、图鉴详情 `最高成交 ¥19,371,213 · 已收藏 ×12` 完整不溢出（`1024-collection-record-i613.png`、`1024-detail-collection-i613.png`）。
- 真实 `HoloCardItem` 卡面（6★ 折扇、384 PNG 图标+全息 shader）：157×218（1024 十连最窄）22.1px、246×342 35.2px、330×458 47.5px，文字均恰为 `¥19,371,213`，无 overflow/truncation，无万/亿（`1024-cards-full-price-i613.png` 等）。
- `CardHoverTip`：`成交价 ¥19,371,213`，不溢出（`1024-hover-tip-i613.png`）。
- `CardDetailOverlay.ShowPull`：`成交价 ¥19,371,213`（`1024-detail-pull-i613.png`）。
- 实际商店升级：把 `valueMult` 拉满 Lv15（×4.90）、`critSell` 拉满（critChance=0.35）、`luck` 拉满；在真实 `GameStore.ExecuteGachaPull` 中（抑制自动结尾）：折扇抽到 3–5 次，每次 `finalPrice=¥19,371,213`、`baseRolledPrice` 同、`isCrit=false`、`critBonus=0`；若按倍率本应 ¥94,918,936。其它物品约 197–297 件均按 `round(base×4.90)`、且暴击 68–94 次正常。

## 3. 配表工坊

- `serve.py`：`ITEM_FIELDS` 加入 `price_unchanged`；`to_bool(value, default=False)` 兼容 true/false/0/1；`prepare_save` 写布尔值、`workspace_from_docs` 读默认 false。
- `config-core.js`：`ITEM_FIELDS`、`DIFF_FIELDS.items`、`canonicalItemFromState`、`copyItemForEdit`、`buildPayload`、`stateSnapshot`、`computeDiff`（缺省/旧基线 false 等价，不会把 48 件全标脏）、`CELL_REVERT_NATIVE.items`、`cellRevertInfo`、`revertComparable`、`addItem` 默认 false 全部接入。
- `editor.js`：物品表 `basePrice` 后新增 `price_unchanged` 列（true/false 下拉，`data-field="price_unchanged"`，change 写布尔值并重算校验/diff）；右键单元格回退沿用通用逻辑。
- fixture `base48-categories`：补入 v0.2.17 新增的 3 条通用词条（261→264 loc）、同步内置键 152 / 翻译记忆 312；catalog 补 `price_unchanged:false` 并保持 LF。`verify.cjs` 同步 10 字段 / 14 格 / 回退计数，新增 price_unchanged 默认/保存/序列化/diff/回退/新增行/编辑器列共 9 项。
- 结果：`verify --no-browser：**749 通过 / 0 失败 / 3 跳过**（跳过 3 项无头浏览器流程；总 752），`tools/config-editor/verify-report.json` 已更新为本次结果；浏览器全量未运行`（`--no-browser`；浏览器全量流程本次未运行，不计入）。
- 备注：fixture 原先还停留在 v0.2.17 之前的 261 loc/149 内置/309 记忆，导致 `verify --no-browser` 在本次开工前已有约 40 项与本次改动无关的失败；本次已把 fixture 与计数对齐到当前真实基础（264/152/312），一并修复。

## 4. Release / 包

- 正式 Release：``Succeeded errors=0 warnings=0 bytes=183638750 time=00:00:09.51``
- 全屏冒烟：title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0；Player.log 无 Exception/Error。见 `release0219-smoke.txt`。
- `Assembly-CSharp.dll` 对比 0.2.18：`price_unchanged` 字符串 0.2.19=True / 0.2.18=False；`PrepareFreeModeOnLaunch=True`；`ShowFinalReceipt=False`；不含 `TrialProbe`/`PresentationTour`/`FairgroundBuild`。
- 包：`Builds/PlushReserve-v0.2.19-Windows-20261227.zip`，`**63,060,422 字节**，161 个文件，`testzip=None`，无 QA/构建脚本；SHA256 `b06037598ccadaefa4d726d69384bc3491aedcf9a8aea1cdd10bf85e7f0a5359``；包内 `使用说明.md` 首行 0.2.19 且与 `docs/晴空游园会.md` 同文。`v0.2.18` 与更早 zip 保留不动。

## 5. 边界 / 说明

- 完整价格仅针对**物品成交价**；商店强化/道具价格、顶栏余额/目标、整批加价（`critBonus`）等仍是原格式（部分继续使用万/亿），符合「其他的不用管」。
- `price_unchanged=true` 被解释为「成交价永远不变」：除不吃 `valueMult` 外，也不参与富豪竞价（否则该物品实际入账会随 critSell 强化变化）。普通物品暴击逻辑未改。
- 未改任何游戏内描述/提示文字；`price_unchanged` 是数据/代码列，物品表描述、本地化 272 条均未动。
- 1024 十连最窄卡面的完整价格会缩到约 22.1px（仍完整可读、不省略）；单抽大卡保持 47.5px。其它普通物品价格大多更短，字号接近原来的 36px。
- 验收通过真实组件方法/按钮回调（`HoloCardItem.Bind`、`CardDetailOverlay.ShowPull`、`CardHoverTip.Show`、`ExecuteGachaPull`）和实拍截图；**未用 OS 级物理鼠标点击**，未做真人长时试玩。真实随机抽取在 QA 中多次采样确认折扇命中；`price_unchanged` 的静态/运行时断言均实跑。
- 验收脚本曾修正两处测试自身问题（合成 6★ 卡未传全息 shader 被 HoloFoil 盖白；英文断言未用英文文案），以及合并 TrialProbe 时漏掉 `money++` 的前情，均仅测试脚本、不影响业务代码。
