# 0.2.8 验收：保存后 Unity 自动更新、提交自动 push、唯一 glyph 占位

日期：2026-12-26。版本 0.2.8。模型红线不变：AI 仍只用 `deepseek-flash`，本轮没有新的 AI 调用/没有使用其他模型。

## 1. “保存并提交后项目没更新”的诊断

- 真实工程数据已更新：19:39 写入 49 件、i613 折扇（6★ ¥19,371,213、glyph=`fan`、icon data URL 58,458 字符、custom_1..3 英文已改）。用户在本地提交了 **`b6cdd62 添加折扇`**，但旧版只 `git commit` 不会 push → 当时 `git status` 显示 `main...origin/main [ahead 1]`，`origin/main` 仍在 `3500104`。**数据没有丢**。
- Unity 侧：主 Editor 进程 pid 69936 从 12-25 一直开着；`Library/ScriptAssemblies/Assembly-CSharp*.dll` 还是 **2026/12/25 21:24**，Play 里的静态 `CollectibleDatabase` / `GameConfig` / `GameLocalization` 只在启动时加载一次 Resources。所以网页改了磁盘，旧 Play 仍显示旧数据。
- 修复：0.2.8 把用户本地提交 `b6cdd62` 推上 origin（用新的 `/api/push`，`ahead 1 → 0`，`origin/main = b6cdd62`）；并新增 Unity Editor 自动监听 + Play 热重载（见下）。真实服务已重启为 0.2.8（pid 42924）。

## 2. Unity 自动更新（C#）

- 新增 `Assets/Scripts/Editor/ConfigAutoRefresh.cs`（`[InitializeOnLoad]`，meta GUID 独立）：
  - `EditorApplication.update` 每 0.35s 检查 `Assets/Resources/Catalog/catalog.json`、`Assets/Resources/Config/game-config.json`、`Assets/Resources/Config/localization.json` 的 mtime+长度，变化后防抖 0.25s；
  - `AssetDatabase.ImportAsset(ForceUpdate)` 三份 JSON + `AssetDatabase.Refresh(ForceUpdate)`，**EditMode 自动导入**（下次 Play 直接用新数据）；
  - **Play 中**在导入后用 `EditorApplication.delayCall` 调 `ReloadInPlay`：`CollectibleIconFactory.ClearCache` → `CollectibleDatabase.ReloadFromResources()`（先解析+校验，失败保留旧目录）→ `GameConfig.Apply(...)` → `GameLocalization.ReloadConfigOverrides()` → `GameBootstrap.Instance.RefreshAfterConfigHotReload()`（重建商店行；活动图鉴/HUD 用新目录重算）。无需退出 Play / Ctrl+R；
  - 非法 JSON/校验失败：`LastStatus`/警告日志，保留旧配表；菜单「亿万娃娃屋 / 立即热重载配表」可手动触发。
- 运行时新增 API：`CollectibleDatabase.ReloadFromResources()`、`CollectibleIconFactory.ClearCache()`、`GameLocalization.ReloadConfigOverrides()`、`GameBootstrap.RefreshAfterConfigHotReload()`、`GameHUDController.RefreshAfterConfigHotReload()`；`GameHUDController` 会 `GalleryUI.Clear` 后重建商店行（旧 `EnsureShopContent` 的缓存不会锁住旧名称/描述）。
- **实测证据**：
  - EditMode Editor batch `FairgroundBuild.AutoRefreshImport` → exit 0，`autorefresh-force-import.txt`：`已自动导入 Unity（EditMode），下次 Play 生效：19:48:44`；Editor 日志 `[ConfigAutoRefresh] 配表已自动导入 Unity；EditMode 下次 Play 生效（无需 Ctrl+R）`。
  - **轮询自动检测**（不调 ForceReload）：Editor batch 启动后只 touch `catalog.json` mtime → `autorefresh-watch-editmode.txt`：**`WATCH_OK elapsed=0.57s 已自动导入 Unity（EditMode）`**（exit 0）。
  - **运行时热重载 API**（真实 49 件 / i613 / fan / icon 数据，PlayerQA `-reloadprobe`，exit 0，`reload-api-1600-log.txt`）：
    - 前：`物品=49 i613=折扇 glyph=fan iconLen=58458 rarity=6 price=19371213 sprite=CustomIcon_i613 384x384 缓存=49`
    - `ReloadFromResources err='' 物品=49 … sprite=CustomIcon_i613 384x384 缓存=1`
    - `GameConfig loaded=True err='' 本地化覆盖=4 hudRefresh=True hudErr=''`
    - `PASS 运行时配置热重载 API：49 件 / i613 折扇 glyph=fan / CustomIcon_i613 384 PNG / 强化/本地化重载 / HUD 刷新无异常`
  - **限制（如实）**：完整的 GUI Unity Play 内“网页保存 → 轮询 → ReloadInPlay → HUD 刷新”交互链路未做端到端自动化（batch 下 `EditorApplication.EnterPlaymode` 测试超时）；上面的 EditMode 轮询自动导入和运行时重载 API 是分开实测通过的。**用户主 Unity 仍是 12-25 的旧程序集**，首次需切回 Unity 窗口让它编译一次新脚本（若正在 Play 需先停这一次 Play；若未自动编译按一次 Ctrl+R）；之后网页保存/提交即自动，无需再手动。独立打包 exe 的 Resources 已烘焙，不能随网页自动变，仍需重新构建（0.2.8 包已带最新 49 件/图标）。

## 3. 网页 0.2.8（tools/config-editor）

- **Chrome 全量：826 通过 / 0 失败 / 0 跳过 / 总 826**；`--no-browser` 651 通过 / 0 失败 / 2 跳过；version 0.2.8；`browserEvidence` 11 张（含 `browser-push-failed.png`、`browser-push-synced.png`、`browser-glyph-placeholder.png`）。verify 用自包含 base48 fixture + `%TEMP%` 临时 git 仓库 + 临时 bare remote；不依赖真实 49 件数据、不向真实仓库 push/commit、不触真实 AI 网关（mock）。
- 自动 push（`/api/commit`）：本地按表 `--only` commit 后自动普通 `git push`（≤60s，不 force/pull/rebase）。成功 `commit.pushed=true`、toast「已提交并推送：short · message」、侧栏按钮变「已同步」；Chrome 实测成功 commit→origin bare 前进。
- **push 失败**：本地 commit 保留、`ok:true` + `commit.pushed:false,pushError`，toast/banner「已本地提交 short，但 push 失败：…」；`git.ahead=1`、侧栏 `#btn-push` 显示「推送到远端（待推送 1）」；修好 remote 后点击重试 → toast 已推送、ahead 0、bare 前进且 HEAD 不变。新增 `POST /api/push`（不 commit；无 upstream 409 / push 被拒或网络 502）；`GET /api/data` git 增加 `ahead/upstream/hasUpstream`。Chrome + HTTP 测试覆盖成功/坏路径/pre-receive 拒绝/重试/此前 unpushed 一并推/无 remote。
- 真实 `/api/push`（pid 42924）：`ahead=1` → `ok=true pushed=true head=b6cdd62 ahead=0`；`origin/main=b6cdd62`，真实页面随后 `@b6cdd62`、`gitChange=0`、push 按钮「推送到远端（已同步）」禁用。
- **glyph / 图标名**：`glyph` 是图集键/唯一占位名，不是文件名；`icon` 是 catalog 内嵌 data URL（无单独文件）。`nextPlaceholderGlyph` 在新增/右键插入时取 `custom_icon_N`（最小未用，避开所有现有 glyph 与 48 图集键）；非图集 glyph 预览 `is-unknown` + 「待生成图标」占位（title 说明占位）；已有 glyph（含 fan/cassette）不改；glyph 仍可编辑、校验只要求非空。Chrome 测试 `custom_icon_1 → custom_icon_2` 递增、新增与插入下一行/最后一行都成立、已有行 glyph 保留、占位预览和 icon 生成后覆盖显示。
- 真实页面无头复核（`real-page-probe-028.json`，未保存）：校验通过；已加载 `物品 49 · 强化 6 · 道具 2 · 星级 4 · 本地化 307（表内 162 / 通用 145）`；`@b6cdd62`、diff 0、侧栏「与 HEAD 一致」；`#unity-note` 新提示（自动导入/Play 热重载/首次编译）；点 `＋新增物品` 两次：i313/`custom_icon_1`、i314/`custom_icon_2`，预览 `glyph-preview is-unknown`（待生成图标）；提交弹窗标题「提交到 Git 并推送」、按钮「提交所选表并推送」、说明含自动 push；`pageErrors=[]`。截图 `real-page-items-028.png`、`real-page-commit-modal-028.png` 在上一目录 `docs/reports/EditorAI027/`（同次真实页面验证产物）。真实数据在探测中未保存、未改。

## 4. 运行时回归（0.2.8，真实 49 件 + i613 图标）

- `Final028-{1024,1600,1920}`：各 **175 PASS / 0 FAIL / 0 WARN / 0 溢出**（`final-cn-*-log.txt`；退出 0）。
- `EnglishFinal028-{1024,1600}`：**0 溢出**（17 行日志/档）；`Ending028-1600` **PASS**；`Freemode028-1600` **PASS**（Ending 前按之前流程备份/清空 QA 专用 `FairgroundCheck20261225` 存档，不碰正式存档）。
- 自定义图标/重载：`CustomIcon_i613 384×384`，缓存 49 → 清空 → 重载后 1 → 再取全部 49；`ReloadFromResources` err=''；HUD 刷新无异常。默认 48 件 0.2.7 的 175×3 仍保留为历史证据。
- `.tools/economy-tests`：本次没有改经济断言或用户数据；用户 i613 的高价仍使旧断言为 30 通过 / 5 失败（4 条依赖默认 48/价格带/EFC 常量的旧断言 + 1 条既有 critSell），如实保留。配表校验（真实页面/`serve.py --check`）=通过。

## 5. 最终 Release / 包

- Release：`Succeeded errors=0 warnings=0 bytes=183341150 time=00:00:10.0511167`（`Release-build-028.txt`）；`Assembly-CSharp.dll` 含 `ReloadFromResources` / `RefreshAfterConfigHotReload` / `ReloadConfigOverrides`，不含 `ConfigAutoRefresh`（Editor 脚本）/`PresentationTour`/`FairgroundBuild`；`app.info`=`Plush Reserve / 亿万娃娃屋`。
- 冒烟（默认全屏）：`Release0.2.8 smoke: title=亿万娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`（`release-028.txt`）。
- 包：`Builds/PlushReserve-v0.2.8-Windows-20261226.zip`；**62,835,988 字节**；SHA256 **`49bc07c12615b2f1764a9ba066ce7c34ec4435ed4e93405861e8abbfc043c29b`**；168 entries、`testzip=None`、无 QA/构建脚本；`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（首行 0.2.8）；`ThirdPartyNotices/` 完整保留。
- 包内已经是用户最新数据：49 件、i613 折扇 glyph=fan + 自定 icon。历史 0.2.6/0.2.7 包仍在 Builds。
- 真实服务 pid 42924（0.2.8）；原 Unity 主进程 69936 需一次性编译新脚本后热重载生效（见 §2 限制）。
