# 亿万娃娃屋 · 配表工坊（tools/config-editor）v0.2.6

把**物品表、强化表、道具表、星级表、本地化文本**做成表格式本地网页：浏览器里直接改中英文与数值，实时校验，**保存回工程**（原子写入三份运行时 JSON），并用左侧「本地修改」栏对比 Git HEAD、**仅本地 commit** 三份数据文件。页面零 CDN / 零第三方库；`serve.py` 仅用 Python 3 标准库。

> **v0.2.6 · 星级表 / 基础概率 / 物品增删**
> - 新增「星级表」页签（rarities，4 行 3–6★）：主色 accent、深色 sub、基础权重 baseWeight、价格权重指数 priceWeightExponent、只读「基础星级概率」「件数」。
> - accent / sub **只在星级表编辑**，是图集缺图时的程序化备用图标配色；正常 48 件都有图集，不改变卡面或星级特效。物品的 accent / sub 由星级表按 `item.rarity` 派生（保存写回 catalog，大写），物品表不再有 accent/sub 可编辑列，也不再校验物品输入的颜色。
> - 物品表新增只读「基础概率」列（3 位小数），随 basePrice / rarity / 星级表 baseWeight / priceWeightExponent 实时刷新；tooltip 与脚注说明它是**基础概率**（实际还受幸运、形态下限、5★/6★ 保底影响）。
> - 物品表可「＋ 新增物品」/删除自定义物品；`builtin-item-ids.json` 的 48 个内置 id 不可删；强化表 / 道具表仍固定 id，不提供加行，UI 说明原因。
> - 运行时已放宽「恰好 48 件」为 **1–200 件**；每星至少 1 件、id 唯一、价格带不重叠等规则保留。
>
> 与 `tools/catalog-editor` 独立，不修改它。`catalog.json` 写回格式与它 / `CollectibleDatabase.ExportCatalogJson()` 一致（2 空格缩进、末尾换行、字段顺序 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`）。

## 快速开始

**Windows：** 双击本目录 `打开配表工坊.cmd`（`cd /d "%~dp0"` 后 `python serve.py --port 0 --open`，自动选空闲端口并打开浏览器）。

```powershell
python tools/config-editor/serve.py            # 默认 http://127.0.0.1:8766/
python tools/config-editor/serve.py --port 0   # 8766 被占用时自动选空闲端口
python tools/config-editor/serve.py --open     # 启动后打开默认浏览器
```

- 默认只监听 `127.0.0.1`，只用于本机配表；**必须通过本地服务器打开**（`file://` 会显示明确启动提示，不支持离线编辑/保存）。
- 没有镜像文件：GET 直接读工程三份 JSON，保存直接写这三份。
- **写完 JSON 记得让 Unity 重新导入**：回到 Unity 先停止 Play，等自动刷新 / 按 Ctrl+R 重新导入，再进入 Play 或重新打包；运行中的旧 Play 不会热更新配置（左侧栏底部与成功提示也会提醒）。
- **升级到 v0.2.6 必须重启正在运行的 `serve.py`**：真实服务若仍是旧代码（不返回 `config.rarities` / `meta.builtinItemIds`，也不写 rarities），新页面会误以为 rarities 缺失并用默认值显示；用旧服务保存会把 rarities 丢掉。请在空闲时重新启动编辑器服务；本仓库提交时**未**动运行中的真实服务进程。
- 模型/引擎运行时读取三份 JSON 的 schema 见下；本工具不改 C# / ProjectSettings。

### serve.py 参数

| 参数 | 说明 |
|---|---|
| `--host` / `--port` | 默认 `127.0.0.1` / `8766`；`--port 0` 自动选空闲端口 |
| `--open` | 启动后打开默认浏览器 |
| `--root <dir>` | 替代工程根目录：三份数据相对它定位，**也作为 Git 仓库根**（验证用临时副本/临时仓库时使用） |
| `--catalog` / `--config` / `--localization` | 分别覆盖三份 JSON 路径（**提交只支持 `--root` 下的标准三路径**；单独覆盖路径时 commit 会被拒绝） |
| `--builtin-keys` | 内置本地化 key 清单路径，默认 `tools/config-editor/builtin-keys.json`（304 条） |
| `--builtin-item-ids` | 内置物品 id 清单路径，默认 `tools/config-editor/builtin-item-ids.json`（48 条，不可删） |
| `--memory` | 翻译记忆路径，默认 `tools/config-editor/translation-memory.json`（305 条） |
| `--atlas` | glyph 图集 PNG 路径；默认先找 `<root>/Assets/Resources/FairgroundIcons/Treasures.png`，否则用真实工程图集（不复制进工具目录） |
| `--check` | 只读校验当前三份文件（与保存同规则），不写盘、不提交、不启动服务 |

> 测试/验证务必用 `--root` 指向临时副本；`verify.cjs` 从不向真实路径 POST，也从不提交真实仓库（前后比较真实文件哈希与真实 HEAD）。

## 一、数据模型（v0.2.6）

### 1. `Assets/Resources/Config/game-config.json`

```json
{
  "rarities": [
    { "rarity": 3, "accent": "#6FA8A0", "sub": "#3F6F68", "baseWeight": 64.0, "priceWeightExponent": 0.5 },
    { "rarity": 4, "accent": "#9A82B8", "sub": "#5E4A78", "baseWeight": 25.0, "priceWeightExponent": 0.5 },
    { "rarity": 5, "accent": "#D8B25C", "sub": "#8A6A2E", "baseWeight": 9.0, "priceWeightExponent": 0.5 },
    { "rarity": 6, "accent": "#C24C58", "sub": "#7E2A34", "baseWeight": 2.0, "priceWeightExponent": 0.5 }
  ],
  "upgrades": [ { "id": "clawSize", "name": "巨型钛金爪", "tag": "CLAW", "desc": "…", "maxLevel": 12, "baseCost": 4000, "costScale": 1.8, "step": 0.05 } ],
  "consumables": [ { "id": "fever_charm", "name": "狂热幸运券 ", "tag": "FEVER", "desc": "…", "baseCost": 8000 } ]
}
```

- **顶层顺序固定 `rarities, upgrades, consumables`**。`rarities` 恰好 4 行，字段顺序固定 `rarity, accent, sub, baseWeight, priceWeightExponent`，`rarity` 必须为 3、4、5、6 且各一行。
- `accent` / `sub`：`#RRGGBB` 颜色（小写输入可接受，payload/保存归一化大写）。它们**只是图集缺图时的程序化备用图标主色 / 深色**；正常图集 48 件都有图，不参与卡面或星级特效。它们是**单源数据**：只在星级表编辑，物品表与 catalog 里的 accent/sub 都是按 `item.rarity` 派生的只读值。修改某星 accent → payload / 保存时该星全部物品的 catalog accent 同步；异星不变。加载时**忽略**磁盘 catalog 中与星级表不一致的 accent/sub（不报错，仍按星级表派生）。`catalog.json` 的 9 字段顺序不变（仍含 accent/sub，只是值派生）。
- `baseWeight`：大于 0 的有限数；`priceWeightExponent`：0–2 的有限数（含边界）。数字字段接受 JSON 数字或十进制数字字符串。
- `upgrades` 恰好 6 行、id 固定 `clawSize, valueMult, clawGrip, luck, clawSpeed, critSell`（不可新增 / 删除；运行时按固定 id / 效果实现）；每行 8 字段 `id,name,tag,desc,maxLevel,baseCost,costScale,step`。`maxLevel` 1–99 整数、`baseCost` 正整数、`costScale` 1–3、`step > 0 且 ≤ 1`。
- `consumables` 恰好 2 行、id 固定 `fever_charm, gold_bless`（不可新增 / 删除）；每行 5 字段 `id,name,tag,desc,baseCost`；`baseCost` 正整数。
- 用户当前数据保留：`fever_charm.name = "狂热幸运券 "`（末尾空格，对应 localization key=`狂热幸运券 `、en=`Fever Ticket`）；**不要改回旧名**。
- **旧 schema 兼容**：如果读到的 `game-config.json` 没有 `rarities`，加载时使用内置默认 4 行（与上表默认值相同）；保存时会写回 `rarities`。相对 Git HEAD 的 diff 会把缺失 rarities 的基线视为**新增 4 行**（20 格；见下「本地修改」）。

### 2. `Assets/Resources/Catalog/catalog.json`（9 字段不变）

```json
{ "items": [ { "id": "i301", "rarity": 3, "name": "复古游戏卡带", "category": "怀旧潮玩",
  "basePrice": 4660, "desc": "…", "glyph": "cassette", "accent": "#6FA8A0", "sub": "#3F6F68" } ] }
```

- 字段顺序固定 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`；**不含 key / English**。`name/category/desc` 写盘时取绑定 localization 条目的 `zh`；`accent/sub` 写盘时按 `item.rarity` 取星级表派生值（大写）。
- 物品 **1–200 条**（原「恰好 48 条」已放宽）。当前真实数据 48 件。每星至少 1 件、`id` 唯一非空、`rarity` 3–6 整数、`basePrice` 正整数、相邻星级价格带 `max[r] < min[r+1]`、`glyph` 非空、绑定 key 有效、中英文文本非空。
- **内置保护**：`builtin-item-ids.json` 的 48 个 id（i301–i312 / i401–i412 / i501–i512 / i601–i612）不可删除；编辑器里这些行的删除按钮禁用，服务端校验也会拒绝缺少内置 id 的 payload。自定义物品可删除。
- 新增物品默认：`rarity=3`；唯一 id 从 `i313`、`i314`… 递增（扫描已用 id）；`basePrice` = 当前 3★ 最高 basePrice + 1（当前 10204 → **10205**；小于 4★ 下限 25250，合法）；`glyph=cassette`；中文名 `新物品 N` / English `New Item N`；类别 `新类别 N` / `New Category N`；描述占位 `新物品 N 的占位描述。` / `Placeholder description for New Item N.`。同时自动追加 3 条绑定的自定义本地化词条（`custom_N`；zh 全局唯一、en 非空），新增后校验立即通过。
- 删除自定义物品时，只清理**它独占的 3 条自定义本地化词条**：删除后仍被其它表行引用的共享 key、内置 key 一律保留；内置物品不可删。
- 价格带校验示例：3★ 最高 10205 与 4★ 最低 25250 不重叠；把 3★ 物品改到 25250 以上 → 校验错误「价格带重叠」，不会保存。3★ 物品数量变化只改变件数与同星价格权重（最高价亦随物品集合变化）。

### 3. `Assets/Resources/Config/localization.json`（结构不变）

```json
{ "entries": [ { "key": "亿万娃娃屋", "zh": "亿万娃娃屋", "en": "Billion-Dollar Dollhouse" } ] }
```

- 每条恰好 `key / zh / en` 三个字符串字段；`key` 稳定、永不因改中文而变；`zh` 与 `en` 都可编辑。`key` 唯一非空；`zh` 非空且**全局唯一**（精确字符串，不 trim）；`en` 非空；内置 key（`builtin-keys.json`，304 条）不可删除（可改 zh/en）。
- 当前真实数据 **304 条**。新增自定义行自动生成唯一 `custom_1`、`custom_2`… key，未被任何表引用且非内置时可删除。用户改名 `狂热幸运券 `（key 即 `狂热幸运券 `，含末尾空格，必须原样保留）保留。
- **单一编辑入口（本地化页隐藏绑定词条）**：物品 / 强化 / 道具表的文本列绑定 `nameKey/categoryKey/descKey`（强化/道具 `nameKey/descKey`），这些绑定词条**完全不在本地化页渲染**（不是置灰/折叠）；本地化页只显示未被三表引用的通用词条。当前 **304 总 / 159 表内绑定隐藏 / 145 通用可见**。新增一件物品会新增 3 条绑定词条 → **307 总 / 162 绑定 / 145 通用**（通用保持 145）；删除该物品后回到 304 / 159 / 145。
- 改表格中文/English → 更新该 key 的 `localization.zh` / `en`；改本地化页通用文案 → 直接写 localization；改本地化页的 zh/en 若影响被引用 key，表格单元格同步。共享 key（当前 `潮流手办` 被 items[2].category / items[13].category 共用）改一处所有引用同步；共享 key 的 `usage=2`、input title 标注「同 key 共 2 处引用…」。
- 筛选只过滤当前可见通用词条；按绑定词（如 `复古游戏卡带` / `巨型钛金爪` / `狂热幸运券 ` / `潮流手办`）搜索 = 0 条并显示空状态说明。`data-loc-row` / `data-index` 始终是 `state.loc` 原始索引（隐藏行不渲染、索引不压缩）。
- 「按中文同步英文」：所有 English 单元格的 `↻` 与右键菜单同理；按当前中文在 `translation-memory.json` **精确匹配**（不调用外部服务）；找不到只 toast「未找到该中文对应的英文，请手动填写」，不清空。按钮数按可见目标动态（物品 144 / 强化 12 / 道具 4 / 本地化 = 当前通用数 145）。
- 运行时仍读完整 304 条（隐藏只是编辑器视图规则，不改变 JSON）。

### 4. 编辑器元数据（非运行时）

| 文件 | 内容 |
|---|---|
| `builtin-keys.json` | `{ "keys": [...] }`，304 个稳定内置 key（迁移时 304 条 localization 的 key，含 `狂热幸运券 `，不含旧代码词条）。保存时一个都不能少。 |
| `builtin-item-ids.json` | `{ "ids": ["i301", …, "i612"] }`，48 个内置物品 id（不可删除）。 |
| `translation-memory.json` | `[{ "zh": "…", "en": "…" }]`，305 条（代码旧词条 ∪ 迁移时 localization，localization 优先）；只用于按中文同步英文。 |

### 5. 基础概率模型（编辑器展示 / 校验与运行时一致）

顺序：**先按权重抽星级，再在同星内按价格加权抽物品**。

- 基础星级概率：`P(r) = baseWeight[r] / Σ baseWeight`（4 行基础权重求和；默认 64,25,9,2 → **64.000% / 25.000% / 9.000% / 2.000%**）。
- 幸运会改变星级权重（现有公式）：`w3 = max(14, baseWeight3 - 2.2*luck)`，`w4 = baseWeight4 + 1.15*luck`，`w5 = baseWeight5 + 1.1*luck`，`w6 = baseWeight6 + 0.45*luck`；此时 `P(r) = w_r / Σw`。**形态 / 5★/6★ 保底只做星级下限过滤**（保底相关不改变同星内的条件概率）。编辑器显示的「基础概率」「基础星级概率」只对应**幸运=0、普通形态、未触发 5★/6★ 保底**的基础值；实际还受幸运、形态下限、5★/6★ 保底影响。
- 同星内价格加权：设该星当前物品 `basePrice` 最大值为 `M`，指数 `e = priceWeightExponent[r]`，`w_i = (M / basePrice_i) ^ e`，`P(item | r) = w_i / Σ(同星 w_j)`，`P(item) = P(r) × P(item | r)`。
  - `e = 0`：同星等概率（每件 `P(r)/件数`）。
  - `e = 0.5`（默认）：越贵概率越低但温和（权重 ∝ 1/√价格）。
  - `e = 1`：严格 `1/basePrice` 反比。
  - 允许 0–2（含边界）。越贵不会更便宜反而更高的性质在 e>0 时对同一星级成立；改 e 只影响该星条件概率，不改基础星级概率。
- 实时刷新：改物品 `basePrice` / `rarity`，或改星级表 `baseWeight` / `priceWeightExponent` → 物品表「基础概率」与星级表「基础星级概率」「件数」立即更新（旧值/非法值显示 `—`）；改星级 `accent/sub` 同步派生到 payload 的 catalog（不重建表格）。星级表非法时校验报错、保存禁用。
- 示例：默认指数 0.5 时 `i301` = 6.502%、`i302` = 6.249%、`i612` = 0.136%（3 位小数百分比）。新增 1 件 3★（basePrice 10205）后 3★ 件数 12→13，总概率仍 = 1。
- **EFC 变化提示**：默认指数 0.5 时，ExpectedFullClearBase 从 `166,153,129` 变为约 `161,157,343`（主流程核算）；1.15× 余量仍满足原目标。修改 `baseWeight` / `priceWeightExponent` 后请重新核算 EFC。

## 二、页面功能

### 顶部与五个页签

- 状态条：加载状态 / 模式徽标 / 未保存修改提示（`● 有未保存修改` ↔ `与磁盘一致`）/ 最近保存摘要；支持 `Ctrl+S`；`beforeunload` 与「重新载入」会确认。「已加载」示例：`已加载：物品 48 · 强化 6 · 道具 2 · 星级 4 · 本地化 304（表内 159 / 通用 145）`（新增 1 件物品后：`物品 49 · … · 星级 4 · 本地化 307（表内 162 / 通用 145）`）。
- 页签顺序：**物品表（动态，默认 48） / 强化表 6 / 道具表 2 / 星级表 4 / 本地化文本 145（只计可见通用）**。
- **星级表（4 行，固定）**：列 `# | rarity（只读）| 主色 accent | 深色 sub | 基础权重 baseWeight | 价格权重指数 priceWeightExponent | 基础星级概率（只读）| 件数（只读）`。4 行 rarity 3–6 只读，不可增删行；其余 4 列行内可编辑（小写颜色可接受，payload/保存大写）。改任意值：「基础星级概率」/「件数」与物品表的「基础概率」实时刷新；accent/sub 改动派生到物品与 catalog（保存后 items 表不显示 accent/sub 但仍派生）。规则见脚注：恰好 4 条、rarity 3–6 各一行、`#RRGGBB`、baseWeight > 0、指数 0–2；概率口径与幸运/形态/保底说明在 hint/脚注/tooltip。
- **物品表（默认 48 行，可 1–200）**：列 `# | id | 星级 | 中文名 | English name | 类别中文 | English category | 固定价值 basePrice | 基础概率（只读） | 中文描述 | English description | glyph（含预览）| 操作（删除）`。**不再有 accent/sub 输入列**（由星级表派生）。所有文本行内编辑；「基础概率」只读 3 位小数、随 basePrice/rarity/星级表权重与指数实时刷新，tooltip 明确「基础概率…实际还受幸运、形态下限、5★/6★ 保底影响」。工具区「＋ 新增物品」：新增一行 3★ + 3 条绑定的自定义本地化（名称/类别/描述，`custom_N`，zh 全局唯一，en 非空；默认 id i313/ i314…、basePrice = 当前 3★ 最高 +1、glyph=cassette）。新增行右侧「删除」按钮对自定义物品可用；内置 48 个 id 的删除按钮禁用并在 title 说明不可删。脚注说明：1–200 条、每星至少 1 件、价格带、accent/sub 取星级表、内置保护、删除只清理独占 3 条自定义词条、基础概率口径。
- **glyph 预览**：glyph 文本左侧 40×40 方块，来自 `Assets/Resources/FairgroundIcons/Treasures.png`（3072×2304，8×6，每格 384）；`GET /api/atlas.png` 直接读原图（不复制进工具目录、不内嵌 base64）；glyph 文本实时切换；未知 glyph 显示「无图」占位。
- **强化表（6 行）**：id（只读固定）、中英文名/描述（单一本地化入口）、tag、maxLevel、baseCost、costScale、step、只读「每级效果」（随 step 实时生成，如 `爪径 +0.05/级`、`售价 +26%/级`、`整批加价概率 +3.5%/级`）。**没有加行 / 删除按钮**；hint 与脚注说明固定六项 id 及运行时按固定 id / 效果实现。
- **道具表（2 行）**：id（只读固定）、中英文名/描述（单一入口）、tag、baseCost；fever 用户改名（`狂热幸运券 ` / `Fever Ticket`）可在此编辑并回写同 key 的 localization。**没有加行 / 删除按钮**；hint/脚注说明固定两项 id 及运行时原因。
- **本地化文本表（4 列，仅通用文案）**：`key（只读 · 稳定）| 中文文本（可编辑）| English（可编辑）| 操作（删除）`。只渲染未被三表引用的通用词条（当前 145；新增物品后绑定词 +3 → 通用仍 145、隐藏 162、总 307）。内置通用 key 不可删（按钮禁用）；新增 custom 行自动 `custom_N`（raw 索引 = 当前 `state.loc.length`，可见）、未引用可删除。

### 左侧「本地修改」栏 + 未提交高亮 + 本地 Git 提交

- 以 **Git HEAD** 为基线：服务端用 `git show HEAD:<rel>` 读取三份数据（`--root <临时仓库>` 时基于该 root 的 Git）。**旧 zh-key schema / 旧无 rarities schema 自动兼容**：旧条目 key 当 zh；缺失 rarities 的旧 config 基线在 diff 中把当前 4 行星级表**视为新增**（4 行 × 5 字段 = 20 格；旧基线 + fever 改名合起来初始 26 格），不报错。验证时真实 HEAD（`43a4a4d`）没有 rarities、工作区已有 rarities，因此当时呈现为这 20 格「星级表新增」；主流程现已统一提交，刷新后应归 0（当前 HEAD 以 `git log -1` 为准）。
- 无 git / 非仓库 / HEAD 不存在 / HEAD 缺少数据文件 → 降级：`git.available=false` + 原因，页面显示「未连接 Git：…」，不显示 diff，提交禁用，编辑/保存仍正常，不崩溃。
- 左侧栏：分支 + HEAD 短 hash；逐格 diff（表名、行 id · 中文名 / 本地化 key、字段、`旧值 → 新值`）；覆盖物品/强化/道具/本地化及 **rarities（rarity/accent/sub/baseWeight/priceWeightExponent）**；**新增 rarities 行/字段逐格列出**；新增本地化行逐字段列出；基线有而当前已删的自定义本地化行列出「（已删除）」。无修改显示「与 HEAD 一致」。
- 跳转映射：点击 diff → 切换对应页签、滚动聚焦单元格、金色闪烁。绑定词的 localization.zh/en diff 标「由表同步」，点击映射到 owning 表单元格（如 items[0].name / consumables[0].name / items[2].category），不跳隐藏行；已删除基线 loc 行 toast 提示无当前单元格。
- **未提交高亮**：所有「当前工作区值 ≠ HEAD」的表格输入/文本域 `is-uncommitted`；新增本地化行整行 `is-uncommitted-row`。星级表输入同样按 diff 标未提交（改 accent / baseWeight / 指数）。保存不提交仍高亮；提交成功 → 基线刷新、高亮清除；重新载入按磁盘 vs HEAD 重新算。
- **提交接口 `POST /api/commit`** `{message, workspace?}`：message 非空 ≤200；带 workspace 先按保存规则完整校验（失败 400 不写不提交）；校验通过原子写三份；无变更 409；`git add -- <三路径>` + `git commit --only -m … -- <三路径>`（参数列表，无 shell）；只提交三份数据文件，无关 staged/untracked 不动；不 push。返回 `{ok:true, saved, commit:{hash,short,message,files,branch,pushed:false}, summary, …回读工作区, git}`。
- 服务端不自动 push、不执行任何远程操作；验证脚本从不提交真实仓库。

## 三、校验规则（`config-core.js` 与 `serve.py` 双份实现；服务端是保存时权威）

- **星级表**：`rarities` 必须恰好 4 条；每行 `rarity` 为 3–6 的整数且各一行（缺行 / 重复报错）；`accent/sub` `#RRGGBB`（小写接受，payload 大写）；`baseWeight > 0` 有限数；`priceWeightExponent` 0–2 有限数（非数字 / NaN / Infinity 非法）。
- **物品**：**1–200 条**；`id` 唯一非空（trim 判空/判重）；`rarity` 3–6 整数；`basePrice` 正整数；`glyph` 非空；每个星级至少 1 件；相邻星级价格带不重叠 `max[r] < min[r+1]`；绑定 key 存在；中文名/类别/描述与 English name/category/description 非空（来自绑定 localization 条目）；**48 个内置 id（builtin-item-ids.json）必须全部存在（内置不可删）**；不再检查物品行 accent/sub（忽略输入，派生自动）。
- 强化：恰好 6 条，id 集合固定（不可新增/删除/重复）；`name/desc/tag` 与 English name/description 非空；`maxLevel` 1–99 整数；`baseCost` 正整数；`costScale` 1–3；`step > 0` 且 `≤ 1`。
- 道具：恰好 2 条，id 集合 `fever_charm, gold_bless`；`baseCost` 正整数；`name/desc/tag` 与 English name/description 非空。
- 本地化：`key` 非空唯一；`zh` 非空且全局唯一（不 trim，精确比较）；`en` 非空；内置 key 必须全部存在（不可删；可改 zh/en）；被表引用的 key 不可删除；新增自定义行 key 自动 `custom_N`。
- 绑定/冲突（服务端）：表行 `*Key` 不存在 → 未绑定；行内中文与绑定条目 zh 不一致 → 中文冲突；行内英文与条目 en 不一致 → 英文冲突；不带 key 时按 zh 匹配，找不到 → 未绑定。
- 所有整数必须为安全整数；数字字段接受 JSON 数字或十进制数字字符串；布尔/非数字文本/NaN/Infinity 非法。
- 校验错误跳转（隐藏绑定词）：校验器对绑定词中文/英文问题同时报在 localization 行与 owning 表字段；编辑器把隐藏行错误映射到 owning 表单元格（清空物品名 → 聚焦 `items[0].name`；中文重复 → 定位 owning 表行；无 localization 死链）。星级表/物品表错误按 `table/index/field` 标红并可点击聚焦。
- **任一份校验失败 → POST 返回 400，三份文件都不写（`/api/commit` 同样不写、不提交）。**

## 四、HTTP API

所有 JSON 响应 `application/json; charset=utf-8` + `Cache-Control: no-store`。

| 方法/路径 | 说明 |
|---|---|
| `GET /api/data` | `{ok, schemaVersion:2, catalog:{items:[…9 字段 + nameKey/categoryKey/descKey + nameEn/categoryEn/descEn，accent/sub 已按星级表派生]}, config:{rarities:[4 行], upgrades…, consumables…}, localization:{entries}, glyphMap, translationMemory, meta:{builtinKeys, builtinItemIds, paths, loadedAt}, git:{…}}`。`git.baseline` 为 HEAD 原始三份。 |
| `GET /api/git/status` | `{ok:true, git:{…同上，不含工作区}}`（无仓库 200 + available:false + reason） |
| `GET /api/atlas.png` / `GET /api/glyph-map` / `GET /api/translation-memory` | 同前（原图直出 / 48 glyph 映射 / 305 条） |
| `GET /api/health` | `{ok, version:2, schemaVersion:2, paths, builtinCount:304, builtinItemCount:48, memoryCount:305, atlasAvailable, git:{…}, now}` |
| `POST /api/save` | 请求体工作区：`{catalog:{items:[…9 基础 + *Key + *En]}, config:{rarities:[…], upgrades, consumables}, localization:{entries}}`。表行 `*Key/*En` 可省略（原始形状按 zh 匹配）；物品 accent/sub 可带但被忽略（按星级表派生）；缺 rarities 的旧 payload 视为默认 4 行。全部校验通过 → 原子写三份 → 回读 → `{ok:true, summary:{savedAt, elapsedMs, items, rarities, upgrades, consumables, localizationEntries, bytes, totalBytes, paths}, …工作区, git}`。**保留现有文件换行风格**（真实 game-config 是 CRLF 时无修改回存仍字节一致；目录里其余 LF 文件保持 LF）。 |
| `POST /api/commit` | 请求体 `{message, workspace?}`；见上。成功 `{ok:true, saved, commit, summary, …}`。 |

失败响应：`400 {ok:false, error, errors?:[{table,index,field,message}]}`（index 0 基，可 null）；`409` 无变更/无 Git/HEAD 缺数据；`415` 非 JSON Content-Type；`413` >4MB；`500` 写入/回读/Git 失败；未知 `/api/*` 404。写盘为「全部临时文件 → 逐个 os.replace → 失败回滚」。新增错误 table：`rarities`（index 0–3，field `rarity/accent/sub/baseWeight/priceWeightExponent`）；内置物品缺失为 `items` 表的全局 `id` 错误。

## 五、迁移 / 提取脚本（未变）

- `migrate-v2.py`：旧 zh-key → `{key,zh,en}` 一次性迁移 + builtin-keys + translation-memory（`--memory-only` 可重建记忆）；已验证幂等。
- `extract-localization.py`：从 C# 提取 exact 词条，`--missing-only`（默认，只补缺失）/ `--resync`（用代码英文重写已匹配词条）/ `--check`（只读）；不覆盖用户改过的 zh/key，保留自定义词条。
- 二者只维护 localization / builtin-keys / memory，不维护 rarities / catalog。本轮未改这些脚本。

## 六、验证 `verify.cjs`

```powershell
node tools/config-editor/verify.cjs               # 全量：基线 + 纯逻辑 + 夹具 + 临时 Git 仓库 HTTP + 无头浏览器
node tools/config-editor/verify.cjs --no-browser  # 跳过浏览器
node tools/config-editor/verify.cjs --keep-temp   # 保留临时目录
```

- 所有写盘只在系统临时目录副本：HTTP / 浏览器各用 `--root` 临时 **Git 仓库**（合成旧 schema 基线：localization 无 key、fever 旧名、**config 无 rarities**；工作区 = 真实当前新 schema 三份数据；另制造无关 staged/untracked 文件）。**从不向真实路径 POST、不提交真实仓库、不动运行中的真实服务**；前后比对真实三份数据 + builtin-keys / builtin-item-ids / memory 哈希与真实 HEAD 未变。
- **最近一次结果（2026-12-26，Chrome 实跑）：通过 760 / 失败 0 / 跳过 0 / 总计 760**（`verify-report.json`；`version:0.2.6`）。
- 覆盖要点：
  1. 真实数据基线：目录 48 / 6 / 2；localization 304 与 builtin-keys 304、translation-memory 305 保留；**rarities 4 行默认值、字段顺序、与 catalog accent/sub 一致；builtin-item-ids 48 个**；fever 改名保留；`--check` 通过；验证时真实 HEAD 43a4a4d 为无 rarities 旧 schema → diff 20 格（旧 schema + fever 合成旧基线 = 26 格）；主流程提交后真实 diff=0。
  2. 纯逻辑：星级表校验（4 行/rarity/颜色/权重/指数/边界/数字字符串）、旧 schema 默认 4 行；**基础概率公式逐项核对 48 件**、指数 0 等概率、0.5 贵低温和、1 严格反比、改 basePrice / rarity / baseWeight / 指数后实时变化、非法 → `—`、总概率=1；accent 改 → 同星全部 payload/catalog 同步、异星不变、小写→大写、忽略物品行颜色；**新增物品（i313/i314、10205/10206、custom_1..6、307→310→304）**、删除只清理独占 3 条自定义本地化（共享自定义 key / 内置 key / 自定义共享内置场景均不误删）、内置 48 id 不可删、超过 200 条 addItem 拒绝、新增后重复 id/价格带/空字段校验；原 key 联动 / 共享 key / 翻译记忆 / glyph / diff（含 rarities 5 字段、旧基线 4 行新增、大小写等价）/无 Git 降级。
  3. 夹具：迁移 / 提取器 --missing-only / --resync / --check / 损坏源码 等回归。
  4. HTTP（临时 Git 仓库）：GET 的 config.rarities / meta.builtinItemIds、保存幂等（含 CRLF 保持）、**星级表保存 → config 大写落盘 + catalog 同星全部派生 + 异星不变 + 重载保留 + 恢复默认**、**新增物品 HTTP 全链路保存 → 49 条 / loc 307 / 绑定 162 / GET 重载仍可删 / 改新增物 / 删除内置 400 / 重载删除 → 48 / 304 / 保存回读**、原 A–G 各表编辑提交隔离、星表 10 组错误输入 400 不写盘、原 23 组错误输入、无 Git / 缺文件降级、畸形请求。
  5. 无头浏览器（Chrome 实跑，5 页签）：初始 48/4/6/2/145；**星级表 4 行 8 列、只读 rarity、64/25/9/2% 与 12 件；改 baseWeight 64→80 实时 68.966% / 物品 i301 7.007%；指数 0 等概率 / 1 严格反比 / 回 0.5；改 accent #aa11bb → 12 件 3★ payload #AA11BB 异星不变；切回物品表基础概率实时（改价 5000 → 6.788% 并还原）；提前保存后既有 reload 仍保留（最终磁盘 #AA11BB/80/0.5、提交/重载/UI 68.966% 保持）**；物品表 13 列含只读基础概率与操作、无 accent/sub 输入、tooltip/脚注口径；glyph 预览解码/实时切换/未知占位；144 同步按钮 / 右键 / 旧记忆 / 未知提示；本地化页仍只渲染 145 通用（行索引精确、绑定词不渲染）、筛选/空状态、共享类别同步与「由表同步」映射跳转、错误映射跳转、保存/提交/重载回归、9 张既有截图更新；**独立物品增删流程：强化/道具无加行按钮且说明存在 → 点＋新增物品 49 行 / 307 / 绑定 162 / 通用 145 / i313 10205 / 概率 4.112% → 改名/改价/改 glyph → 保存 catalog 49 条 + 派生 #6FA8A0/#3F6F68 + 9 字段 → 提交 → 重载保留仍可删 → 点删除回 48 / 304 / 159 / 145 → 保存重载仍一致**；无 console/page error。
- 结果：`tools/config-editor/verify-report.json`（含 `browserEvidence`）；截图在 `tools/config-editor/evidence/`（11 张）：`browser-rarity-table.png`（星级表 4 行 + 概率/件数）、`browser-items-added.png`（新增第 49 行 + 概率列）、`browser-localization.png`、`browser-localization-custom.png`、`browser-context-menu.png`、`browser-shared-category.png`、`browser-glyph-sidebar.png`、`browser-items-sidebar.png`、`browser-after-save.png`、`browser-committed.png`、`browser-items-final.png`。有失败退出码 1；无浏览器时浏览器项如实记为跳过。

## 七、文件清单

| 文件 | 说明 |
|---|---|
| `index.html` | 页面：顶栏 / 状态条 / 左侧「本地修改」栏 / 5 页签（含星级表） / 校验 / 表格 / 右键菜单 / toast |
| `editor.css` | 样式：表格式、侧栏、未提交高亮、glyph 预览、同步按钮、右键菜单、概率只读单元格、工具区说明、响应式折叠 |
| `editor.js` | 交互：星级表、物品基础概率、新增/删除物品、key 绑定渲染、同步按钮/右键、glyph 预览、侧栏 diff/高亮、保存/重载、Git 提交、错误/确认 |
| `config-core.js` | 纯逻辑（浏览器+Node 共用）：rarities 校验与派生、概率模型、物品增删/内置保护、key 联动、翻译记忆、glyph、payload/序列化、相对 HEAD 逐格 diff |
| `serve.py` | 服务器：静态 + `/api/data` `/api/save` `/api/git/status` `/api/commit` `/api/atlas.png` `/api/glyph-map` `/api/translation-memory` `/api/health` + `--check`；rarities 校验/默认/派生、内置物品保护、换行保持 |
| `extract-localization.py` | 代码 exact 提取 / key 结构维护：`--missing-only` / `--resync` / `--check` |
| `migrate-v2.py` | 旧 zh-key → 稳定 key 迁移 + builtin keys + translation memory |
| `builtin-keys.json` | 304 个稳定内置 key 清单（编辑器元数据） |
| `builtin-item-ids.json` | 48 个内置物品 id 清单（不可删除） |
| `translation-memory.json` | 305 条翻译记忆 |
| `打开配表工坊.cmd` | 双击启动（`cd /d "%~dp0"` + `python serve.py --port 0 --open`） |
| `verify.cjs` | 验证脚本（真实数据基线 + 纯逻辑 + 夹具 + HTTP + 无头浏览器） |
| `verify-report.json` | 最近一次验证结果（生成物） |
| `evidence/` | 浏览器冒烟截图（生成物） |
| `README.md` | 本文件 |

运行时数据：`Assets/Resources/Catalog/catalog.json`（9 字段 schema 未变，真实文件本轮未改）、`Assets/Resources/Config/game-config.json`（主流程已落盘 `rarities,upgrades,consumables`，真实文件本轮未改）、`Assets/Resources/Config/localization.json`（key schema，304 条，本轮未改）。

## 八、已知边界 / 注意

- **范围**：本轮 `tools/config-editor/**` 改动（config-core.js / serve.py / editor.js / index.html / editor.css / verify.cjs / verify-report.json / evidence 新增两张 / README.md / builtin-item-ids.json）；验证阶段未 commit/push；主流程已统一提交 C#/ProjectSettings/真实数据/文档并推送（当前 HEAD 以 `git log -1` 为准）。
- **真实数据现状**：`localization.json` 304 条 key 结构，`狂热幸运券 ` 保留；`catalog.json` 字节未变；`game-config.json` 新增 30 行 rarities（4 行，CRLF）；提交后真实数据与 HEAD 一致（diff=0）。真实服务已由主流程重启为新代码（61918 端口），刷新页面即可用；**以后升级仍必须先重启 `serve.py`**，否则旧服务不识别新字段。
- **旧 schema 基线**：缺 rarities 的基线在 diff 中按「新增 4 行 × 5 字段 = 20 格」；`hydrateRaw` / 服务端加载缺 rarities 的 config 用默认 4 行（默认颜色/权重/指数与真实默认一致）。旧 schema 基线有 rarities 后（主流程提交）diff 归 0。
- **accent/sub 的用途**：只在图集缺图时用于程序化备用图标；正常 48 件都有图集时不会改变卡面或星级特效。改它只影响 catalog 的派生字段与备用图标，不影响运行时抽奖概率。
- **物品增删边界**：新物品固定 3★、默认 id 从 i313 起递增（不存在则取下一个空闲的 i3NN；4★+ 不在 UI 新增），basePrice 取当前 3★ 最高 +1；若当前 3★ 最高 +1 不慎越过 4★ 下限（用户已把 3★ 价改得很高时）新行会立即校验报错提示价格带重叠，需自行调价。每星至少 1 件与 48 个内置 id 不可删由校验兜底（删除唯一的自定义星物品会报「没有任何物品」）。「物品表」删除按钮只对自定义物品启用；`builtin-item-ids.json` 缺失时服务端不阻止删除（警告到 stderr）——请保持清单文件存在。删除只清理本行引用的、非内置、删除后没有任何表引用的 3 条自定义本地化 key；若你手工把新物品的绑定改成共享/内置 key，则对应 key 保留（可能留下未引用自定义 key，可在本地化页删）。
- **物品表 diff 按行索引对齐**（与原强化/道具方式一致）：新增行只在末尾追加；删除的是末尾自定义行时不影响内置行对齐。若同时有多个自定义行并删除靠前的自定义行，后面的自定义行会前移，侧栏可能把后续行显示为变更——保存/提交后归零（不丢数据）。
- **星级表**行不可增删；校验要求恰 4 行 3–6 各一行，但不强制行顺序（diff 按 rarity 值对齐）。非法 `baseWeight`/指数会使基础概率显示 `—` 并阻止保存。概率随物品集合变化（同星最高 basePrice 变化会改变所有同星权重）。
- 「基础概率」「基础星级概率」是基础值（幸运=0、普通形态、未触发 5★/6★ 保底时）；实际运行时还受幸运权重公式、形态下限过滤、5★/6★ 保底影响。编辑器的展示/校验与运行时同口径（仅展示基础值；保底/形态具体过滤规则在 C# 运行时实现，不在本工具范围）。
- 翻译记忆只做精确 `zh` 查找；要支持新中文，手工在 `translation-memory.json` 增加 `{zh,en}` 并重启 serve.py。不调用外部服务。
- 提交 `git commit --only -- <三路径>`：不包含无关暂存文件，不 push；若仓库 hooks 会改文件请自行确认；提交失败不会破坏已保存的数据（`saved:true`）。无 Git / HEAD 缺文件 / 路径被 `--catalog` 等改到仓库外：提交禁用并说明原因，编辑/保存不受影响。提交仅支持仓库根下标准三路径。
- 无头浏览器验证依赖本机 Chrome/Edge + puppeteer（自动查全局 npm 的 mermaid-cli 内 puppeteer；可用 `PUPPETEER_MODULE` / `CHROME_PATH` 指定）；无环境时如实跳过。验证临时目录 `%TEMP%/catch-doll-config-editor-verify-*`，正常结束自动清理（`--keep-temp` 保留）。
- 未修改 Unity C# / ProjectSettings / catalog-editor；Unity 侧读取三份 JSON 的接入由主流程负责（schema 见上）。

## 九、常见问题：升级后仍显示旧行为 / 旧 `serve.py` 未重启

**现象**：页面有新版界面（星级表页签等），但数据异常：顶部没有 `星级表`、切换后 `state.rarities` 为空/默认值、保存后 `game-config.json` 的 rarities 丢失，或校验提示类似 `内置词条不可删除…` / 左侧「未连接至 Git」。

**原因**：`serve.py` 是常驻进程，浏览器每次从磁盘加载 HTML/JS/CSS 是新版，但旧进程仍跑旧 API/旧 schema。旧 `serve.py` 不返回 `config.rarities` / `meta.builtinItemIds`，也不写 rarities；**用旧服务保存会丢 rarities**。

**处理**：在没人使用编辑器时，关掉旧 `serve.py` 控制台窗口（或任务管理器结束旧的 `python serve.py` 进程，不要误杀别的 Python 服务），重新双击 `打开配表工坊.cmd` 或 `python tools/config-editor/serve.py --port <原端口>`；浏览器 **Ctrl+F5 硬刷新** / 打开新标签页。**不要**在旧服务仍在运行时用新页面保存；本次交付未重启真实服务（`pid 46872` 保持原状），由主流程统一处理。

**修复后自检**：顶部校验通过；`GET /api/data` 含 `schemaVersion:2`、`config.rarities`（4 行）与 `meta.builtinItemIds`（48 个）；`GET /api/health` 的 `builtinItemCount` 为 48；左栏分支 + HEAD 短 hash 正确。
