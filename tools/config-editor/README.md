# 巨型娃娃屋 · 配表工坊（tools/config-editor）v0.2.10

把**物品表、强化表、道具表、星级表、本地化文本**做成表格式本地网页：浏览器里直接改中英文与数值，实时校验，**保存回工程**（原子写入三份运行时 JSON），并用左侧「本地修改」栏对比 Git HEAD、在「提交到 Git」弹窗里**按逻辑表部分提交**；提交成功后**自动 push 当前分支到 origin**（不 force；失败保留本地 commit 并可在侧栏「推送到远端」重试）。页面零 CDN / 零第三方库；`serve.py` 仅用 Python 3 标准库；AI 只使用 **deepseek-flash** 一个模型。

> **v0.2.10 · 侧栏表级右键一键回退 + 可编辑单元格右键一键回退**
> - **侧栏逻辑表右键 `#git-table-context-menu`**：在左侧「本地修改」只针对有 diff 的 `.git-table-btn` 右键 → `↩ 一键回退「表名」到 HEAD` + `表名 · N 项变更（含绑定本地化）` 提示。点击后调用 `Core.revertTable(state, git, table)`：**只回退该逻辑表全部未提交改动到 HEAD 基线**；其他表、通用 loc 等保留。items 恢复 HEAD catalog.items（icon/顺序/行数；移除新增、恢复被删）并清理/恢复 items 所有的绑定 loc；upgrades/consumables 同理；rarities 恢复 HEAD 四行（含 baseWeight / exponent / accent / sub；accent/sub 派生用回退后的星级）；localization 只还原未绑定通用词条（改的还原、新增移除、删除恢复），不动 owning 表绑定词。`bound` loc 归属按等价逆合并：key 的 owning 表集合（base ∪ current）若含 `table` 之外的 owning 表则保留当前值，否则用基线；通用 key 仅在回退 localization 时还原。回退后 `recompute()` + 当前页重渲染 + 侧栏/校验/高亮/dirty 更新；该表 diff=0 则从侧栏消失，全零显示「与 HEAD 一致」；toast `已回退 强化表 的 N 项更改到 HEAD`。无 Git/无 baseline 不给回退（toast/错误提示）；无需确认。菜单点外部 / Esc / 滚动 / 切页关闭、clamp 在视口内。
> - **可编辑单元格右键一键回退**：任何有未提交 diff 的可编辑 Input/Textarea（items id/rarity/name/nameEn/category/categoryEn/basePrice/desc/descEn/glyph；upgrades / consumables 可编辑字段；rarities accent/sub/baseWeight/priceWeightExponent；通用 localization zh/en）右键 → `#cell-revert-menu` `↩ 一键回退该单元格到 HEAD` + 当前 `rowLabel · 字段 · 旧：… → 当前：…`（长值截断）。只回退该格规范源：绑定的 name/category/desc 及 *En 实际改对应 loc key 的单个 zh/en 字段（共享 key 同步所有引用格）；basePrice/rarity/glyph/id/tag/数值等改原生字段；rarities 改对应行字段（accent/sub 大写归一比较，catalog 派生同步）；通用 loc 改该 entry 的该字段。**不改同行其他格**。未改格 / 只读派生格（基础概率、概率、件数、#、固定只读 id 等）不弹回退、不 preventDefault、不劫持原生右键。**新增行**（HEAD 无此行）任意可编辑格 → 菜单文字 `↩ 回退此新增行（移除整行）`，点击整行移除：items 走 `deleteItem` 清理独占绑定 loc；通用 loc 新增词条移除整条；其他 added 场景同理。**EN 单元格**继续使用现有 `#en-context-menu`：`↻ 按中文同步英文（记忆 / deepseek-flash）` 保留，未提交时显示追加项 `#ctx-en-revert`「↩ 一键回退该单元格到 HEAD」/「↩ 回退此新增行（移除整行）」；未改时回退项隐藏（同步仍可用）。菜单点外部/Esc/滚动/切页关闭、clamp 视口；右键输入框不改变其焦点；改值后按最新 state/diff 实时判断。回退后 `recompute()` + `renderCurrentTab(true)` + toast（`已回退「English name」到 HEAD` / `已回退新增行（移除整行）：i313 · 新物品 1`）。回退目标是 HEAD（不是磁盘）：若之前保存但未提交（diff 仍存在）也可回退；回退后可能 dirty，按现有「与磁盘一致 / 有未保存修改」逻辑显示，可再保存。
> - **纯函数（`config-core.js`）**：`revertTable(state, git, table)`（原地改 state，返回 `{ok,changed,table,label,revertedCount,remainingCount}`；无 Git/未知表 `ok:false`）；`cellRevertInfo(state, git, table, index, field)`（`{ok,changed,addedRow,fieldLabel,rowLabel,oldValue,newValue,key?}`，只读/未改/新增行可判定）；`revertCell(state, git, table, index, field)`（原地回退，返回 `{ok,changed,addedRow,removedRow,table,index,field,fieldLabel,rowLabel}`）。保存/提交/自动 push 语义未变；回退后保存写入该表 baseline、其他表保持；可再次提交。
> - **测试**：core 覆盖表级 items/upgrades/consumables/rarities/localization 回退矩阵、共享 loc、删除行/新增行、保留其他表、旧 schema 默认 4★、无 Git/baseline 拒绝；cell 覆盖 basePrice/nameEn 独立、共享类别 zh/en 单语言同步、rarity accent/baseWeight 单格、通用 loc zh/en 单格、新增物品任意格整行移除+清理 loc、新增通用词条移除整条、未改/只读不弹、改 id 行列。Chrome 新增独立 `browserRevertFlow`：侧栏右键强化/物品/星级/本地化逐表回退 + 保存 + 再提交回归 + 新增/混合单元格右键、EN 菜单同步/回退共存、菜单 Esc/外部/滚动/切页/clamp；新截图 `browser-table-revert-menu.png`、`browser-cell-revert.png`。

> **v0.2.9 · 提交弹窗改为 DT 风格「左表清单 + 右按行差异网格」**
> - **`#commit-modal` 两栏**：宽 `min(1360px, 96vw)`、高 `min(840px, calc(100vh - 40px))`，header / footer 固定。左栏 `#commit-left-panel` 仅列有变更的逻辑表（每表 checkbox + 表名按钮 + `N 行 · M 列`，不再铺逐格 diff）；点表名切换右侧预览（`.is-preview` 蓝底暖色高亮，默认第一张有变更表），checkbox 独立决定提交哪些表（默认全选）。切换预览/勾选不会丢提交说明或已选状态。
> - **右栏 DT 风格差异网格 `#commit-diff-grid`**：`table.commit-diff-table` 一行 = 一条原生变更记录（按稳定 id / 行键聚合），列 = 该表所有行改动过的原生字段并集（按 `DIFF_FIELDS` 原生顺序；某行没改此列显示 `—`）。行首 `.commit-diff-kind`（新增/修改/删除）+ `rowLabel`（如 `i313 · 新物品 1`、`clawSize · 巨型钛金爪·改`、`rarity=3 · 3★`、`key=开始游戏`）。新增格只有 `.commit-diff-new`（绿底新值）；修改格新值 + `.commit-diff-old` 小字「旧：…」；删除行只显示旧值 + 「已删除」；长文本截断 + `title` 全量；icon 仅显示 `自定义图标 PNG · 约 N 字节` 摘要（title 也是摘要，不出现完整 data URL）。旧 `.commit-change` / `.commit-changes` / `.commit-change-kind` 逐格列表已移除。
> - **纯函数 `Core.diffRows(state, git, diffArg)`**：返回每个逻辑表 `{id,label,tab,note,rows:[{key,kind,rowLabel,cells:[{field,fieldLabel,oldValue,newValue,kind}]}],columns:[{field,label}],rowCount,colCount,nativeCount,boundCount,count}`（用 `rows.length` / `columns.length` 即左/右行·列数）。**仅 `it.table === 分组 id` 的原生 diff 进网格**：items/upgrades/consumables 每行按当前 index（删除按 `rowLabel`）聚合，rarities 按 rarity 值行聚合，localization 通用按 key 聚合；绑定本地化 zh/en **不重复作为列或行**，只计入 `boundCount = group.count - nativeCount`。右栏 header 写 `N 行 · M 列`，`boundCount>0` 时注明「另有 N 个绑定本地化格随表提交（不在网格重复显示）」。顶部侧栏「本地修改 N」仍为 `diff.count` 原口径（含绑定 loc）；提交按表选择 / `POST /api/commit` 部分提交 / 自动 push 语义完全不变。
> - **测试**：core `diffRows` 覆盖 ①新增 1 行物品→1 行 · 10 列（10 原生 + 6 绑定，总 diff 16）②新增 2 行→2 条 ③强化 name+nameEn+step（含绑定 loc）→1 行 3 列 ④星级 accent+baseWeight→1 行 2 列 ⑤通用 loc zh+en→1 行 2 列 ⑥混合改/增/删→3 行、列并集 10、缺列 `—`、旧/新值；Chrome 断言左栏只列变更表、切换预览与 checkbox 独立、提交说明/部分提交/自动 push 失败重试回归，并刷新 `browser-commit-modal.png`、新增 `browser-commit-modal-rows.png`（新增一行）与 `browser-glyph-placeholder.png`。

> **v0.2.8 · 提交自动 push / 失败重试 / 新行唯一占位 glyph / Unity 自动刷新提示**
> - **`/api/commit` 自动 push**：本地 `--only` 提交成功后自动 `git push` 当前分支到 upstream（普通 push；不 force、不自动 pull/rebase、超时 60s）。成功 `commit.pushed=true`、页面 toast「已提交并推送：<short> · message」；**push 失败仍 `ok:true`**（本地 commit 已成功，data/commit/hash 正常）并带 `commit.pushed:false, pushError`，banner/toast「已本地提交 <short>，但 push 失败：…」，数据不丢。
> - **`POST /api/push` 手动补救**（不 commit，只 push）：成功 `{ok:true,pushed:true,head,short,branch,upstream,ahead:0,git}`；无 Git/无 upstream → 409，push 被拒/网络 → 502，均为 `{ok:false,pushed:false,error}`。`GET /api/data` 的 git 新增 `ahead` / `upstream` / `hasUpstream`。侧栏新增 `#btn-push`「推送到远端」：有 upstream 时显示；`ahead>0` 可点并显示「待推送 N」；`ahead=0` 显示「已同步」禁用。弹窗按钮文案「提交所选表并推送」；不再写「仅本地 commit 不自动 push」。推送前需已有 upstream；无 origin/无 upstream 的提交仍本地成功并给出明确 `pushError`。多次提交自动 push 会把此前未推送的本地提交一起推上是正常行为。
> - **新行 glyph 唯一占位名**：`＋ 新增物品`、右键 `插入下一行`、`插入到最后一行` 创建的新行自动生成 `custom_icon_1`、`custom_icon_2`…（取最小未使用 N，避开所有现有物品 glyph（含真实数据 `fan`、`cassette` 等）与 8×6 图集键）；不再默认 `cassette`。已有行 glyph 不改。**`glyph` 是图集键 / 唯一占位名，不是文件名；`icon` 是内嵌在 `catalog.json` 的 PNG data URL（base64），不落单独文件**。非图集 glyph 预览显示「待生成图标」占位（不显示坏图 / 不误导为现有图），仍可编辑；校验只要求 glyph 非空，**不限制为 48 个图集键**；「DS 生成图标」成功仍用自定义 icon（与 glyph 名字无关）。
> - **Unity 自动刷新提示**：工程 JSON 写入后 **Unity Editor 会自动导入**；**Play 中会热重载配表 / 图标 / 文案（无需重启 Play；首次安装热重载脚本需 Unity 编译一次；独立 exe 仍需重新打包）**。`#unity-note` 与 README 不再写旧的「停止 Play / Ctrl+R / 旧 Play 不会热更新」。
> - **verify 自包含**：测试数据用 `evidence/fixtures/base48/`（git `c72aa94` 的 48 件 / 304 本地化新 schema 快照），不依赖用户后续数据或真实 HEAD；每个临时仓库附**临时 bare remote**（origin + upstream）；验证仅只读保护真实工程数据/HEAD。当前真实数据（2026-12-26：50 件 / 310 本地化 / HEAD `220e879`，用户提交「更改游戏名，增加篮球物品」：品牌 亿万娃娃屋→巨型娃娃屋 / Giant Dollhouse；新增 i313 篮球 3★ basePrice 25000 glyph=basketball 自定 icon data URL / custom_4..6）未被 verify 写改。

> **v0.2.7 · 逻辑表侧栏 / 提交弹窗（部分提交）/ 任意物品可删 + 行号右键菜单 / deepseek-flash 翻译与图标**
> - **左侧「本地修改」只显示表名 + 变更数**（物品表 / 强化表 / 道具表 / 星级表 / 本地化文本，仅列有变更的表）；不再逐格列 old→new，旧 `#git-diff-list` 逐格项已移除。表名可点击切到对应页签；无变更显示「与 HEAD 一致」；顶部「本地修改 N」仍为逻辑 diff 总格数。
> - **「提交到 Git…」弹窗 `#commit-modal`**：每个有变更的逻辑表一个复选框（默认全选）+ 表名 + 变更数 + 该表逐格具体更改（v0.2.9 起改为左表清单 + 右按行 DT 网格，见顶部 v0.2.9 说明）+ 提交说明 `#commit-message`（默认 `配表更新 YYYY-MM-DD HH:mm`，必填 ≤200）。绑定 loc 变更归 owning 表，本地化文本组只含未绑定通用词条；星级表组注明同步 catalog 同星 accent / sub。取消 / Esc / 点击遮罩关闭；「提交所选表到 Git」。
> - **`POST /api/commit {message, tables?, workspace?}` 支持按逻辑表部分提交**：先按现有流程校验并写盘整个 workspace；再依据 HEAD 基线 + 当前工作区构造「只应用所选表」的最终三文件（catalog 由最终 rarities 派生同星 accent/sub；最终 localization 的 bound 词条随 owning 表、通用词条随 localization，顺序=基线顺序+当前新增顺序），用 `prepare_save` 最终校验/序列化；备份当前三文件→临时写入最终三文件→`git commit --only -m msg -- <三路径>`（不 `git add` 未选内容）→ **finally 恢复完整当前工作区**。未选表的修改仍为本地未提交工作区改动；成功返回 `commit:{hash,short,message,tables,files,...}` 与新 data/baseline（v0.2.8 起此流程成功后还会自动 push，见顶部 v0.2.8 说明）。`tables` 缺省=全部（兼容旧调用）。
> - **取消 48 件内置物品不可删**：`builtin-item-ids.json` / `meta.builtinItemIds` / `--builtin-item-ids` 全部移除；任意物品（原 48 件与新增）都可删除，删除只清理该行独占的绑定词（共享 key 如 潮流手办 保留）；删到某星 0 件报「X★ 没有任何物品」且不可保存。**物品表 `#` 行号右键自定义菜单**：删除该行 / 插入下一行（正下方新行：新 id、3★、basePrice=当前 3★ 最高+1、glyph=唯一占位 custom_icon_N、3 条 custom loc）/ 插入到最后一行；Esc / 点击外部 / 滚动 / 切页关闭；不抢当前输入焦点；其它表 `#` 不支持。
> - **`builtin-keys.json` 收敛为 145 条通用（未被表引用）key**；表内绑定词由 owning 表拥有，可随行删除/重建；`localization.json` 仍 304 条（159 表内 + 145 通用）。`extract-localization.py --check / --missing-only` 同步新语义。
> - **英文同步未命中 → deepseek-flash 翻译**：所有 English 单元格 `↻` / 右键先精确查翻译记忆（命中同旧行为）；未命中调用 `POST /api/ai/translate {text}`（`deepseek-flash`、`reasoning_effort:high`、`max_tokens:32000`），成功写回该 key 的 `localization.en`（联动所有引用格、标未保存、toast「deepseek-flash 翻译完成」）；等待中按钮禁用显示「翻译中…」；失败 toast「deepseek-flash 翻译失败：…（未修改，可手动填写）」并保留原英文；空中文提示先填中文；服务端内存缓存；**不写 translation-memory.json**。
> - **物品图标 icon**：`catalog.json` 物品可带可选 `icon`（`data:image/png;base64,...`，384×384 PNG，解码后 ≤512KB），**只能作为第 10 字段排在 sub 之后**；无 icon 仍 9 字段。glyph 列新增「DS 生成图标」与「恢复图集」；`POST /api/ai/icon` 仅用 **deepseek-flash**（模型硬编码；`reasoning_effort:high`、`max_tokens:96000`、temperature 0.4，用户要求图标只考虑质量、不吝啬 token）写 512×512 SVG → 本地安全清理/viewBox 归一 → 本机无头 Chrome/Edge 渲染 → PIL 量化 384×384 → PNG dataUrl；等待 3–5 分钟（总超时 ≥600s），按钮「生成中…」+「deepseek-flash 正在画，约 2–4 分钟」；失败保留现有 icon；设置 icon 后预览用自定义 `<img>`（不再显示图集裁切），可恢复图集清空 icon。**绝不调用其它模型**。
> - `MAX_BODY` 提升到 64MB；`prepare_save` 校验 icon；`verify.cjs` 全程用 `CONFIG_EDITOR_AI_MOCK=1`（不触真实网关）并用 `evidence/fixtures/ds-icon-sample.png` 作 mock 图标；真实 deepseek-flash 调用由主流程另行实测。
>
> 与 `tools/catalog-editor` 独立，不修改它。`catalog.json` 写回格式与它 / `CollectibleDatabase.ExportCatalogJson()` 一致（2 空格缩进、末尾换行、字段顺序 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`，有 icon 时再 `icon`）。

## 快速开始

**Windows：** 双击本目录 `打开配表工坊.cmd`（`cd /d "%~dp0"` 后 `python serve.py --port 0 --open`，自动选空闲端口并打开浏览器）。

```powershell
python tools/config-editor/serve.py            # 默认 http://127.0.0.1:8766/
python tools/config-editor/serve.py --port 0   # 8766 被占用时自动选空闲端口
python tools/config-editor/serve.py --open     # 启动后打开默认浏览器
```

- 默认只监听 `127.0.0.1`，只用于本机配表；**必须通过本地服务器打开**（`file://` 会显示明确启动提示，不支持离线编辑/保存）。
- 没有镜像文件：GET 直接读工程三份 JSON，保存直接写这三份。
- **Unity 自动刷新**：工程 JSON 写入后 Unity Editor 会自动导入；Play 中会热重载配表 / 图标 / 文案（无需重启 Play；首次安装热重载脚本需 Unity 编译一次；独立 exe 仍需重新打包）。
- **服务升级**：v0.2.10 仅改静态页面/CSS/JS 与 `config-core.js`，刷新页面即可；若服务仍是 v0.2.8 之前的旧进程，需重启 `serve.py`（v0.2.8 新 API：`POST /api/push`、`/api/commit` 自动 push、git `ahead/upstream/hasUpstream`）。真实 61918 当前服务已由主流程重启为 0.2.10（pid 63920）；以后升级同样注意刷新/重启。
- 模型/引擎运行时读取三份 JSON 的 schema 见下；本工具不改 C# / ProjectSettings。

### serve.py 参数

| 参数 | 说明 |
|---|---|
| `--host` / `--port` | 默认 `127.0.0.1` / `8766`；`--port 0` 自动选空闲端口 |
| `--open` | 启动后打开默认浏览器 |
| `--root <dir>` | 替代工程根目录：三份数据相对它定位，**也作为 Git 仓库根**（验证用临时副本/临时仓库时使用） |
| `--catalog` / `--config` / `--localization` | 分别覆盖三份 JSON 路径（**提交只支持 `--root` 下的标准三路径**；单独覆盖路径时 commit 会被拒绝） |
| `--builtin-keys` | 内置通用本地化 key 清单路径，默认 `tools/config-editor/builtin-keys.json`（145 条未被表引用的通用 key） |
| `--memory` | 翻译记忆路径，默认 `tools/config-editor/translation-memory.json`（305 条） |
| `--atlas` | glyph 图集 PNG 路径；默认先找 `<root>/Assets/Resources/FairgroundIcons/Treasures.png`，否则用真实工程图集（不复制进工具目录） |
| `--check` | 只读校验当前三份文件（与保存同规则），不写盘、不提交、不启动服务 |

> 测试/验证务必用 `--root` 指向临时副本；`verify.cjs` 从不向真实路径 POST，也从不提交真实仓库（前后比较真实文件哈希与真实 HEAD）。
>
> **AI 环境变量**：`CONFIG_EDITOR_AI_MOCK=1`（verify 默认；不触网，translate 返回确定性占位、icon 返回 `evidence/fixtures/ds-icon-sample.png`；文本含 `__AI_FAIL__` 或 `CONFIG_EDITOR_AI_MOCK_FAIL=1` 模拟失败）。真实调用只读 `DEEPSEEK_API_KEY`（环境变量优先，否则 `~/.dsh/.credentials.yaml` 的 `DEEPSEEK_API_KEY`，只读绝不打印/写日志）与 `DS_GATEWAY_URL`（默认 `https://ai.leihuo.netease.com/v1`）。

## 一、数据模型（v0.2.10）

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
- `accent` / `sub`：`#RRGGBB` 颜色（小写输入可接受，payload/保存归一化大写）。它们是物品图标的主色 / 深色（图集缺图备用 + 「DS 生成图标」时传给 deepseek-flash 的星级配色）。它们是**单源数据**：只在星级表编辑，物品表与 catalog 里的 accent/sub 都是按 `item.rarity` 派生的只读值。修改某星 accent → payload / 保存时该星全部物品的 catalog accent 同步；异星不变。加载时**忽略**磁盘 catalog 中与星级表不一致的 accent/sub（不报错，仍按星级表派生）。`catalog.json` 的 9 字段顺序不变（仍含 accent/sub，只是值派生）。
- `baseWeight`：大于 0 的有限数；`priceWeightExponent`：0–2 的有限数（含边界）。数字字段接受 JSON 数字或十进制数字字符串。
- `upgrades` 恰好 6 行、id 固定 `clawSize, valueMult, clawGrip, luck, clawSpeed, critSell`（不可新增 / 删除；运行时按固定 id / 效果实现）；每行 8 字段 `id,name,tag,desc,maxLevel,baseCost,costScale,step`。`maxLevel` 1–99 整数、`baseCost` 正整数、`costScale` 1–3、`step > 0 且 ≤ 1`。
- `consumables` 恰好 2 行、id 固定 `fever_charm, gold_bless`（不可新增 / 删除）；每行 5 字段 `id,name,tag,desc,baseCost`；`baseCost` 正整数。
- 用户当前数据保留：`fever_charm.name = "狂热幸运券 "`（末尾空格，对应 localization key=`狂热幸运券 `、en=`Fever Ticket`）；**不要改回旧名**。
- **旧 schema 兼容**：如果读到的 `game-config.json` 没有 `rarities`，加载时使用内置默认 4 行（与上表默认值相同）；保存时会写回 `rarities`。相对 Git HEAD 的 diff 会把缺失 rarities 的基线视为**新增 4 行**（20 格；见下「本地修改」）。

### 2. `Assets/Resources/Catalog/catalog.json`（默认 9 字段 + 可选第 10 字段 icon）

```json
{ "items": [ { "id": "i301", "rarity": 3, "name": "复古游戏卡带", "category": "怀旧潮玩",
  "basePrice": 4660, "desc": "…", "glyph": "cassette", "accent": "#6FA8A0", "sub": "#3F6F68" } ] }
```

- 字段顺序固定 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`（**有自定义图标时再追加 `icon`**）；**不含 key / English**。`name/category/desc` 写盘时取绑定 localization 条目的 `zh`；`accent/sub` 写盘时按 `item.rarity` 取星级表派生值（大写）。无 icon 时仍恰好 9 字段。稳定 fixture（`evidence/fixtures/base48/`，git `c72aa94` 快照）48 件无 icon；当前真实数据（HEAD `220e879`）50 件，i313 篮球 3★ basePrice 25000 glyph=`basketball` + 自定 icon（data URL）/ custom_4..6，品牌中文 `巨型娃娃屋` / en `Giant Dollhouse`，localization 310，核心数据干净。
- **可选 `icon`**：`data:image/png;base64,...`，解码后必须是合法 PNG（签名校验）、≤512KB、384×384（服务端只强制前缀/PNG 签名/大小；UI 由 deepseek-flash 生成 384 PNG）。空串等价于无 icon（保存时省略该字段）。`prepare_save` 与前端 `validateIconDataUrl` 校验；非法 icon 报 `items[i].icon` 错误并 400 不写盘。
- 物品 **1–200 条**（原「恰好 48 条」已放宽）。稳定 fixture 48 件；当前真实数据 50 件（i313 篮球已提交到 HEAD `220e879`）。每星至少 1 件、`id` 唯一非空、`rarity` 3–6 整数、`basePrice` 正整数、相邻星级价格带 `max[r] < min[r+1]`、`glyph` 非空、绑定 key 有效、中英文文本非空。**glyph 只校验非空，不再限定 48 个图集键**（`fan`、`custom_icon_N` 等非图集名合法）。
- **任意物品可删（v0.2.7 取消内置保护）**：原 48 件与新增物品同等可删；`builtin-item-ids.json` 文件 / `meta.builtinItemIds` / `--builtin-item-ids` 均已移除。删除后若某星级 0 件报「X★ 没有任何物品」且不可保存，直到加回或改星。
- 新增物品默认：`rarity=3`；唯一 id 从 `i313`、`i314`… 递增（扫描已用 id）；`basePrice` = 当前 3★ 最高 basePrice + 1（fixture 10204 → **10205**；小于 4★ 下限 25250，合法）；**`glyph` 自动唯一占位名 `custom_icon_1` / `custom_icon_2`…**（`nextPlaceholderGlyph`：取最小未使用 N，避开所有现有物品 glyph 与 8×6 图集键）；中文名 `新物品 N` / English `New Item N`；类别 `新类别 N` / `New Category N`；描述占位 `新物品 N 的占位描述。` / `Placeholder description for New Item N.`。同时自动追加 3 条绑定的自定义本地化词条（`custom_N`；zh 全局唯一、en 非空），新增后校验立即通过。**已有行 glyph 不改**。
- **glyph vs icon 说明（v0.2.8）**：**没有图标文件名**。`glyph` 是 8×6 图集 `Treasures.png` 的图集键，或新行的唯一占位名（如 `custom_icon_1`）；它不是生成图标的文件名，也不是保存文件名。`icon` 是内嵌在 `catalog.json` 的 PNG `data:image/png;base64,...`（无单独文件）。非图集 glyph 的预览显示「待生成图标」占位（`is-unknown`，不显示坏图）；仍可编辑。创建新行（＋新增 / 插入下一行 / 插入到最后一行）都自动分配唯一占位 glyph 并递增；点「DS 生成图标」成功写入 `icon`（与 glyph 名无关），预览改为自定义 `<img>`。
- 删除任意物品时，只清理**它独占的绑定本地化词条**（名称/类别/描述；原 48 件的表内绑定词与 custom_N 同等对待）。删除后仍被其它表行引用的共享 key（如 `潮流手办` 被 items[2]/items[13] 共用）保留；通用内置 key 也保留。删除原 48 件之一 i301（独占 3 条）实测 48→47、304→301；删除共享类别行 i303 只少 2 条（名称+描述），类别保留。
- **`#` 行号右键菜单（仅物品表）**：`删除该行`（任意行，等价删除 + 独占 loc 清理）/ `插入下一行`（该行正下方插入：新 id、3★、basePrice=当前 3★ 最高+1、glyph=唯一占位名 `custom_icon_N`、3 条绑定 custom loc，同新增规则）/ `插入到最后一行`（等价追加；再次追加 glyph 递增 `custom_icon_2`…）。菜单按鼠标位置显示并限制在视口内；Esc / 点击外部 / 滚动 / 切页关闭；右键不改变当前输入焦点；其它表 `#` 不支持。原「＋ 新增物品」按钮保留。
- 价格带校验示例：3★ 最高 10205 与 4★ 最低 25250 不重叠；把 3★ 物品改到 25250 以上 → 校验错误「价格带重叠」，不会保存。3★ 物品数量变化只改变件数与同星价格权重（最高价亦随物品集合变化）。

### 3. `Assets/Resources/Config/localization.json`（结构不变）

```json
{ "entries": [ { "key": "亿万娃娃屋", "zh": "亿万娃娃屋", "en": "Billion-Dollar Dollhouse" } ] }
```

- 每条恰好 `key / zh / en` 三个字符串字段；`key` 稳定、永不因改中文而变；`zh` 与 `en` 都可编辑。`key` 唯一非空；`zh` 非空且**全局唯一**（精确字符串，不 trim）；`en` 非空。`builtin-keys.json` 收敛为 **145 条通用（未被表引用）key**（含 开始游戏 / 设置 等），它们不可删除（可改 zh/en）；**159 条表内绑定词由 owning 表拥有**，不再属于内置 key，可随行删除/重建（如删除 i301 时 `复古游戏卡带` 可被删）。
- 当前真实数据 **304 条**。新增自定义行自动生成唯一 `custom_1`、`custom_2`… key，未被任何表引用且非内置时可删除。用户改名 `狂热幸运券 `（key 即 `狂热幸运券 `，含末尾空格，必须原样保留）保留。
- **单一编辑入口（本地化页隐藏绑定词条）**：物品 / 强化 / 道具表的文本列绑定 `nameKey/categoryKey/descKey`（强化/道具 `nameKey/descKey`），这些绑定词条**完全不在本地化页渲染**（不是置灰/折叠）；本地化页只显示未被三表引用的通用词条。当前 **304 总 / 159 表内绑定隐藏 / 145 通用可见**。新增一件物品会新增 3 条绑定词条 → **307 总 / 162 绑定 / 145 通用**（通用保持 145）；删除该物品后回到 304 / 159 / 145。
- 改表格中文/English → 更新该 key 的 `localization.zh` / `en`；改本地化页通用文案 → 直接写 localization；改本地化页的 zh/en 若影响被引用 key，表格单元格同步。共享 key（当前 `潮流手办` 被 items[2].category / items[13].category 共用）改一处所有引用同步；共享 key 的 `usage=2`、input title 标注「同 key 共 2 处引用…」。
- 筛选只过滤当前可见通用词条；按绑定词（如 `复古游戏卡带` / `巨型钛金爪` / `狂热幸运券 ` / `潮流手办`）搜索 = 0 条并显示空状态说明。`data-loc-row` / `data-index` 始终是 `state.loc` 原始索引（隐藏行不渲染、索引不压缩）。
- 「按中文同步英文」：所有 English 单元格的 `↻` 与右键菜单同理；先按当前中文在 `translation-memory.json` **精确匹配**（命中同旧行为、toast 说明翻译记忆）；**未命中时调用 `POST /api/ai/translate {text}` 用 deepseek-flash 翻译**（唯一模型），成功写回该 key 的 `localization.en` 并联动所有同 key 单元格、标未保存、toast「deepseek-flash 翻译完成：…」；等待中按钮 disabled 显示「翻译中…」防重复点击；空中文提示先填中文；DS 未配置/失败/空译文 toast「deepseek-flash 翻译失败：…（未修改，可手动填写）」，保留原英文；新加行的「新物品 1 / 新类别 1 / 占位描述」等同样可点 ↻ 获取英文。服务端内存缓存（同 text），**不写 translation-memory.json**。按钮数按可见目标动态（物品 144 / 强化 12 / 道具 4 / 本地化 = 当前通用数 145）。
- 运行时仍读完整 304 条（隐藏只是编辑器视图规则，不改变 JSON）。

### 4. 编辑器元数据（非运行时）

| 文件 | 内容 |
|---|---|
| `builtin-keys.json` | `{ "keys": [...] }`，**145 条通用（未被表引用）内置 key**（按 localization 顺序；含 开始游戏 / 设置，不含 `复古游戏卡带` / `巨型钛金爪` / `狂热幸运券 ` 等 159 条表内绑定词）。保存时这 145 条一个都不能少。 |
| `translation-memory.json` | `[{ "zh": "…", "en": "…" }]`，305 条（代码旧词条 ∪ 迁移时 localization，localization 优先）；只用于按中文同步英文。 |
| `evidence/fixtures/ds-icon-sample.png` | verify mock 图标 fixture（384×384 PNG，44,263 字节；`CONFIG_EDITOR_AI_MOCK=1` 时 `/api/ai/icon` 原样返回其 dataUrl；不参与真实调用）。 |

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
- **物品表（默认 48 行，可 1–200）**：列 `# | id | 星级 | 中文名 | English name | 类别中文 | English category | 固定价值 basePrice | 基础概率（只读） | 中文描述 | English description | glyph（含预览）| 操作（删除）`。**不再有 accent/sub 输入列**（由星级表派生）。所有文本行内编辑；「基础概率」只读 3 位小数、随 basePrice/rarity/星级表权重与指数实时刷新，tooltip 明确「基础概率…实际还受幸运、形态下限、5★/6★ 保底影响」。工具区「＋ 新增物品」：新增一行 3★ + 3 条绑定的自定义本地化（名称/类别/描述，`custom_N`，zh 全局唯一，en 非空；默认 id i313/ i314…、basePrice = 当前 3★ 最高 +1、glyph=唯一占位名 custom_icon_N）。**任意物品（含原 48 件）右侧「删除」按钮全部可用**。`#` 行号右键菜单提供删除该行 / 插入下一行 / 插入到最后一行。脚注说明：1–200 条、每星至少 1 件、价格带、accent/sub 取星级表、任意物品可删（共享 key 保留、空星报错）、可选 icon 规则、基础概率口径。
- **glyph 预览 + DS 生成图标**：无自定义 icon 时，glyph 文本左侧 40×40 方块来自 `Assets/Resources/FairgroundIcons/Treasures.png`（3072×2304，8×6，每格 384）；`GET /api/atlas.png` 直接读原图（不复制进工具目录、不内嵌 base64）；glyph 文本实时切换；非图集 glyph（如新行占位 custom_icon_N / 真实数据 fan）显示「待生成图标」占位（is-unknown，无图集背景、不是坏图）。**glyph 是图集键或唯一占位名（不是文件名）；icon 是内嵌在 catalog.json 的 PNG data URL（无单独文件）**。glyph 列另有 **「DS 生成图标」** 按钮：用该行当前 name / category / desc / rarity / glyph + 星级 accent/sub 调 `POST /api/ai/icon`（deepseek-flash 写 SVG → 本地无头 Chrome/Edge → 384 PNG dataUrl）；生成中按钮禁用显示「生成中…」+ 行内状态「deepseek-flash 正在画，约 2–4 分钟」，允许等待 3–5 分钟（总超时 ≥600s）；成功设置该行 `icon`，预览改显示自定义 `<img>`（不再显示图集裁切），标未保存、diff / 高亮更新、toast；失败保留现有 icon。**「恢复图集」** 清空 icon 回到 glyph 图集预览；glyph 文本输入仍保留（有 icon 时为回退/元数据）。保存后 `catalog.json` 写 `icon`（仅非空时，第 10 字段）；`GET /api/data` 的 items[].icon 返回（无 icon 行 `""`）；重新载入保留。
- **强化表（6 行）**：id（只读固定）、中英文名/描述（单一本地化入口）、tag、maxLevel、baseCost、costScale、step、只读「每级效果」（随 step 实时生成，如 `爪径 +0.05/级`、`售价 +26%/级`、`整批加价概率 +3.5%/级`）。**没有加行 / 删除按钮**；hint 与脚注说明固定六项 id 及运行时按固定 id / 效果实现。
- **道具表（2 行）**：id（只读固定）、中英文名/描述（单一入口）、tag、baseCost；fever 用户改名（`狂热幸运券 ` / `Fever Ticket`）可在此编辑并回写同 key 的 localization。**没有加行 / 删除按钮**；hint/脚注说明固定两项 id 及运行时原因。
- **本地化文本表（4 列，仅通用文案）**：`key（只读 · 稳定）| 中文文本（可编辑）| English（可编辑）| 操作（删除）`。只渲染未被三表引用的通用词条（当前 145；新增物品后绑定词 +3 → 通用仍 145、隐藏 162、总 307）。内置通用 key 不可删（按钮禁用）；新增 custom 行自动 `custom_N`（raw 索引 = 当前 `state.loc.length`，可见）、未引用可删除。

### 左侧「本地修改」栏 + 未提交高亮 + 本地 Git 提交

- 以 **Git HEAD** 为基线：服务端用 `git show HEAD:<rel>` 读取三份数据（`--root <临时仓库>` 时基于该 root 的 Git）。**旧 zh-key schema / 旧无 rarities schema 自动兼容**：旧条目 key 当 zh；缺失 rarities 的旧 config 基线在 diff 中把当前 4 行星级表**视为新增**（4 行 × 5 字段 = 20 格；旧基线 + fever 改名合起来初始 26 格），不报错。验证时真实 HEAD（`43a4a4d`）没有 rarities、工作区已有 rarities，因此当时呈现为这 20 格「星级表新增」；主流程现已统一提交，刷新后应归 0（当前 HEAD 以 `git log -1` 为准）。
- 无 git / 非仓库 / HEAD 不存在 / HEAD 缺少数据文件 → 降级：`git.available=false` + 原因，页面显示「未连接 Git：…」，不显示 diff，提交禁用，编辑/保存仍正常，不崩溃。
- 左侧栏：分支 + HEAD 短 hash；**只按逻辑表汇总：表名 + 变更数**（物品表 / 强化表 / 道具表 / 星级表 / 本地化文本；仅列有变更表；不显示逐格 old→new、不渲染 note 说明）。绑定 loc 变更归 owning 表（物品表/强化表/道具表），「本地化文本」组只统计未绑定通用词条的新增/修改/删除；各逻辑表 count 之和 == 顶部「本地修改 N」/ `#git-change-count`（= diff.items 总格数，建议口径仍为变更格总数）。表名按钮可点击切到对应页签。无修改显示「与 HEAD 一致」。
- **提交弹窗（v0.2.9 DT 风格）**：宽 `min(1360px, 96vw)`，body 两栏——左栏仅列有变更的逻辑表，每表 checkbox + 表名按钮 + `N 行 · M 列`（不再铺逐格）；点表名切换右侧预览（当前 `.is-preview` 高亮），默认预览第一张有变更表。右栏 `#commit-diff-grid` → `table.commit-diff-table`：一行一条原生变更记录，列=改动过的原生列并集（原生字段顺序，缺列 `—`）；行首 `.commit-diff-kind` 新增/修改/删除 + rowLabel；修改格新值绿底 + 旧值小字「旧：…」，新增仅新值，删除仅旧值 + 已删除；长文本截断+title 全量，icon 只显示「自定义图标 PNG · 约 N 字节」摘要（title 同摘要，不出现完整 data URL）。header 显示 `N 行 · M 列`；有绑定时注明「另有 N 个绑定本地化格随表提交（不在网格重复显示）」。旧 `.commit-change` / `.commit-changes` / `.commit-change-kind` 已移除。星级表 header note 仍注明同步 catalog 同星 accent / sub（`g.note`）。
- **右键一键回退（v0.2.10）**：左侧「本地修改」每个有 diff 的逻辑表 `.git-table-btn` 可右键 → `#git-table-context-menu` `↩ 一键回退「表名」到 HEAD`（含 N 项变更提示）；只回退该表所有未提交改动到 HEAD，其他表/通用 loc 保留。任何有未提交 diff 的可编辑单元格右键 → `#cell-revert-menu` `↩ 一键回退该单元格到 HEAD`（只还原该格规范源；共享 loc 同步；新增行任意格「回退此新增行（移除整行）」）。EN 单元格沿用 `#en-context-menu`（同步项保留 + 未提交时出现 `#ctx-en-revert`）。未改格/只读派生字段不弹回退、不劫持原生右键；菜单 Esc/外部/滚动/切页关闭、clamp 视口。回退后重渲染并 toast；不自动保存/提交，可再保存/提交。
- **未提交高亮**：所有「当前工作区值 ≠ HEAD」的表格输入/文本域 `is-uncommitted`；新增本地化行整行 `is-uncommitted-row`。星级表输入同样按 diff 标未提交（改 accent / baseWeight / 指数）。保存不提交仍高亮；提交成功 → 基线刷新、高亮清除；重新载入按磁盘 vs HEAD 重新算。
- **提交接口 `POST /api/commit`** `{message, tables?, workspace?}`：message 非空 ≤200；`tables` 可选（items / upgrades / consumables / rarities / localization 的子集；缺省=全部，兼容旧调用；空数组/未知表 400）。带 workspace 先按保存规则完整校验（失败 400 不写不提交）并写盘整个 workspace（未选修改保留在本地）；**按表部分提交**先构造只应用所选表的最终三文件（最终 catalog 每项 accent/sub 由最终 rarities 派生；最终 localization 的 bound 词条按当前/基线 owning 表归属、所选 owning 表用当前 loc、否则基线，通用词条按是否选 localization；顺序=基线顺序+当前新增条目的当前顺序），用现有 `prepare_save` 最终校验/序列化；比较 HEAD 后若所选表无实际差异 409 不提交；然后**备份当前三文件→临时写入最终三文件→`git commit --only -m … -- <三路径>`（不经 `git add` 把未选内容入库）→ finally 恢复完整当前三文件**；成功则新 HEAD 只含所选表（commit.files 仅实际变化的三路径子集），未选表仍为未提交工作区修改。无关 staged/untracked 保持不动。本地提交成功后**自动 `git push` 当前分支到 upstream**（普通 push，不 force、不自动 pull/rebase，超时 60s）：成功 `commit.pushed=true`；失败仍 `ok:true`（本地 commit 成功）并带 `commit.pushed=false` + `pushError`。返回 `{ok:true, saved, commit:{hash,short,message,tables,files,branch,pushed,pushError?}, summary, …回读当前工作区, git(新 HEAD/baseline/ahead/upstream/hasUpstream)}`。旧 schema 基线（缺 key 或 rarities）不支持按表部分提交（409 提示先完整提交一次）；缺省 tables 的整库提交仍保持旧流程兼容。
- **自动 push / 手动 `POST /api/push`**：commit 成功自动 push；push 失败时本地 commit 保留（`commit.pushed:false, pushError`），banner/toast「已本地提交 <short>，但 push 失败：…」。`POST /api/push` 不 commit 只 push；成功 `{ok:true,pushed:true,head,short,branch,upstream,ahead:0,git}`，无 Git/无 upstream 409、push 被拒/网络 502，均 `{ok:false,pushed:false,error}`。`GET /api/data` 的 git 增加 `ahead`（本地领先 upstream 的提交数，无 upstream 为 null）/ `upstream`（如 origin/main）/ `hasUpstream`。侧栏 `#btn-push`：有 upstream 时显示（`git-push-row`）；`ahead>0` 可点并显示「推送到远端（待推送 N）」；`ahead=0` 显示已同步禁用。多次提交自动 push 会把此前 unpushed 的本地提交一起推上（正常）。不 force、不自动 pull/rebase。验证脚本只在临时仓库 + 临时 bare remote 上提交/推送，绝不提交或 push 真实仓库。

## 三、校验规则（`config-core.js` 与 `serve.py` 双份实现；服务端是保存时权威）

- **星级表**：`rarities` 必须恰好 4 条；每行 `rarity` 为 3–6 的整数且各一行（缺行 / 重复报错）；`accent/sub` `#RRGGBB`（小写接受，payload 大写）；`baseWeight > 0` 有限数；`priceWeightExponent` 0–2 有限数（非数字 / NaN / Infinity 非法）。
- **物品**：**1–200 条**；`id` 唯一非空（trim 判空/判重）；`rarity` 3–6 整数；`basePrice` 正整数；`glyph` 非空（任意非空文本，**不限定 48 个图集键**）；每个星级至少 1 件；相邻星级价格带不重叠 `max[r] < min[r+1]`；绑定 key 存在；中文名/类别/描述与 English name/category/description 非空（来自绑定 localization 条目）；可选 `icon` 仅允许 `data:image/png;base64,`（PNG 签名、base64 合法、解码 ≤512KB；空串省略）。**不再有内置物品 id 保护**；任意物品可删。不再检查物品行 accent/sub（忽略输入，派生自动）。
- 强化：恰好 6 条，id 集合固定（不可新增/删除/重复）；`name/desc/tag` 与 English name/description 非空；`maxLevel` 1–99 整数；`baseCost` 正整数；`costScale` 1–3；`step > 0` 且 `≤ 1`。
- 道具：恰好 2 条，id 集合 `fever_charm, gold_bless`；`baseCost` 正整数；`name/desc/tag` 与 English name/description 非空。
- 本地化：`key` 非空唯一；`zh` 非空且全局唯一（不 trim，精确比较）；`en` 非空；**145 条通用内置 key 必须全部存在（不可删；可改 zh/en）**；表内绑定词由 owning 表拥有（不再受内置保护，直接删只报「未绑定本地化词条」，应由表行/删除物品随行清理）；被表引用的 key 不可在本地化页直接删；新增自定义行 key 自动 `custom_N`。
- 绑定/冲突（服务端）：表行 `*Key` 不存在 → 未绑定；行内中文与绑定条目 zh 不一致 → 中文冲突；行内英文与条目 en 不一致 → 英文冲突；不带 key 时按 zh 匹配，找不到 → 未绑定。
- 所有整数必须为安全整数；数字字段接受 JSON 数字或十进制数字字符串；布尔/非数字文本/NaN/Infinity 非法。
- 校验错误跳转（隐藏绑定词）：校验器对绑定词中文/英文问题同时报在 localization 行与 owning 表字段；编辑器把隐藏行错误映射到 owning 表单元格（清空物品名 → 聚焦 `items[0].name`；中文重复 → 定位 owning 表行；无 localization 死链）。星级表/物品表错误按 `table/index/field` 标红并可点击聚焦。
- **任一份校验失败 → POST 返回 400，三份文件都不写（`/api/commit` 同样不写、不提交）。**

## 四、HTTP API

所有 JSON 响应 `application/json; charset=utf-8` + `Cache-Control: no-store`。

| 方法/路径 | 说明 |
|---|---|
| `GET /api/data` | `git` 含 `ahead/upstream/hasUpstream`；`{ok, schemaVersion:2, catalog:{items:[…9 字段 + icon(空串=无) + nameKey/categoryKey/descKey + nameEn/categoryEn/descEn，accent/sub 已按星级表派生]}, config:{rarities:[4 行], upgrades…, consumables…}, localization:{entries}, glyphMap, translationMemory, meta:{builtinKeys(145 通用), paths, loadedAt}, git:{…}}`。不再有 `meta.builtinItemIds`。`git.baseline` 为 HEAD 原始三份。 |
| `GET /api/git/status` | `{ok:true, git:{…同上，不含工作区}}`（无仓库 200 + available:false + reason） |
| `GET /api/atlas.png` / `GET /api/glyph-map` / `GET /api/translation-memory` | 同前（原图直出 / 48 glyph 映射 / 305 条） |
| `GET /api/health` | `{ok, version:2, schemaVersion:2, paths, builtinCount:145, memoryCount:305, atlasAvailable, aiModel:'deepseek-flash', aiMock:bool, git:{…}, now}`（无 builtinItemCount） |
| `POST /api/save` | 请求体工作区：`{catalog:{items:[…9 基础 + 可选 icon + *Key + *En]}, config:{rarities:[…], upgrades, consumables}, localization:{entries}}`。表行 `*Key/*En` 可省略（原始形状按 zh 匹配）；物品 accent/sub 可带但被忽略（按星级表派生）；icon 可选（data:image/png;base64,...，PNG 签名、≤512KB，空串省略）；缺 rarities 的旧 payload 视为默认 4 行。全部校验通过 → 原子写三份 → 回读 → `{ok:true, summary:{savedAt, elapsedMs, items, rarities, upgrades, consumables, localizationEntries, bytes, totalBytes, paths}, …工作区, git}`。**保留现有文件换行风格**（真实 game-config 是 CRLF 时无修改回存仍字节一致；目录里其余 LF 文件保持 LF）。 |
| `POST /api/commit` | 请求体 `{message, tables?, workspace?}`；见上（按表部分提交规则 + 本地提交成功后自动 push）。成功 `{ok:true, saved, commit:{hash,short,message,tables,files,branch,pushed,pushError?}, summary, …回读当前工作区, git(新 HEAD)}`。push 失败仍 200 ok:true，`commit.pushed:false, pushError`。 |
| `POST /api/push` | 请求体 `{}`；不 commit，只把当前分支普通 `git push` 到 upstream（超时 60s，不 force）。成功 200 `{ok:true,pushed:true,head,short,branch,upstream,ahead:0,git}`；无 Git/无 upstream 409 `{ok:false,pushed:false,error,git}`；push 被拒/网络失败 502 `{ok:false,pushed:false,error,head,short,branch,git}`。失败/成功都不改变本地 HEAD。 |
| `POST /api/ai/translate` | 请求 `{text}` 中文非空；返回 `{ok:true, en, text, model:'deepseek-flash', cached, mock?}`；只用 deepseek-flash（reasoning_effort high / max_tokens 32000 / temp 0.4），内存缓存（同 text），不写 translation-memory.json。空 text 400；未配置 key 503；网关/超时/空译文 502/504 明确错误。mock 模式：新物品 N→New Item N、新类别 N→New Category N、新物品 N 的占位描述。→Placeholder description for New Item N.、开始游戏→Start Game，其它 `[EN] <text>`；含 `__AI_FAIL__` 或 `CONFIG_EDITOR_AI_MOCK_FAIL=1` → 502。 |
| `POST /api/ai/icon` | 请求 `{name,category,desc,rarity,glyph,accent,sub}`（缺字段 400）；返回 `{ok:true, dataUrl:'data:image/png;base64,...', model:'deepseek-flash', kind:'svg', width:384, height:384, bytes}`（mock 多 `mock:true`）。真实路径：`/chat/completions` 只用 `deepseek-flash`（reasoning_effort high、max_tokens **96000**、temperature 0.4；不设低预算）→ 提取 `<svg>`（去 ```svg 包裹/废话）→ 安全清理（拒绝 script / foreignObject / image / on* / javascript: / 外链 href / url(http 非 #) / DOCTYPE）→ viewBox 归一 0 0 512 512 → 本地无头 Chrome/Edge（CHROME_PATH / EDGE / 默认路径；不复制真实图集）渲染 384×384 → PIL `convert('RGB').resize((384,384)).quantize(256, MEDIANCUT, NONE).save(optimize=True)` → 返回 PNG dataUrl；总超时 ≥600s，临时文件 finally 清理；key/提示词不回显。模型无完整 SVG / finish_reason=length / 渲染失败 → 502 明确错误请重试，绝不切其它模型。mock：成功返回 `evidence/fixtures/ds-icon-sample.png` 的 dataUrl（384 PNG，44,263B）；`__AI_FAIL__` 或 `CONFIG_EDITOR_AI_MOCK_FAIL=1` → 502。 |

失败响应：`400 {ok:false, error, errors?:[{table,index,field,message}]}`（index 0 基，可 null）；`409` 无变更 / 所选表无实际差异 / 无 Git / HEAD 缺数据 / 旧 schema 基线不支持部分提交 / `/api/push` 无 upstream；`415` 非 JSON Content-Type；`413` >64MB；`500` 写入/回读/Git 失败；`502/503/504` AI 上游/未配置/超时、`/api/push` push 失败 502；未知 `/api/*` 404。写盘为「全部临时文件 → 逐个 os.replace → 失败回滚」。错误 table：`rarities`（index 0–3，field `rarity/accent/sub/baseWeight/priceWeightExponent`）、`items` 的 `icon`、`localization` 通用内置 key 缺失等。按表部分提交：空选表 / 未知表 / 空消息 / 完整 workspace 校验失败 / 最终组合校验失败（如只选 items 后与基线通用词条中文重复）均 400 不提交；所选表无实际差异 409 不提交；提交失败 finally 恢复完整当前工作区。**本地 commit 成功后 push 失败不属于 HTTP 失败**（仍 200 ok:true + `commit.pushed:false/pushError`；`git.ahead` 增加，可点 `#btn-push` 或 `POST /api/push` 重试）。

## 五、迁移 / 提取脚本

- `migrate-v2.py`：旧 zh-key → `{key,zh,en}` 一次性迁移 + builtin-keys + translation-memory（`--memory-only` 可重建记忆）；已验证幂等。
- `extract-localization.py`：从 C# 提取 exact 词条，`--missing-only`（默认，只补缺失）/ `--resync`（用代码英文重写已匹配词条）/ `--check`（只读）；不覆盖用户改过的 zh/key，保留自定义词条。**v0.2.7 内置键新语义**：读取 catalog / game-config 当前三表引用的中文文本（load_table_texts）与现存 loc 的 bound key；**内置只收「未被表引用的代码词条」**（写入 builtin-keys 时只保留这类通用代码 key；当前真实数据=145 条），表内词条由 owning 表拥有、可随行删除/重建。`--check` 的 missingBuiltin 只针对 manifest 的 145 通用键；`--missing-only` 不再把 159 条表内绑定词写回内置清单（fixture 中非代码的用户改名 key 也不再算内置）。`migrate-v2.py` 未改（旧一次性迁移，之后可运行 extract 收敛）。
- 二者只维护 localization / builtin-keys / memory，不维护 rarities / catalog。

## 六、验证 `verify.cjs`

```powershell
node tools/config-editor/verify.cjs               # 全量：稳定 fixture 基线 + 纯逻辑 + 夹具 + HTTP + AI mock + 部分提交 + 自动 push + 无头浏览器
node tools/config-editor/verify.cjs --no-browser  # 跳过浏览器（697 通过 / 0 失败 / 3 跳过，仅余三段浏览器）
node tools/config-editor/verify.cjs --keep-temp   # 保留临时目录
```

- **自包含稳定 fixture**：测试数据一律取 `evidence/fixtures/base48/`（git `c72aa94` 的 48 件 / 304 本地化新 schema 快照），**不依赖真实数据当前 49 件 / HEAD af1d590，也不随用户后续编辑而变**。真实工程三份数据 + builtin-keys / translation-memory 只做只读保护（验证前后比较真实文件哈希与真实 HEAD 未变，不向真实路径 POST / commit / push）。`verify.cjs` 的 `REAL` 指向 fixture，`ACTUAL` 指向真实数据仅用于只读保护。
- **临时 Git 仓库 + 临时 bare remote**：`makeTempGitRepo`（旧 schema 合成基线）与 `makeCurrentSchemaGitRepo`（fixture 新 schema 基线）在系统临时目录初始化仓库后，`attachBareRemote` 用 `git clone --bare` 生成同目录 `*-bare.git` 作为 `origin`，并 `git push -u origin HEAD` 设置 upstream；**origin URL 始终是临时 bare 路径，绝不是真实 origin**。所有临时仓库另制造无关 `unrelated-staged.txt`（已暂存）与 `untracked.txt`。所有 `--root` 均指这些临时仓库。
- **AI 全程 mock**：测试服务器带 `CONFIG_EDITOR_AI_MOCK=1`（不触真实网关、不读真实 key、不调用任何其它模型）；AI 失败路径用 `__AI_FAIL__` / mock fail 标记或 `DS_GATEWAY_URL` 指向本机关闭端口 + dummy key，不访问真实网关。真实 deepseek-flash 不在此处调用（由主流程另测）。
- **最近一次结果（2026-12-26，Chrome 实跑）：通过 947 / 失败 0 / 跳过 0 / 总计 947**（`verify-report.json`；`version:0.2.10`；`browserEvidence` 列出本次 14 张截图）。`--no-browser` 为 697 通过 / 0 失败 / 3 跳过（总计 700）。
- 覆盖要点：
  1. **稳定 fixture 基线**：48 / 6 / 2；localization 304（159 表内 / 145 通用）；`builtin-keys.json` = 145 条未被表引用的通用 key（与 `Core.locStats` 动态结果一致；159 条绑定词不在内置）；`builtin-item-ids.json` 已删除；translation-memory 305；rarities 4 行默认值 / 字段顺序 / 与 catalog 派生色一致；fever 改名保留；`serve --check --root base48` / `extract --check --root base48`（C# 源只读）通过；fixture 基线 diff=0（旧基线兼容断言保留）。
  2. **纯逻辑**：原星级表 / 概率 / 校验 / 翻译记忆 / glyph / diff 回归；**任意物品可删**（i301 48→47、304→301；删除共享类别行 i303 只少独占 2 条、潮流手办 保留；再删 i402 才删类别；3★ 删空 →「3★ 没有任何物品」校验失败）、`addItem(state, 1)` 插入下一行 / 追加；**新行 glyph 唯一占位**：`addItem` 不再用 cassette，依次 `custom_icon_1` → `custom_icon_2`；`nextPlaceholderGlyph` 避开已有 glyph（含 fan、custom_icon_1）与 48 图集键；已有行 glyph 不变；非图集 glyph / fan / custom_icon_N 校验通过（只要求非空，不引入 48 glyph 白名单）；icon 合法/非法校验、payload 条件带 icon、serializeCatalog 第 10 字段、icon diff / stateSnapshot、无 icon 仍 9 字段；`groupDiff` 逻辑表分组；`resolveEnTarget`；按 id 对齐 diff（中间插入后 diff=16 不误报后续行）。 **v0.2.9 新增 `Core.diffRows` ①–⑥**：① 新增 1 行物品 → 物品表 1 行 · 10 列（10 原生 + 6 绑定，总 diff 16，不是 16 行/格）② 新增 2 行 → 2 条数据行 i313/i314（10 列不变）③ 强化 name+nameEn+step（含绑定 loc）→ 1 行 3 列（中文名 / English name / 每级数值 step，另有 2 个绑定本地化格；无 key= 重复行）④ 星级 accent+baseWeight → 同 3★ 行 1 行 2 列 ⑤ 通用本地化 zh+en → 1 行 2 列（key=开始游戏）⑥ 混合修改 i301(basePrice/glyph) + 新增 i313 + 删除 i302 → 3 条行记录、列并集 10、修改行只 2 格有值其余缺省（UI —）、新增 10 格仅新值、删除 10 格仅旧值。 **v0.2.10**：`revertTable` 每个逻辑表（items / upgrades / consumables / rarities / localization）表级回退矩阵：新增行/删除行、共享 key、只清独占 loc、保留其他表、accent 派生自当前 rarities、旧 schema 默认 4★、无 Git/baseline 拒绝；`cellRevertInfo` / `revertCell` 各规范源单格回退（basePrice/nameEn 独立、共享类别 zh/en 单语言、rarity accent/baseWeight、通用 loc zh/en、新增物品任意格→整行+独占 loc 清理、新增通用词条→整条移除、未改/只读不弹、改 id 旧行按 nameKey 识别后回退 id 不删行）。
  3. **夹具**：迁移 / 提取器 --missing-only / --resync / --check / 损坏源码回归；内置键新语义（内置只收通用代码词条；fixture 中非代码的用户改名 key 不算内置；新代码词条后 builtin 10→11）。
  4. **HTTP（旧 schema 临时 Git 仓库 + 临时 bare remote）**：GET 的 rarities / meta / builtinKeys 145 / icon 空串 / health aiModel=deepseek-flash、aiMock / git ahead=0 hasUpstream；保存幂等（CRLF 保持）；星级表保存派生；新增 49 件/307/162/145（新行 glyph=custom_icon_1）→ 保存重载 → 非法 icon 400 不写盘 → 合法 icon 第 10 字段 / GET items[].icon / 重载保留 / 清空回 9 字段 → 删除回 48/304 → **再删 i301 → 47/301 保存回读** → **删共享类别行 i303 → 46/299、潮流手办 保留**；原 A–G 编辑 / 提交隔离；**G4/G6 提交自动 push 到临时 bare remote：commit.pushed=true、bare HEAD 与 git ls-remote 前进、ahead=0**；H 错误输入 400；无 Git / 缺 HEAD 文件降级；畸形请求。
  4b. **AI mock 接口**：translate 确定性占位、空中文 400、`__AI_FAIL__` 502、不写 translation-memory；icon mock 返回 44,263B 384×384 PNG fixture dataUrl、失败标记 502、缺字段 400、额外字段忽略、不写 memory；关闭 mock + 坏 `DS_GATEWAY_URL` + dummy key → translate/icon 均 5xx 明确错误且无结果；**SVG 安全单测**（```svg 包裹 / viewBox 归一 0 0 512 512 或 256→512 可归一；script / foreignObject / image / on* / javascript: / 外链 href / url(http 拒绝；无 svg 报错）；**render_svg_to_png 真调本机无头 Chrome/Edge → 384×384 PNG**（直接传内联 SVG，不调用模型）。
  4c. **按逻辑表部分提交矩阵（每个临时仓库 HEAD=fixture 新 schema，带临时 bare remote）**：P-A 同时改 物品表 / 强化表 / 星级表 / 本地化通用词条，只选 items+rarities：成功、commit.tables/files 正确、HEAD 只含所选表内容、git status 只剩未选 config/localization 修改、无关 staged/untracked 保持、磁盘恢复完整当前工作区、/api/data diff 只剩强化表 5 + 本地化文本 1 = 6；**pushed=true 且 bare HEAD 到新 HEAD（提交内容仅三数据文件）**；再提交剩余 upgrades+localization 成功（仅 config/localization）、最终 diff=0、bare HEAD 一致。P-B 只选 rarities（同时改未选物品名/价）：commit 仅 catalog+config，未选 item 名字/价格不进 commit，HEAD localization 等于基线；已 push。P-C 删除 i301 + 共享类别行 i303，只选 items：commit 仅 catalog+localization，HEAD 46 件 / loc 299、潮流手办 保留；已 push。P-D 空选表 400 / 未知表 400 / 空消息 400 / workspace 校验失败 400 不写不提交；只选 rarities 无实际差异 409 HEAD 不变；最终组合校验失败 400 不提交。P-E pre-commit hook 拒绝 → 500、HEAD 不变、saved=true、finally 恢复完整当前三文件；移除 hook 重试成功 pushed=true、bare HEAD 一致。全程未 force、未用 git add 把未选内容入库、未触真实 remote。
  4d. **自动 push / 手动 push 补救（`pushTests`，临时 bare remote）**：PUSH-0 临时仓库带 origin（bare）+ upstream、ahead=0；PUSH-1 自动 push 成功：pushed=true、ahead=0、bare HEAD 与 git ls-remote 前进；PUSH-2 临时 remote 改坏路径：本地 commit 保留（HEAD 前进）、响应仍 ok:true + pushed:false + pushError、bare 仍旧、ahead=1；PUSH-3 GET ahead=1 / diff=0 / 数据不丢；PUSH-4 坏远端 POST /api/push → 502 `{ok:false,pushed:false,error}`，HEAD/ahead 不变；PUSH-5 修好 remote → POST /api/push 200 pushed:true、ahead=0、bare HEAD=新 HEAD、HEAD 不变（不产生新 commit）；PUSH-6 GET ahead=0；PUSH-7 bare pre-receive hook 拒绝：本地 commit 仍成功、pushed:false + pushError、ahead=1、远端仍旧；PUSH-8 移除 hook 后 POST /api/push 成功 ahead=0；PUSH-9 手工制造 unpushed 本地提交（local-extra.txt，ahead=1）后再自动 commit → 普通 git push 把此前 unpushed 提交一并推上（bare 含 local-extra.txt、ahead=0）；PUSH-10/11/12 无 remote 仓库：hasUpstream=false / upstream=null / ahead=null，提交本地成功 + pushed:false + pushError，POST /api/push → 409 且 HEAD 不变。
  5. **无头浏览器主流程（Chrome 实跑；mock AI）**：初始 fixture HEAD diff=0、侧栏「与 HEAD 一致」且只列表名；侧栏新文案自动 push；初始 ahead=0 → `#btn-push`「已同步」禁用；48 行 144 同步 / 48 预览 / 48 删除全可用 / 13 列无 accent/sub；glyph 未知/恢复；本地化 145；星级表 8 列；记忆命中；**未命中 DS mock 翻译**（等待态、toast 完成）与**失败保留原英文**；共享类别联动；主编辑后 diff=16（物品 8 / 强化 5 / 星级 2 / 本地化 1）；**DS 生成图标等待态「生成中…」+「deepseek-flash 正在画，约 2–4 分钟」→ img 预览 / diff / 恢复图集 / 再生成**；**提交弹窗按钮「提交所选表并推送」**；只选 items+rarities 提交 → toast「已提交并推送」含短 hash、弹窗关闭、**临时 bare HEAD 与 ls-remote 到新 HEAD**、`#btn-push` 已同步禁用、HEAD 内容验证未选未入库；保存/重载 diff=6；重开重开弹窗只剩 upgrades/localization，默认预览强化表 1 行 · 3 列（另有 2 绑定）；新增 custom_1 通用词条（146 通用 / 305 总）；弹窗新增标记；**故意把临时 remote 改坏路径 → 只选 localization 提交：本地 commit 成功（HEAD 前进、diff=5）、toast/banner「已本地提交 <short>，但 push 失败：…」、ahead=1、`#btn-push` 显示可点「待推送 1」、bare 仍 headAfterA**；修好 remote → 点 `#btn-push` → toast「已推送到远端：<short>」、ahead=0、按钮回「已同步」禁用、bare HEAD=headAfterB、HEAD 未变；最后提交 upgrades → 自动推送（bare=headFinal、toast「已提交并推送」）、diff=0、侧栏一致、高亮清空、提交按钮禁用、说明重置；错误映射/重载。截图：`browser-push-failed.png`、`browser-push-synced.png` 及 v0.2.7 的 browser-*.png。
  5b. **无头浏览器物品右键流程（Chrome 实跑）**：初始 48 删除按钮全可用 / 48 DS 按钮 / ＋新增在 / 强化道具无加行 / 非物品表 # 不弹菜单；focus items[0].name → 右键 # 行号 3 项菜单（视口内）、焦点仍是 name、截图 `browser-row-context-menu.png` →「插入下一行」index=1 **i313 / 3★ / 10205 / glyph=custom_icon_1（唯一占位）/ custom_1-3**、原 i302 顺延、diff=16；**已有 48 行 glyph 不变；下一个占位 custom_icon_2；非图集占位预览 is-unknown + title「占位」 + ::after「待生成图标」、无图集背景，截图 `browser-glyph-placeholder.png`**；新行清空英文 → 点 ↻ → DS mock 翻译 New Item 1；空中文提示先填中文；新行 DS 生成图标成功 → img/dataUrl/diff=17 → 失败标记保留旧 icon；保存 49/307 落盘 catalog 第 2 位 glyph=custom_icon_1 + 第 10 字段 icon → 重载保留 img → 恢复图集 diff17→16 + 保存 9 字段 + 重载 div；按钮删除新增行回 48/304 diff=0 保存重载；右键菜单 Esc/点击外部/滚动/切页关闭、视口右下 clamp；**右键「插入到最后一行」glyph=custom_icon_1 → 再次右键追加 glyph=custom_icon_2、i314、10206、custom_4-6、diff=32** → 重载回 48；删除原 i301 → 47/301/diff16、弹窗仅 1 行 · 10 列 deleted（旧值 + 已删除，6 绑定随表） → 保存重载 → **弹窗提交并自动 push** → HEAD 47/301（config 基线）→ 侧栏一致；右键「删除该行」删除共享类别行 i303 → 46/299、潮流手办 保留、diff14 → 保存重载一致；再删剩余 10 件 3★ → 36 件、校验「3★ 没有任何物品」、保存/提交按钮禁用 → 重载恢复 46 件 / diff 14 / 校验通过；全程无 pageerror / console error / 失败请求（故意 mock 502 已从 console 判定排除）。
- **5c. 无头浏览器回退流程（Chrome 实跑，mock AI）**：初始 baseline diff=0。改物品 name+basePrice / 强化 name+step / 星级 accent+baseWeight / 通用 loc zh+en / 新增物品 1 行 → diff 26（items19 / upgrades3 / rarities2 / loc2）。侧栏右键强化表：`#git-table-context-menu` 文案「↩ 一键回退『强化表』到 HEAD」+「强化表 · 3 项变更（含绑定本地化）」，Esc / 外部点击 / 滚动 / 切页关闭，右下派发 clamp 在视口内；截图 `browser-table-revert-menu.png`；点击回退 → upgrades 与绑定 loc/step 回 baseline（0.05）、items19/rarities2/loc2 保留（总23）、toast「已回退 强化表 的 3 项更改到 HEAD」、侧栏移除强化表、DOM 刷新 baseline。保存 → 磁盘 upgrades baseline / 其他表修改保留 / diff 23 / dirty=false / 可提交。再回退 items → 48件/304loc、新增行与 custom_1..3 移除、i301 baseline、星级 #AA22CC/80 与通用 loc 保留、catalog accent 派生 #AA22CC、toast 19、侧栏剩 rarities,localization；回退 rarities → #6FA8A0/64、派生同步、diff2 仅 loc；回退 localization → 通用 baseline、diff0、侧栏「与 HEAD 一致」、dirty=true（未写盘）；保存 baseline 后再次修改 basePrice→4665 走提交弹窗（items 1行·1列）→「已提交并推送」、HEAD/bare 前进、diff0。单元格：改 i301 basePrice 4665→4677 + nameEn → items3；basePrice 右键 `#cell-revert-menu` 显示「↩ 一键回退该单元格到 HEAD」+ 固定价值 basePrice 旧 4665→当前 4677，截图 `browser-cell-revert.png`；Esc/外部关闭、右下 clamp；点击只回退 basePrice→4665，nameEn 仍 Changed Cell Name（diff2），toast；EN nameEn 右键 `#en-context-menu` 同步项保留 + `#ctx-en-revert` 回退项，点击回 loc.en baseline、UI 同步、diff0、toast；未改 EN 仍显示同步菜单但回退项隐藏；未改非 EN 右键 dispatchEvent 返回 true（不 preventDefault、无菜单）；共享类别 i303/i404 的 category zh/en 单格回退分别同步两行（6→3→0；en baseline Designer Toys）；rarity accent / baseWeight 单格回退（baseWeight 81→64，派生色同步）；通用 loc zh/en 单格回退（2→1→0）；新增物品任意格 glyph 右键 →「↩ 回退此新增行（移除整行）」→ 整行+独占 loc 移除（49→48 / 307→304），i301 basePrice 4677 仍保留（17→1）；再回退 basePrice→0；新增通用词条 custom_1 zh 右键同菜单 → 整条移除（305→304）diff0；全程无 pageerror/console error/失败请求。
- 结果：`tools/config-editor/verify-report.json`（含 `browserEvidence`）；截图在 `tools/config-editor/evidence/`：本轮新增 `browser-table-revert-menu.png`（侧栏「强化表 · 3 项变更（含绑定本地化）」+「↩ 一键回退『强化表』到 HEAD」菜单，items/upgrades/rarities/localization 修改并存）、`browser-cell-revert.png`（i301 basePrice 格右键 cell 回退菜单：固定价值 basePrice 旧 4665→当前 4677 + 回退按钮；同行 nameEn 仍 Changed Cell Name）；刷新已有 12 张（browser-commit-modal / rows、push-failed / synced、glyph-placeholder、row-context-menu、ai-* / rarity / localization / after-save / committed）；`browserEvidence` 共 14 张。旧 v0.2.6 历史截图仍保留在 evidence/ 但不在本轮 `browserEvidence`。有失败退出码 1；无浏览器时浏览器项如实记为跳过。

## 七、文件清单

| 文件 | 说明 |
|---|---|
| `index.html` | 页面：顶栏 / 状态条 / 左侧「本地修改」逻辑表列表 / 5 页签（含星级表） / 校验 / 表格 / 宽两栏提交弹窗 `#commit-modal`（`#commit-left-panel` 左表清单 + `#commit-diff-panel` 右差异网格 `#commit-diff-grid`，`#commit-diff-title/summary/note`）/ 侧栏推送行 `#git-push-row` / 右键菜单：`#en-context-menu`（`#ctx-sync-en` + `#ctx-en-revert`）、`#cell-revert-menu`（`#cell-revert-target` / `#ctx-cell-revert`）、`#git-table-context-menu`（`#git-table-revert-target` / `#ctx-git-table-revert`）、`#row-context-menu` / toast；`#unity-note` 为 Unity 自动刷新说明 |
| `editor.css` | 样式：表格式、逻辑表侧栏、宽 1360px 两栏提交弹窗（左表清单蓝底高亮 / 右侧 DT 差异网格 `.commit-diff-table` / 新值绿底 `.commit-diff-new` / 旧值小字 `.commit-diff-old` / 空列 `.is-empty` — / 表头与首列 sticky / 内部独立滚动）、未提交高亮、glyph 预览 / 自定义图标 / 图标按钮、同步按钮等待态、右键菜单 `.context-menu-label` / 单元格回退 / 表级回退、概率只读单元格、响应式折叠 |
| `editor.js` | 交互：星级表、物品基础概率、任意物品增删/右键插入（新行 glyph 自动唯一占位 `custom_icon_N`）、icon 生成/恢复图集、待生成占位预览、key 绑定渲染、同步按钮/右键（记忆 → deepseek-flash 翻译 → 失败保留）、glyph 预览、逻辑表侧栏、两栏提交弹窗（`Core.diffRows` 左表清单/右按行 DT 网格、点表名切预览、checkbox 选表部分提交并自动 push、失败提示）、`#btn-push` 手动推送重试、**侧栏逻辑表右键一键回退 / 可编辑格右键一键回退 / EN 菜单同步+条件回退**、保存/重载、错误映射/确认 |
| `config-core.js` | 纯逻辑（浏览器+Node 共用）：rarities 校验与派生、概率模型、物品增删（任意）/按位置插入、`nextPlaceholderGlyph` 唯一占位 glyph、icon 校验、key 联动、翻译目标解析、翻译记忆、glyph、payload/序列化、相对 HEAD 按 id 对齐逐格 diff、`groupDiff` 逻辑表分组、`diffRows` DT 按行原生聚合、**`revertTable` / `cellRevertInfo` / `revertCell` 表级/单元格回退到 HEAD（共享 loc 逆合并 / 新增行整行移除）** |
| `serve.py` | 服务器：静态 + `/api/data` `/api/save` `/api/git/status` `/api/commit`(按表部分提交 → 自动 push) `/api/push`(只 push) `/api/ai/translate` `/api/ai/icon` `/api/atlas.png` `/api/glyph-map` `/api/translation-memory` `/api/health` + `--check`；git ahead/upstream/hasUpstream、rarities 校验/默认/派生、icon 校验、换行保持、deepseek-flash（唯一模型）网关/SVG 安全/Chrome 渲染/PIL 量化、mock 模式 |
| `extract-localization.py` | 代码 exact 提取 / key 结构维护：`--missing-only` / `--resync` / `--check`；v0.2.7 起内置只收未被表引用的 145 通用代码词条，表内绑定词归表拥有 |
| `migrate-v2.py` | 旧 zh-key → 稳定 key 迁移 + builtin keys + translation memory |
| `builtin-keys.json` | 145 条通用（未被三表引用）内置 key 清单（编辑器元数据）——旧 304 条清单已收敛；原 `builtin-item-ids.json` 已删除 |
| `translation-memory.json` | 305 条翻译记忆 |
| `evidence/fixtures/ds-icon-sample.png` | AI mock 图标 fixture（384×384 PNG） |
| `evidence/fixtures/base48/Assets/...` | 稳定测试数据 fixture：git `c72aa94` 的 48 件 / 304 本地化新 schema 快照（catalog/game-config/localization）；verify 不依赖真实数据的后续编辑 |
| `打开配表工坊.cmd` | 双击启动（`cd /d "%~dp0"` + `python serve.py --port 0 --open`） |
| `verify.cjs` | 验证脚本（稳定 fixture 基线 + 纯逻辑含 `diffRows` ①–⑥ + 夹具 + HTTP + AI mock/SVG 渲染 + 部分提交矩阵 + 自动 push/手动重试/无 upstream 矩阵 + 临时 bare remote + 无头浏览器主流程（两栏 DT 弹窗 / 切换预览 / 混合行 `—` / push 失败重试）、物品右键流程、回退流程（表级/单元格右键/新增行/EN 菜单/保存/再提交）；全程 mock 不触真实 AI 网关） |
| `verify-report.json` | 最近一次验证结果（生成物） |
| `evidence/` | 浏览器冒烟截图（生成物：含 `browser-commit-modal.png` / `browser-row-context-menu.png` / `browser-ai-translate.png` / `browser-ai-icon.png` / `browser-push-failed.png` / `browser-push-synced.png` / `browser-glyph-placeholder.png` / `browser-commit-modal-rows.png` / `browser-table-revert-menu.png` / `browser-cell-revert.png` 等） |
| `README.md` | 本文件 |

运行时数据：稳定 fixture `evidence/fixtures/base48/Assets/...`（48 件 / 304，无 icon）。当前真实数据（HEAD `220e879`，用户提交「更改游戏名，增加篮球物品」）：50 件 / 310 本地化，品牌 亿万娃娃屋→巨型娃娃屋 / en Giant Dollhouse，新增 i313 篮球（3★ / basePrice 25000 / glyph=basketball / 自定 icon data URL）/ custom_4..6；本轮 v0.2.10 仅只读保护，未改真实数据/C#/ProjectSettings/docs。

## 八、已知边界 / 注意

- **范围（v0.2.10）**：子任务只改 `tools/config-editor/**`；主流程另改运行时 C# / ProjectSettings / docs 并统一提交；验证只用临时 `--root` 仓库与临时 bare remote；未 commit/push 真实仓库，未动真实 61918 服务 pid 45080。当前真实 HEAD=`220e879`（origin 同），50 件 / 310 本地化，真实数据只读未改。
- **表级/单元格右键回退（v0.2.10）**：侧栏 `.git-table-btn` 右键 `#git-table-context-menu` → `Core.revertTable(state, git, table)`；只回退该逻辑表到 HEAD，其他表保留。loc 用等价逆合并：key 的 owning 表集合（base∪current）中存在 table 以外的 owning 表 → 保留当前（共享给其他表）；否则用基线；通用 key 仅当回退 `localization` 时还原。items 恢复 HEAD 行/icon/顺序并清理新增行独占 loc、恢复删除行 loc；upgrades/consumables 恢复对应配置；rarities 恢复 HEAD 4 行并据以派生 accent/sub；localization 仅还原未绑定通用词条。回退不写盘（需用户保存）；回退后若已保存过其他表可能 dirty=true，按现有 dirty 逻辑显示；可保存/再次提交。
- **单元格右键回退（v0.2.10）**：`cellRevertInfo` / `revertCell`。文本字段回退 loc 的单语言 zh/en（共享 key 同步所有引用格）；原生字段回退 state 原值；rarities 单格回退并同步派生；通用 loc 单格。HEAD 无此行的 added 行任意可编辑格右键 → 整行移除（items 用 deleteItem 清理独占绑定 loc；通用 loc 新词条移除整条）；修改行只回退该格，其他格保留。未改/只读派生字段不弹菜单、不 preventDefault。EN 单元格继续用 `#en-context-menu`：同步项保留，未提交时显示 `#ctx-en-revert` 回退项，未改时隐藏。回退仅影响内存 state（相对 HEAD baseline），不直接写盘、不提交。
- **限制/边界（v0.2.10）**：回退目标固定为 HEAD（不是磁盘）；无 Git/baseline 时不可回退并 toast/error；旧 schema 缺 rarities 的基线回退 rarities 得到默认 4 行（仍按现有 baseline 语义）；跨 owning 表共享的 loc key 按上述逆合并保留当前值，因此回退该表后可能仍残留该共享 loc 带来的 diff（remainingCount>0 时 toast 说明）；items id 被改时 `cellRevertInfo` 用不可编辑的 nameKey 兜底识别旧行（回退 id 不删行）。
- **提交弹窗 DT 网格（v0.2.9）**：`Core.diffRows` 仅按 `it.table === 分组 id` 的原生 diff 聚合；items/upgrades/consumables 每行按当前 index（新增/修改）或 rowLabel（删除）合并；rarities 每行按 rarity 行；localization 通用词条按 key。列并集按 `DIFF_FIELDS` 原生顺序（localization zh,en），某行未改列在 UI 显示 `—`。绑定本地化 zh/en 不进入 cells/columns，只计入 `boundCount = group.count - nativeCount`，header 写「另有 N 个绑定本地化格随表提交（不在网格重复显示）」；左栏行/列数和顶部「本地修改 N」（仍为 diff.count 含绑定）解释清楚。点左表名只换右网格（不重建 checkbox / 不改提交说明/已选状态）；表 checkbox 默认全选，部分提交/自动 push 语义与接口不变。旧 `.commit-change` / `.commit-changes` 逐格 DOM 已移除。
- **自动 push（v0.2.8）**：本地 `--only` commit 成功后普通 `git push` 当前分支到 upstream（不 force、不自动 pull/rebase、60s 超时）；成功 `commit.pushed:true`、toast「已提交并推送：<short> · message」。push 失败（无 origin/无 upstream/网络/被拒）**仍 HTTP 200 ok:true**，commit.hash 正常，带 `commit.pushed:false` + `commit.pushError`；UI banner/toast「已本地提交 <short>，但 push 失败：…」，本地提交保留、数据不丢；`git.ahead` >0。补救：`POST /api/push`（不 commit，只 push；成功 `{ok:true,pushed:true,head,short,branch,upstream,ahead:0,git}`；无 Git/无 upstream 409、被拒/网络 502 `{ok:false,pushed:false,error}`，HEAD 不变）与侧栏 `#btn-push`：有 upstream 时显示、ahead>0 可点显示「待推送 N」、ahead=0「已同步」禁用。多次提交自动 push 把此前 unpushed 提交一起推上是正常行为。验证的临时 repo 均 attach `*-bare.git` 临时 remote + upstream，绝不对真实 origin 执行 push。
- **AI 唯一模型**：`deepseek-flash`（硬编码，无回退、不调用 gpt-image-2 / gemini / doubao / seedream / kimi 等其它模型；verify 全程 `CONFIG_EDITOR_AI_MOCK=1` 不触网）。真实调用：主流程实测 translate 1.1–1.3s（新物品 1 → New Item 1）；icon 114.6s 成功返回 384 PNG（31,470B）。本轮按用户「只考虑生成质量」要求：icon `max_tokens:96000`、`reasoning_effort:high`、temperature 0.4；translate `max_tokens:32000`。若 `finish_reason=length` / 模型未返回完整 SVG / 渲染失败 → 502 明确错误请重试，不切换模型。
- **AI key 与网关**：服务端只读 `DEEPSEEK_API_KEY`（环境变量优先，否则 `~/.dsh/.credentials.yaml` 的 `DEEPSEEK_API_KEY`；绝不打印/写日志/写进仓库）与可选 `DS_GATEWAY_URL`（默认 `https://ai.leihuo.netease.com/v1`）。提示词/key 不回显给前端（可回 model 名）。渲染使用本机无头 Chrome/Edge（CHROME_PATH / EDGE / 默认路径；与 verify 同口径）→ PIL 量化（不用 PyMuPDF）；需本机 Pillow。总超时 ≥600s，临时文件 finally 清理；SVG 先过安全检查，拒绝 `<script>` / `<foreignObject>` / `<image>` / `on*=` / `javascript:` / 外链 href / 非 `#` 的 `url(...)` / DOCTYPE；viewBox 归一 0 0 512 512。
- **AI mock**：`CONFIG_EDITOR_AI_MOCK=1` 下 `/api/ai/translate` 确定性占位（新物品 N→New Item N；新类别 N→New Category N；新物品 N 的占位描述。→Placeholder description for New Item N.；开始游戏→Start Game；其它 `[EN] <text>`），`/api/ai/icon` 返回 `evidence/fixtures/ds-icon-sample.png`（44,263B 384 PNG）的 dataUrl；请求文本/字段含 `__AI_FAIL__` 或 `CONFIG_EDITOR_AI_MOCK_FAIL=1` 时返回 502 模拟失败。mock 不做任何网关请求、不读 key。
- **翻译**：`↻` / 右键先精确查 `translation-memory.json`，命中同旧行为（toast 说明翻译记忆）；未命中调用 `/api/ai/translate`（服务端内存缓存同 text，不落盘、不改 `translation-memory.json`）；空中文提示先填中文；等待中按钮 disabled 显示「翻译中…」；失败 toast「deepseek-flash 翻译失败：…（未修改，可手动填写）」并保留原英文。真实翻译质量由主流程另测。
- **fixture 与真实数据现状**：verify 使用稳定 `evidence/fixtures/base48/`（48 件 / 304，159 表内 + 145 通用，无 icon）不依赖真实数据后续修改。当前真实数据（HEAD 220e879）：50 件 / 310 本地化，品牌改为 巨型娃娃屋 / en Giant Dollhouse，新增 i313 篮球 3★ basePrice 25000 glyph=basketball + 自定 icon 与 custom_4..6（用户经网页保存并提交）；`builtin-keys.json` 145 通用；`translation-memory.json` 305；v0.2.10 未写改真实三份 JSON/HEAD。
- **glyph 唯一占位（v0.2.8）**：`glyph` 是图集键 / 唯一占位名，**不是文件名**；`icon` 是内嵌 `catalog.json` 的 PNG data URL，**无单独文件**。新增行（＋新增 / 右键插入下一行 / 插入到最后一行）`nextPlaceholderGlyph` 取最小未用 N → `custom_icon_1`、`custom_icon_2`…，避开所有现有物品 glyph（含 fixture cassette / 真实 fan）与 48 图集键；已有行 glyph 不改。非图集 glyph → 预览 `is-unknown` 显示「待生成图标」占位（CSS ::after，title 说明占位；不是坏图），仍可编辑；校验只要求 glyph 非空，**不限制 48 图集键**；「DS 生成图标」写 icon（与 glyph 名无关）。
- **Unity 自动刷新（v0.2.8 提示）**：工程 JSON 写入后 Unity Editor 自动导入；Play 中热重载配表 / 图标 / 文案（无需重启 Play；首次安装热重载脚本需 Unity 编译一次；独立 exe 仍需重新打包）。左侧 `#unity-note` 与 README 已更新，不再有旧「停止 Play / Ctrl+R / 不会热更新」文案；C# 由主流程实现，本工具不改。
- **旧 schema 兼容**：缺 rarities 的旧基线 diff 仍按「新增 4 行 × 5 字段 = 20 格」；旧 schema（缺稳定 key 或 rarities）不支持按表部分提交（409，请先完整提交一次）；不传 `tables` 的旧式整库 `/api/commit` 仍走兼容流程。`hydrateRaw` / 服务端加载缺 rarities 的 config 用默认 4 行。
- **部分提交（按逻辑表）**：`tables` ∈ items / upgrades / consumables / rarities / localization；缺省=全部。服务端先校验并写盘整个 workspace（未选修改保留本地）；再以 HEAD 基线 + 当前工作区构造最终三文件：最终 items/upgrades/consumables/rarities 按是否选表取当前或基线；最终 catalog accent/sub 一律由最终 rarities 派生（icon 随最终 items）；最终 localization：bound key 归属（当前或基线引用）任一 owning 表被选 → 用当前条目（当前无则删），否则基线条目；未绑定通用词条 → 选 localization 用当前（含新增删除），否则基线；顺序 = 基线条目基线顺序 + 当前新增条目当前顺序。最终 payload 走现有 `prepare_save` 校验/序列化；与 HEAD 字节比较无实际差异 → 409 不提交。随后备份当前三文件 → 临时写最终三文件 → `git commit --only -m msg -- <三路径>`（不经 `git add` 带入未选内容）→ finally 恢复完整当前三文件。成功 commit 只含所选表实际变化文件（`commit.files` 子集）；未选表继续为未提交工作区修改；无关 staged / untracked 原样保留；本地提交成功后 v0.2.8 起自动 push 到 upstream（失败保留本地 commit，见顶部说明）。若组合后校验失败（如只选 items 与基线通用词条中文重复）→ 400 不提交。若 git commit 被 hook 拒绝/失败 → 500，磁盘恢复完整当前工作区（含未选修改），可修正后重试。注意：已提前 staged 的三份数据文件可能被 `--only` 提交/恢复流程改写其 index 状态（不属“无关 staged”，不保证保留其暂存态；提交以工作区为准）。
- **物品增删 / 右键**：任意物品可删（原 48 件与新增同等；`builtin-item-ids.json` 已删除）。删除清理仅由该行引用的绑定本地化条目（名称/类别/描述；共享 key 如 潮流手办 只要还有引用就保留；通用内置 key 永远保留）；删到某星级 0 件 → 校验「X★ 没有任何物品」不可保存，直到加回或改星。物品 `#` 行号右键菜单（仅物品表）：删除该行 / 插入下一行（正下方新行：新 id、3★、basePrice=当前 3★ 最高+1、glyph=唯一占位 `custom_icon_N`、3 条绑入 custom_N 本地化）/ 插入到最后一行（再追加 glyph 递增）；Esc / 点击外部 / 滚动（表格或窗口）/ 切页关闭；右键在 mousedown 阻止默认行为、不抢当前输入焦点；位置限制在视口内；其它表 `#` 不支持。原「＋ 新增物品」保留（等价追加）。若当前 3★ 最高+1 越过 4★ 下限会立即报价格带重叠；上限 200 条。
- **diff 对齐**：v0.2.7 起 `computeDiff` 对物品/强化/道具按稳定 id 对齐（不再按行索引），中间插入/删除行不会把后续行误报为变更；仅变更字段标 `is-uncommitted`。`groupDiff` 逻辑表分组：绑定 loc 变更按当前 owning 引用（删除时按基线 zh）归 owning 表；未绑定通用词条归本地化文本；各逻辑表 count 之和 == diff.count（顶部「本地修改 N」口径）。逐格 old→new 只在提交弹窗显示（v0.2.9 起为左表清单 + 右按行 DT 网格：`diffRows` 行聚合原生列，长文本截断（>120 字符加 …）+ title 全量；icon 只显示 PNG 摘要（title 同摘要，不再放整段 dataUrl）；新增/修改/删除用 `.commit-diff-kind` 行首徽标，修改/删除格分别保留旧值，缺列 `—`）。
- **icon 字段**：第 10 字段，仅非空时写入 catalog；`prepare_save` / 前端校验 `data:image/png;base64,` 前缀、合法 base64、PNG 签名、解码后 ≤512KB；空串可省略。`GET /api/data` 的 items[].icon 无 icon 为空串；重载保留；「恢复图集」清空 icon 回 glyph 图集。有 icon 时改 glyph 文本不替换自定义预览（glyph 仅回退/元数据）。`MAX_BODY` 提升到 64MB。
- **星级表** 仍固定 4 行 3–6 各一行（行不可增删）；accent/sub 既是图集缺图备用色，也是 DS 图标配色；改星级 accent 只改变 catalog 同星派生色与图标配色，不重复计入物品表 diff。基础概率显示仍为幸运=0、普通形态、未触发保底的基础值；实际还受幸运/形态/保底影响。
- **本地化内置 145 通用**：`extract-localization.py --check / --missing-only` 以「未被表引用的代码词条」为内置；当前真实数据 145（包含 开始游戏 / 设置 等）；159 表内绑定词由表拥有、可随行删除/重建。`migrate-v2.py` 未改（旧一次性迁移）；若重跑迁移，之后再跑 extract 可收敛内置键。表内绑定词直接删除只报「未绑定本地化词条」，本地化页仍只显示 145 通用、全量 304 底层记录。
- **验证环境**：无头 Chrome/Edge + puppeteer（自动查全局 npm 的 mermaid-cli 内 puppeteer；可用 PUPPETEER_MODULE / CHROME_PATH / EDGE 指定）；无环境时如实跳过。验证临时目录 `%TEMP%/catch-doll-config-editor-verify-*`（含各 `*-bare.git` 临时 remote）正常结束自动清理（`--keep-temp` 保留）。真实仓库 HEAD 与数据哈希前后校验不变；未提交/未 push 真实仓库。
- **未修改**：Unity C# / ProjectSettings / catalog-editor / docs / 真实数据 JSON；运行时读取 `CatalogRecord.icon` / `CollectibleDef.icon` / `CollectibleIconFactory` 等由主流程负责。

## 九、常见问题：升级后仍显示旧行为 / 旧 `serve.py` 未重启

**现象**：页面是新版，但点「DS 生成图标」/「↻ 翻译」提示 404，提交弹窗按表提交报错/不按表，没有自动 push / 没有 `#btn-push`，或 `/api/data` 的 git 没有 ahead/upstream、仍有 `meta.builtinItemIds`、`/api/health` 有 `builtinItemCount`。

**原因**：`serve.py` 是常驻进程：浏览器每次从磁盘加载 HTML/JS/CSS 是新版，但旧进程仍跑旧 API。旧 `serve.py` 没有 `/api/ai/*`、不支持 `/api/commit {tables}` 与自动 push、没有 `POST /api/push` 与 ahead/upstream，仍认 304 条内置键 / 48 条内置物品保护。

**处理**：在没人使用编辑器时关掉旧 `serve.py` 控制台窗口（或任务管理器结束旧的 `python serve.py` 进程，别误杀别的 Python 服务），重新双击 `打开配表工坊.cmd` 或 `python tools/config-editor/serve.py --port <原端口>`；浏览器 **Ctrl+F5 硬刷新** / 新标签页。**不要**在旧服务仍在运行时用新页面保存。主流程已重启真实 61918 服务（0.2.9 现 pid 45080）并刷新复核页面。

**修复后自检**：顶部校验通过；`GET /api/health` 含 `aiModel:'deepseek-flash'`、`builtinCount:145`（无 `builtinItemCount`）；`GET /api/data` 的 git 含 `ahead/upstream/hasUpstream`、无 `meta.builtinItemIds`、items[].icon 存在（无 icon 为空串）；左侧「本地修改」只显示逻辑表名 + 数字；有 upstream 时显示 `#btn-push`；弹窗按钮为「提交所选表并推送」；`POST /api/ai/translate` 可用；真实服务 `aiMock:false`。
