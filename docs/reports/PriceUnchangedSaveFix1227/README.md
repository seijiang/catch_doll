# 配表工坊热修：折扇 `price_unchanged` 改 true → Ctrl+S → 页面自动变 false

日期：2026-12-27。范围：配表工坊（`tools/config-editor/serve.py` / `editor.js` / `verify.cjs`）。**游戏运行时未改，0.2.20 包不变。**

## 1. 结论（根因）

**不是当前代码把 true 存错了，而是「新页面 + 旧 `serve.py` 进程」混用。**

- 配表工坊的浏览器静态文件（`index.html` / `editor.js` / `config-core.js`）每次请求都从磁盘读取；但 Python 的 `serve.py` 是 **进程启动时加载到内存**的。
- 更新到 0.2.19/0.2.20 后，之前 12:09 启动的旧 `serve.py`（PID 60640，端口 61918，加载的是 0.2.19 之前的 Python 代码）仍在后台运行。
- 浏览器刷新后拿到的是**新 editor.js** → 所以你能看到 `price_unchanged` 列、也能把折扇改成 `true` 并显示为 true；
- 按 Ctrl+S 时请求发给了**旧 Python 进程**：旧 `prepare_save` 不认识 `price_unchanged`，写盘时直接忽略该字段；回读的 workspace 里没有这个字段 → `copyItemForEdit` 默认 `toBool(undefined)=false` → 页面重新渲染成 **false**。
- 同一旧进程在 **14:32:35** 还曾把真实 `catalog.json` 的 52 个 `price_unchanged` 字段用旧内存数据写没了（旧保存）。已从 0.2.19 提交恢复。
- 这是 `tools/config-editor/README.md` 以前就记录过的旧服务混用坑；本次除重启服务/恢复数据外，新增了**能力握手与旧服务禁写保护**，以后不会静默丢字段。

## 2. 对照复现（隔离副本，不碰真实数据）

`api-old-vs-new.txt`（同一份 catalog 内容、同一组操作：设 i613 true → POST `/api/save` → 读响应/磁盘/重新 GET）：

| 服务端 | GET 是否带字段 | POST 响应 | 磁盘 | 重新 GET |
|---|---|---|---|---|
| 当前 `serve.py`（0.2.21） | 有（初始 true） | `true` | `true` | `true` |
| 旧 0.2.18 `serve.py`（`ba2c300^`） | **字段不存在** | **字段不存在** | **字段不存在** | **字段不存在**（页面默认 false） |

真实 Chrome（1600×1000，`editor_repro_browser.cjs`）：

- **新服务**（`chrome-new-server.log`）：初始折扇 `false` → 下拉改 `true`（state true、dirty）→ 模拟 Ctrl+S → 页面 `state=true` / `<select>=true` / dirty=false / 摘要「已保存 … 52 物品 … 278 本地化」/ 磁盘 `true` / pageErrors=[] / 旧服务横幅隐藏。
- **旧服务 + 新页面**（`chrome-old-server-guard.log`，用旧 serve.py 同目录加载新页面模拟）：加载后 `server:null`，页面顶部显示旧服务警告；改 `true` 后 Ctrl+S → toast「配表服务是旧版：未保存，请重启配表工坊」，`dirty=true`、state/select 仍 `true`、**不写盘**。不再出现设 true→保存→变 false 或静默丢字段。

## 3. 处理与现状

1. 已停止 12:09 遗留的旧 `serve.py`（PID 60640）。
2. 已从 HEAD（`ba2c300`）恢复真实 `catalog.json`：52 件都含 `price_unchanged`，**仅 i613 折扇 = true**（恢复后 `serve.py --check` 通过：52 件 / 49 类 / 4 星 / 6 强化 / 2 道具 / 预期 1 亿 / 本地化 278）。
3. 已在 **61918** 启动最新版服务：`appVersion=0.2.21`、`pid=75488`、`features=["price_unchanged"]`，GET `/api/data` 中 `i613.price_unchanged=True`。浏览器在旧页面按 **Ctrl+F5**（或新开 `http://127.0.0.1:61918/`）即可使用；若你是用 `打开配表工坊.cmd` 在其它端口开的，请关掉那个旧窗口后重新双击。
4. 防呆代码：
   - `serve.py`：`/api/data` 的响应与 `/api/health` 均返回 `server = {appVersion:"0.2.21", pid, features:["price_unchanged"]}`（`_data_response` 同时服务 GET、保存响应、提交响应）。
   - `editor.js`：`serverInfo` 从 `resp.server` 读取；页面加载、`save()`（含 Ctrl+S）、`commit()` 都检查 `server.features` 是否含 `price_unchanged`。缺失时显示持久错误横幅（说明旧服务会丢掉该列、如何重启 + Ctrl+F5），并**拒绝保存/提交**（不发 `/api/save`），不会丢数据；用重启后的新服务刷新/重新载入后警告自动消失并恢复正常保存。`window.__configEditor.getServerInfo` 供测试读取。
   - 未改运行时 C#/`catalog.json` 内容（仅恢复被旧服务抹掉的字段）；未重新出游戏包。

## 4. 自动化回归

`verify.cjs` 新增（`**756 通过 / 0 失败 / 3 跳过（总 759）**（新增 7 项：server 能力标记×2、editor.js 防呆静态×1、price_unchanged true 的 HTTP 保存/响应/磁盘/GET 回读/恢复×5）`）：

- GET `/api/data`：`server.appVersion=0.2.21` / `features` 含 `price_unchanged` / `pid`。
- `/api/health`：`appVersion` / `features` 同步断言。
- `editor.js` 含 `serverSupportsPriceUnchanged` / `STALE_SERVER_PRICE_MSG` / 「当前页面已禁止保存/提交」静态断言。
- HTTP 真实保存：fixture 物品 0 `price_unchanged:false→true` → POST `/api/save` → 响应 true、磁盘 true、字段位于 `basePrice` 后（index 5）→ GET 回读仍 true → 恢复 false 并校验 `catalog.json` 字节回到基线（后续 749 项在干净基线上继续）。
- 验证脚本输出见 `verify0221-fieldfix.log`；`tools/config-editor/verify-report.json` 已刷新。浏览器侧新增验证为本报告第 2 节的两段 Chrome 脚本（未并入 verify 的三段无头浏览器全量流程；本轮未跑那 3 段全量）。

## 5. 证据文件

- `api-old-vs-new.txt`：当前/旧 serve.py 的 GET-POST-磁盘-回读逐项对照。
- `chrome-new-server.log`、`chrome-old-server-guard.log`：Chrome 抓取输出。
- `editor_repro_browser.cjs.txt`：浏览器复现脚本（隔离副本 + 模拟 Ctrl+S）。
- `verify0221-fieldfix.log`、`verify-report.json` 刷新（见仓库）。

## 6. 以后遇到

改 `serve.py` 后必须**重启**配表工坊服务（只刷新页面不够；静态 JS/CSS 刷新即可生效，所以会出现「新页面+旧服务」）。新版页面发现旧服务会红条提示并禁止保存；按提示关掉旧窗口、重新运行 `tools/config-editor/打开配表工坊.cmd`，再 Ctrl+F5。不要无视横幅在旧进程上继续保存。
