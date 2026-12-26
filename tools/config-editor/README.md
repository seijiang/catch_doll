# 巨型娃娃屋 · 配表工坊（tools/config-editor）v0.2.12

把**物品表、类别表、强化表、道具表、星级表、本地化文本**做成表格式本地网页：浏览器里直接改中英文与数值，实时校验，**保存回工程**（原子写入三份运行时 JSON），并用左侧「本地修改」栏对比 Git HEAD、在「提交到 Git」弹窗里**按逻辑表部分提交**；提交成功后**自动 push 当前分支到 origin**（不 force；失败保留本地 commit 并可在侧栏「推送到远端」重试）。页面零 CDN / 零第三方库；`serve.py` 仅用 Python 3 标准库；AI 只使用 **deepseek-flash** 一个模型。

> **v0.2.12 · 类别独立成「类别表」 + 物品表类别下拉（categoryId） + 类别表部分提交/回退/浏览器覆盖**
> - **新数据契约（三份文件不变）**：`game-config.json` 顶层新增 `categories`（顺序 `categories, rarities, upgrades, consumables`），每条 `{id, zh, en}`，共 50 条 `cat_001..cat_050`；`id` 稳定只读、`zh` 非空唯一、`en` 非空；类别至少 1 条。`catalog.json` 仍只写 `category` = 类别表对应 `zh`（**不写 categoryId / categoryKey / categoryEn**，仍无 icon 9 字段 / 有 icon 第 10 字段）。`localization.json` 删除全部类别词条（含 key=custom_2/custom_5/custom_8），只保留名称/描述绑定 + 通用 145；不再有 categoryKey / categoryEn / 类别绑定输入。`state.items[].categoryId` 引用 `state.categories`（可派生中文显示）；新增/插入物品只在默认第一类别 `cat_001`，仅创建名称/描述 2 条 `custom_N` 绑定 loc（不创建类别词条）。新 schema fixture：`evidence/fixtures/base48-categories/`（base48 同迁移：48 件 / 50 类别 / 257 本地化 = 名称+描述绑定 112 + 通用 145；3 个未使用类别 cat_013/cat_025/cat_050）；旧 `base48/` 仅留作历史快照。
> - **新页签「类别表」**（顺序：物品表 / **类别表** / 强化表 / 道具表 / 星级表 / 本地化文本）：列 `# | id（只读）| 中文名 zh | English name en | 使用件数（只读）| 操作（删除）`；hint/footnote 说明类别本地化唯一入口、zh 唯一、物品表直接选它、删除仅未使用。`#btn-add-category`「＋ 新增类别」自动取最小未用 `cat_NNN`（已有 50 → `cat_051`），默认 zh `新类别 N` / en `New Category N` 唯一；类别 zh/en 直接行内编辑（`Core.setCategoryZh/En`）；使用件数按 items.categoryId 实时统计，使用中删除按钮禁用且 title「仍被 N 件物品使用，不能删除」（调用 `Core.deleteCategory` 也拦截并 toast）；未使用可删；未提交高亮/校验/保存/重载/diff 接入。类别表不写入 localization。
> - **物品表**：移除「类别中文」「English category」两个绑定输入列，改一个 `select[data-table="items"][data-field="categoryId"]` 类别下拉（选项来自类别表顺序，value=categoryId，文本 `中文 · English`，当前类别回显）；选即改 `item.categoryId`，不编辑 loc、不产生类别词条；换类别只产生 `items.categoryId` diff（1 项，UI/right-click/DT 网格显示旧类别 zh → 新类别 zh，不显示内部 id；title 同 zh）。仅改类别表 zh 时只归 categories 1 项，**不**在 items 重复逐物品 diff（catalog category 文本/所有引用物品派生显示同步）。共享类别 i303/i404 共用 cat_003（潮流手办）自然复用同一 id，不再有重复中文报错。名称/描述 zh/en 绑定 loc 保留；新增物品只生成 name+desc 两条 custom loc（新增 1 行 diff 13 = 9 原生 + 4 绑定；旧测试计数相应更新）。物品校验 categoryId 必须存在（缺失/不存在 → items[i].categoryId 错误）；不再要求类别 loc。
> - **diff/分组/提交弹窗**：`LOGICAL_TABLES` 增加 `categories`（物品表后、类别表；`groupDiff`/`diffRows`/侧栏/commit 左栏 / DT 网格全支持）；`DIFF_FIELDS.categories = zh,en`；`items` 字段换为 `categoryId`（label 类别）；旧 category/categoryEn 删除。computeDiff 逐表按 id 对齐；类别新增/删除按行；类别 zh 只归 categories；items 换类别 → `items.categoryId` old/new 为类别 id（UI 转 zh）。本地化文本组仅通用 145（类别已退出 loc）；`locStats` = 257 total / 112 bound / 145 generic（新 fixture）。`buildPayload` config 顶 categories 字段；items 带 categoryId + 派生 category，无 categoryKey/categoryEn；`serializeConfig` 写 categories 在前，`serializeCatalog` 只写 category。
> - **Server `prepare_save` / `GET /api/data`**：`GET` 返回 `config.categories`、items `categoryId`/派生 `category`；校验 categories ≥1、id 非空唯一、zh 非空唯一、en 非空、每个 item.categoryId 存在（原始磁盘形状 payload 只给 category zh 时兼容按 zh 解析 categoryId）；config 写 categories 在前，catalog category=最终 categories 按 categoryId 的 zh；localization 无类别词条。`--check` 迁移后真实工作区通过（51 物品 / 50 类别 / 263 本地化 / 星级4 / 强化6 / 道具2）。`extract-localization.py` 不再把 items.category 当表内文本；`--check` 通用内置仍 145、表内 112（新 fixture 257 = 112+145）。
> - **部分提交 `build_partial_commit_plan`（categories）**：`final_categories = 选 categories ? 当前 : 基线`；`final_items = 选 items ? 当前 : 基线`（按 categoryId）；最终 catalog 每行 category 文本 = 最终 categories 按 item.categoryId 的 zh 派生（只选 categories 改 zh/新增类别时 catalog 同步更新并入库；只选 items 换类别时用基线 categories zh）。最终组合若 item.categoryId 不存在 / 类别 zh 重复 → prepare_save 400 不提交（若带 workspace，完整当前工作区按既有语义先保存保留，HEAD 不变）。未选表修改仍保留工作区；自动 push / 失败重试照旧。
> - **回退 v0.2.12**：`revertTable('categories')` 恢复基线 categories（其他表保留）；若当前 item.categoryId 引用被回退掉的新增类别 → 不崩溃，校验报 items.categoryId 无效，UI banner/toast 提示「校验未通过…请先修正引用/改物品类别」。类别表 zh/en 单格 `revertCell`；物品表 categoryId 下拉单格回退到基线 categoryId（菜单显示旧/新类别 zh）；新增类别任意格回退 = 未使用移除整行；被引用时 `revertCell` 返回 `{ok:false, reason:'category-in-use', error:'仍被 N 件物品使用，不能删除…'}`，UI toast/错误条提示，不删；旧 categoryKey revert 逻辑已清理。`revertTable('items')` 同时回退 categoryId 与派生 category，categories 修改保留。
> - **测试**：新 fixture `base48-categories` 全套（baseline/纯逻辑/HTTP/partial commit/三套 Chrome）：类别表 50 显示、下拉选择、新增 cat_051、使用件数、未使用可删、使用中拦截、重复 zh 校验定位、改 zh/en 派生、保存/读回、类别表 diff/逐格/整表回退、分类被引用回退拦截、新增类别引用后表级回退校验失败提示；新增 P-F1..F19 类别表部分提交（只选 categories→catalog 类别文本派生；只选 items 换类别→用基线类别 zh；缺类别 400 不提交）；新截图 `browser-category-table.png`、`browser-category-dropdown.png`，并刷新 commit modal 等既有截图。最终 verify 读数与截图数见第六节。

> **v0.2.10（历史）· 侧栏表级右键一键回退 + 可编辑单元格右键一键回退**
> - **侧栏逻辑表右键 `#git-table-context-menu`**：在左侧「本地修改」只针对有 diff 的 `.git-table-btn` 右键 → `↩ 一键回退「表名」到 HEAD` + `表名 · N 项变更（含绑定本地化）` 提示。点击后调用 `Core.revertTable(state, git, table)`：**只回退该逻辑表全部未提交改动到 HEAD 基线**；其他表、通用 loc 等保留。items 恢复 HEAD catalog.items（icon/顺序/行数；移除新增、恢复被删）并清理/恢复 items 所有的绑定 loc；upgrades/consumables 同理；rarities 恢复 HEAD 四行（含 baseWeight / exponent / accent / sub；accent/sub 派生用回退后的星级）；localization 只还原未绑定通用词条（改的还原、新增移除、删除恢复），不动 owning 表绑定词。`bound` loc 归属按等价逆合并：key 的 owning 表集合（base ∪ current）若含 `table` 之外的 owning 表则保留当前值，否则用基线；通用 key 仅在回退 localization 时还原。回退后 `recompute()` + 当前页重渲染 + 侧栏/校验/高亮/dirty 更新；该表 diff=0 则从侧栏消失，全零显示「与 HEAD 一致」；toast `已回退 强化表 的 N 项更改到 HEAD`。无 Git/无 baseline 不给回退（toast/错误提示）；无需确认。菜单点外部 / Esc / 滚动 / 切页关闭、clamp 在视口内。
> - **可编辑单元格右键一键回退**：任何有未提交 diff 的可编辑 Input/Textarea（items id/rarity/name/nameEn/category/categoryEn/basePrice/desc/descEn/glyph；upgrades / consumables 可编辑字段；rarities accent/sub/baseWeight/priceWeightExponent；通用 localization zh/en）右键 → `#cell-revert-menu` `↩ 一键回退该单元格到 HEAD` + 当前 `rowLabel · 字段 · 旧：… → 当前：…`（长值截断）。只回退该格规范源：绑定的 name/category/desc 及 *En 实际改对应 loc key 的单个 zh/en 字段（共享 key 同步所有引用格）；basePrice/rarity/glyph/id/tag/数值等改原生字段；rarities 改对应行字段（accent/sub 大写归一比较，catalog 派生同步）；通用 loc 改该 entry 的该字段。**不改同行其他格**。未改格 / 只读派生格（基础概率、概率、件数、#、固定只读 id 等）不弹回退、不 preventDefault、不劫持原生右键。**新增行**（HEAD 无此行）任意可编辑格 → 菜单文字 `↩ 回退此新增行（移除整行）`，点击整行移除：items 走 `deleteItem` 清理独占绑定 loc；通用 loc 新增词条移除整条；其他 added 场景同理。**EN 单元格**继续使用现有 `#en-context-menu`：`↻ 按中文同步英文（记忆 / deepseek-flash）` 保留，未提交时显示追加项 `#ctx-en-revert`「↩ 一键回退该单元格到 HEAD」/「↩ 回退此新增行（移除整行）」；未改时回退项隐藏（同步仍可用）。菜单点外部/Esc/滚动/切页关闭、clamp 视口；右键输入框不改变其焦点；改值后按最新 state/diff 实时判断。回退后 `recompute()` + `renderCurrentTab(true)` + toast（`已回退「English name」到 HEAD` / `已回退新增行（移除整行）：i313 · 新物品 1`）。回退目标是 HEAD（不是磁盘）：若之前保存但未提交（diff 仍存在）也可回退；回退后可能 dirty，按现有「与磁盘一致 / 有未保存修改」逻辑显示，可再保存。
> - **纯函数（`config-core.js`）**：`revertTable(state, git, table)`（原地改 state，返回 `{ok,changed,table,label,revertedCount,remainingCount}`；无 Git/未知表 `ok:false`）；`cellRevertInfo(state, git, table, index, field)`（`{ok,changed,addedRow,fieldLabel,rowLabel,oldValue,newValue,key?}`，只读/未改/新增行可判定）；`revertCell(state, git, table, index, field)`（原地回退，返回 `{ok,changed,addedRow,removedRow,table,index,field,fieldLabel,rowLabel}`）。保存/提交/自动 push 语义未变；回退后保存写入该表 baseline、其他表保持；可再次提交。
> - **测试**：core 覆盖表级 items/upgrades/consumables/rarities/localization 回退矩阵、共享 loc、删除行/新增行、保留其他表、旧 schema 默认 4★、无 Git/baseline 拒绝；cell 覆盖 basePrice/nameEn 独立、共享类别 zh/en 单语言同步、rarity accent/baseWeight 单格、通用 loc zh/en 单格、新增物品任意格整行移除+清理 loc、新增通用词条移除整条、未改/只读不弹、改 id 行列。Chrome 新增独立 `browserRevertFlow`：侧栏右键强化/物品/星级/本地化逐表回退 + 保存 + 再提交回归 + 新增/混合单元格右键、EN 菜单同步/回退共存、菜单 Esc/外部/滚动/切页/clamp；新截图 `browser-table-revert-menu.png`、`browser-cell-revert.png`。

> **v0.2.9（历史）· 提交弹窗改为 DT 风格「左表清单 + 右按行差异网格」**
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
  "categories": [ { "id": "cat_001", "zh": "怀旧潮玩", "en": "Retro Toys" }, "…共 50 条 cat_001..cat_050…" ],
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

- **顶层顺序固定 `categories, rarities, upgrades, consumables`（v0.2.12）**。`categories` 至少 1 条，每条 `{id, zh, en}`：`id` 非空唯一且只读（既有 cat_001..cat_050），`zh` 非空且唯一（类别显示名），`en` 非空——类别本地化的唯一入口；`catalog.json` 的 `category` 文本按物品 `categoryId` 从本表 zh 派生。旧 schema（无 categories）不再是本版 verify 主 fixture。`rarities` 恰好 4 行，字段顺序固定 `rarity, accent, sub, baseWeight, priceWeightExponent`，`rarity` 必须为 3、4、5、6 且各一行。
- `accent` / `sub`：`#RRGGBB` 颜色（小写输入可接受，payload/保存归一化大写）。它们是物品图标的主色 / 深色（图集缺图备用 + 「DS 生成图标」时传给 deepseek-flash 的星级配色）。它们是**单源数据**：只在星级表编辑，物品表与 catalog 里的 accent/sub 都是按 `item.rarity` 派生的只读值。修改某星 accent → payload / 保存时该星全部物品的 catalog accent 同步；异星不变。加载时**忽略**磁盘 catalog 中与星级表不一致的 accent/sub（不报错，仍按星级表派生）。`catalog.json` 的 9 字段顺序不变（仍含 accent/sub，只是值派生）。
- `baseWeight`：大于 0 的有限数；`priceWeightExponent`：0–2 的有限数（含边界）。数字字段接受 JSON 数字或十进制数字字符串。
- `upgrades` 恰好 6 行、id 固定 `clawSize, valueMult, clawGrip, luck, clawSpeed, critSell`（不可新增 / 删除；运行时按固定 id / 效果实现）；每行 8 字段 `id,name,tag,desc,maxLevel,baseCost,costScale,step`。`maxLevel` 1–99 整数、`baseCost` 正整数、`costScale` 1–3、`step > 0 且 ≤ 1`。
- `consumables` 恰好 2 行、id 固定 `fever_charm, gold_bless`（不可新增 / 删除）；每行 5 字段 `id,name,tag,desc,baseCost`；`baseCost` 正整数。
- 用户当前数据保留：`fever_charm.name = "狂热幸运券 "`（末尾空格，对应 localization key=`狂热幸运券 `、en=`Fever Ticket`）；**不要改回旧名**。
- **categories（v0.2.12）**：50 条 `cat_001..cat_050`（zh 唯一，en 非空）；新建类别自动取最小未用 cat_NNN；`zh` 被所有引用物品的 `catalog.category` 派生同步。无 categories 的旧 schema 不保证加载。缺失 `rarities` 但 categories 存在的状态仍按默认 4 行（历史兼容）。

### 2. `Assets/Resources/Catalog/catalog.json`（默认 9 字段 + 可选第 10 字段 icon）

```json
{ "items": [ { "id": "i301", "rarity": 3, "name": "复古游戏卡带", "category": "怀旧潮玩",
  "basePrice": 4660, "desc": "…", "glyph": "cassette", "accent": "#6FA8A0", "sub": "#3F6F68" } ] }
```

- 字段顺序固定 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`（**有自定义图标时再追加 `icon`**）；**不含 categoryId / categoryKey / English**。`name/desc` 写盘时取绑定 localization 的 `zh`；**`category` = 按物品 `categoryId` 从 `game-config.categories` 取对应 `zh`**（不在 catalog 写 categoryId）；`accent/sub` 按 `item.rarity` 取星级表派生（大写）。新 schema fixture `evidence/fixtures/base48-categories/`：48 件 / 50 类别 / 257 loc / 无 icon。真实工作区（迁移未提交）HEAD `8f45b11`（旧 schema 51 件 / 313 loc）→ 新 schema 51 件 / 50 类别 / 263 loc，`catalog.json` 不变（仍 51 件）。
- **可选 `icon`**：`data:image/png;base64,...`，解码后必须是合法 PNG（签名校验）、≤512KB、384×384（服务端只强制前缀/PNG 签名/大小；UI 由 deepseek-flash 生成 384 PNG）。空串等价于无 icon（保存时省略该字段）。`prepare_save` 与前端 `validateIconDataUrl` 校验；非法 icon 报 `items[i].icon` 错误并 400 不写盘。
- 物品 **1–200 条**；新 fixture 48 件；迁移后真实工作区 51 件。每星至少 1 件、`id` 唯一非空、`rarity` 3–6 整数、`categoryId` 必须存在于类别表、`basePrice` 正整数、相邻星级价格带不重叠、`glyph` 非空、名称/描述绑定 key 有效、中英文非空。**glyph 只校验非空，不再限定 48 个图集键**（`fan`、`custom_icon_N` 等非图集名合法）。
- **任意物品可删（v0.2.7 取消内置保护）**：原 48 件与新增物品同等可删；`builtin-item-ids.json` 文件 / `meta.builtinItemIds` / `--builtin-item-ids` 均已移除。删除后若某星级 0 件报「X★ 没有任何物品」且不可保存，直到加回或改星。
- 新增物品默认：`rarity=3`；唯一 id i313…；`basePrice` = 当前 3★ 最高 +1（fixture 10205）；`glyph=custom_icon_1` 唯一占位；中文 `新物品 N` / en `New Item N`；描述占位 `新物品 N 的占位描述。` / `Placeholder description for New Item N.`；**`categoryId` 默认第一类别 cat_001（怀旧潮玩）**，可在物品表下拉改；**只追加 2 条绑定自定义 loc（名称 custom_N / 描述 custom_N+1）**，不创建类别词条；新增 1 行总 diff 13 = 9 原生 + 4 绑定 loc。
- **glyph vs icon 说明（v0.2.8）**：**没有图标文件名**。`glyph` 是 8×6 图集 `Treasures.png` 的图集键，或新行的唯一占位名（如 `custom_icon_1`）；它不是生成图标的文件名，也不是保存文件名。`icon` 是内嵌在 `catalog.json` 的 PNG `data:image/png;base64,...`（无单独文件）。非图集 glyph 的预览显示「待生成图标」占位（`is-unknown`，不显示坏图）；仍可编辑。创建新行（＋新增 / 插入下一行 / 插入到最后一行）都自动分配唯一占位 glyph 并递增；点「DS 生成图标」成功写入 `icon`（与 glyph 名无关），预览改为自定义 `<img>`。
- 删除任意物品时只清理**它独占的绑定名称/描述 loc（2 条）**；共享 key/通用内置 key 保留。**类别不在 localization**：删除 i301 → 48→47 / loc 257→255；类别表 cat_001 仍保留（使用件数变 0，可手动删类别）；删除 i303（共享类别行）只少独占名称+描述 2 条（255→253），类别 cat_003 潮流手办保留并仍被 i402 引用。
- **`#` 行号右键菜单（仅物品表）**：`删除该行`（任意行，等价删除 + 独占 loc 清理）/ `插入下一行`（该行正下方插入：新 id、3★、basePrice=当前 3★ 最高+1、glyph=唯一占位名 `custom_icon_N`、3 条绑定 custom loc，同新增规则）/ `插入到最后一行`（等价追加；再次追加 glyph 递增 `custom_icon_2`…）。菜单按鼠标位置显示并限制在视口内；Esc / 点击外部 / 滚动 / 切页关闭；右键不改变当前输入焦点；其它表 `#` 不支持。原「＋ 新增物品」按钮保留。
- 价格带校验示例：3★ 最高 10205 与 4★ 最低 25250 不重叠；把 3★ 物品改到 25250 以上 → 校验错误「价格带重叠」，不会保存。3★ 物品数量变化只改变件数与同星价格权重（最高价亦随物品集合变化）。

### 3. `Assets/Resources/Config/localization.json`（结构不变）

```json
{ "entries": [ { "key": "亿万娃娃屋", "zh": "亿万娃娃屋", "en": "Billion-Dollar Dollhouse" } ] }
```

- 每条恰好 `key / zh / en` 三个字符串字段；`key` 稳定、永不因改中文而变；`zh` 与 `en` 都可编辑。`key` 唯一非空；`zh` 非空且**全局唯一**（精确字符串，不 trim）；`en` 非空。`builtin-keys.json` 收敛为 **145 条通用（未被表引用）key**（含 开始游戏 / 设置 等），它们不可删除（可改 zh/en）；**159 条表内绑定词由 owning 表拥有**，不再属于内置 key，可随行删除/重建（如删除 i301 时 `复古游戏卡带` 可被删）。
- 新 schema fixture **257 条**；真实工作区迁移后 **263 条**（旧 HEAD 313 − 类别词条 50，含删 key=custom_2/custom_5/custom_8）。类别词条不再进 loc（无 categoryKey/categoryEn）；新增自定义行自动 `custom_N`。
- **单一编辑入口**：物品 / 强化 / 道具表的名称/描述绑定 `nameKey/descKey`（物品不再有 categoryKey），绑定词条不在本地化页渲染；类别 zh/en 只在类别表维护，已从 localization 迁出。新 fixture **257 总 / 112 名称+描述绑定隐藏 / 145 通用可见**（真实工作区 263 / 118 / 145）。新增一件物品只加 2 条绑定词 → **259 总 / 114 绑定 / 145 通用**；删除回 257 / 112 / 145。
- 改表格中文/English（仅名称/描述）→ 更新该 key 的 localization zh/en；改通用文案直接写 loc；类别 zh/en 只在类别表改，改类别 zh 会同步所有引用物品的派生 category 显示/catalog 写盘。新 fixture 无共享 loc key（共享类别原语已改为共享 categoryId cat_003，不再是 loc 共享）。
- 筛选只过滤当前可见通用词条；按绑定词（复古游戏卡带 / 巨型钛金爪 / 狂热幸运券 ）或已迁出类别（怀旧潮玩 / 潮流手办）搜索 = 0 条并显示空状态说明。`data-loc-row` / `data-index` 始终是 `state.loc` 原始索引（隐藏行不渲染、索引不压缩）。
- 「按中文同步英文」：所有 English 单元格的 `↻` 与右键菜单同理；先按当前中文在 `translation-memory.json` **精确匹配**（命中同旧行为、toast 说明翻译记忆）；**未命中时调用 `POST /api/ai/translate {text}` 用 deepseek-flash 翻译**（唯一模型），成功写回该 key 的 `localization.en` 并联动所有同 key 单元格、标未保存、toast「deepseek-flash 翻译完成：…」；等待中按钮 disabled 显示「翻译中…」防重复点击；空中文提示先填中文；DS 未配置/失败/空译文 toast「deepseek-flash 翻译失败：…（未修改，可手动填写）」，保留原英文；新加行的「新物品 1 / 新类别 1 / 占位描述」等同样可点 ↻ 获取英文。服务端内存缓存（同 text），**不写 translation-memory.json**。按钮数按可见目标动态（物品 96 = 48×2 名称/描述 / 强化 12 / 道具 4 / 本地化 = 当前通用数 145）。
- 运行时读取 localization + game-config.categories 的 zh→en 映射（类别不再写入 localization；新 fixture 257 条 / 真实迁移后 263 条）。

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

### 顶部与六个页签

- 状态条：加载状态 / 模式徽标 / 未保存修改提示（`● 有未保存修改` ↔ `与磁盘一致`）/ 最近保存摘要；支持 `Ctrl+S`；`beforeunload` 与「重新载入」会确认。「已加载」示例（新 fixture）：`已加载：物品 48 · 类别 50 · 强化 6 · 道具 2 · 星级 4 · 本地化 257（表内 112 / 通用 145）`（新增 1 件物品后：`物品 49 · 类别 50 · … · 本地化 259（表内 114 / 通用 145）`）。
- 页签顺序：**物品表（默认 48） / 类别表 50（动态） / 强化表 6 / 道具表 2 / 星级表 4 / 本地化文本 145（只计可见通用）**。
- **类别表（v0.2.12 新页签，50 行）**：列 `# | id（只读）| 中文名 zh | English name en | 使用件数（只读）| 操作（删除）`；hint/footnote 说清类别本地化唯一入口、zh 唯一（不要重复建同名类别，物品表直接选它）、删除仅未使用。工具区「＋ 新增类别」→ 自动 `cat_051`（最小未用 cat_NNN）、默认 `新类别 1` / `New Category 1`；zh/en 可直接编辑；使用件数按 items.categoryId 实时统计（cat_001=1、cat_003=2、cat_013/025/050=0）；使用中删除按钮禁用（title「仍被 N 件物品使用，不能删除」），未使用可删；重复 zh/空 zh/空 en/id 重复 → 校验错误定位 categories 行；未提交高亮/保存/重载/diff 全部接入。类别表不写 localization。
- **星级表（4 行，固定）**：列 `# | rarity（只读）| 主色 accent | 深色 sub | 基础权重 baseWeight | 价格权重指数 priceWeightExponent | 基础星级概率（只读）| 件数（只读）`。4 行 rarity 3–6 只读，不可增删行；其余 4 列行内可编辑（小写颜色可接受，payload/保存大写）。改任意值：「基础星级概率」/「件数」与物品表的「基础概率」实时刷新；accent/sub 改动派生到物品与 catalog（保存后 items 表不显示 accent/sub 但仍派生）。规则见脚注：恰好 4 条、rarity 3–6 各一行、`#RRGGBB`、baseWeight > 0、指数 0–2；概率口径与幸运/形态/保底说明在 hint/脚注/tooltip。
- **物品表（默认 48 行，可 1–200，12 列）**：列 `# | id | 星级 | 中文名 | English name | 类别（下拉 select categoryId） | 固定价值 basePrice | 基础概率（只读） | 中文描述 | English description | glyph（含预览）| 操作（删除）`。**类别中文 / English category 两个输入列已移除**，改为类别下拉（选项来自类别表，value=categoryId，显示 `zh · en`，50 项）；选即改 `item.categoryId`，不编辑 loc、不生成类别词条，换类别在 items 组产生 `categoryId` 1 项 diff（显示旧/新类别 zh）。类别 zh 只在类别表改（归属 categories，不重复逐物品 diff）。不再有 accent/sub 输入列（由星级表派生）。所有文本行内编辑；「基础概率」只读 3 位小数、随 basePrice/rarity/星级表权重与指数实时刷新，tooltip 明确「基础概率…实际还受幸运、形态下限、5★/6★ 保底影响」。工具区「＋ 新增物品」：新增一行 3★ + 3 条绑定的自定义本地化（名称/描述 2 条 `custom_N`，zh 唯一，en 非空；默认 categoryId=cat_001，可下拉改；默认 id i313/i314…、basePrice = 当前 3★ 最高 +1、glyph 唯一占位 custom_icon_N）。**任意物品（含原 48 件）右侧「删除」按钮全部可用**。`#` 行号右键菜单提供删除该行 / 插入下一行 / 插入到最后一行。脚注说明：1–200 条、每星至少 1 件、价格带、accent/sub 取星级表、任意物品可删（共享 key 保留、空星报错）、可选 icon 规则、基础概率口径。
- **glyph 预览 + DS 生成图标**：无自定义 icon 时，glyph 文本左侧 40×40 方块来自 `Assets/Resources/FairgroundIcons/Treasures.png`（3072×2304，8×6，每格 384）；`GET /api/atlas.png` 直接读原图（不复制进工具目录、不内嵌 base64）；glyph 文本实时切换；非图集 glyph（如新行占位 custom_icon_N / 真实数据 fan）显示「待生成图标」占位（is-unknown，无图集背景、不是坏图）。**glyph 是图集键或唯一占位名（不是文件名）；icon 是内嵌在 catalog.json 的 PNG data URL（无单独文件）**。glyph 列另有 **「DS 生成图标」** 按钮：用该行当前 name / category / desc / rarity / glyph + 星级 accent/sub 调 `POST /api/ai/icon`（deepseek-flash 写 SVG → 本地无头 Chrome/Edge → 384 PNG dataUrl）；生成中按钮禁用显示「生成中…」+ 行内状态「deepseek-flash 正在画，约 2–4 分钟」，允许等待 3–5 分钟（总超时 ≥600s）；成功设置该行 `icon`，预览改显示自定义 `<img>`（不再显示图集裁切），标未保存、diff / 高亮更新、toast；失败保留现有 icon。**「恢复图集」** 清空 icon 回到 glyph 图集预览；glyph 文本输入仍保留（有 icon 时为回退/元数据）。保存后 `catalog.json` 写 `icon`（仅非空时，第 10 字段）；`GET /api/data` 的 items[].icon 返回（无 icon 行 `""`）；重新载入保留。
- **强化表（6 行）**：id（只读固定）、中英文名/描述（单一本地化入口）、tag、maxLevel、baseCost、costScale、step、只读「每级效果」（随 step 实时生成，如 `爪径 +0.05/级`、`售价 +26%/级`、`整批加价概率 +3.5%/级`）。**没有加行 / 删除按钮**；hint 与脚注说明固定六项 id 及运行时按固定 id / 效果实现。
- **道具表（2 行）**：id（只读固定）、中英文名/描述（单一入口）、tag、baseCost；fever 用户改名（`狂热幸运券 ` / `Fever Ticket`）可在此编辑并回写同 key 的 localization。**没有加行 / 删除按钮**；hint/脚注说明固定两项 id 及运行时原因。
- **本地化文本表（4 列，仅通用文案）**：`key（只读 · 稳定）| 中文文本（可编辑）| English（可编辑）| 操作（删除）`。只渲染未被三表引用的通用词条（当前 145；新 fixture 257 = 112 名称/描述绑定隐藏 + 145 通用；新增物品后绑定词 +2 → 259 / 114 / 145；已无类别词条）。内置通用 key 不可删（按钮禁用）；新增 custom 行自动 `custom_N`（raw 索引 = 当前 `state.loc.length`，可见）、未引用可删除。

### 左侧「本地修改」栏 + 未提交高亮 + 本地 Git 提交

- 以 **Git HEAD** 为基线：服务端用 `git show HEAD:<rel>` 读取三份数据（`--root <临时仓库>` 时基于该 root 的 Git）。**旧 zh-key schema / 旧无 rarities schema 自动兼容**：旧条目 key 当 zh；缺失 rarities 的旧 config 基线在 diff 中把当前 4 行星级表**视为新增**（4 行 × 5 字段 = 20 格；旧基线 + fever 改名合起来初始 26 格），不报错。验证时真实 HEAD（`43a4a4d`）没有 rarities、工作区已有 rarities，因此当时呈现为这 20 格「星级表新增」；主流程现已统一提交，刷新后应归 0（当前 HEAD 以 `git log -1` 为准）。
- 无 git / 非仓库 / HEAD 不存在 / HEAD 缺少数据文件 → 降级：`git.available=false` + 原因，页面显示「未连接 Git：…」，不显示 diff，提交禁用，编辑/保存仍正常，不崩溃。
- 左侧栏：分支 + HEAD 短 hash；**只按逻辑表汇总：表名 + 变更数**（物品表 / **类别表** / 强化表 / 道具表 / 星级表 / 本地化文本；仅列有变更表；类别表排物品表后；不显示逐格 old→new、不渲染 note 说明）。类别表是类别本地化唯一 owning 表（不写 loc）；items 换类别归 items.categoryId；类别表 zh/en 归 categories；改类别 zh 不同时计入 items。绑定 loc 变更归 owning 表（物品表/强化表/道具表），「本地化文本」组只统计未绑定通用词条的新增/修改/删除；各逻辑表 count 之和 == 顶部「本地修改 N」/ `#git-change-count`（= diff.items 总格数，建议口径仍为变更格总数）。表名按钮可点击切到对应页签。无修改显示「与 HEAD 一致」。
- **提交弹窗（v0.2.9 起 DT 风格，v0.2.12 支持 categories）**：宽 `min(1360px, 96vw)`，body 两栏——左栏仅列有变更的逻辑表（含类别表；类别 diff 格 `zh,en`、items `categoryId` 列显示类别 zh），每表 checkbox + 表名按钮 + `N 行 · M 列`（不再铺逐格）；点表名切换右侧预览（当前 `.is-preview` 高亮），默认预览第一张有变更表。右栏 `#commit-diff-grid` → `table.commit-diff-table`：一行一条原生变更记录，列=改动过的原生列并集（原生字段顺序，缺列 `—`）；行首 `.commit-diff-kind` 新增/修改/删除 + rowLabel；修改格新值绿底 + 旧值小字「旧：…」，新增仅新值，删除仅旧值 + 已删除；长文本截断+title 全量，icon 只显示「自定义图标 PNG · 约 N 字节」摘要（title 同摘要，不出现完整 data URL）。header 显示 `N 行 · M 列`；有绑定时注明「另有 N 个绑定本地化格随表提交（不在网格重复显示）」。旧 `.commit-change` / `.commit-changes` / `.commit-change-kind` 已移除。星级表 header note 仍注明同步 catalog 同星 accent / sub（`g.note`）。
- **右键一键回退（v0.2.10 起，v0.2.12 接入类别表）**：左侧「本地修改」每个有 diff 的逻辑表 `.git-table-btn` 可右键 → `#git-table-context-menu` `↩ 一键回退「表名」到 HEAD`（含 N 项变更提示）；只回退该表所有未提交改动到 HEAD，其他表/通用 loc 保留。类别表 zh/en 单格、物品 categoryId 下拉单格、新增类别任意格（被引用则阻止并 toast「仍被 N 件物品使用，不能删除」）及整表回退均支持；类别表回退若让现有物品引用缺失类别 → 校验失败 + banner/toast 提示先改物品类别（不崩溃）。任何有未提交 diff 的可编辑单元格右键 → `#cell-revert-menu` `↩ 一键回退该单元格到 HEAD`（只还原该格规范源；共享 loc 同步；新增行任意格「回退此新增行（移除整行）」）。EN 单元格沿用 `#en-context-menu`（同步项保留 + 未提交时出现 `#ctx-en-revert`）。未改格/只读派生字段不弹回退、不劫持原生右键；菜单 Esc/外部/滚动/切页关闭、clamp 视口。回退后重渲染并 toast；不自动保存/提交，可再保存/提交。
- **未提交高亮**：所有「当前工作区值 ≠ HEAD」的表格输入/文本域 `is-uncommitted`；新增本地化行整行 `is-uncommitted-row`。星级表输入同样按 diff 标未提交（改 accent / baseWeight / 指数）。保存不提交仍高亮；提交成功 → 基线刷新、高亮清除；重新载入按磁盘 vs HEAD 重新算。
- **提交接口 `POST /api/commit`** `{message, tables?, workspace?}`：message 非空 ≤200；`tables` 可选（items / **categories** / upgrades / consumables / rarities / localization 的子集；缺省=全部，兼容旧调用；空数组/未知表 400）。**categories 合并**：final_categories = 选 categories ? 当前 : 基线；final_items = 选 items ? 当前 : 基线；最终 catalog 每行 category = 最终 categories 按 item.categoryId 的 zh 派生 → 只选 categories 改类别 zh/新增类别时 catalog 类别文本随之更新并入库；只选 items 换类别时用基线 categories 的 zh；缺 categoryId 或最终类别 zh 重复 → 最终 prepare_save 400 不提交。带 workspace 先按保存规则完整校验（失败 400 不写不提交）并写盘整个 workspace（未选修改保留在本地）；**按表部分提交**先构造只应用所选表的最终三文件（最终 catalog 每项 accent/sub 由最终 rarities 派生；最终 localization 的 bound 词条按当前/基线 owning 表归属、所选 owning 表用当前 loc、否则基线，通用词条按是否选 localization；顺序=基线顺序+当前新增条目的当前顺序），用现有 `prepare_save` 最终校验/序列化；比较 HEAD 后若所选表无实际差异 409 不提交；然后**备份当前三文件→临时写入最终三文件→`git commit --only -m … -- <三路径>`（不经 `git add` 把未选内容入库）→ finally 恢复完整当前三文件**；成功则新 HEAD 只含所选表（commit.files 仅实际变化的三路径子集），未选表仍为未提交工作区修改。无关 staged/untracked 保持不动。本地提交成功后**自动 `git push` 当前分支到 upstream**（普通 push，不 force、不自动 pull/rebase，超时 60s）：成功 `commit.pushed=true`；失败仍 `ok:true`（本地 commit 成功）并带 `commit.pushed=false` + `pushError`。返回 `{ok:true, saved, commit:{hash,short,message,tables,files,branch,pushed,pushError?}, summary, …回读当前工作区, git(新 HEAD/baseline/ahead/upstream/hasUpstream)}`。旧 schema 基线（缺 key 或 rarities）不支持按表部分提交（409 提示先完整提交一次）；缺省 tables 的整库提交仍保持旧流程兼容。
- **自动 push / 手动 `POST /api/push`**：commit 成功自动 push；push 失败时本地 commit 保留（`commit.pushed:false, pushError`），banner/toast「已本地提交 <short>，但 push 失败：…」。`POST /api/push` 不 commit 只 push；成功 `{ok:true,pushed:true,head,short,branch,upstream,ahead:0,git}`，无 Git/无 upstream 409、push 被拒/网络 502，均 `{ok:false,pushed:false,error}`。`GET /api/data` 的 git 增加 `ahead`（本地领先 upstream 的提交数，无 upstream 为 null）/ `upstream`（如 origin/main）/ `hasUpstream`。侧栏 `#btn-push`：有 upstream 时显示（`git-push-row`）；`ahead>0` 可点并显示「推送到远端（待推送 N）」；`ahead=0` 显示已同步禁用。多次提交自动 push 会把此前 unpushed 的本地提交一起推上（正常）。不 force、不自动 pull/rebase。验证脚本只在临时仓库 + 临时 bare remote 上提交/推送，绝不提交或 push 真实仓库。

## 三、校验规则（`config-core.js` 与 `serve.py` 双份实现；服务端是保存时权威）

- **类别表（v0.2.12）**：`categories` 至少 1 条；每行 `{id,zh,en}`：id 非空唯一；zh 非空且唯一（与本地化 zh 各自约束）；en 非空；使用件数只读由 items 统计。删除类别仅允许未使用（Core.deleteCategory / revertCell 均拦截）。新增类别自动 cat_NNN / 新类别 N / New Category N。
- **星级表**：`rarities` 必须恰好 4 条；每行 `rarity` 为 3–6 的整数且各一行（缺行 / 重复报错）；`accent/sub` `#RRGGBB`（小写接受，payload 大写）；`baseWeight > 0` 有限数；`priceWeightExponent` 0–2 有限数（非数字 / NaN / Infinity 非法）。
- **物品**：**1–200 条**；`id` 唯一非空（trim 判空/判重）；`categoryId` 必须引用类别表中的 id；`rarity` 3–6 整数；`basePrice` 正整数；`glyph` 非空（任意非空文本，**不限定 48 个图集键**）；每个星级至少 1 件；相邻星级价格带不重叠 `max[r] < min[r+1]`；名称/描述绑定 key 存在；中文名/描述与 English name/description 非空（来自绑定 localization 条目）；**不再有类别 loc 绑定字段**；可选 `icon` 仅允许 `data:image/png;base64,`（PNG 签名、base64 合法、解码 ≤512KB；空串省略）。**不再有内置物品 id 保护**；任意物品可删。不再检查物品行 accent/sub（忽略输入，派生自动）。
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

```bash
# 在工程根目录（D:\Own\unity_project\catch_doll）运行：
node tools/config-editor/verify.cjs              # 全量（含无头 Chrome 实跑，若本机可用；约 10+ 分钟）
node tools/config-editor/verify.cjs --no-browser  # 跳过浏览器（692 通过 / 0 失败 / 3 跳过（总计 695））
node tools/config-editor/verify.cjs --keep-temp   # 保留临时目录便于排查
```

- **主测试 fixture（v0.2.12）**：`evidence/fixtures/base48-categories/Assets/Resources/{Catalog/catalog.json, Config/game-config.json, Config/localization.json}` —— 由旧 `base48` 快照同口径迁移的新 schema：**48 件 / 50 类别（cat_001..cat_050）/ 257 本地化 = 112 名称+描述绑定 + 145 通用 / 星级4 / 强化6 / 道具2 / 无 icon**；含 3 个未使用类别（cat_013 / cat_025 / cat_050）；不依赖真实数据/真实 HEAD。旧 `evidence/fixtures/base48/` 仅保留为历史快照，不再是主 fixture；旧 schema 无 categories 不再作为主兼容路径（旧 baseline 仅保留无 rarities 的历史兼容用例）。
- **真只读保护**：真实数据（当前 HEAD `8f45b11` 旧 schema；工作区已迁移 51 件 / 50 类别 / 263 本地化未提交）三份 JSON、builtin-keys、translation-memory 只读；验证前后比较真实文件哈希与 HEAD；所有写/提交/push 只在系统临时目录仓库 + 临时 bare remote；不调用真实 AI 网关（`CONFIG_EDITOR_AI_MOCK=1`）；不触碰真实服务（pid 63920）。
- **最近一次结果（Chrome 实跑）**：**通过 972 / 失败 0 / 跳过 0 / 总计 972**（`verify-report.json`；`version: 0.2.12`；`browserEvidence` 列出本次 16 张截图）。`--no-browser` 为 **692 通过 / 0 失败 / 3 跳过（总计 695）**。
- **覆盖（v0.2.12）**：
  1. **新 schema fixture 基线**：48 物品 / 50 类别（cat_001 怀旧潮玩 … cat_050 历史遗物，id/zh 唯一）/ 257 loc（112 绑定 + 145 通用）；catalog 仍只 9 字段、无 categoryId/categoryKey；localization 已删全部类别词（无 潮流手办 loc）；hydrate 后 i301→cat_001、i303/i404→cat_003；3 个未使用类别；类别使用件数（cat_001=1 / cat_003=2 / 其余）；`serve --check` 通过 48/50/4/6/2/257；`extract-localization --check` 通过（145 通用 + 112 表内）；静态 UI 检查（类别页签/下拉/新增删除/校验文案/categoryId diff 显示）。
  2. **纯逻辑**：类别增删改（addCategory cat_051/新类别1/New Category1；setCategoryZh 同步 i303/i404 派生 category；setCategoryEn 只改 en；setItemCategoryId 不新增 loc；validate 类别重复 zh/空 zh/空 en/id 重复/categoryId 不存在；categoryUsage / canDeleteCategory / deleteCategory）；物品增删只生成 2 条 custom loc（新增 diff 13）；全套原星级/概率/glyph/翻译记忆/编辑联动回归；diff（改类别 zh 仅 categories 1，不重复 items；换类别 items.categoryId 1；diffRows 9 列）；`revertTable` categories/items/etc、类别 zh/en 单格、categoryId 单格、新增类别任意格（未使用移除；被引用阻止 `category-in-use`）、新增类别被引用后表级回退 → 校验失败 items.categoryId；items 级回退保留 categories；旧 loc 共享类别回退用例已移除。
  3. **夹具/提取器**：fixture 内 `extract-localization.py --check`/`--missing-only` 与旧夹具/损坏源码/缺失文件等 fixtureTests 回归；新 schema 类别词不计入通用/绑定。
  4. **HTTP + 保存**：GET config.categories 50 / items categoryId+派生 category、无 categoryKey/categoryEn；新增物品保存 259 loc（只增 custom_1 名称 / custom_2 描述，无类别词条，category=怀旧潮玩）；删 i301 → 255 loc（只清名称/描述 2 条，类别仍 50 条）；删共享类别行 i303 → 253 loc、i402 categoryId=cat_003 / category=潮流手办；原始文件形状 payload（无 categoryId）按 category zh 回退解析通过。
  5. **按表部分提交 P-F1..F19（新 schema 临时 Git 仓库 + bare remote）**：只选 categories（改 cat_003 zh/en + 新增 cat_051 + 未选 items 改价/改名）→ 200 pushed，commit.tables=[categories]，files=catalog+config；HEAD config categories 51、catalog i303/i404 category=新 zh、未选 items 改价/改名未入库、HEAD localization 仍基线；提交后 /api/data 仅剩未选 items 3 项；再提交剩余 items 成功。只选 items 换类别（i301 cat_001→cat_002）+ 改价/改名、未选 categories 改 zh/en+新增类别 → HEAD catalog i301.category=基线类别「工艺摆件」、i303/i404 仍「潮流手办」、HEAD config 仍基线 50 条、HEAD loc 含名称改动无类别词；提交后 categories 未选修改 4 项（cat_003 zh/en + 新增 cat_051）留工作区。只选 items 而 i301.categoryId=cat_051 不在最终基线 categories → 最终组合 400 `categoryId` 类别校验失败，HEAD 不变不提交（完整当前工作区按既有语义 saved=true 保留）；同工作区 categories+items 一起提交 → 成功 catalog i301.category=新类别 1、config 51、bare 同步。
  6. **自动 push/手动重试/无 upstream、AI mock、旧 HTTP 保存/错误隔离**：原套件按新 schema 与新计数更新后全回归（push 失败保留本地 commit + POST /api/push 补救、AI translate/icon mock 等）。
  7. **Chrome browserSmoke**：初始载入 48 / 类别 50 / loc 257(112+145)；6 页签顺序；物品表 12 列（无旧类别中文/English category、类别 select 48 个、旧 category/categoryEn 输入 0 个、96 个英文同步按钮）；类别表 50 行 6 列/只读 id/使用件数/cat_013 等 3 个未使用可删、47 个使用中禁用+title；截图 `browser-category-table.png`。类别下拉 50 选项/显示 `zh · English`，截图 `browser-category-dropdown.png`；换类别 i301→cat_002 仅 items.categoryId 1 项且无类别 loc；类别表改 zh → 仅 categories 1 项、i303/i404 派生同步，改 en 单独、改回 zero；新增 cat_051 / 物品下拉选它 → 使用件数 1、删除禁用 title「仍被 1 件物品使用，不能删除」；未使用新增可删；重复 zh / 空 en 校验定位 categories[50]；重载清理。原主编辑流程 + DT 提交弹窗（物品 1 行 · 5 列等）+ 部分提交 + push 失败重试 + 新增一般词条全部回归（截图刷新 `browser-commit-modal.png` / `browser-commit-modal-rows.png` / `browser-ai-icon.png` / `browser-ai-translate.png` / `browser-localization.png` / `browser-rarity-table.png` / `browser-after-save.png` / `browser-push-failed.png` / `browser-push-synced.png` 等）。
  8. **Chrome browserItemFlow（按新 schema 更新）**：插入下一行 index=1 i313 / 3★ / 10205 / glyph=custom_icon_1 / 默认 cat_001 / custom_1-2（diff 13）；DT 弹窗 1 行 · 9 列、bound 4、列 `id,rarity,name,nameEn,categoryId,basePrice,desc,descEn,glyph`、新增行 categoryId 显示「怀旧潮玩」；翻译/DS icon/保存重载（259 loc）/恢复图集/删除新增回 257；混合 3 行 9 列 / bound 8 / 总计 28 格；删除 i301 → 47/255，DT 删除 1 行 · 9 列 bound 4；右键删除 i303 → 46/253，类别表 cat_003 保留；删空 3★ 校验失败并重载恢复。
  9. **Chrome browserRevertFlow（按新 schema + 类别回退扩展）**：初始改物品 name+basePrice / 强化 name+step / 星级 accent+baseWeight / 通用 loc zh+en / 新增物品 1 行 → diff 23（items16 / upgrades3 / rarities2 / loc2），49 件 / 259 loc；侧栏强化表回退 3 → 20，保存（磁盘 upgrades baseline / 其他修改保留）→ 物品表回退 16 → 48 件/257 loc、剩余 4、toast 16 → 星级表 2 → 本地化 2 → diff 0、侧栏「与 HEAD 一致」、dirty true → 保存 baseline → 改 basePrice 4665 再次提交/自动 push 成功。单元格：basePrice 与 nameEn 独立回退、EN 菜单同步/回退共存、未改不劫持；**类别表 zh 单格回退（仅 categories 1 项、i303/i404 派生同步）→ en 单格；物品类别下拉单格回退（显示旧/新类别 zh 无内部 id、回 cat_001、catalog category 回怀旧潮玩）；新增类别任意格回退移除整行；被 i301 引用时回退被阻止并 toast「仍被 1 件物品使用，不能删除」；先回退物品类别再移除新增类别成功；类别表整表回退移除 cat_051 后 i301 引用失效 → 校验失败定位 items.categoryId + banner/toast 提示、不崩溃；再单格回退 categoryId → 校验恢复、banner 清除、diff 0**；星级 accent/baseWeight 单格、通用 loc zh/en 单格、新增物品任意格整行移除（49→48 / 259→257，i301 basePrice 保留）、新增通用词条任意格移除（258→257）全回归；截图 `browser-table-revert-menu.png`、`browser-cell-revert.png`。
- **本次截图（`browserEvidence`）**：新增 **`browser-category-table.png`**（类别表 50 行 / 使用件数 / 删除按钮禁用）、**`browser-category-dropdown.png`**（物品表类别下拉 cat_001 怀旧潮玩 · Retro Toys），并刷新既有的 `browser-commit-modal.png`（两栏 DT 弹窗）、`browser-commit-modal-rows.png`（新增行 9 列）、`browser-row-context-menu.png`、`browser-glyph-placeholder.png`、`browser-ai-translate.png`、`browser-ai-icon.png`、`browser-localization.png`、`browser-rarity-table.png`、`browser-after-save.png`、`browser-push-failed.png`、`browser-push-synced.png`、`browser-table-revert-menu.png`、`browser-cell-revert.png`；共 16 张。有失败退出码 1；`--no-browser` 时浏览器项如实记为跳过（3 项）。

## 七、文件清单

| 文件 | 说明 |
|---|---|
| `index.html` | 页面：顶栏 / 状态条 / 左侧「本地修改」逻辑表列表 / 6 页签（含类别表、星级表） / 校验 / 表格 / 宽两栏提交弹窗 `#commit-modal`（`#commit-left-panel` 左表清单 + `#commit-diff-panel` 右差异网格 `#commit-diff-grid`，`#commit-diff-title/summary/note`）/ 侧栏推送行 `#git-push-row` / 右键菜单：`#en-context-menu`（`#ctx-sync-en` + `#ctx-en-revert`）、`#cell-revert-menu`（`#cell-revert-target` / `#ctx-cell-revert`）、`#git-table-context-menu`（`#git-table-revert-target` / `#ctx-git-table-revert`）、`#row-context-menu` / toast；`#unity-note` 为 Unity 自动刷新说明 |
| `editor.css` | 样式：表格式、逻辑表侧栏、宽 1360px 两栏提交弹窗（左表清单蓝底高亮 / 右侧 DT 差异网格 `.commit-diff-table` / 新值绿底 `.commit-diff-new` / 旧值小字 `.commit-diff-old` / 空列 `.is-empty` — / 表头与首列 sticky / 内部独立滚动）、未提交高亮、glyph 预览 / 自定义图标 / 图标按钮、同步按钮等待态、右键菜单 `.context-menu-label` / 单元格回退 / 表级回退、概率只读单元格、响应式折叠 |
| `editor.js` | 交互：**类别表（新增/删除/使用件数/zh-en）与物品类别下拉 categoryId**、星级表、物品基础概率、任意物品增删/右键插入（新行 glyph 自动唯一占位 `custom_icon_N`）、icon 生成/恢复图集、待生成占位预览、key 绑定渲染、同步按钮/右键（记忆 → deepseek-flash 翻译 → 失败保留）、glyph 预览、逻辑表侧栏、两栏提交弹窗（`Core.diffRows` 左表清单/右按行 DT 网格、点表名切预览、checkbox 选表部分提交并自动 push、失败提示）、`#btn-push` 手动推送重试、**侧栏逻辑表右键一键回退 / 可编辑格右键一键回退 / EN 菜单同步+条件回退**、保存/重载、错误映射/确认 |
| `config-core.js` | 纯逻辑（浏览器+Node 共用）：**categories 状态/校验/使用件数/addCategory/deleteCategory；item.categoryId 与派生 category；categories diff/回退**、rarities 校验与派生、概率模型、物品增删（任意）/按位置插入、`nextPlaceholderGlyph` 唯一占位 glyph、icon 校验、key 联动、翻译目标解析、翻译记忆、glyph、payload/序列化、相对 HEAD 按 id 对齐逐格 diff、`groupDiff` 逻辑表分组、`diffRows` DT 按行原生聚合、**`revertTable` / `cellRevertInfo` / `revertCell` 表级/单元格回退到 HEAD（共享 loc 逆合并 / 新增行整行移除）** |
| `serve.py` | 服务器：静态 + `/api/data`（含 config.categories / items.categoryId/category） `/api/save` `/api/git/status` `/api/commit`(按表部分提交含 categories → 自动 push) `/api/push`(只 push) `/api/ai/translate` `/api/ai/icon` `/api/atlas.png` `/api/glyph-map` `/api/translation-memory` `/api/health` + `--check`；git ahead/upstream/hasUpstream、rarities 校验/默认/派生、icon 校验、换行保持、deepseek-flash（唯一模型）网关/SVG 安全/Chrome 渲染/PIL 量化、mock 模式 |
| `extract-localization.py` | 代码 exact 提取 / key 结构维护：`--missing-only` / `--resync` / `--check`；v0.2.12 不再把 items.category 当表内 loc 文本（类别迁出 loc）；内置只收未被表引用的 145 通用代码词条，表内 112 名称/描述绑定词归表拥有 |
| `migrate-v2.py` | 旧 zh-key → 稳定 key 迁移 + builtin keys + translation memory |
| `builtin-keys.json` | 145 条通用（未被三表引用）内置 key 清单（编辑器元数据）——旧 304 条清单已收敛；原 `builtin-item-ids.json` 已删除 |
| `translation-memory.json` | 305 条翻译记忆 |
| `evidence/fixtures/ds-icon-sample.png` | AI mock 图标 fixture（384×384 PNG） |
| `evidence/fixtures/base48-categories/Assets/...` | **v0.2.12 主测试 fixture**：base48 迁移新 schema（48 件 / 50 类别 / 257 本地化 = 112 绑定 + 145 通用；categories 用真实 50 条 id/zh/en；无 icon）；verify 不依赖真实数据/真实 HEAD |
| `evidence/fixtures/base48/Assets/...` | 旧 schema 历史快照（48 件 / 304 本地化；保留但不再作为主 fixture） |
| `打开配表工坊.cmd` | 双击启动（`cd /d "%~dp0"` + `python serve.py --port 0 --open`） |
| `verify.cjs` | 验证脚本（base48-categories 新 schema 基线 + 纯逻辑含类别/下拉/categoryId/类别回退 + 夹具 + HTTP + AI mock/SVG 渲染 + 部分提交矩阵（含 P-F1..F19 类别表部分提交）+ 自动 push/手动重试/无 upstream + 无头浏览器主流程（类别表/下拉/新增删除校验/DT 弹窗/push 失败重试）、物品右键流程、回退流程（类别表/类别下拉/表级/单元格/新增类别拦截/EN 菜单/保存/再提交）；全程 mock 不触真实 AI 网关） |
| `verify-report.json` | 最近一次验证结果（生成物） |
| `evidence/` | 浏览器冒烟截图（生成物：含 `browser-commit-modal.png` / `browser-row-context-menu.png` / `browser-ai-translate.png` / `browser-ai-icon.png` / `browser-push-failed.png` / `browser-push-synced.png` / `browser-glyph-placeholder.png` / `browser-commit-modal-rows.png` / `browser-table-revert-menu.png` / `browser-cell-revert.png` / **`browser-category-table.png` / `browser-category-dropdown.png`** 等） |
| `README.md` | 本文件 |

运行时数据：主测试 fixture `evidence/fixtures/base48-categories/Assets/...`（48 件 / 50 类别 / 257 本地化，无 icon）。真实仓库 HEAD=`8f45b11 物品表添加`（旧 schema，51 件 / 313 本地化）；工作区由主流程迁移（未提交，只读保护）：`game-config.json` 新增 50 类别、`localization.json` 313→263、`catalog.json` 不变 51 件。备份 `Logs/BeforeCategoriesMigration/`；v0.2.12 仅改 tools/config-editor/**，未改真实数据/C#/ProjectSettings/docs。

## 八、已知边界 / 注意

- **范围（v0.2.12）**：子任务只改 `tools/config-editor/**`；主流程负责 C# / 数据迁移 / 提交；验证只用临时 `--root` 仓库 + 临时 bare remote；未 commit/push 真实仓库，未动真实 61918 服务 pid 63920。真实 HEAD=`8f45b11`（旧 schema）；真实工作区迁移只读未改（51 件 / 50 类别 / 263 本地化，catalog 51 件不变）。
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
- **类别表边界（v0.2.12）**：`categories` 为新 schema 必需；没有做旧 schema（无 categories）的自动双写转换（主流程负责迁移；旧 base48 仅作历史快照）。类别 id 稳定只读（新建 cat_NNN 最小未用），没有提供手动改 id/手动重排；`zh` 唯一是精确字符串（不 trim）不跨 localization 约束；删除仅未使用。`revertTable('categories')` 可能使仍引用被移除新增类别的 item.categoryId 失效：这是允许的可恢复状态（校验定位 items.categoryId，banner/toast 提示先改选类别；可再右键该物品 categoryId 单格回退/手动改），不是崩溃；`revertCell` 删除被引用新增类别则立即阻止并 toast「仍被 N 件物品使用，不能删除」。类别 zh 改动只归 categories（catalog 文本派生同步），不重复计 items；items 换类别是 items.categoryId 1 项。旧 categoryKey/categoryEn 输入/绑定/diff/revert 逻辑已移除；读取旧对象残留字段会被忽略。`Base` 旧 baseline 若无 categories 不支持部分提交；新 fixture 与迁移后工作区正常。`build_partial_commit_plan` 的最终组合若非法（缺类别/重复类别 zh 等）→ 400 不提交；若带 workspace，既有语义是完整当前工作区先 saved=true 写盘保留（HEAD 不变）。
- **部分提交（按逻辑表，v0.2.12 更新）**：`tables` ∈ items / categories / upgrades / consumables / rarities / localization；categories 取当前当选中否则基线，items 按当前/基线，最终 catalog.category = 最终 categories 按 final item.categoryId 的 zh 派生（只选 categories 时 catalog 类别文本同步入库；只选 items 换类别时用基线类别 zh）。其余同下：
`tables` ∈ items / upgrades / consumables / rarities / localization；缺省=全部。服务端先校验并写盘整个 workspace（未选修改保留本地）；再以 HEAD 基线 + 当前工作区构造最终三文件：最终 items/upgrades/consumables/rarities 按是否选表取当前或基线；最终 catalog accent/sub 一律由最终 rarities 派生（icon 随最终 items）；最终 localization：bound key 归属（当前或基线引用）任一 owning 表被选 → 用当前条目（当前无则删），否则基线条目；未绑定通用词条 → 选 localization 用当前（含新增删除），否则基线；顺序 = 基线条目基线顺序 + 当前新增条目当前顺序。最终 payload 走现有 `prepare_save` 校验/序列化；与 HEAD 字节比较无实际差异 → 409 不提交。随后备份当前三文件 → 临时写最终三文件 → `git commit --only -m msg -- <三路径>`（不经 `git add` 带入未选内容）→ finally 恢复完整当前三文件。成功 commit 只含所选表实际变化文件（`commit.files` 子集）；未选表继续为未提交工作区修改；无关 staged / untracked 原样保留；本地提交成功后 v0.2.8 起自动 push 到 upstream（失败保留本地 commit，见顶部说明）。若组合后校验失败（如只选 items 与基线通用词条中文重复）→ 400 不提交。若 git commit 被 hook 拒绝/失败 → 500，磁盘恢复完整当前工作区（含未选修改），可修正后重试。注意：已提前 staged 的三份数据文件可能被 `--only` 提交/恢复流程改写其 index 状态（不属“无关 staged”，不保证保留其暂存态；提交以工作区为准）。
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
