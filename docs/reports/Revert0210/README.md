# 0.2.10 验收：表级/单元格右键一键回退；最新 50 件 + 巨型娃娃屋数据包

日期：2026-12-26。版本 0.2.10。

## 1. 为什么“刚保存/提交了项目还是没更新”

- 用户提交 **`220e879 更改游戏名，增加篮球物品`** 已成功并被自动 push：`git ls-remote origin main = 220e879`，`ahead 0`。真实数据校验通过：品牌 key `亿万娃娃屋` zh→`巨型娃娃屋`、en→`Giant Dollhouse`；新增 **i313 篮球**（3★、¥25,000、glyph `basketball`、自定 icon data URL 39,294 字符、custom_4..6）→ **50 件 / 310 本地化（表内 165 / 通用 145）**。数据确实在工程里。
- 仍未看到变化的原因（硬证据）：主 Unity Editor 进程 69936 命令行 `-projectpath D:\Own\unity_project\catch_doll`，但 `Library/ScriptAssemblies/Assembly-CSharp.dll` / `-Editor.dll` 仍是 **2026/12/25 21:24:21/22**，`Temp/UnityLockfile` 12-25 21:27；说明 0.2.8 新增的 `ConfigAutoRefresh` 等脚本从未被这个 Editor 编译。Play 里整套新逻辑（自动热重载、品牌标题更新、图鉴刷新）都没运行，不只是图鉴不刷新。
- 另一个原因：0.2.9 的 `Builds/Windows/PlushReserve.exe` 打于 21:15 左右（早于 220e879 的 21:4x），所以若看的是独立 exe，也还是旧品牌/旧图鉴。
- **解决**：先把 0.2.10 新包（已含用户最新 50 件/巨型娃娃屋/篮球）重新生成；Unity Play 那边请**停止当前 Play → 切回 Unity 窗口等它编译新脚本（若未自动，Ctrl+R；也可直接重启 Unity Editor）→ 再 Play**，以后每次网页保存自动热重载才会生效。首次编译是 0.2.8 就说明过的一次性安装步骤；编译后所有保存自动，无需手动 Ctrl+R/退出 Play。
- 0.2.10 品牌探针（PlayerQA，用户数据）：`品牌探针 中文=巨型娃娃屋 英文=巨型娃娃屋 customized=True 场景字数=2 窗口标题=巨型娃娃屋`；`场景品牌文字 招牌主标题=巨型娃娃屋 | 门头品牌字=巨型娃娃屋`；`开始页 Logo图active=False 文字回退active=True 文本=巨型娃娃屋`；英文分支 `当前=Giant Dollhouse fallback=Giant Dollhouse 窗口标题=Giant Dollhouse`；`进入后 顶栏Brand=巨型娃娃屋 … 窗口标题=巨型娃娃屋`。Release 冒烟真实窗口标题也已是 **巨型娃娃屋**。

## 2. 0.2.10 新功能（tools/config-editor）

- **表级右键回退**：左栏「本地修改」只列有变更表；每个表项右键 → `#git-table-context-menu`：提示「物品表 · N 项变更（含绑定本地化）」+ 按钮「↩ 一键回退『物品表』到 HEAD」。点击调用 `Core.revertTable(state, git, table)`：
  - 仅该逻辑表回 HEAD；其他表当前修改全部保留。items 恢复行/icon/顺序、移除新增行并清独占 loc、恢复被删行、恢复 items 拥有绑定 loc；upgrades/consumables/rarities 恢复 HEAD 对应配置（rarities 固定 4 行，catalog accent/sub 保存时按回退后的星级派生）；localization 只恢复未绑定通用词条，不碰绑定 loc。
  - 绑定 loc 按「等价逆合并」规则：一个 key 若还被所选表之外的表引用则保留当前（该表可能残留共享 loc diff，toast/README 说明）；同表多行共享（如潮流手办）随表回退到基线。
  - 回退后 toast「已回退 X 的 N 项更改到 HEAD」；重算校验/未提交高亮/diff/侧栏（表从侧栏消失直到再改）；Esc/外部/滚动/切页关闭菜单，位置 clamp 视口。回退目标是 HEAD，不是磁盘：回退后 state 按与磁盘差异显示 dirty，可再保存。
- **单元格右键回退**：每个可编辑输入/文本域（items 原生字段、upgrades/consumables 可编辑字段、rarities 4 个可编辑字段、通用 localization zh/en）在该格未提交有 diff 时右键：
  - 非英文格：`#cell-revert-menu` — 标题（行标识 · 字段 · 旧值→当前值）+ 按钮「↩ 一键回退该单元格到 HEAD」。点击调用 `Core.revertCell(state, git, table, index, field)`，只回退该格对应规范源；同/它行其他已改格保留。
  - English 单元格：仍用 `#en-context-menu`「↻ 按中文同步英文」，未提交时额外显示 `#ctx-en-revert` 回退项，未改时隐藏；原来的同步功能不受影响。
  - 映射：名称/类别/描述 zh/en → 回退绑定 loc 的**该语言字段**（共享 key 同步所有引用行）；basePrice/rarity/glyph/id 等原生字段直接回退；accent/sub/baseWeight/priceWeightExponent → state.rarities 单格回退并派生 catalog；通用 loc zh/en 单格回退。
  - **新增行**：HEAD 无此行，任意格右键显示「↩ 回退此新增行（移除整行）」→ 移除整条新增行（物品还清独占绑定 loc）；新增通用词条同理移除整词条。未改格/只读派生格（#、基础概率、概率、件数等）不显示回退、不 preventDefault，不劫持原生右键。
- 两套菜单均不超出视口、点击外部/Esc/滚动/切页关闭，右键不影响现有 # 行号菜单 & EN 同步菜单。

## 3. 工坊验证（Chrome 实跑）

- **Chrome 全量：947 通过 / 0 失败 / 0 跳过 / 总 947**（`verify-report-0210.json`，version 0.2.10，`generatedAt 2026-12-26T14:42:43Z`，`browserEvidence` 14 张；新增 `browser-table-revert-menu.png`、`browser-cell-revert.png`）。`--no-browser`：**697 通过 / 0 失败 / 3 跳过**（总 700，第三段为浏览器回退流程）。真实数据只读 guard：HEAD 前后均 `220e879`、50/310 未动；全程 AI mock、临时 `--root` + base48 fixture + 临时 bare remote，不触真实网关/不写真实仓库。
- 回退流程 Chrome 覆盖（`browserRevertFlow`）：diff26（items19/upgrades3/rarities2/loc2）→ 右键强化表一键回退 3，保留 items19/rarities2/loc2 → 保存：upgrades 回 baseline、其他保留、diff23、dirty=false → 回退物品表 19（48 件/304 loc、新增行 custom_1..3 移除、星级+通用 loc 保留、catalog accent 派生保留）→ 回退星级 2 → 回退本地化 2 → 全部 diff0、侧栏「与 HEAD 一致」但 dirty=true → 保存 baseline → 再改 4665、提交自动 push 成功；basePrice 与 nameEn 独立回退（改 2 格回退 1 格只剩另 1 格）；EN 菜单同步/回退共存、未改隐藏；未改非 EN 右键不被 preventDefault；共享类别 zh/en 回退同步两行（diff6→3→0，en 回 Designer Toys）；rarity accent/baseWeight 单格回退；通用 loc zh/en 单格；新增物品 glyph 回退移除整行+独占 loc（17→1→0）；新增通用词条 zh 回退移除整条（305→304）；全程无 pageerror/console error。
- Core 纯测试覆盖 `revertTable`（items/upgrades/consumables/rarities/localization 各表、共享 loc、新增/删除行、保留其他表）、`cellRevertInfo` / `revertCell`（原生/loc 单语言/共享/added 行/只读拒绝等）。
- 真实 61918 页面（pid 63920，HEAD `220e879`，不保存）：校验通过、50 件/310 本地化（表内 165 / 通用 145）、`gitChange=0`；只改内存 i301 basePrice 4660→4665 → `gitChange=1`、侧栏「物品表 1」；右键侧栏物品表：菜单 `物品表 · 1 项变更（含绑定本地化） / ↩ 一键回退「物品表」到 HEAD`；右键该格：`i301 · 复古游戏卡带 · 固定价值 basePrice · 旧：4660 → 当前：4665 / ↩ 一键回退该单元格到 HEAD`；点回退 → 值 4660、`gitChange=0`、侧栏「与 HEAD 一致」、toast `已回退「固定价值 basePrice」到 HEAD`、`pageErrors=[]`。截图 `real-page-table-revert-menu-0210.png`、`real-page-cell-revert-0210.png`，JSON `real-page-probe-0210.json`。未保存、数据未改。

## 4. 运行时 / Release / 包（0.2.10，用户最新数据）

- 版本：ProjectSettings / Test021 / LocalQA builder 均 0.2.10；运行时 C# 与 0.2.8 相同（热重载 API + 自定义 icon）；数据换成用户最新 50 件 / 310 本地化。
- 0.2.10 QA 1600（真实最新数据）：**173 PASS / 2 FAIL / 0 WARN / 0 溢出**。两 FAIL 均为旧品牌硬编码断言：`开始页：品牌+tagline保留…`、`游园会首页…独立字标…`——要求烘焙 `Marquee` 字标/「亿万娃娃屋」，而用户已把品牌改成「巨型娃娃屋」，代码按 BrandRuntime 显示文字回退 Logo（非功能错误；其余 173 项通过）。`Brand0210-1600` 探针 PASS：窗口标题/场景招牌/顶栏 = 巨型娃娃屋，EN = Giant Dollhouse。0.2.10 未重跑三档/英文/结尾/自由模式全套（运行时 C# 与 0.2.8 相同；0.2.8 的 175×3 等记录继续作为代码基线；最新数据导致品牌旧断言差异已单列如上）。`.tools/economy-tests` 仍 30/5（4 条旧数据断言 + critSell），未改用户数据/旧断言。
- Release：`Succeeded errors=0 warnings=0 bytes=183381086 time=00:00:12.5132213`（`Release-build-0210.txt`）。
- 冒烟（默认全屏，新数据已编译进包）：**`Release0.2.10 smoke: title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`**（`release-0210.txt`）——确认你的改名生效。
- 最终包：`Builds/PlushReserve-v0.2.10-Windows-20261226.zip`；**62,872,282 字节**；SHA256 **`83581c19f9f766c02383ed4f059e561bc823013b7e84f0f7352e55c8abdfd20d`**；168 entries、`testzip=None`、无 QA/构建脚本、`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（首行 `# 巨型娃娃屋 · 晴空绒绒游园会 0.2.10`）、`ThirdPartyNotices/` 完整；内含最新 50 件（i313 篮球 3★ ¥25,000 glyph=basketball + 自定 icon，i613 折扇 fan + icon）及品牌巨型娃娃屋/Giant Dollhouse。
- 真实服务 0.2.10 pid 63920；HEAD 即将随本次功能提交前进（提交后见最终回复）。**你仍需在 Unity 主进程做一次：停 Play → 等编译/必要时 Ctrl+R → 再 Play**；不要继续用 0.2.9 旧 exe 看新数据。
