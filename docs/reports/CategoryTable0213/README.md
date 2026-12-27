# 0.2.13 验收：类别表 English 同步按钮 + 统一单元格右键菜单

日期：2026-12-27。主功能提交见最终回复；真实 HEAD（本轮开工）`8165642 物品表添加 KPI冠军戒指`。真实数据：**52 件 / 50 类别 / 265 本地化（表内 120 / 通用 145）**；`体育娱乐` 2 件（篮球 + KPI冠军戒指）、`潮流手办` 2 件。

## 1. 用户反馈与根因

v0.2.12 新类别表为了让类别本地化独立，en 列写成普通 `inputHtml('categories', i, 'en', row.en)`，没有沿用其他 English 列的 `.en-cell` 包装：

- 没有可见的 `↻` 同步按钮；
- 右键走普通 `#cell-revert-menu`，不是绑定 English 统一的 `#en-context-menu`（无「按中文同步英文」）；
- 类别 zh 修改格的右键回退（`#cell-revert-menu`）其实已能用，但 en 列看起来没有右键同步功能、不够统一。
说明：未修改的格按原需求不弹回退（不劫持原生右键），只有相对 HEAD 有改动的格才显示回退。

## 2. 修复（只改 tools/config-editor/**，无真实数据/C# 改动）

- **类别表 en 改为 `.en-cell`**：`buildCategoriesTable()` 调 `enCellHtml('categories', i, null, 'en', 'English name en', { rawValue: row.en, ... })`，支持 raw 值不需要 localization 绑定。每行包含：
  - `input[data-table="categories"][data-index="i"][data-field="en"]`
  - 可见 `button.sync-btn[data-action="sync-en"][data-sync-table="categories"][data-sync-index="i"][data-sync-field="en"]`，title/aria「按中文同步英文」，文字 `↻`；
  - `.en-cell[data-en-sync="1"][data-en-table="categories"][data-en-index="i"][data-en-field="en"]`。
- **统一右键**：类别 en 修改格右键 → `#en-context-menu`，同步项（`↻ 按中文同步英文（记忆 / deepseek-flash）`）+ 回退项（`↩ 一键回退该单元格到 HEAD`；新增类别行→`↩ 回退此新增行（移除整行）`）。未改右键：同步在、回退隐藏；不弹 `#cell-revert-menu`。类别 zh 修改格仍是 `#cell-revert-menu`（旧：类别中文 → 当前）且只有有改动才显示；只读/未改格不劫持；下拉换类别仍在通用菜单回退。回退后重绘 `.en-cell`/↻ 正常。
- **同步逻辑（不写 loc）**：`Core.resolveEnTarget(state,'categories',index,'en')` 返回 `{ok, kind:'category', source:'categories', table:'categories', enField:'en', index, id, key:'cat:'+id, zh:row.zh, entry:row}`；`Core.syncEnFromMemory(state,'categories',index,'en')` 按 `row.zh` 查 `state.translationMemory`：命中只写 `row.en` 返回 ok/en/zh；未命中→not-found；空 zh→empty-zh；**state.loc 逐字不变/不增 loc**。
- **performSync**：类别目标走同一个 ↻ 按钮与 `#ctx-sync-en`。记忆命中 toast `已按翻译记忆同步英文：…`；未命中则 POST `/api/ai/translate`（deepseek-flash；测试 mock），期间 ↻ disabled「翻译中…」/is-busy/aria-busy；成功后按 **target.id** 找当前类别写 `categories[idx].en`（不写 loc；因 id 稳定，不因数组变化写错行）；空 zh/失败/类别被删会 toast 不改数据并恢复按钮；渲染与 recompute 正常。
- **fixture**：已同步主流程 v0.2.12 更新后的 C# 内置英文（品牌 `Giant Dollhouse`、gold_bless `升级24只普通娃娃/Upgrade 24 normal dolls`）以便 extract --check 在新 fixture 中通过；真实数据/真实 C# 未改。 
- 文档/版本：tools README 增 v0.2.13 段；verify report version 0.2.13；serve.py 版本文字 0.2.13。

## 3. 工坊验证

- **Chrome 全量：994 通过 / 0 失败 / 0 跳过 / 总 994**；`--no-browser`：**698 通过 / 0 失败 / 3 跳过 / 总 701**。
- `verify-report-0213.json`：version **0.2.13**，`generatedAt 2026-12-27T00:42:22.084Z`，`browserEvidence` **17** 张（新增 `browser-category-en-sync-menu.png`，其余 16 张刷新）。真实工作区只读 guard：开工/收尾 HEAD 均 `8165642`、数据 52/50/265 未动（agent 中途报 51/50/263 是更新前读数；最终数据已由主流程确认为 52/50/265）；AI 全 mock，不触真实网关；临时 fixture/root/bare remote；失败截图与 __pycache__ 清理。
- 新增 pure Core 6 项：resolve target / memory 命中写 row.en 且 loc 不变、diff0 / miss→not-found 不改 / 空 zh / 非法目标。
- 新增 Chrome 13 项：类别表 50 `.en-cell` + 50 个 ↻；未改右键同步在回退隐；改第 1 行 en=`Old Toys` diff1、loc 257（fixture）/无新增 loc；改后右键显示两项并截图；记忆命中同步 `怀旧潮玩→Retro Toys` 写 row.en、diff0、无对应 loc 条目；同步后右键回退隐；改第 13 行 zh=`AI同步类别测试` 后点 ↻ → AI mock busy → 成功写 `[EN] AI同步类别测试` 到 category.en、不写 loc、diff2、按钮恢复、无 loc 条目；修改后右键回退恢复旧 en、zh 修改保留 diff1；重载回基线；browserRevertFlow 加类别 en 统一菜单两项 + 新增类别 en 两项及 `#ctx-en-revert` 阻止引用。
- 原 972 项按新行为适配后全回归通过。 
- 真实工作区：`serve.py --check` → **物品 52 / 类别 50 / 星级 4 / 强化 6 / 道具 2 / 本地化 265** 通过；`extract-localization.py --check` → 通过（localization 265、内置 145、匹配代码 256 + 翻译记忆旧词条 48、自定义/非代码 key 120、表内 120、英文不一致 0）。

## 4. 真实 61918 页面不保存探测（HEAD 8165642，服务 pid 70712）

`real-page-probe-0213.json`、`real-page-category-en-sync-menu-0213.png`：

- `已加载：物品 52 · 类别 50 · 强化 6 · 道具 2 · 星级 4 · 本地化 265（表内 120 / 通用 145）`；`gitChange=0`。
- 类别表页 `.en-cell[data-en-table=categories]` **50** 个，`[data-action=sync-en][data-sync-table=categories]` **50** 个；第 1 行 zh=`怀旧潮玩`、en=`Retro Toys`。
- 把第 1 行 en 改为 `Old Toys`（input 事件）→ `gitChange=1`、侧栏「类别表 1」、`locLen=265`（无新 loc）；右键该 en 输入 → `#en-context-menu.hidden=false`、`#ctx-sync-en` 可见文字 `↻ 按中文同步英文（记忆 / deepseek-flash）`、`#ctx-en-revert` 可见文字 `↩ 一键回退该单元格到 HEAD`、`#cell-revert-menu.hidden=true`；截图 `real-page-category-en-sync-menu-0213.png`。
- 点 `#ctx-sync-en` → en 回 `Retro Toys`、`gitChange=0`、toast `已按翻译记忆同步英文：Retro Toys`、`locLen=265`。
- 再改 en=`Old Toys` → 右键 → 点 `#ctx-en-revert` → en `Retro Toys`、`gitChange=0`、toast `已回退「English name en」到 HEAD`。
- 改第 1 行 zh=`怀旧潮玩X`（change 事件）→ `gitChange=1`；右键该 zh 输入 → `#cell-revert-menu.hidden=false`、文字 `cat_001 · 怀旧潮玩X · 中文名 zh · 旧：怀旧潮玩 → 当前：怀旧潮玩X / ↩ 一键回退该单元格到 HEAD`、`#en-context-menu.hidden=true`；点 `#ctx-cell-revert` → zh 回 `怀旧潮玩`、`gitChange=0`、toast `已回退「中文名 zh」到 HEAD`。
- `pageErrors=[]`；以上均未保存，真实磁盘/HEAD 未动。 

## 5. 运行时 / Release / 包

- 本轮 **C# 未改**（仅版本号/QA 探针期望更新到 52 件）；最终 0.2.13 QA 构建 `-categoryprobe`：`类别探针 物品=52 类别数=50 篮球=篮球/体育娱乐/basketball`、`英文OK=50/50 篮球类别英文=Sports and Entertainment 潮流手办英文=Designer Toys 缺失=`、**`PASS 类别表运行时：52件/50类别英文翻译全部可用（不含 localization 类别词条）`**（你 `8165642` 新增的 KPI冠军戒指复用 `体育娱乐`，类别表仍 50 类；数据 52 件/265 loc 均已进包）。
- 本轮未重跑完整运行时全套 QA（上轮旧 Regression 底本 18 条历史用例不匹配、非本功能）；用 categoryprobe + Release/冒烟做 targeted 验收，不声称全套通过。
- Release：`Succeeded errors=0 warnings=0 bytes=183431198 time=00:00:09.5276270`（`Release-build-0213.txt`）。
- 默认全屏冒烟：**`Release0.2.13 smoke: title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`**（`release-0213.txt`）。
- 最终包：`Builds/PlushReserve-v0.2.13-Windows-20261227.zip`；**62,909,183 字节**；SHA256 **`940c6b32a347304372bdc8096a7e187dc7ec5f9a6ecdeb87548f418eda4bf50c`**；168 entries、`testzip=None`、无 QA/构建脚本、`使用说明.md` 与 docs 0.2.13 字节一致、ThirdPartyNotices 保留；包含用户最新 52 件（KPI冠军戒指）/50类/265本地化、巨型娃娃屋字标、篮球/折扇图标。
- 真实服务 61918：本轮改工具后静态页刷新即可；主流程在提交后重启服务为 0.2.13。网页 Ctrl+F5 即可看到类别表 en 的 ↻ 和统一右键；本轮无 C# 改动，不需要为此重新编译 Unity。 
