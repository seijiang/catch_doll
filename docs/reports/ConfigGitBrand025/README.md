# 0.2.5 工程同步修复、配表 Git 提交与品牌全链路验收

日期：2026-12-26。版本 0.2.5。QA 用产品 `FairgroundCheck20261225` 与独立测试副本；未触碰正式玩家存档。

## 1. 工程与 0.2.4 包为什么看起来不一致

- 0.2.4 的 zip 在 13:54 生成；用户在网站保存的改名在 14:54 才写入 `Assets/Resources/Config/game-config.json` 与 `localization.json`（`狂热幸运券 (下15抽)` → `狂热幸运券 `；`Fever Ticket (15 pulls)` → `Fever Ticket`），旧 zip 自然没有。
- 主 Unity Editor pid 69936 自 12-25 21:26 一直开着；日志显示它加载过旧备份场景并进入过旧 Play。退出/保存时，编辑器把旧内存的 `ProjectSettings.asset` 写回成 `bundleVersion: 0.1.0`、`fullscreenMode: 3`（Windowed）；同时 `game-config.json`/`localization.json` 虽已落盘，旧 Play 的静态配置不会热更新。
- 处理：保留用户改名；0.2.5 将工程设置恢复为 `bundleVersion 0.2.5`、`fullscreenMode 1`（默认全屏），并重新打包。**建议用户先停止 Play 并重启一次 Unity Editor**，避免旧进程再次把旧内存设置写回。
- 0.2.5 的 key 化 `localization.json` 已把用户的 `狂热幸运券 ` / `Fever Ticket` 作为 304 条之一保留（`key` 与 `zh` 均为 `狂热幸运券 `）。

## 2. 本地化 key 化 + 中文可编辑（运行时已实测）

- `localization.json` 新 schema：`{"entries":[{"key","zh","en"}]}`，304 条，`key` 稳定；`builtin-keys.json` 为 304 个 key；`translation-memory.json` 305 条。
- 运行时 `GameLocalization` 加载：`_enByKey` / `_zhByKey` / `_enByZh`；中文模式下 `Translate(key)` 返回可编辑的 `zh`，英文模式优先 key 对应 `en`，也支持表格改中文后按当前文本（`_enByZh`）取英文；C# 内置词典保留为未覆盖回退/动态片段规则。
- 运行时实测（测试副本改 `开始游戏` 的 zh → `开始冒险`，brand → `超级娃娃屋` / `Super Dollhouse`）：
  - `配置加载 loaded=True … 本地化覆盖=3 开始=开始冒险`
  - 中文开始页：标题「超级娃娃屋」、按钮「开始冒险」（`zh-edit-start.png`）。
  - 切英文：标题 `Super Dollhouse`、按钮仍 `Start Game`（`zh-edit-start-en.png`）——改中文不改 key 的英文。
- 中文 1024/1600/1920 全量回归各 **175 PASS / 0 FAIL / 0 溢出 / 0 error**；英文 1024/1600 无溢出（见 `cn-*-log.txt`、`english-*-log.txt`）。

## 3. 品牌名「亿万娃娃屋」全链路同步

改本地化表 `key=亿万娃娃屋` 的 zh/en 后，运行时同步：

| 位置 | 验证结果 |
|---|---|
| 开始页标题 | 烘焙 Marquee 图隐藏，文字回退显示 `超级娃娃屋`；英文 `Super Dollhouse` |
| 顶栏品牌 | `Brand` 文本 = `超级娃娃屋` |
| 场景后墙主标题、门头品牌字 | 2 个世界 TMP 文本 `招牌主标题`、`门头品牌字` 均为 `超级娃娃屋`（`AppliedSceneTexts=2`） |
| 结尾揭示画面品牌 | `EndingSequenceUI` 同规则：IsBrandCustomized 时隐藏 Marquee 改用文字（与开始页同一本地化 key） |
| 抽卡界面品牌小字 | 使用同一 key `亿万娃娃屋`，随 LocalizedText 同步 |
| Windows 窗口标题 | 中文 `超级娃娃屋`；切换英文后 `Super Dollhouse`；回中文后 `超级娃娃屋` |

日志：`brand-1600-log.txt`、`zh-edit-logo.txt`；截图：`brand-start.png`、`brand-start-en.png`、`brand-roam.png`、`zh-edit-start.png`、`zh-edit-start-en.png`。
不随品牌改的边界：`PlushReserve.exe` 文件名、Unity productName / 存档目录（保持 `亿万娃娃屋` 以兼容旧存档）、场景编辑视图里的烘焙字（进 Play/构建后替换）。

## 4. 网页配表工坊新增

- **左侧本地修改侧栏**：与 git HEAD 逐格比较，列出表/行/字段 old→new（含未保存与已保存未提交）；点击可跳转单元格；显示分支、HEAD、待提交计数；无修改显示「与 HEAD 一致」。
- **未提交高亮**：工作区值 ≠ HEAD 的单元格加高亮；未保存另有 dirty 状态；提交后清空。
- **提交到 Git**：填提交说明 →「提交到 Git」：校验+保存工作区 → 只 `git add` + `git commit --only` 三份数据文件；不带入其它 staged/working 文件；不 push；返回 commit hash；刷新 HEAD 基线。
- **中文可编辑 + 英文按中文同步**：本地化表 `key | 中文文本 | English`；英文格有 `↻` 按钮与右键「按中文同步英文」；按翻译记忆查找，无匹配只提示不清空；不是机器翻译。
- **glyph 图标**：物品表 glyph 列显示 8×6 图集真实缩略图，随 glyph 变化；不复制 atlas JS。
- 配表工坊验证：`tools/config-editor/verify-report.json`（2026-12-26T07:41:02Z）**443 passed / 0 failed / 0 skipped**，其中无头 Chrome 90 项；截图见 `tools/config-editor/evidence/`（7 张，已同步到本目录：`browser-glyph-sidebar.png`、`browser-context-menu.png`、`browser-committed.png`、`browser-localization.png`、`browser-items-sidebar.png`、`browser-after-save.png`）。真实工程数据哈希在验证前后一致；真实 git HEAD 验证前后仍为 `365cc95`（子任务未提交）。
- 独立 HTTP/Git 复核：`config-editor-git-proof.txt`（临时 git 仓库：只提交改动数据文件，无关 staged 文件仍在暂存区，空消息 400、无变更 409、不 push）。

## 5. 回归与构建

- 新 key 化数据下中文 1024/1600/1920 各 175 PASS、0 FAIL、0 WARN、0 溢出、`结束 错误=0`（`cn-*-log.txt`）；英文 1024/1600 0 溢出（`english-*-log.txt`）。
- 结尾（`ending-1600-log.txt`）：触发/立即写盘/重读/ESC+Tab+暂停锁定全 True；结束 nextGoal=True、goal=「新目标 ¥1,000,000,000 · 10.00%」、mode=FreeRoam、control=True；PASS；9 张 ending 截图无文字溢出。
- 自由模式（`freemode-1600-log.txt`）：存档 escaped=True money=100000000、按钮=自由模式；进入后 noEnding=True、goalVisible=False、只显示金额；PASS。
- 正式 Release 构建与启动冒烟见 `release-025.txt` / 交付说明。

## 6. 验证后用户反馈：校验报旧内置 key 错误 +「未连接至 Git」

- 现象截图：校验结果 `1 项错误`，`内置词条不可删除：key="狂热幸运券 (下15抽)"`；左侧 `未连接至 Git`。
- 排查：配表服务进程 **PID 67400**，启动于 **14:47:20**（0.2.5 更新之前），命令行 `python serve.py --port 0 --open`，监听 `127.0.0.1:61918`。它内存里仍是旧 `builtin-keys`（含旧 key `狂热幸运券 (下15抽)`）与旧 API：
  - `GET /api/health` 返回 `version: 1`（无 `memoryCount`/`atlasAvailable`）
  - `GET /api/data` 的字段只有 `ok, catalog, config, localization, meta`，**没有 `git`、`schemaVersion`**
  - `GET /api/git/status` → 404
  - 浏览器是磁盘上的新前端 JS（有侧栏/同步按钮），旧后端 + 新前端混用 → 旧 key 校验错误 + Git 未连接提示。配表数据本身没坏（`serve.py --check` 通过，304 条）。
- 处理：停止旧 PID 67400，在原端口 `61918` 启动当前 `serve.py`（新 PID 46872）。
  - `/api/health`：`version=2 builtin=304 memory=305 atlas=True`
  - `/api/data`：`schemaVersion`、`git` 均存在；`git.available=True branch=main head=d0c9ee0 baseline=True`
  - `/api/git/status`：`ok=True available=True`
  - 无头 Chrome 实际打开 `http://127.0.0.1:61918/`：`校验结果=通过`、`validationList` 为空、Git 提示 hidden、`main @d0c9ee0`、`本地修改 0`、`与 HEAD 一致`、`与磁盘一致`、144 个同步按钮、48 个 glyph 预览、`pageErrors=[]`；截图 `real-page-after-restart.png`。
- 以后若再遇到：关闭旧「配表工坊」控制台窗口 → 重新双击 `打开配表工坊.cmd` → 浏览器 Ctrl+F5（或打开新标签页）；排查说明已写进 `tools/config-editor/README.md` 第九节。
- 最终包：`PlushReserve-v0.2.5-Windows-20261226.zip`，SHA256 `3d4f9c6ca011529cd178461c90ad0e4bdaaa7ff8fe2b510f2f95c5a194e12991`。
