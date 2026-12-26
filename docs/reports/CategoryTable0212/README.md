# 0.2.12 验收：独立类别表 + 物品表类别下拉，类别本地化移出物品/本地化表

日期：2026-12-27。主功能提交 `732034a`。真实数据（提交前 `8f45b11 物品表添加` 的最新 51 件保留）。

## 1. 问题与方案

原实现把类别中文直接当 localization 的共享 key（`categoryKey`）：同中文必然落到同一个词条，但新建物品若再输入已存在的类别中文，会被“本地化 zh 必须唯一”拦下；类别改名也靠改共享词条，和物品名称/描述词条混在一起。现改为**类别独立成表**：

- **数据**：`game-config.json` 顶层新增 `categories`（顺序在 `rarities` 前）：50 条 `{ id, zh, en }`，稳定 id `cat_001…cat_050`（从 51 件现有物品的 `catalog.category` 与旧 localization 类别词条迁移；`潮流手办` 2 件共用 `cat_003`，其余 49 类各有 1 件）。`localization.json` 313→**263** 条（移除全部 50 条类别词条，含 key=custom_2/5/8；剩 118 条名称/描述绑定 + 145 通用）。`catalog.json` 51 件不变，仍写 `category`=类别表对应 zh（不写 categoryId）。迁移前备份：`Logs/BeforeCategoriesMigration/`（未提交）；映射表见 `category-map-0212.json`，摘要见 `real-data-summary-0212.json`。用户 `8f45b11` 新增的物品/数据未丢。
- **类别表 UI**：新页签，列 `# | id（只读 cat_N）| 中文名 zh | English name en | 使用件数（只读）| 操作（删除）`；`＋ 新增类别` 自动取最小未用 id（当前下一个 cat_051）、默认唯一 zh/en；zh/en 行内编辑；zh 唯一非空、en 非空、id 唯一；使用中类别不能删除（0 件可删），删除/重复校验有提示并定位到类别表；使用件数按物品表 categoryId 实时统计。**类别本地化只在类别表维护**。
- **物品表**：移除「类别中文」「English category」两列与 categoryKey/categoryEn 绑定，改为一个 **类别下拉 `<select data-field="categoryId">`**（按类别表顺序，显示 `zh · en`，value=稳定 id）。选同一类别只复用同一 categoryId，不再出现“类别中文重复”报错；新增物品默认 `cat_001`，只创建名称/描述 2 条自定义绑定词条（不再创建类别 loc）。保存 catalog 的 category=类别表 zh，loc 不含类别。
- **运行时**：`GameConfigFile.categories` / `CategoryConfigRecord`；`GameLocalization.LoadConfigOverrides()` 从 game-config categories 补 `_enByZh[zh]=en`，物品 `CollectibleDef.category` 仍为 zh，英文类别可显示；热重载会重读。把内置英文同样对齐：品牌→`Giant Dollhouse`、gold_bless 默认描述→`升级24只普通娃娃` / `Upgrade 24 normal dolls`（`extract-localization.py --check` 英文不一致 0）。
- **diff/提交/回退**：新增逻辑表 `categories`（侧栏/DT 提交弹窗左表清单/行网格含类别表）；类别 zh 改 → 派生 catalog 物品 category 文本变化归类别表、不重复计入 items；物品换类别 → items 表 `类别` 一列（旧/新类别 zh）。按表部分提交（P-F1..F19）：只选 categories 改 zh → catalog category 文本派生入库；只选 items 换类别 → 用基线 categories zh 解析；只选 items 但引用基线不存在的 cat_051 → 400 不提交、HEAD 不变；同选 categories+items 成功。类别表/物品类别下拉的单格回退、新增类别任意格回退（被引用则阻止提示）、类别表整表回退（若留下失效 categoryId → 校验定位 items.categoryId/toast，可再回退该格恢复，不崩溃）；自动 push 照旧。

## 2. 工坊验证（agent editor-v027 实跑，临时 fixture/root/bare remote，AI mock）

- **Chrome 全量：972 通过 / 0 失败 / 0 跳过 / 总 972**；`--no-browser` **692 通过 / 0 失败 / 3 跳过（总 695）**；`verify-report-0212.json` version 0.2.12（`generatedAt 2026-12-26T16:35:42Z`），`browserEvidence` **16** 张（新增 `browser-category-table.png`、`browser-category-dropdown.png`，另 14 张刷新）。
- 新 fixture `evidence/fixtures/base48-categories/` = **48 件 / 50 类别（真实 cat_001..cat_050，3 个未使用类别 cat_013/cat_025/cat_050）/ 257 loc（112 绑定 +145 通用）/ 无 icon**；旧 base48 保留为历史快照。覆盖：类别表 50 行、只读 id、行内 zh/en、新增 cat_051、使用件数、0 件删除、使用中禁删、重复 zh/空 en 校验；类别下拉 50 选项；改动类别 zh 只归 categories 1 项；物品换类别 diff/保存；DT 类别表行网格；P-F1..F19 部分提交（含只选 categories 的 `git show` catalog 派生、只选 items 用基线类别、400 校验）；类别表/下拉/新增类别回退与整表回退可恢复；旧 947 套件按新 schema/新计数全回归（DT 行网格、自动 push、glyph、AI mock 等）。
- 真实工作区命令：`serve.py --check` → **物品 51 / 类别 50 / 星级 4 / 强化 6 / 道具 2 / 本地化 263** 通过；`extract-localization.py --check` → 通过（localization 263；内置 145；匹配代码 256 + 翻译记忆旧词条 48；自定义/非代码 key 118；**英文不一致 0**）。
- 已知边界（agent 标注）：① 旧 schema（无 categories）baseline 的部分提交兼容未做，新 schema/迁移后正常；② `revertTable('categories')` 可能暂时留下失效 item.categoryId，校验会报错定位、可再回退该格恢复；③ 部分提交最终组合非法 400 不提交，但完整当前工作区按既有语义 `saved=true` 保留工作区；④ 新 fixture 有 3 个未使用类别，真实数据 50 类全部被引用。

## 3. 真实页面不保存探测（61918，服务 0.2.12 pid 70712，HEAD 732034a）

`real-page-probe-0212.json`、`real-page-category-table-0212.png`、`real-page-category-dropdown-0212.png`：

- `已加载：物品 51 · 类别 50 · 强化 6 · 道具 2 · 星级 4 · 本地化 263（表内 118 / 通用 145）`；页签计数 物品 51 / 类别 50 / 本地化页 145（仅通用）；`gitChange=0`、校验通过。
- 物品表 `select.category-select` = **51 个**（每件一个），旧的 `categoryKey/categoryEn` 输入 = **0**；第一行下拉 `cat_001` 选中显示 `怀旧潮玩 · Retro Toys`，选项完整 50 个（按类别表顺序，`潮流手办 · Designer Toys`、`体育娱乐 · Sports and Entertainment`、`历史遗物 · Historical Relic` 等）。
- 类别表页表格行= 50 行；截图见 `real-page-category-table-0212.png`。
- 内存把第一件 i301 的类别下拉从 `cat_001 怀旧潮玩` 改到 `cat_003 潮流手办` → `gitChange=1`、侧栏「物品表 1」、校验通过（不保存）；右键该下拉 → 菜单 `i301 · 复古游戏卡带 · 类别 · 旧：怀旧潮玩 → 当前：潮流手办 / ↩ 一键回退该单元格到 HEAD`；点击回退 → `cat_001`、`gitChange=0`、侧栏「与 HEAD 一致」、toast `已回退「类别」到 HEAD`；`pageErrors=[]`。**未保存，磁盘/HEAD 未改**。

## 4. 运行时 / Release / 包

- 最终构建（0.2.12）targeted QA：`-categoryprobe` → `物品=51 类别数=50 篮球=篮球/体育娱乐/basketball`、`英文OK=50/50 篮球类别英文=Sports and Entertainment 潮流手办英文=Designer Toys 缺失=`、**PASS 类别表运行时：51件/50类别英文翻译全部可用（不含 localization 类别词条）**；`-brandprobe` 仍 PASS（开始页 Logo图active=True、文字回退active=False、巨型娃娃屋）。
- 0.2.12 **未重跑完整运行时全套 QA**（旧 Regression 底本有 18 条历史暂停/音效/键位用例与新 UI 不匹配，非本功能引入）；本轮用类别探针、品牌探针、Release 冒烟做 targeted 验收，不声称全套通过。`docs/reports/BrandPatch0211/README.md` 记录了上轮该 QA 底本状态。
- Release：`Succeeded errors=0 warnings=0 bytes=183383526 time=00:00:09.7400165`（`Release-build-0212.txt`）。
- 默认全屏冒烟：**`Release0.2.12 smoke: title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`**（`release-0212.txt`）。
- 最终包：`Builds/PlushReserve-v0.2.12-Windows-20261227.zip`；**62,873,723 字节**；SHA256 **`8fe959fe6d3fc92f09eb7140ea56b494f8d8927dcd18ab854f974831a099cbe4`**；168 entries、`testzip=None`、无 QA/构建脚本、`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（0.2.12）、ThirdPartyNotices 保留；含迁移后 51 件/50 类/263 本地化、新巨型娃娃屋字标、篮球/折扇 icon 等。 
- 提交：`732034a feat(v0.2.12): 类别独立类别表、物品表类别下拉；类别本地化移出物品/本地化表`（数据迁移 + 运行时 + 工坊 + 测试在同提交）；已 push origin main。真实服务已重启 0.2.12 pid 70712。
