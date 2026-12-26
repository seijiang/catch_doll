# 0.2.9 验收：提交弹窗改为 DT 风格「左表清单 + 右按行差异网格」

日期：2026-12-26。版本 0.2.9。用户原话：提交时的变更列表不要一个单元格一行，要类似 DT 表——左边显示有哪些改的表，对每个表按行显示该行改了哪些列；只新增一行就给一行新增的行。

## 1. 改了什么

- `Core.diffRows(state, git, diffArg)`（`tools/config-editor/config-core.js`）：仅聚合**原生表字段**（`it.table === 分组 id`），按原生行键聚成行，列的并集按 `DIFF_FIELDS` 原生字段顺序：
  - items/upgrades/consumables：added/changed 按当前 `index`、deleted 按 `rowLabel` 聚合；同一行多个字段 → 一行多列；
  - rarities：按 rarity 行聚合；通用 localization：按 key 聚合 zh/en；
  - 绑定本地化（loc 归 owning 表）**不重复进 rows/cells/columns**；`boundCount = group.count - nativeCount`；网格 header 注明「另有 N 个绑定本地化格随表提交（不在网格重复显示）」。提交仍按原逻辑包含这些绑定本地化格，表级部分提交、自动 push 均不变。
- 提交弹窗（`index.html`/`editor.js`/`editor.css`）：宽 `min(1360px,96vw)`、高 `min(840px, calc(100vh - 40px))`，header/footer 固定，左右两栏独立滚动：
  - **左栏 `#commit-left-panel`**：只列有变更的逻辑表；每个 = checkbox + 表名按钮 + `N 行 · M 列`；点表名只切右栏预览并 `.is-preview` 高亮（不重建 checkbox，不丢提交说明/已选状态）；默认预览第一张有变更表。
  - **右栏 `#commit-diff-grid`**：`table.commit-diff-table`，一行=一条原生记录（`.commit-diff-row` / `data-diff-kind`），首列 `.commit-diff-kind` 新增/修改/删除徽标 + `.commit-diff-rowlabel`（如 `i313 · 新物品 1`）；列=`th.commit-diff-col[data-field]`；格=`td.commit-diff-cell[data-field]`：新值 `.commit-diff-new` 绿底，修改格同时旧值小字 `.commit-diff-old`「旧：…」，新增只有新值，删除只有旧值+已删除；未改列 `—`；长文本截断+title 全量；icon 仅显示「自定义图标 PNG · 约 N 字节」摘要（title 也不出现 data URL）。
  - 旧 `.commit-change` / `.commit-changes` / `.commit-change-kind` 逐格列表已完全移除（DOM 检查=0）。提交说明、取消/提交、Esc/遮罩、校验错误、表级 checkbox、自动 push 成功→已同步、push 失败→banner+「推送到远端」重试全部保留。

## 2. 工坊验证（Chrome 实跑）

- **Chrome 全量：856 通过 / 0 失败 / 0 跳过 / 总 856**（`verify-report-029.json`，version 0.2.9，`browserEvidence` 12 张截图）；`--no-browser`：663 通过 / 0 失败 / 2 跳过（总 665）。真实数据只读哈希/HEAD guard：HEAD 前后均 `af1d590`、49 件/307 本地化未变。测试全程 AI mock、临时 `--root` + base48 fixture + 临时 bare remote，无真实网关/真实 push。
- 新覆盖：
  - 核心：①新增 1 行物品 → 1 行 · 10 原生列（+6 绑定，总 diff 16）②新增 2 行 → 2 行 ③强化 name+nameEn+step（含绑定 loc）→ 1 行 3 列、无 `key=` 重复行 ④星级 accent+baseWeight → 同 3★ 行 1 行 2 列 ⑤通用 loc zh+en → 1 行 2 列 ⑥混合修改+新增+删除 → 3 行、10 列并集、未改列 `—`、旧/新值。
  - Chrome：默认预览物品表 1 行 5 列（name / nameEn / desc / glyph / icon，另有 3 绑定）；点左栏切星级 1 行 2 列、强化 1 行 3 列、本地化 1 行 1 列并切回，勾选/说明保留；**插入 1 行物品 → 左栏「1 行 · 10 列」、右栏仅 1 条 added 行 `i313 · 新物品 1`、10 个新值格**（id/星级/中文名/English name/类别/English category/basePrice/中文描述/English description/glyph），6 绑定只在 header 提示；新增 2 行 → 2 条；混合修改 i301（basePrice+glyph）+ 新增 i313 + 删除 i302 → 3 行（修改/新增/删除），修改行 8 列 `—`、新增 10 新值、删除 10 旧值+已删除；删除 i301 → 1 行 10 列 deleted + 6 绑定；旧 `.commit-change` DOM=0；1024×768 弹窗在屏内、两栏都在、右侧可横向滚动、按钮/header/footer 可见、页面无横向溢出；自动 push 成功 / 坏 remote 失败保留本地提交 / 点 `#btn-push` 重试 全部回归通过。
- 截图：`browser-commit-modal.png`（DT 两栏网格，多表混合）、`browser-commit-modal-rows.png`（新增行一行多列）、`browser-glyph-placeholder.png` 等 12 张见 `tools/config-editor/evidence/` 与 `verify-report-029.json` 的 `browserEvidence`。

## 3. 真实 61918 页面复核（未保存任何改动）

- 服务重启为 0.2.9（pid 45080）；HEAD `af1d590`；已加载 `物品 49 · 强化 6 · 道具 2 · 星级 4 · 本地化 307（表内 162 / 通用 145）`，校验通过、`gitChange=0`、`#btn-push`「推送到远端（已同步）」禁用。
- 真实页面无头：点 `＋ 新增物品` 一次（只改内存）→ 打开提交弹窗：标题「提交到 Git 并推送」，右栏 `物品表`、`1 行 · 10 列`、note `另有 6 个绑定本地化格随表提交（不在网格重复显示）`；表格 **1 条数据行** `added` / `i313 · 新物品 1` / 10 个原生列：id, 星级 rarity, 中文名, English name, 类别中文, English category, 固定价值 basePrice, 中文描述, English description, glyph；旧逐格列表元素=0；提交按钮「提交所选表并推送」，默认说明 `配表更新 2026-12-26 21:14`；`pageErrors=[]`。截图 `real-page-commit-modal-029.png`、`real-page-probe-029.json`。数据未保存、真实数据仍 49/307。

## 4. 版本 / Release / 包

- 0.2.9 仅改配表工坊静态页面/CSS/JS/config-core/文档/版本号；运行时 C#、数据格式与 0.2.8 相同 → **0.2.8 的运行时回归仍适用**（Final028 三档各 175 PASS / 0 失败 / 0 溢出、英文 0 溢出、Ending/Freemode PASS、`-reloadprobe` PASS、Editor 轮询自动导入 0.57s），0.2.9 未重跑运行时全套；本次只重建 Release 并冒烟。
- Release：`Succeeded errors=0 warnings=0 bytes=183341150 time=00:00:07.8550147`（`Release-build-029.txt`）。
- 冒烟（默认全屏）：`Release0.2.9 smoke: title=亿万娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`（`release-029.txt`）。
- 包：`Builds/PlushReserve-v0.2.9-Windows-20261226.zip`；**62,834,514 字节**；SHA256 **`afa9dbbe405883cabc9bf86f32f826081c841fc0ab177572f7a1a2f76aed5795`**；164 entries（较 0.2.8 少 4 个 `亿万娃娃屋_BurstDebugInformation_DoNotShip` 调试条目，运行文件不缺）、`testzip=None`、无 QA/构建脚本；`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（首行 0.2.9）；`ThirdPartyNotices/` 保留；内含最新 49 件/折扇 icon。
- 已知：旧自动化若依赖 `.commit-change` DOM 需改用 `.commit-diff-row` / `td[data-field]`；绑定 loc 不进网格是刻意设计（header 计数说明，提交仍包含）。`.tools/economy-tests` 的 30/5 状态（用户 6★ 高价触发的 4 条旧数据断言 + 既有 critSell）未改，与 0.2.8 相同。
