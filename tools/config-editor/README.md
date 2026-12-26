# 亿万娃娃屋 · 配表工坊（tools/config-editor）

把**物品表、强化表、道具表、本地化文本**做成一个表格式本地网页：在浏览器里直接改中英文文本与数值，实时校验，点「保存回工程」后**一次性原子写入**三份运行时 JSON。页面不依赖任何 CDN / 第三方库，`serve.py` 仅用 Python 3 标准库。

> 与 `tools/catalog-editor` 独立：本工具不读取它的核心脚本，不修改它的文件；`catalog.json` 的写回格式与它 / `CollectibleDatabase.ExportCatalogJson()` 逐字一致（2 空格缩进、末尾换行、字段顺序 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`）。

## 快速开始

**Windows：** 双击本目录的 `打开配表工坊.cmd`（等价于 `cd /d "%~dp0"` 后 `python serve.py --port 0 --open`，自动选空闲端口并打开浏览器）。

或手动：

```powershell
# 在工程根目录执行
python tools/config-editor/serve.py            # 默认 http://127.0.0.1:8766/
python tools/config-editor/serve.py --port 0   # 8766 被占用时自动选空闲端口
python tools/config-editor/serve.py --open     # 启动后打开默认浏览器
```

- 默认只监听 `127.0.0.1`，只用于本机配表；保存后刷新 Unity 的 Play / 重新打包含有改动。
- 页面**必须通过本地服务器打开**（`http://127.0.0.1:8766/`）。直接双击 `index.html`（`file://`）会显示明确的启动提示，不提供离线编辑/导出模式；浏览器不允许 `file://` 页面写回工程文件。
- 没有镜像文件：服务器每次 GET 都直接读工程三份 JSON，保存也直接写这三份；不存在需要同步的 `tools/config-editor/*.json` 副本。
- 保存后页面用服务端回读结果刷新状态与摘要；「重新载入」重新 GET 磁盘数据（有未保存修改会先确认）。

### 命令行参数（serve.py）

| 参数 | 说明 |
|---|---|
| `--host` | 监听地址，默认 `127.0.0.1` |
| `--port` | 端口，默认 `8766`；`0` = 自动选空闲端口（启动日志会打印实际地址） |
| `--open` | 启动成功后打开默认浏览器 |
| `--root <dir>` | **替代工程根目录**：三份数据相对它定位（验证 / 测试必须用临时副本） |
| `--catalog` / `--config` / `--localization` | 分别覆盖三份 JSON 路径（优先于 `--root`） |
| `--builtin-keys` | 内置键清单路径，默认 `tools/config-editor/builtin-keys.json` |
| `--check` | 用与保存完全相同的规则校验三份当前文件，打印结果后退出；不启动服务、不写盘 |

> 测试/验证时**务必**使用 `--root` 指向临时工程副本，绝不要对真实三份数据直接测试写盘。`serve.py --check` 为只读。

## 页面

顶部固定 4 个页签，切页签不重新请求数据、不丢未保存修改：

1. **物品表**（48 行）：`id, 星级, 中文名, English name, 类别中文, English category, 固定价值 basePrice, 中文描述, English description, glyph, accent, sub` 全部行内直接编辑；颜色为 `#RRGGBB` 文本输入。
2. **强化表**（6 行）：`id`（只读）, 中文名, English name, tag, 中文描述, English description, 最大等级 maxLevel, 初始成本 baseCost, 成本倍率 costScale, 每级数值 step；另有只读「每级效果」列，按当前 step 实时生成（如 `爪径 +0.05/级 · 倍率 = 1 + 等级 × step`、`售价 +26%/级`、`整批加价概率 +3.5%/级`）。
3. **道具表**（2 行）：`id`（只读）, 中文名, English name, tag, 中文描述, English description, 基础成本 baseCost。
4. **本地化文本表**：`中文原文 zh / English en` 两列，可直接改英文、新增行、删除新增行。内置词条（代码 `GameLocalization*.cs` 精确词条）的中文原文只读、不可删除；被物品/强化/道具表引用的新增行也不能直接删除（先在对应表改名/替换）；未被引用的新增行可删除。支持按中文/英文关键字筛选（只影响显示，不改数据）。

页面固定显示：

- **加载状态**：徽标（本地服务器 · 可写回工程 / 加载中 / 未连接）、已加载条目数、加载失败的面板（含启动方式）；离线 `file://` 会显示明确提示。
- **未保存修改提示**：`● 有未保存修改` / `与磁盘一致`；切页签不丢改动；关闭/刷新前触发浏览器确认；「重新载入」前也会确认。
- **校验错误列表**：实时校验，问题字段标红（`is-invalid` / `aria-invalid`），错误可点击跳转到对应页签与单元格；全部通过显示「全部规则通过」。
- **保存回工程**、**重新载入** 按钮；`Ctrl+S` 等同保存。校验不通过时保存按钮禁用；若绕过页面直接 POST 非法数据，服务端同样返回 400 且不写盘。保存失败时错误列表展示服务端返回的问题。
- 保存成功后顶部显示摘要：`已保存 HH:mm:ss · 物品 48 · 强化 6 · 道具 2 · 本地化 N 条 · x 字节 [· 替换旧中文键 n 个] [· 表文本补入本地化 n 条]`。

### 文本联动规则（重要）

- 表格的 English 列与本地化表**共用同一条目**（键 = 中文原文）。改物品/强化/道具表的 English，会更新本地化表里对应 `zh` 的 `en`；反过来改本地化表的 English，表格同中文的行立即显示新英文。**同一 zh 永远只有一个 en**。
- 在物品/强化/道具表里改**中文**（名称 / 类别 / 描述，`change` 时提交，即失焦或回车）：
  - 旧中文键不再被任何表引用 → 本地化条目**原地改名**为新键（英文保留）；若新键已存在，则合并到已存在的键（英文取已存在键的值）；
  - 旧中文键仍被其他表/行引用（如共享类别）→ 旧键保留，为新键补一条同英文的条目；等最后一处旧引用也改完后再移除旧键；
  - 被替换掉的旧键若是内置键，视为合法改名（保存时允许它从 `localization.json` 中消失）；否则内置键不可删除；
  - 服务端也会依据「旧磁盘表文本 vs 新表文本」做同样的改名迁移：直接 POST 改表中文而不动 `localization.entries`，旧键会被自动替换为新键（英文取自表内 English 或旧条目）；改名后的新键自动补入本地化表。
- 在本地化表里改**自定义行**的中文原文：若有表引用该中文，表内引用一并联动改名；内置行的中文原文只读。
- 校验会拦截同一 `zh` 的英文冲突：表内 English 与本地化表不一致、或同一 `zh` 在不同表对应不同英文 → 400「英文冲突」。

### 校验规则（前端 config-core.js 与 serve.py 双份实现、一致口径）

- 物品：恰好 48 条；`id` 唯一且非空（按 trim 判空/判重）；`rarity` 为 3–6 整数；`basePrice` 正整数；`name/category/desc/glyph` 非空；English name / category / description 非空；`accent/sub` 为 `#RRGGBB`（小写可接受，保存归一化为大写）；每个星级至少 1 件；相邻星级价格带不重叠：`max[r] < min[r+1]`（3★<4★<5★<6★）。
- 强化：恰好 6 条且 id 集合必须为 `clawSize, valueMult, clawGrip, luck, clawSpeed, critSell`（不可新增/删除/重复）；`name/desc/tag` 与 English name/description 非空；`maxLevel` 1–99 整数；`baseCost` 正整数；`costScale` 1–3；`step > 0` 且 `≤ 1`（每级步进，允许小数与数字字符串）。
- 道具：恰好 2 条且 id 集合必须为 `fever_charm, gold_bless`；`baseCost` 正整数；`name/desc/tag` 与 English name/description 非空。
- 本地化：`zh` 非空且唯一（精确字符串比较，**不 trim**——现有词条包含 `"再拆 "`、`" 件"` 等首尾空格，以及 `\n` 换行键，必须原样保留）；`en` 非空；新增条目的 `zh` 不能与现有键重复；加载时存在且来自代码的内置键不可删除（因表内中文改名被替换的除外）。
- 所有整数必须为安全整数（`|n| ≤ 9007199254740991`）；数字字段接受 JSON 数字或十进制数字字符串（如 `"0.05"`）；布尔、非数字文本、NaN/Infinity 均判非法。
- **任一份校验失败 → POST 返回 400，三份文件都不写。**

## 三份运行时数据文件与 schema

路径（位于 `Assets/Resources/`，Unity 运行时直接读）：

### `Assets/Resources/Catalog/catalog.json`（原有格式不变）

```json
{ "items": [ { "id": "i301", "rarity": 3, "name": "复古游戏卡带", "category": "怀旧潮玩",
  "basePrice": 4660, "desc": "…", "glyph": "cassette", "accent": "#6FA8A0", "sub": "#3F6F68" } ] }
```

恰好 48 条，字段顺序固定 `id, rarity, name, category, basePrice, desc, glyph, accent, sub`；**不含**任何 English 字段。与现有 `catalog-editor` / `CollectibleDatabase.ExportCatalogJson()` 输出逐字一致。

### `Assets/Resources/Config/game-config.json`（新增）

```json
{
  "upgrades": [
    { "id": "clawSize", "name": "巨型钛金爪", "tag": "CLAW", "desc": "…",
      "maxLevel": 12, "baseCost": 4000, "costScale": 1.8, "step": 0.05 }
  ],
  "consumables": [
    { "id": "fever_charm", "name": "狂热幸运券 (下15抽)", "tag": "FEVER",
      "desc": "接下来15抽幸运提升\n仅影响藏品", "baseCost": 8000 }
  ]
}
```

- 根：`{ upgrades: Upgrade[], consumables: Consumable[] }`；固定顺序 6 项强化、2 项道具。
- `Upgrade`：`id: string`；`name: string`（中文，本地化键）；`tag: string`（英文标签，如 `CLAW`）；`desc: string`（中文，可含 `\n`）；`maxLevel: int`；`baseCost: int`；`costScale: number`；`step: number`。**恰好这 8 个字段，无 `*En` 字段**。
- `Consumable`：`id: string`；`name: string`；`tag: string`；`desc: string`；`baseCost: int`。**恰好 5 个字段**。
- Unity 解析建议：`JsonUtility.FromJson<GameConfig>`，定义 `[Serializable] class UpgradeRow { public string id; public string name; public string tag; public string desc; public int maxLevel; public int baseCost; public float costScale; public float step; }` 与 `ConsumableRow`，根 `class GameConfig { public UpgradeRow[] upgrades; public ConsumableRow[] consumables; }`。`step` 用 float/double 均可。
- `step` 是**每级步进**，按 id 对应 `GameStore.UpgradeDefs.effectText` 的现有语义（由运行时按 id 解释）：`clawSize` 爪径倍率 `1 + 等级×step`（当前 0.05）；`valueMult` 售价 `+等级×step`（当前 0.26 即 +26%/级）；`clawGrip` 夹持力倍率 `1 + 等级×step`（0.08）；`luck` 幸运权重 `+等级×step`（0.65）；`clawSpeed` 速度倍率 `1 + 等级×step`（0.09）；`critSell` 整批加价概率 `等级×step`（0.035 即 3.5%/级）。`maxLevel/baseCost/costScale` 与原来一样用于 `Math.Round(baseCost × costScale^level)` 成本曲线。
- 初始生成依据：`Assets/Scripts/Data/GameStore.cs` 的 `UpgradeDefs` / `ConsumableDefs` 文本与数值 + `effectText` 步进常量（`verify.cjs` 每次都会对照源码检查一致性）。

### `Assets/Resources/Config/localization.json`（新增）

```json
{ "entries": [ { "zh": "亿万娃娃屋", "en": "Billion-Dollar Dollhouse" }, … ] }
```

- 根：`{ entries: { zh: string, en: string }[] }`，**每条恰好 zh / en 两个字段**（无 `builtin` 等编辑器元数据——它们放在 `tools/config-editor/builtin-keys.json` 与页面状态里）。
- 生成：`extract-localization.py` 合并 `Assets/Scripts/UI/GameLocalization.cs` 的 `Exact` 字典（初始化器 `{ "中文", "English" },`）与 `Assets/Scripts/UI/GameLocalization.Content.cs` 的 `Exact["中文"] = "English";` 全部精确词条；动态正则 / 片段替换规则不在网页里、不导出。顺序：主字典顺序在前，Content 新词条按顺序追加；同 zh 冲突时 **Content 优先**（脚本会报告冲突）。
- 也包含网页新增的自定义词条、以及表内改中文后迁移来的新键；所有物品/强化/道具表中文文本在保存后都能在 entries 里找到对应英文。
- **包含现有全部精确词条**（数量随代码词条增减；本文件生成时 304 条 = main 143 + content 162 − 重叠 1）。`zh` 精确匹配、大小写/空白/换行敏感（见上）；`en` 可含 `\n` 与首尾空格。
- Unity 解析建议：`JsonUtility` 可直接反序列化根对象（不要用根数组）：`[Serializable] class LocalizationEntry { public string zh; public string en; }`、`class LocalizationFile { public LocalizationEntry[] entries; }`；再构建 `Dictionary<string,string>(StringComparer.Ordinal)`。找不到英文时沿用现有 `GameLocalization.Translate` 的 fallback 逻辑即可。**加载 JSON 的词条应覆盖/优先于代码内置 Exact**，这样网页里改的英文、新增词条才会生效；中文原文不变时行为与旧内置字典一致。注意保留现有 `Translate` 的 `NormalizeCurrencyForEnglish` 与正则规则。

### 内置键清单 `tools/config-editor/builtin-keys.json`（编辑器元数据，不是运行时数据）

```json
{ "keys": ["亿万娃娃屋", "…"] }
```

由 `extract-localization.py` 每次写入 localization.json 时同步写出，顺序为合并后的词条顺序。`serve.py` 用它识别「内置键」并阻止删除：保存时以**磁盘旧 localization 中存在的内置键**为保护集合（加载时已不在 JSON 里的旧键不追溯）。`serve.py` 启动时若发现 C# 源码能解析出更新的内置键，会优先按源码识别并提示清单过期；请运行提取脚本同步。

## 保存接口（本地 HTTP）

所有响应 `application/json; charset=utf-8`，`Cache-Control: no-store`。

### `GET /api/data`

返回工作区（比磁盘三份 JSON 多出从 localization 反查的 English 列与 meta）：

```json
{
  "ok": true,
  "catalog": { "items": [ { "id": "...", "rarity": 3, "name": "...", "category": "...", "basePrice": 4660,
                            "desc": "...", "glyph": "...", "accent": "#6FA8A0", "sub": "#3F6F68",
                            "nameEn": "...", "categoryEn": "...", "descEn": "..." } ] },
  "config": { "upgrades": [ { "…8 字段…", "nameEn": "...", "descEn": "..." } ],
              "consumables": [ { "…5 字段…", "nameEn": "...", "descEn": "..." } ] },
  "localization": { "entries": [ { "zh": "...", "en": "..." } ] },
  "meta": {
    "builtinKeys": ["…"],            // 代码精确词条清单
    "requiredBuiltinKeys": ["…"],    // 当前磁盘 localization 中存在的内置键（不可删除集合）
    "paths": { "catalog": "…", "config": "…", "localization": "…" },
    "loadedAt": "2026-12-26T14:05:12+08:00"
  }
}
```

磁盘三份文件缺失/JSON 解析失败 → 500 `{ok:false,error}`。

### `POST /api/save`

请求：`Content-Type: application/json`，body 为工作区负载（**与 GET 同形，表行可带 `*En`，`meta` 不需要**）：

```json
{
  "catalog": { "items": [ { "id": "i301", "rarity": 3, "name": "复古游戏卡带", "category": "怀旧潮玩",
                           "basePrice": 4660, "desc": "…", "glyph": "cassette", "accent": "#6FA8A0", "sub": "#3F6F68",
                           "nameEn": "Retro Game Cartridge", "categoryEn": "Retro Toys", "descEn": "…" } ] },
  "config": { "upgrades": [ { "…8 字段…", "nameEn": "…", "descEn": "…" } ],
              "consumables": [ { "…5 字段…", "nameEn": "…", "descEn": "…" } ] },
  "localization": { "entries": [ { "zh": "…", "en": "…" } ] }
}
```

- 表行的 `nameEn/categoryEn/descEn` 可省略（如直接拿原始三份 JSON 来 POST）：缺省时从 `localization.entries` 的 `zh→en` 回退取英文；提供了就必须与本地化表一致，否则 400「英文冲突」。
- 保存语义：
  1. 先校验全部内容（物品/强化/道具/本地化/英文冲突/内置键保护/中文键改名迁移/表文本补入本地化）；**任何错误 → 400，三份文件都不写**；
  2. 校验通过后：按旧磁盘表文本识别「旧中文键 → 新中文键」，把不再被任何表引用的旧键从本地化表移除，并把表文本里缺失的 zh 按表内英文补入本地化表；
  3. 三份内容先写同目录临时文件并 fsync，再逐个 `os.replace`；中途失败回滚原文件；
  4. **回读磁盘**验证后返回 200：与 GET 相同的数据字段 + `summary`。

成功响应：

```json
{
  "ok": true,
  "summary": {
    "savedAt": "2026-12-26T14:05:12+08:00",
    "elapsedMs": 12,
    "items": 48, "upgrades": 6, "consumables": 2, "localizationEntries": 304,
    "bytes": { "catalog": 18942, "config": 2258, "localization": 34944 },
    "totalBytes": 56144,
    "renamedOldKeys": ["复古游戏卡带"],
    "addedFromTables": [],
    "paths": { "catalog": "…", "config": "…", "localization": "…" }
  },
  "catalog": { "items": [ "…含 nameEn…" ] },
  "config": { "upgrades": [ "…" ], "consumables": [ "…" ] },
  "localization": { "entries": [ "…" ] },
  "meta": { "…" }
}
```

失败响应：`400 { "ok": false, "error": "校验未通过，未写入任何文件", "errors": [ { "table": "items|upgrades|consumables|localization", "index": 0, "field": "basePrice", "message": "…" } ] }`。`index` 为 0 基行号，可能为 `null`（全局错误）；`field` 可为 `null`。`415` 非 JSON Content-Type；`400` 畸形 JSON / 空 body / 非对象；`413` body 超 4MB；`500` 写入或回读失败；未知 `/api/*` → `404`。

## 提取脚本 `extract-localization.py`

从 `GameLocalization.cs`（`Exact` 字典初始化器）与 `GameLocalization.Content.cs`（`Exact[...] = ...;`）提取精确词条。C# 字符串解析支持普通字符串转义（`\" \\ \n \r \t \0 \a \b \f \v \uXXXX \UXXXXXXXX \xXX`、UTF-16 代理对）、逐字字符串 `@"..."`（`""` → `"`）；注释会被跳过；遇到不支持的插值/原始字符串会明确报错（不会静默读错）。

```powershell
python tools/config-editor/extract-localization.py            # 默认 --missing-only：只补 JSON 缺少的代码词条
python tools/config-editor/extract-localization.py --resync   # 用代码英文重写所有内置词条（Content 优先）
python tools/config-editor/extract-localization.py --check    # 只读：JSON 是否覆盖全部精确词条且英文一致；不通过退出码 1
python tools/config-editor/extract-localization.py --root D:/tmp/project   # 指定工程根
# 可选覆盖：--main-cs / --content-cs / --out / --manifest / --report <json>
```

行为：

- **默认 `--missing-only`**：读取现有 `localization.json`，保留现有全部条目（**不覆盖手工编辑的英文**、保留自定义词条），只把 JSON 中缺失的代码词条按合并顺序追加；报告「现有英文与代码不同」的条目但不改它们。
- **`--resync`**：按代码重写全部代码精确词条（同 zh 冲突 Content 优先），保持代码词条顺序；**保留 JSON 里代码之外的自定义词条**（按原顺序追加）。适合代码里新增/修改了文案后同步。注意：如果某中文键已通过网页改名、而 C# 里仍保留旧字符串，`--resync` 会把旧键重新补回；请同时更新 C# 文案，或先用 `--missing-only` 查看差异。
- **`--check`**：只读校验 JSON 是否覆盖全部代码精确词条且英文一致、无重复/空值；不一致退出码 1 并列出缺失/不一致；不写任何文件。
- 写入 `localization.json` 时同步写 `tools/config-editor/builtin-keys.json`（`--root` 模式下写到 `<root>/tools/config-editor/builtin-keys.json`）。`--check` 不写盘。输出统一 `{"entries":[{"zh","en"}]}`、2 空格缩进、UTF-8 无 BOM、末尾换行。
- 新加代码词条后的推荐流程：先运行（默认 `--missing-only`）→ 可再跑 `--check` → 配表工坊里就能看到并编辑这些内置词条。页面服务 `serve.py` 启动时也会检查源码与清单是否一致并提示。

## 验证 `verify.cjs`

```powershell
node tools/config-editor/verify.cjs               # 全量：静态 + 纯逻辑 + 提取夹具 + 临时 HTTP 服务 + 无头浏览器冒烟
node tools/config-editor/verify.cjs --no-browser  # 跳过浏览器（无 puppeteer/Chrome 时自动跳过并写明）
node tools/config-editor/verify.cjs --keep-temp   # 保留临时副本目录
```

- 所有写盘测试只在系统临时目录的工程副本里进行（从真实三份数据复制；`serve.py --root <副本>`）。**绝不向真实路径 POST**；开头/结尾比对真实 `catalog.json`、`game-config.json`、`localization.json`、`builtin-keys.json` 的 SHA-256，确认测试未改动真实文件。
- 覆盖内容：
  1. 真实数据基线与来源一致性：条目数、字段顺序、`GameStore.cs`（6 强化 / 2 道具 / step 常量）、catalog/config 中文是否全部在 localization 有英文、六条新结尾/自由模式词条、规范格式、`extract-localization.py --check`、页面必需控件/零外链/启动脚本/语法；
  2. 纯逻辑（Node 直接 require `config-core.js`）：物品/强化/道具/本地化每一条校验规则的正反例、边界值、数字字符串、改名联动（唯一键、共享类别、改名为已存在键、自定义词条联动、内置保护）、新增/删除词条、payload 形状与统一格式、每级效果提示；
  3. 提取脚本夹具：C# 各类转义、逐字字符串、代理对、Content 冲突优先、`--missing-only` 保护手工编辑、`--resync` 重写并保留自定义、`--check` 通过与失败、损坏源码明确失败；
  4. 临时 HTTP 服务：`GET /api/data`、`/api/health`、静态页面；首次 POST 幂等且三文件与真实源字节一致；**修改物品 / 强化 / 道具 / 本地化分别落盘到对应 JSON 且重新 GET 可见**；改名迁移；省略 `*En` 回退；GET→POST 幂等；18 组错误输入 400 且三文件哈希不变；畸形 JSON / 错 Content-Type / 空 body 400/415 不写盘；摘要条目数/字节数/时间；
  5. 无头浏览器（若本机有 Chrome/Edge + 可解析的 puppeteer；脚本会自动找全局 npm 下 `@mermaid-js/mermaid-cli` 的 puppeteer，也可用 `PUPPETEER_MODULE` / `CHROME_PATH` 指定）：打开页面 → 四表渲染（48/6/2/N 行）→ 物品/强化/道具/本地化编辑与联动 → 新增/删除自定义词条 → 保存 → 回读磁盘校验 → 刷新/重载 → 校验错误列表、禁用保存、重载确认 → 截图；
  6. 真实文件哈希复核 + 临时目录清理。
- 结果写 `tools/config-editor/verify-report.json`（每项通过/失败/跳过 + 详情、真实文件哈希、浏览器截图路径）；截图写 `tools/config-editor/evidence/*.png`。有失败时退出码 1。
- 若本机无浏览器/puppeteer：浏览器部分记为「跳过」并写明原因，其余（静态 + 纯逻辑 + HTTP）仍完整执行；报告会如实反映。

## 文件清单

| 文件 | 说明 |
|---|---|
| `index.html` | 页面结构（4 页签、状态条、校验面板、保存/重载） |
| `editor.css` | 表格式样式（横向滚动、粘性表头、错误标红、响应式） |
| `editor.js` | 页面交互：渲染四表、行内编辑、联动、实时校验、加载/保存/重载、未保存提示 |
| `config-core.js` | 纯逻辑核心（浏览器 + Node 共用）：规范化、校验、编辑辅助、payload、统一序列化 |
| `serve.py` | 本地服务器（标准库）：静态页面 + GET `/api/data` + POST `/api/save` + 原子写三文件；`--check` |
| `extract-localization.py` | 从 C# 精确词条提取 / 合并 / `--missing-only` / `--resync` / `--check` |
| `builtin-keys.json` | 内置键清单（编辑器元数据；由提取脚本维护） |
| `打开配表工坊.cmd` | Windows 双击启动（`cd /d "%~dp0"` + `python serve.py --port 0 --open`） |
| `verify.cjs` | 验证脚本（纯逻辑 + 夹具 + HTTP + 无头浏览器） |
| `verify-report.json` | 最近一次验证结果（生成物） |
| `evidence/` | 浏览器冒烟截图（生成物） |
| `README.md` | 本文件 |

运行时数据（工程内）：`Assets/Resources/Catalog/catalog.json`（原有，网页保存时按原格式重写）、`Assets/Resources/Config/game-config.json`（新增）、`Assets/Resources/Config/localization.json`（新增）。

## 已知边界与注意事项

- 物品 `id` 可以改（与现有 catalog-editor 一致）；但改 `id` 可能影响旧存档的图鉴/收藏关联，非必要不建议改。强化/道具 `id` 只读。
- 现有的 47 个类别中「潮流手办」被 i303 与 i402 共用；共享中文的行天然共用同一英文。若要让两行英文不同，必须先把其中一行的中文改成不同的键（单向改名会新增/迁移条目，原共享键在最后一处引用改完后移除）。
- 新建自定义词条行后：未被任何表引用时删除按钮可用；若在表中使用它，需先把表里对应中文改成别的键后才能删除该行；内置键永远不提供删除（中文只读，只能改英文）。
- 本地化表不提供整表 JSON 导入/导出、不支持离线 `file://` 编辑（按需求保持简单，只做表格式编辑 + 本地服务器保存）。
- 内置键清单与 C# 源码不一致时，`serve.py` 启动会在 stderr 提示并优先按源码内置键识别；`verify.cjs` 会跑 `extract-localization.py --check` 暴露缺口。发布/提交前若改过 C# 本地化文案，请跑一次提取脚本并重新运行 `verify.cjs`。
- 验证脚本临时副本用完即删（`--keep-temp` 可保留）；如异常中断，临时目录位于系统 `%TEMP%/catch-doll-config-editor-verify-*`，可手动清理。
- 本工具不修改 Unity C# / ProjectSettings；运行时接入由主流程负责（三份 JSON 均为显式字段，可按上面 schema 解析）。
