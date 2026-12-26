# 亿万娃娃屋 · 配表工坊（tools/config-editor）v0.2.5

把**物品表、强化表、道具表、本地化文本**做成表格式本地网页：浏览器里直接改中英文与数值，实时校验，**保存回工程**（原子写入三份运行时 JSON），并用左侧「本地修改」栏对比 Git HEAD、**仅本地 commit** 三份数据文件。页面零 CDN / 零第三方库；`serve.py` 仅用 Python 3 标准库。

> **v0.2.5 修正 · 单一编辑入口**：本地化文本页**只显示未被物品 / 强化 / 道具表引用的通用文案（当前 145 条）**；被三表 `name / category / desc` 绑定的 **159 条已隐藏**（不渲染、不是置灰）。这些名称/类别/描述统一在物品 / 强化 / 道具表编辑——底层仍是同一条 `localization` 记录（key 稳定），改表会同步，**不需要两边都改**。`localization.json` 仍保留全部 304 条供运行时查词。

> 与 `tools/catalog-editor` 独立，不修改它。`catalog.json` 写回格式与它 / `CollectibleDatabase.ExportCatalogJson()` 逐字一致（2 空格缩进、末尾换行、字段顺序 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`）。

## 快速开始

**Windows：** 双击本目录 `打开配表工坊.cmd`（`cd /d "%~dp0"` 后 `python serve.py --port 0 --open`，自动选空闲端口并打开浏览器）。

```powershell
python tools/config-editor/serve.py            # 默认 http://127.0.0.1:8766/
python tools/config-editor/serve.py --port 0   # 8766 被占用时自动选空闲端口
python tools/config-editor/serve.py --open     # 启动后打开默认浏览器
```

- 默认只监听 `127.0.0.1`，只用于本机配表；**必须通过本地服务器打开**（`file://` 会显示明确启动提示，不支持离线编辑/保存）。
- 没有镜像文件：GET 直接读工程三份 JSON，保存直接写这三份。
- **写入的是工程 JSON；回到 Unity 请先停止 Play，等自动刷新 / 按 Ctrl+R 重新导入，再进入 Play 或重新打包；运行中的旧 Play 不会热更新配置**（左侧栏底部与成功提示均会提醒）。
- 模型/引擎运行时读取三份 JSON 的 schema 见下；本工具不改 C# / ProjectSettings。

### serve.py 参数

| 参数 | 说明 |
|---|---|
| `--host` / `--port` | 默认 `127.0.0.1` / `8766`；`--port 0` 自动选空闲端口 |
| `--open` | 启动后打开默认浏览器 |
| `--root <dir>` | 替代工程根目录：三份数据相对它定位，**也作为 Git 仓库根**（验证用临时副本/临时仓库时使用） |
| `--catalog` / `--config` / `--localization` | 分别覆盖三份 JSON 路径（**提交只支持 `--root` 下的标准三路径**；单独覆盖路径时 commit 会被拒绝，避免提交错文件） |
| `--builtin-keys` | 内置 key 清单路径，默认 `tools/config-editor/builtin-keys.json` |
| `--memory` | 翻译记忆路径，默认 `tools/config-editor/translation-memory.json` |
| `--atlas` | glyph 图集 PNG 路径；默认先找 `<root>/Assets/Resources/FairgroundIcons/Treasures.png`，否则用真实工程图集（不复制进工具目录） |
| `--check` | 只读校验当前三份文件（与保存同规则），不写盘、不提交、不启动服务 |

> 测试/验证务必用 `--root` 指向临时副本；`verify.cjs` 从不向真实路径 POST，也从不提交真实仓库（前后比较真实文件哈希与真实 HEAD）。

## 一、数据模型（v0.2.5：稳定 key + 中文可编辑）

### 1. `Assets/Resources/Config/localization.json`

```json
{ "entries": [ { "key": "亿万娃娃屋", "zh": "亿万娃娃屋", "en": "Billion-Dollar Dollhouse" } ] }
```

- 每条**恰好** `key` / `zh` / `en` 三个字符串字段；`key` 稳定、**永不因改中文而变**；`zh` 与 `en` 都可编辑。
- `key` 唯一非空；`zh` 非空且**全局唯一**（精确字符串，不 trim）；`en` 非空。
- 迁移基线：当前 304 条，迁移时 `key = 旧 zh`、`zh = 旧 zh`、`en` 保持当前值。包含用户对 `狂热幸运券 ` / `Fever Ticket` 的改名（key 即 `狂热幸运券 `，含末尾空格，必须原样保留——**精确匹配，不 trim**）。
- 内置 key 不可删除（见 `builtin-keys.json`）；新增自定义行自动生成唯一 `custom_1`、`custom_2`… key，未被任何表引用且非内置时可删除。
- **key 不会因为改中文而变**：改中文只改 `zh`；旧版“改中文就重命名 key”的逻辑已移除。
- **单一编辑入口（本地化页隐藏绑定词条）**：`localization.json` 仍保留全部 304 条（运行时要按 key 查任意词条，不能删）；编辑器「本地化文本」页只渲染**未被物品 / 强化 / 道具表引用**的通用词条 → 当前 **304 总 / 159 表内绑定隐藏 / 145 通用可见**（由 `Core.locStats(state)` 按 `Core.locUsage(state)` 动态计算，不写死）。绑定词条**完全不出现在该页**（含筛选结果），不是置灰/折叠；请到 owning 表改中文/English。隐藏行不渲染但保留 `state.loc` 原始索引（`data-index`/`data-loc-row` 用原始索引，稀疏不压缩）。
- **单一数据源**：三表文本列绑定 `nameKey/categoryKey/descKey`（强化/道具：`nameKey/descKey`），改表中文 → 更新该 key 的 `localization.zh` 并写盘到 `catalog/game-config`；改表 English → 更新 `localization.en`；改本地化页通用文案 → 直接写 `localization`。任何入口都只改同一条 loc 记录；key 不变、不产生重复词条。
- **共享 key**：当前唯一共享绑定是 `潮流手办`（`items[2].category` 与 `items[13].category`，`Core.locUsage=2`）；两行共用同一 key / 同一 loc 记录，改任一行的中文或 English，另一行与 loc 同步；shared 绑定的 input `title` 为「同 key 共 2 处引用，如 items[2].category / items[13].category」，`data-shared-count="2"`，物品表脚注列出共享 key。共享类别改中文 → key 仍 `潮流手办`，`items[2].category` / `items[13].category` 与 `loc.zh` 同步、保存后 catalog 两行一致。
- **计数与提示（动态）**：页签徽标 = 本页可见通用数（当前 145；新增自定义后 146）；顶部「已加载」= `物品 48 · 强化 6 · 道具 2 · 本地化 304（表内 159 / 通用 145）`；筛选计数 = `本页显示 X / 145 条 · 表内已隐藏 159 条`；页内说明明确「仅显示未绑定到三张表的通用界面文案（145 条）；另有 159 条名称 / 类别 / 描述由物品 / 强化 / 道具表管理，已隐藏，请在对应表修改。底层是同一份 localization 记录，改表会同步，不需要两边都改」。新增/删除自定义后数字随动（如 +1 → 305 / 159 / 146）。
- **筛选/新增/删除/同步范围**：筛选只过滤当前可见通用词条（key / 中文 / English）；按绑定词（`复古游戏卡带`、`巨型钛金爪`、`狂热幸运券 `、`潮流手办` 或某条表内 desc 的 key）搜索 = **0 条**，并显示空状态说明「绑定到物品 / 强化 / 道具表的词条已隐藏，请在对应表修改」。新增自定义行仍由本地化页操作（`custom_N`，usage=0 → 可见）；删除只针对未被三表引用的自定义行（内置 key 即使隐藏也不可删）；「按中文同步英文」按钮/右键仅作用于当前可见行。英文 ↻ 按钮数 = 可见目标数：物品 144（48×3）、强化 12（6×2）、道具 4（2×2）、本地化 = 可见通用条数（145，新增后 146）。
- Unity 建议：`JsonUtility` 反序列化 `{entries:[{key,zh,en}]}` → `Dictionary<string,string>`（key→en；中文原文用 `zh`）。加载 JSON 词条覆盖 / 优先于代码内置 `Exact`。`zh`/`key` 精确匹配、大小写/空白/换行敏感（含首尾空格键与 `\n` 换行键），`en` 可含 `\n`。**运行时仍读完整 304 条**（隐藏只是编辑器视图规则，不改变 JSON）。

### 2. `tools/config-editor/builtin-keys.json`（编辑器元数据，非运行时）

```json
{ "keys": ["亿万娃娃屋", "…"] }
```

- **稳定 key 列表**（不是中文文案）；当前 304 个 = 迁移时 304 条 localization 的 key（含 `狂热幸运券 `，不含旧代码词条 `狂热幸运券 (下15抽)`）。
- 保存时内置 key 一个都不能少（可改 zh / en）；`--missing-only` / `--resync` 只追加新代码词条的 key，不把自定义 key 变内置。

### 3. `tools/config-editor/translation-memory.json`（编辑器元数据）

```json
[ { "zh": "狂热幸运券 (下15抽)", "en": "Fever Ticket (15 pulls)" }, { "zh": "狂热幸运券 ", "en": "Fever Ticket" } ]
```

- 由 (1) 迁移前代码 `GameLocalization*.cs` 的 Exact 精确词典（含旧 key `狂热幸运券 (下15抽)` → `Fever Ticket (15 pulls)`）与 (2) 迁移时 localization 的 zh/en 合并；相同 zh 冲突**以现有 localization 为准**；翻译记忆里的旧代码词条不计入内置 key、也不会被 `--missing-only` 补回 localization。
- 当前 305 条 = 代码 304 条 ∪ 迁移时 localization 304 条（仅多出旧 fever 词条）。
- 只用于**「按中文同步英文」**按钮/右键菜单：按当前中文**精确匹配**查 `zh→en`；纯离线，不调用外部翻译服务；无模糊匹配/机器翻译。手工维护时直接编辑本文件（`[{zh,en}]`、`{"entries":[...]}`、`{zh:en}` 服务端都可读；当前文件为数组）。改完重启 serve.py 生效。

### 4. `Assets/Resources/Catalog/catalog.json`（原有格式不变）

```json
{ "items": [ { "id": "i301", "rarity": 3, "name": "复古游戏卡带", "category": "怀旧潮玩",
  "basePrice": 4660, "desc": "…", "glyph": "cassette", "accent": "#6FA8A0", "sub": "#3F6F68" } ] }
```

恰好 48 条，字段顺序固定 9 个；**不含 key / English**。`name/category/desc` 写盘时取绑定 localization 条目的 `zh`。**没有修改真实 catalog.json**（与 Git HEAD 逐字节一致）。

### 5. `Assets/Resources/Config/game-config.json`（结构不变）

```json
{
  "upgrades": [
    { "id": "clawSize", "name": "巨型钛金爪", "tag": "CLAW", "desc": "…",
      "maxLevel": 12, "baseCost": 4000, "costScale": 1.8, "step": 0.05 }
  ],
  "consumables": [
    { "id": "fever_charm", "name": "狂热幸运券 ", "tag": "FEVER",
      "desc": "接下来15抽幸运提升\n仅影响藏品", "baseCost": 8000 }
  ]
}
```

- 根 `{upgrades: Upgrade[], consumables: Consumable[]}`；`Upgrade` 恰好 8 字段（`id,name,tag,desc,maxLevel,baseCost,costScale,step`），`Consumable` 恰好 5 字段（`id,name,tag,desc,baseCost`）。无 key / English 字段。
- 用户当前改动保留：`fever_charm.name = "狂热幸运券 "`（注意末尾空格）；对应 localization key=`狂热幸运券 `、zh=`狂热幸运券 `、en=`Fever Ticket`。**不要改回旧名**。
- Unity：`JsonUtility` 定义 `UpgradeRow`（`int maxLevel; int baseCost; float costScale; float step;`）与 `ConsumableRow`、根 `GameConfig`。`step` 为每级步进，按 id 解释（与 `GameStore.UpgradeDefs.effectText` 一致）：`clawSize` 爪径倍率 `1+等级×step`；`valueMult` 售价 `+等级×step`（0.26=+26%/级）；`clawGrip` 夹持力倍率；`luck` 幸运权重；`clawSpeed` 速度倍率；`critSell` 整批加价概率（0.035=+3.5%/级）。

### 6. 绑定关系（不写入 catalog / game-config）

- 物品/强化/道具表的文本列不存文本，只绑定 `nameKey/categoryKey/descKey`（强化/道具：`nameKey/descKey`）。**绑定关系保存在内存状态 / API 响应中，不写入 `catalog.json`、`game-config.json`**。
- 加载（`GET /api/data`）：按 `表内中文 == localization.zh` 精确匹配回 key，返回 `*Key`、`*En` 与中文。若某表中文找不到对应 zh（或给了不存在的 key），`GET /api/data` 返回 500 并说明行/字段，避免静默错绑。
- 保存（`POST /api/save`）：负载行带 `*Key` 时按 key 绑定，并严格校验行内 `zh`/`*En` 与绑定条目一致；不带 key 的原始形状负载按 zh 匹配；所有表文本必须绑定到有效条目。保存后回读 / 重新 GET 仍按 zh 匹配回同一 key（key 稳定）。
- 编辑语义（单一数据源 = localization 条目）：
  - 改表格中文 → 更新该行绑定 key 的 `localization.zh`；`catalog/game-config` 中文写盘时同步为新 zh；key 不变。同一 key 被多行引用（如共享类别 `潮流手办` 的 i303/i402）→ 改一处、所有引用行同步显示/写盘同一 zh。
  - 改表格 English → 更新该 key 的 `localization.en`；同 key 所有引用列同步。
  - 改本地化表的 `zh` / `en` → 所有引用该 key 的表格单元格同步显示；保存时表内中文/英文随之写盘。
  - 改本地化表的 `zh` 若与另一条 `zh` 相同 → 校验错误「中文文本重复」；中文唯一、key 唯一始终强制（不再做“改名合并”；key 固定）。

## 二、页面功能

### 顶部与四个页签

- 状态条：加载状态 / 模式徽标 / 未保存修改提示（`● 有未保存修改` ↔ `与磁盘一致`）/ 最近保存摘要（条目数、字节、时间）；支持 `Ctrl+S` 保存；`beforeunload` 与「重新载入」会确认。「已加载」显示 `物品 48 · 强化 6 · 道具 2 · 本地化 304（表内 159 / 通用 145）`；页签徽标：物品 48 / 强化 6 / 道具 2 / **本地化 145**（只计本页可见通用词条）。
- **物品表（48 行）**：`id, 星级, 中文名, English name, 类别中文, English category, 固定价值 basePrice, 中文描述, English description, glyph（含预览）, accent, sub`；全部行内编辑。颜色为 `#RRGGBB` 文本（小写可接受，保存归一化大写）。**表内中文 / English 名称、类别、描述就是本地化唯一入口**（物品表说明与脚注会写明；共享 key 如 `潮流手办` 改一处会同步所有引用行；共享单元格 `title` 标「同 key 共 2 处引用，如 items[2].category / items[13].category」+ `data-shared-count="2"`）。
  - **glyph 图标预览**：glyph 文本左侧 40×40 方块，来自 `Assets/Resources/FairgroundIcons/Treasures.png`（3072×2304，8 列 × 6 行，每格 384×384；映射与 catalog-editor 的 `ATLAS_GLYPHS` 一致，48 个 glyph）。由 `GET /api/atlas.png` 直接读取原图（**不复制进工具目录**、不生成 catalog-atlas.js），前端 CSS `background-position` 裁切；glyph 文本变化时实时切换；未知 glyph 显示「无图」虚线占位。
- **强化表（6 行）**：`id`（只读）, 中文名, English name, tag, 中文描述, English description, maxLevel, baseCost, costScale, step；「每级效果」只读列随 step 实时生成（如 `爪径 +0.05/级 · 倍率 = 1 + 等级 × step`、`售价 +26%/级`、`整批加价概率 +3.5%/级`）。表头说明：中文/English 名称、描述是本地化唯一入口（本地化页不重复显示绑定词条）。
- **道具表（2 行）**：`id`（只读）, 中文名, English name, tag, 中文描述, English description, baseCost。表头说明同上；`fever_charm` 的用户改名（`狂热幸运券 ` / `Fever Ticket`）可在此直接编辑并回写同 key 的 localization。
- **本地化文本表（4 列，仅通用文案）**：`key（只读 · 稳定）| 中文文本（可编辑）| English（可编辑）| 操作`。**只渲染未被三表引用的通用词条**（当前 145 行；绑定词条 159 条不渲染；不是置灰/折叠）。页内说明与筛选计数同步（见上）；筛选无匹配时显示空状态行：按绑定词搜索为 0 条，并提示「绑定到物品 / 强化 / 道具表的词条已隐藏，请在对应表修改」。内置通用 key 不可删除（删除按钮禁用，中文/英文都可改）；新增自定义行自动 `custom_N`（raw 索引 = 当前 `state.loc.length`，可见）；未被表引用的自定义行可删除；`data-loc-row` / `data-index` 始终用 `state.loc` 原始索引（稀疏，隐藏行不压缩）。**不再有「类型」列**（4 列严格）。

### 英文单元格「按中文同步英文」

- 所有 English 单元格（物品 3 列、强化/道具 2 列、本地化表 English 列）右侧都有 `↻` 小按钮（`title="按中文同步英文"`）；单元格右键菜单也有「按中文同步英文」。按钮数 = **可见目标数**：物品 144（48×3）、强化 12（6×2）、道具 4（2×2）、本地化 = 可见通用条数（当前 145，新增后 146；**不是 304**）。右键菜单只对当前可见 `.en-cell` 生效。
- 点击后：取该格当前对应中文（本地化表 = 同行 `zh`；表格 = 绑定 key 的 `zh`），在 `translation-memory.json` 中**精确匹配**查英文，找到则写入该 key 的 `localization.en`（同 key 所有位置同步、标未保存修改、侧栏/未提交高亮更新）；找不到只 toast「未找到该中文对应的英文，请手动填写」，**不清空、不改成中文**。中文为空时提示先填中文。离线工作，不调用外部翻译。
- 例：把中文改成旧词 `狂热幸运券 (下15抽)` 后点同步 → `Fever Ticket (15 pulls)`；当前 `狂热幸运券 ` → `Fever Ticket`。本地化页同步/右键只对可见通用文案（如 `开始游戏` → `Start Game`）。

### 左侧「本地修改」栏 + 未提交高亮 + 本地 Git 提交

- 以 **Git HEAD** 为基线：服务端用 `git show HEAD:<rel>` 读取三份数据（`--root <临时仓库>` 时基于该 root 的 Git）。**旧 zh-key schema 自动兼容**（旧条目 key 当 zh）；**无 git / 非仓库 / HEAD 不存在 / HEAD 缺少数据文件** → 降级：`git.available=false` + 原因，页面显示「未连接 Git：…」，不显示 diff，提交禁用，但编辑/保存仍正常，不崩溃。
- 左侧栏（≥280px；宽 312px；可折叠，窄屏自动收起；顶部「本地修改 N」按钮再展开）：
  - 标题「本地修改」+ 待提交变更计数；分支 + HEAD 短 hash（`@xxxxxxx`，title 为完整 hash 与 commit message）。
  - 逐格 diff：表名、行（id · 当前中文名 / 本地化 `key=…`）、字段、`旧值 → 新值`（文本截断，`title` 全量）。覆盖三表所有字段（含中英文、数值、glyph、accent/sub、tag 等）与本地化 `zh/en`；**新增本地化行**逐字段列出；**基线有而当前已删的自定义行**也列出（`（已删除）`）。包含未保存 + 已保存未提交的修改（按当前内存工作区 vs HEAD 计算）。无修改显示「与 HEAD 一致」。
  - **跳转映射（隐藏绑定词不产生死链）**：点击 diff 条目 → 切到对应页签、滚动并聚焦对应单元格、短暂金色闪烁（`flash-target`）。**绑定词的 `localization.zh/en` diff 标「由表同步」小标签**（`data-diff-bound="1"`），点击时按 `locUsage` 第一处映射到 owning 表单元格（如 `items[0].name`、`items[2].category`、`consumables[0].name`）并 toast 指出 owning 位置；不会跳到已隐藏的本地化行。被删除的基线本地化行（无当前条目）点击 toast「在 HEAD 中存在、当前已删除，没有可跳转的单元格」。通用词条的 localization diff 正常跳本地化页对应行。侧栏计数 = 实际 diff 条目数 = 可点击条目数（绑定词的 loc diff 仍是底层文件真实变更，因此保留并映射，不隐藏计数；「由表同步」标签说明来源）。
  - 提交说明输入框：默认自动填 `配表更新 YYYY-MM-DD HH:mm`（可改；最多 200 字）；底部注明「仅本地 commit，不自动 push」与 Unity 刷新提示。
- **未提交单元格高亮**：所有「当前工作区值 ≠ HEAD」的表格输入/文本域加 `is-uncommitted` 类（浅琥珀底 + 内描边；可与 `is-invalid` 标红叠加）；**新增本地化行整行**加 `is-uncommitted-row`（行底色 + 左侧金条）。保存但不提交 → 高亮仍在；提交成功 → HEAD 前进、基线刷新、侧栏显示「与 HEAD 一致」、高亮全部清除。重新载入后按磁盘 vs HEAD 重新计算。
- **提交接口 `POST /api/commit`**：`{ message, workspace? }`
  1. `message` 必须为非空字符串（trim 后；>200 字报错）；
  2. 若带 `workspace`：先做与 `/api/save` 相同的完整校验（**任何校验失败 → 400，不写盘、不提交**），通过后原子写三份数据；不带 `workspace` 时校验磁盘当前数据；
  3. 比较三份磁盘文件 vs HEAD，**无变更 → 409**；
  4. `git add -- <三个数据路径>` → `git commit --only -m <message> -- <三个数据路径>`（subprocess 参数列表，绝不 `shell=True`）；**只提交三份数据文件**；无关的已暂存文件留在暂存区、无关未暂存/未跟踪文件不受影响；**不 push**；
  5. 返回 `{ok:true, commit:{hash, short, message, files, branch, pushed:false}, summary, ...回读工作区, git:新HEAD/新基线}`；git 失败返回 500 明确错误（若数据已保存则 `saved:true`，提示数据已保存但未提交；数据文件保持有效已保存状态）。
- 服务端不自动 push、不执行任何远程操作；验证脚本从不提交真实仓库。

## 三、校验规则（`config-core.js` 与 `serve.py` 双份实现；服务端是保存时权威）

- 物品：恰好 48 条；`id` 唯一非空（trim 判空/判重）；`rarity` 3–6 整数；`basePrice` 正整数；`glyph` 非空；`accent/sub` `#RRGGBB`；每个星级至少 1 件；相邻星级价格带不重叠 `max[r] < min[r+1]`；绑定 key 存在；中文名/类别/描述与 English name/category/description 非空（来自绑定 localization 条目）。
- 强化：恰好 6 条，id 集合必须为 `clawSize, valueMult, clawGrip, luck, clawSpeed, critSell`（不可新增/删除/重复）；`name/desc/tag` 与 English name/description 非空；`maxLevel` 1–99 整数；`baseCost` 正整数；`costScale` 1–3；`step > 0` 且 `≤ 1`。
- 道具：恰好 2 条，id 集合 `fever_charm, gold_bless`；`baseCost` 正整数；`name/desc/tag` 与 English name/description 非空。
- 本地化：`key` 非空唯一；`zh` 非空且全局唯一（**不 trim**，精确比较）；`en` 非空；**内置 key 必须全部存在**（不可删除；可改 zh/en）；被表引用的 key 不可删除；新增自定义行 key 自动 `custom_N`。
- 绑定/冲突（服务端）：表行 `*Key` 不存在 → 未绑定错误；行内中文与绑定条目 `zh` 不一致 → 「中文冲突」；行内 English 与绑定条目 `en` 不一致 → 「英文冲突」；不带 key 时按 zh 匹配，找不到 → 未绑定错误。
- **校验错误跳转（隐藏绑定词）**：校验器对绑定词的中文/英文问题会同时报在 `localization` 行（如「中文文本不能为空」「中文文本重复」）与 owning 表字段。编辑器渲染错误列表时把这类 `table='localization'` 且该行已被三表绑定的错误**映射到 owning 表单元格（`locUsage` / `locRefs` 第一处）**：清空物品名 → 点击「本地化表…中文文本不能为空」定位/聚焦/闪烁 `items[0].name`；中文重复 → 定位到 owning 表行；`applyMarks` 同步把 owning 表单元格标红（不依赖隐藏行）。错误消息文字可保留「本地化表第 N 行」原索引；点击目标与标红始终是可见表字段，**不会出现点了没反应的隐藏行死链**。无法映射的内置缺失等全局错误保持非链接文字。
- 所有整数必须为安全整数；数字字段接受 JSON 数字或十进制数字字符串（如 `"0.05"`）；布尔/非数字文本/NaN/Infinity 非法。
- **任一份校验失败 → POST 返回 400，三份文件都不写（`/api/commit` 同样不写、不提交）。**

## 四、HTTP API

所有 JSON 响应 `application/json; charset=utf-8` + `Cache-Control: no-store`。

| 方法/路径 | 说明 |
|---|---|
| `GET /api/data` | 工作区：`{ok, schemaVersion:2, catalog:{items:[…9 字段 + nameKey/categoryKey/descKey + nameEn/categoryEn/descEn]}, config:{upgrades,consumables}, localization:{entries:[{key,zh,en}]}, glyphMap:{glyphs,columns,rows,tile,atlasUrl}, translationMemory:[{zh,en}], meta:{builtinKeys,paths,loadedAt}, git:{available,reason,branch,head:{hash,short,message},baseline:{catalog,config,localization},repoRoot,files}}`。`git.baseline` 为 HEAD 原始三份（旧 schema 原样返回）。 |
| `GET /api/git/status` | `{ok:true, git:{…同上，不含工作区}}`（无仓库时 200 + `available:false` + reason） |
| `GET /api/atlas.png` | 直接返回 `Treasures.png` 原图（`image/png`，7,367,643 字节）；找不到 404 JSON；不复制文件 |
| `GET /api/glyph-map` | `{ok, glyphs:[48], columns:8, rows:6, tile:384, atlasUrl}` |
| `GET /api/translation-memory` | `{ok, entries:[{zh,en}]}` |
| `GET /api/health` | `{ok, version:2, schemaVersion:2, paths, builtinCount, memoryCount, atlasAvailable, git:{available,branch,head,reason}, now}` |
| `POST /api/save` | 请求体 = 工作区负载：`{catalog:{items:[…9 基础字段 + *Key + *En]}, config:{upgrades,consumables}, localization:{entries:[{key,zh,en}]}}`。**表行 `*Key` / `*En` 可省略**（原始形状按 zh 匹配）。全部校验通过 → 原子写三份 → 回读 → `{ok:true, summary:{savedAt, elapsedMs, items, upgrades, consumables, localizationEntries, bytes:{catalog,config,localization}, totalBytes, paths}, …GET 同形工作区, git}`；失败见下。 |
| `POST /api/commit` | 请求体 `{message, workspace?}`；见上。成功：`{ok:true, saved, commit:{hash,short,message,files,branch,pushed:false}, summary, …工作区, git}`。 |

失败响应：`400 {ok:false, error, errors?:[{table,index,field,message}]}`（`index` 0 基，可 null；`field` 可 null）；`409 {ok:false, error}`（无变更 / 无 Git / HEAD 缺数据）；`415` 非 JSON Content-Type；`413` >4MB；`500` 写入/回读/Git 失败；未知 `/api/*` → 404。工作区结构最后回读；写盘为「全部临时文件 → 逐个 `os.replace` → 失败回滚」。

## 五、迁移与提取脚本

### `migrate-v2.py`（一次性迁移 + 翻译记忆）

```powershell
python tools/config-editor/migrate-v2.py                 # 真实工程：旧 zh-key → stable key（已执行；重复运行为幂等 no-op）
python tools/config-editor/migrate-v2.py --root <临时工程>
python tools/config-editor/migrate-v2.py --memory-only   # 仅重建 translation-memory.json（不碰 localization/builtin-keys）
# 可选：--localization/--catalog/--config/--manifest/--memory/--main-cs/--content-cs/--report <json>
```

- 旧结构 `{"entries":[{zh,en}]}` → 新结构 `{key: 旧 zh, zh: 旧 zh, en}`；`builtin-keys.json` = 迁移时全部稳定 key（旧数据 304 条，含 `狂热幸运券 `）；`translation-memory.json` = 已有记忆 ∪ 代码 exact ∪ 当前 localization（localization 优先，冲突记录在 `--report` 的 `memoryConflicts`）。
- 迁移前校验所有表中文都能在 localization.zh 中找到；已在 key 结构时跳过结构迁移（不覆盖 key/zh/en）。
- 当前真实工程已迁移；`verify.cjs` 在夹具副本上重复验证迁移/幂等/优先级。

### `extract-localization.py`（代码精确词条维护）

```powershell
python tools/config-editor/extract-localization.py               # 默认 --missing-only
python tools/config-editor/extract-localization.py --resync      # 用代码英文重写已匹配词条
python tools/config-editor/extract-localization.py --check       # 只读检查；不通过退出码 1
# 可选：--root / --main-cs / --content-cs / --out / --manifest / --memory / --report <json>
```

- 从 `GameLocalization.cs` 的 `Exact` 字典初始化器与 `GameLocalization.Content.cs` 的 `Exact[...] = ...;` 提取（支持 C# 常规转义 `\" \\ \n \r \t \uXXXX \UXXXXXXXX \xXX`、代理对、逐字字符串 `@"..."`；损坏源码明确失败）。
- 匹配规则：代码词条按 **key == 代码 zh** 或 **zh == 代码 zh** 匹配现有 localization 条目（匹配后比对英文）；**仅存在于翻译记忆的代码旧词条**（如用户改名后的 `狂热幸运券 (下15抽)`）视为已覆盖：不补回、不报缺失；其余代码词条才算缺失。
- `--missing-only`：只补缺失的新代码词条（`key = 中文`，若冲突则 `code_N`），加入 `builtin-keys.json`；**不改已有条目英文**（与代码不同只报告 `keptExistingDiff`）。`--resync`：用代码英文重写已匹配代码词条（Content 优先；不覆盖用户改过的 zh/key），补缺失新词条，保留自定义词条；`--check`：结构/覆盖/英文一致/内置键齐全（内置清单里的 key 必须都在 localization 中）。
- 新代码词条推荐流程：改 C# → 运行默认 `--missing-only`（或 `--resync`）→ `--check` → 配表工坊中可见/编辑。加 `--memory-only` 的 `migrate-v2.py` 可补翻译记忆（不影响 localization）。

## 六、验证 `verify.cjs`

```powershell
node tools/config-editor/verify.cjs               # 全量：基线 + 纯逻辑 + 夹具 + 临时 Git 仓库 HTTP + 无头浏览器
node tools/config-editor/verify.cjs --no-browser  # 跳过浏览器（无 puppeteer/Chrome 自动跳过并写明）
node tools/config-editor/verify.cjs --keep-temp   # 保留临时目录
```

- 所有写盘只在系统临时目录副本：HTTP / 浏览器各用 `--root` 临时 **Git 仓库**——**HEAD = 合成的旧 zh-key 基线**（等价 v0.2.4：localization 无 key、fever 旧名 / 旧英文，可测旧 schema 兼容与初始 6 项 diff；真实 HEAD 已是 v0.2.5 新 schema，不再假设真实 HEAD 为旧结构），工作区 = 真实当前新 schema 三份数据；再制造已暂存 `unrelated-staged.txt` 与未跟踪 `untracked.txt`。**从不向真实路径 POST、不提交真实仓库、不动运行中的真实服务**；前后比对真实三份数据 + builtin/memory 哈希与真实 HEAD 未变。
- 覆盖（详见 `verify-report.json` 的 `checks`，v0.2.5 修正后 **533 项：通过 533 / 失败 0 / 跳过 0**）：
  1. 真实数据：304 条 key/zh/en、304 内置 key、305 翻译记忆、key=zh 初始、fever 用户改动保留、catalog 与 HEAD 一致、GameStore 同步、提取器/`serve --check`、页面静态检查；**真实 HEAD 为新 schema 且数据与 HEAD 一致（真实 diff=0）**；合成旧基线：旧 schema 兼容 + 初始 6 项 diff；**`Core.locStats` = 总 304 / 表内绑定隐藏 159 / 通用可见 145、`visibleIndexes` 稀疏原始索引、`locRefs` 共享 key `潮流手办` → items[2].category / items[13].category、绑定示例 usage>0**；
  2. 纯逻辑：全部校验规则、key 固定编辑联动、共享 key（zh 同步两行 / English 同步两行 / key 不变）、内置保护、自定义 key、翻译记忆同步/未找到/旧词条、glyph 映射、diff 逐格/新增/删除/标记/无 Git 降级；`locStats` 新增自定义（305/159/146、可见新行）、自定义 key 被表引用后隐藏且不可删（305/160/145）；
  3. 夹具：旧 schema→key 迁移、翻译记忆优先级、C# 转义、`--missing-only`/`--resync`/`--check`、新代码词条、自定义词条保留、损坏源码；
  4. HTTP：GET/各接口/图集 PNG 签名与尺寸、基线保存幂等、物品/强化/道具/本地化修改分别落盘、key 固定、本地化→表格同步、原始形状回退、25 组错误输入 400 不写盘、提交成功只含三数据文件且 message 正确/HEAD 前进/基线刷新/无关 staged 保留/untracked 保留、空消息/超长/校验失败/无变更/无 Git/HEAD 缺文件、错误请求后仍可正常保存（本修正未改 serve.py / 后端 API，仍全部通过）；
  5. 无头浏览器（Chrome 实跑）：**本地化页只渲染 145 行通用词条（行索引精确 == visibleIndexes 的 145 个原始索引；DOM 无 `复古游戏卡带` / `巨型钛金爪` / `狂热幸运券 ` / `潮流手办` / 物品0 desc 等绑定 key）；页签 145、载入摘要 304（表内 159 / 通用 145）、筛选计数 `X / 145 · 表内已隐藏 159`；页内说明与空状态；按绑定词搜索 0 条 + 隐藏说明**；glyph 预览真实解码 + 实时切换 + 未知占位；同步按钮数量（物品 144 / 强化 12 / 道具 4 / 本地化 145）+ 未找到 / 旧记忆 / 右键菜单；共享类别 `潮流手办`：items[2].category 改中文 → items[13] 同步、改 English 两行同步、title 标「同 key 共 2 处引用，如 items[2].category / items[13].category」、脚注标共享 key；物品/强化/道具表各改中文或英文 → 同 key loc 同步（含 fever 在道具表改名 → loc 回写、key 仍 `狂热幸运券 `）；通用 `开始游戏` 仍可改 zh/en 并保存；新增自定义 145→146、删除回 146、raw 索引 304/305；左侧栏 diff/计数/分支 HEAD、未提交高亮及整行、**「由表同步」标签 + 点击绑定词 loc diff → 映射聚焦 owning 表单元格（consumables[0].name / items[2].category / items[0].name；不跳隐藏行）**；**校验错误跳转：清空物品名 → `本地化表…中文文本不能为空` 映射聚焦 items[0].name；中文重复 → owning items[?].name；无 localization 死链 / 无未映射错误；applyMarks 标红 owning 字段**；保存后摘要/落盘/高亮保留且隐藏保持；提交后「与 HEAD 一致」/高亮清除/HEAD 前进/无关 staged 保留/提交内容正确；重新载入后校验恢复且**隐藏集合保持（146 通用；`潮流手办` 改中文后两行与 loc 同步并仍隐藏；305/159/146）**；Unity 提示；9 张截图；无 console/page error。
- 结果：`tools/config-editor/verify-report.json`；截图：`tools/config-editor/evidence/`（`browser-localization.png` 145 通用 + 隐藏说明、`browser-localization-custom.png` 新增 custom 行 146、`browser-context-menu.png`、`browser-shared-category.png` 共享类别 + 由表同步映射、`browser-glyph-sidebar.png`、`browser-items-sidebar.png`、`browser-after-save.png`、`browser-committed.png`、`browser-items-final.png`）。有失败退出码 1；无浏览器时浏览器项如实记为跳过。

## 七、文件清单

| 文件 | 说明 |
|---|---|
| `index.html` | 页面：顶栏 / 状态条 / 左侧「本地修改」栏 / 4 页签 / 校验 / 表格 / 右键菜单 / toast |
| `editor.css` | 样式：表格式、侧栏（深色）、未提交高亮、glyph 预览、同步按钮、右键菜单、响应式折叠 |
| `editor.js` | 交互：key 绑定渲染、四表编辑、同步按钮/右键菜单、glyph 实时预览、侧栏 diff/高亮、保存/重载、Git 提交、错误/确认 |
| `config-core.js` | 纯逻辑（浏览器+Node）：新 schema 校验、编辑联动、翻译记忆同步、glyph 映射、payload/序列化、相对 HEAD 逐格 diff |
| `serve.py` | 服务器：静态 + `/api/data` `/api/save` `/api/git/status` `/api/commit` `/api/atlas.png` `/api/glyph-map` `/api/translation-memory` `/api/health` + `--check` |
| `extract-localization.py` | 代码 exact 提取 / 新 key 结构维护：`--missing-only` / `--resync` / `--check` |
| `migrate-v2.py` | 旧 zh-key → 稳定 key 迁移 + builtin keys + translation memory（`--memory-only` 可重建记忆） |
| `builtin-keys.json` | 304 个稳定内置 key 清单（编辑器元数据；由迁移/提取脚本维护） |
| `translation-memory.json` | 305 条翻译记忆（迁移前代码 exact ∪ 迁移时 localization；编辑器元数据） |
| `打开配表工坊.cmd` | 双击启动（`cd /d "%~dp0"` + `python serve.py --port 0 --open`） |
| `verify.cjs` | 验证脚本（含临时 Git 仓库与无头浏览器） |
| `verify-report.json` | 最近一次验证结果（生成物） |
| `evidence/` | 浏览器冒烟截图（生成物） |
| `README.md` | 本文件 |

运行时数据：`Assets/Resources/Catalog/catalog.json`（未改）、`Assets/Resources/Config/game-config.json`（结构不变）、`Assets/Resources/Config/localization.json`（新 key schema）。

## 八、已知边界 / 注意

- **真实数据现状**：`localization.json` 304 条为 v0.2.5 key 结构（key=迁移时 zh，`狂热幸运券 ` 保留）；`game-config.json` 的 `fever_charm.name = "狂热幸运券 "` 保留；`catalog.json` 字节未变。真实仓库已由主流程提交 `d0c9ee0`（v0.2.5）、文档提交 `f9c4316` 及本地化单一入口修正提交（最新以 `git log -1` 为准）；**真实数据与 HEAD 一致（当前无未提交配表改动，diff=0）**。v0.2.5 修正（本地化页隐藏表内绑定词条 / 单一入口 / 错误与侧栏跳转映射）**只改 `tools/config-editor/**`**（editor.js / editor.css / config-core.js / verify.cjs / README.md / verify-report.json / evidence）：未改真实 JSON、未改 serve.py 或 C#、未动运行中的真实服务；验证时真实数据哈希与真实 HEAD 未变。
- **隐藏规则边界**：`localization.json` 仍保留全部 304 条（运行时按 key 查词条；隐藏只是编辑器「本地化文本」页的展示/编辑规则，不是数据删除）。被三表 `name/category/desc` 引用的 159 条不在本地化页渲染（含筛选结果），唯一编辑入口在 owning 表；共享 key（当前 `潮流手办`）的两行仍共用一条 loc 记录（key 不变）。若未来某自定义 key 被表绑定（当前 UI 不支持改绑定，服务端/核心可表达），它也会自动隐藏且不可删；解除绑定后重新出现在本地化页。本地化页底部规则文字里的「本地化表第 N 行」仍是 `state.loc` 原始索引（点击/标红已映射到 owning 表字段）。
- 内置 key 列表与本地化：内置 key 不可删除；改内置 `zh` 不会改 key。新增自定义行 `custom_N` 目前只能作为额外本地化词条（页面不提供改表绑定 key 的交互；服务端/核心校验支持表绑定任意存在的 key）。
- 翻译记忆只做精确 `zh` 查找；要支持新中文，手工在 `translation-memory.json` 增加 `{zh,en}` 并重启 serve.py（或改代码后 `migrate-v2.py --memory-only` 合并）。不调用外部服务。
- 本地修改栏按「行索引」对齐物品/强化/道具（表行不可增删/排序）；本地化按 key 对齐。**旧 schema 基线**（v0.2.4 等价：旧本地化 key 视为 zh）下，fever 改名显示为旧行删除 + 新行新增 + 道具中文/英文变化（6 项）；当前真实 HEAD 已是新 schema 时该场景按 0 项（验证中用临时 Git 仓库的合成旧基线覆盖旧 schema 兼容与 6 项初始 diff）。绑定词的 `localization.zh/en` diff 标「由表同步」，点击映射到 owning 表单元格；被删除的基线本地化行只 toast 提示（无当前单元格可跳）。
- 提交用 `git commit --only -- <三路径>`：**不包含**无关暂存文件，提交后无关暂存仍在索引；不会 push。若仓库配置了会改动文件的 hooks，请自行确认；提交失败不会破坏已保存的数据（返回明确错误 + `saved:true`）。
- 无 Git / HEAD 缺文件 / 路径被 `--catalog` 等改到仓库外：提交禁用并说明原因，编辑/保存不受影响。
- 提交只支持仓库根（`--root` 或工程根）下的标准三路径；`--catalog` 等单独覆盖路径仍可保存，但 commit 会返回 400 拒绝，避免提交错文件。
- 验证脚本无头浏览器依赖本机 Chrome/Edge + puppeteer（自动查全局 npm 的 mermaid-cli 内 puppeteer；可用 `PUPPETEER_MODULE` / `CHROME_PATH` 指定）；无环境时如实跳过。
- 未修改 Unity C# / ProjectSettings / catalog-editor / catalog.json；Unity 侧读取三份 JSON 的接入由主流程负责（schema 见上）。
- 临时目录：系统 `%TEMP%/catch-doll-config-editor-verify-*`，正常验证结束自动清理（`--keep-temp` 保留）；若异常中断可手动删除。

## 九、常见问题：旧 `serve.py` 进程未重启

**现象**：页面已经显示新版界面（左侧「本地修改」栏、glyph 图标等），但顶部校验报错类似
`内置词条不可删除：key="狂热幸运券 (下15抽)"（内置 key 不能删除；可修改其 zh / en）`，
同时左侧显示「未连接至 Git」，或提交按钮不可用。

**原因**：`打开配表工坊.cmd` 的 `serve.py` 是常驻进程。若它在本次配表升级之前就已启动（例如 0.2.4 时开的窗口），
它内存里仍是旧的 `builtin-keys`（旧 key `狂热幸运券 (下15抽)`）和旧 API（`/api/data` 没有 `git`/`schemaVersion` 字段）；
而浏览器里的 HTML/JS 每次从磁盘读，已经是新版本。旧后端 + 新前端混用就会出现上述提示，**不是配表数据坏了**。

**处理**：

1. 关掉运行旧 `serve.py` 的控制台窗口（或在任务管理器结束旧的 `python serve.py` 进程）；
2. 重新双击 `tools/config-editor/打开配表工坊.cmd`（若旧页面知道端口，也可在原端口重启 `python serve.py --port <原端口>`）；
3. 浏览器 **Ctrl+F5 硬刷新**（或打开新开的标签页；旧标签可能还缓存旧 JS）。

**修复后自检**：顶部 `校验结果 = 通过`、左栏显示 `main @d0c9ee0` 与「与 HEAD 一致」；`/api/data` 含 `schemaVersion: 2` 与 `git.available: true`。
2026-12-26 真实页面复核结果见 `docs/reports/ConfigGitBrand025/README.md` 第 6 节与截图 `real-page-after-restart.png`。
