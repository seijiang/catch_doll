# 亿万娃娃屋 · 藏品配表工坊（tools/catalog-editor）

离线可用的本地配表网站：编辑 48 件藏品的名称、描述和游戏同款图标，实时校验、实时计算期望经济、导出 JSON / CSV / 单张 PNG、导入 JSON 还原，并可通过轻量本地服务器把结果直接写回工程 `Assets/Resources/Catalog/catalog.json`。

页面本身**零外部依赖、无 CDN、无外网请求**；`serve.py` 仅使用 Python 3 标准库。

## 目录内容

| 文件 | 说明 |
|---|---|
| `index.html` | 页面入口（离线双击即可打开） |
| `editor.css` | 亿万娃娃屋配色样式（墨绿/酒红/黄铜/奶油白） |
| `editor.js` | 页面交互：搜索/星级筛选/编辑/实时校验/经济面板/导入导出/写回 |
| `catalog-core.js` | 纯逻辑核心：校验、价格带、期望经济、JSON/CSV 序列化（浏览器与 Node 共用） |
| `catalog-data.js` | 离线内嵌当前目录（`window.CATALOG_DATA`），由 `serve.py` 同步生成 |
| `catalog.json` | 工程 `catalog.json` 的镜像，供本地服务器模式读取 |
| `打开藏品工坊.cmd` | Windows 双击启动，自动选择可用的本机端口并打开浏览器 |
| `catalog-atlas.js` | 游戏原图集的离线副本。启动本地服务或执行 `--sync-only` 时自动从工程同步 |
| `serve.py` | 本地服务器：静态页面 + 启动同步 + `POST /api/save` 写回工程 + 服务端二次校验 |
| `verify-logic.cjs` | 纯逻辑验证（Node，无第三方包；可与 .NET 纯逻辑输出交叉比对） |
| `verify-browser.cjs` | 无头浏览器验证（本地 Chrome/Edge + 本机 puppeteer；不修改正式工程文件） |

## 打开方式

### 方式一：本地服务器（推荐，可一键写回工程）

Windows 已安装 Python 3 时，双击本目录的 `打开藏品工坊.cmd` 即可。编辑时保留命令行窗口。保存后重新进入 Unity Play 即可看到改动，已打包的游戏需要重新构建。调整已有物品时建议保留 ID，避免影响旧存档的图鉴关联。点击「换图」可选择现有 48 幅图标，主色、副色仅对后备绘制生效。

```powershell
# 在工程根目录执行（Windows PowerShell / PowerShell 7 均可）
python tools/catalog-editor/serve.py
# 浏览器打开 http://127.0.0.1:8765/
```

- 顶部徽标显示「本地服务器模式 · 可写回工程」，「保存回工程」按钮可用。
- 点击「保存回工程」后：
  1. 服务端对提交的目录做一次完整校验（与 `CollectibleDatabase.ValidateCatalog` 规则一致）；
  2. 校验通过 → 原子写入 `Assets/Resources/Catalog/catalog.json`（UTF-8、无 BOM、2 空格缩进、末尾换行，与 `CollectibleDatabase.ExportCatalogJson()` 逐字一致）；
  3. 同步本目录 `catalog.json` 镜像与离线内嵌 `catalog-data.js`；
  4. 页面提示写回路径与字节数。刷新页面后会读取新 `catalog.json`。
- 校验不通过时按钮禁用；即使绕过页面直接 `POST /api/save`，服务端也会返回 400 错误列表且不写文件。
- 可选参数：`--port 9000`、`--host 127.0.0.1`、`--catalog <path>`（默认指向工程）、`--sync-only`。
- 服务器只监听 `127.0.0.1`，仅用于本机配表。

### 方式二：离线文件模式（双击 `index.html`）

- 直接双击 `index.html`（`file://`）：页面使用 `catalog-data.js` 内嵌数据，徽标显示「离线文件模式 · 下载/导入可用」。
- 编辑、校验、经济面板、导入 JSON、导出 JSON / CSV 全部可用；「保存回工程」按钮禁用。
- 导出的 `catalog.json` 与工程格式逐字一致，可手动复制替换 `Assets/Resources/Catalog/catalog.json`；随后运行一次
  `python tools/catalog-editor/serve.py --sync-only` 同步镜像和内嵌数据（或直接使用方式一保存）。

## 页面功能

- **顶部概览**：校验状态；`ExpectedFullClearBase`；`1 亿 + 全部升级成本` 及 `1.15×` 需求；余量与比值是否满足。
- **固定价值与形态期望**：3★–6★ 的 `basePrice`（固定价值）最小–最大值区间、期望单件面价（该星固定价值均值）、相邻星级缝隙校验（`max[r] < min[r+1]`）；三形态（普通 3★+ / 优质 4★+ / 稀有 5★+）生成占比与期望单件。
- **全部升级成本**：与 `GameStore.UpgradeDefs` 同步的 6 项升级初始成本、每级倍率、等级与总成本。
- **搜索**：按 ID / 名称 / 类别 / 描述 / glyph / 颜色 / 星级模糊过滤。
- **星级筛选**：全部 / 3★ / 4★ / 5★ / 6★。
- **表格编辑**：id、rarity、name、category、basePrice（固定价值）、desc、glyph、accent、sub 全部可编辑；每行显示游戏图集缩略图，可点击「换图」从 48 幅图中选择并同步 Glyph，点击「PNG」导出当前 384×384 图标；颜色可用取色器或 `#RRGGBB` 文本。表格未修改时 `basePrice` 即卡片面价（`valueMult=1`）。
- **实时校验**（与 C# 规则对齐）：
  - 目录必须恰好 48 件；
  - `id` 非空且唯一；
  - `name` / `category` / `desc` / `glyph` 非空（缺字即空 `glyph`）；
  - `rarity` 为 3–6 的整数；`basePrice` 为正整数；
  - `accent` / `sub` 为 `#RRGGBB`；
  - 3–6★ 每档至少 1 件；相邻星级价格带不重叠：`bandMax[r] < bandMin[r+1]`（3★<4★<5★<6★）。
  - 问题字段标红，顶部显示问题数量与列表；校验通过前无法写回工程。
- **编辑**：`desc` 在卡面/藏品详情可读；每件 1–2 句完整中文描述。修改后显示「有未保存修改」。
- **导出 JSON**：下载 `catalog.json`，内容与 `Assets/Resources/Catalog/catalog.json` 格式逐字一致（未修改时字节级相等）。
- **导出 CSV**：下载 `catalog.csv`，UTF-8 BOM + CRLF、表头 `id,rarity,name,category,basePrice,desc,glyph,accent,sub`；含逗号/引号/换行的字段正确加引号转义。
- **导入 JSON**：选择 `{ "items": [...] }` 结构的 JSON 还原整张表（支持先前导出的 JSON；结构与校验错误会提示）。
- **重新载入**：放弃当前修改，重新读取 `catalog.json`（服务器模式）或内嵌数据（离线模式）。

## 校验与数值口径

与游戏代码保持同一口径（`Assets/Scripts/Data/CollectibleDatabase.cs`、`GameStore.cs`）：

- **固定物品价值（2026-12-16 改版）**：同一物品在任何形态/星级下限/批次/开卡下价值固定；目录里的 `basePrice` 就是该物品的固定价值，也是 `valueMult = 1` 时的卡片面价。
- `RollItem` 只随机抽取星级与物品，不再随机成色（condition）与行情抖动（jitter）；`PullResult.condition` 保留为中性占位（`id="fixed"`、`label=""`，不参与定价与显示），`isCrit` 仍按原概率逐件判定，暴击整批加价机制不变。
- **卡片面价**：`finalPrice = round(物品固定价值 basePrice × valueMult)`；同一物品在同一 `valueMult` 下永远同价。`valueMult` 取自 `valueMult` 升级（Lv0 = 1，每级 +0.26，满级 4.9）。
- **固定价值区间**：`bandMin[r]`/`bandMax[r]` 取该星级所有物品 `basePrice` 的最小/最大值；必须满足 `bandMax[r] < bandMin[r+1]`（3★<4★<5★<6★）。在同一 `valueMult` 下，任何高星物品面价都高于任何低星物品。
- **形态**：普通（3★ 下限，世界占比 85%）/ 优质（4★ 下限，12%）/ 稀有（5★ 下限，3%）；只过滤星数池，不改价格/权重/暴击。
- 基础星数权重：3★ 64 / 4★ 25 / 5★ 9 / 6★ 2（经济口径无幸运升级）。
- `ExpectedFullClearBase`：按 1800 只初始娃娃、形态占比 85/12/3%、无售价升级 / 无幸运升级 / 无暴击计算；某星级期望单件面价 = 该星级物品固定价值（`basePrice`）的算术平均值（物品等概率抽取）。
- 校验要求：`ExpectedFullClearBase ≥ 1.15 × (1 亿 + 全部升级成本)`。

当前目录固定结果（2026-12-16 固定价值改版；改价/改成本后请以页面实时结果为准）：

| 项目 | 数值 |
|---|---|
| 3★ / 4★ / 5★ / 6★ 固定价值区间 | [4,660, 10,204] / [25,250, 51,738] / [141,423, 290,803] / [1,049,348, 2,419,948] |
| 3★ / 4★ / 5★ / 6★ 期望单件面价（固定价值均值） | 7,252.33 / 38,019.17 / 213,674.67 / 1,686,523.00 |
| `ExpectedFullClearBase` | 166,153,129（精确 166,153,129.18） |
| 全部升级总成本 | 39,504,887 |
| 1 亿 + 全部升级成本 | 139,504,887 |
| 1.15× 需求 | 160,430,620.05 |
| 余量 | +5,722,509.13 |
| 覆盖比值 | 1.1910（满足） |
| 形态单件期望（普通 / 优质 / 稀有） | 67,107.47 / 173,516.59 / 481,465.27 |
| 升级项总成本 | clawSize 5,779,156；valueMult 16,578,106；clawGrip 6,501,551；luck 7,223,946；clawSpeed 511,675；critSell 2,910,453 |

> 固定价值由旧随机定价（物品档内位置 0.55 + 成色归一 0.35 + 行情抖动归一 0.10）按各物品的期望重算而来，保留了旧 EFC≈1.66 亿与严格星级区间，同时让「目录 basePrice = 卡片面价」。推导与验收记录见 `docs/reports/economy-2026-12-16-fixed-value.md`。
>
> 升级成本常量写在 `catalog-core.js` 的 `UPGRADE_DEFS` 中，必须与 `GameStore.UpgradeDefs` 同步；`verify-logic.cjs --csharp` 会逐项核对。若在代码里调整升级成本，请同步修改本文件并重新运行验证。

## 数据如何被游戏加载

- 游戏运行时 `CollectibleDatabase` 静态构造函数优先调用 `Resources.Load<TextAsset>("Catalog/catalog")` 加载 `Assets/Resources/Catalog/catalog.json`；
- 解析失败或校验失败（重复 id、缺字段、缺 glyph、星级越界、价格带重叠、非 48 件等）时打印 `Debug.LogWarning` 并回退到 `CollectibleDatabase.cs` 内置默认目录；
- 所以：**通过本页面「保存回工程」写回的文件一定能通过同一套校验并被游戏采用**；若只改了 `catalog.json` 没改代码默认表，游戏正常会读取 JSON，而回退时仍是代码默认表（两者一致性能由 `check-defaults` 验证）。
- 工程 `catalog.json` 也可由代码默认目录重新生成（会覆盖手改内容，谨慎）：
  ```powershell
  dotnet run --project .tools/economy-tests -- export
  python tools/catalog-editor/serve.py --sync-only
  ```

## 验证

```powershell
# 1) C# 纯逻辑回归（Data/GameStore，不经 Unity）
.\.tools\catalog-run.ps1
# 2) 仅网站纯逻辑（Node，无第三方包）
node tools/catalog-editor/verify-logic.cjs --csharp .tools/catalog-editor-evidence/csharp-economy.json
# 3) 无头浏览器验证（需要本机 Chrome/Edge + 可解析的 puppeteer；缺失时可设置 PUPPETEER_MODULE / CHROME_PATH）
node tools/catalog-editor/verify-browser.cjs
```

`verify-browser.cjs` 覆盖：
- `file://` 离线模式：校验状态、EFC/需求/余量/比值数字、48 行表格（10 列，无「档内位置」）、固定价值区间表（含 3★–6★ 区间与缝隙校验）、升级表、三形态摘要（固定价值口径，不再出现成色/抖动）；
- 搜索、星级筛选、修改固定价值后区间实时更新与恢复；
- 实时校验：空描述 / 价格带重叠 / 问题字段标红 / 错误面板 / 恢复后通过；
- 导出 JSON 下载内容与工程 `catalog.json` **逐字一致**；修改后导出反映当前内容；
- 导出 CSV（BOM / 49 行 / 表头 / 完整描述 / i301 固定价值 4660）；
- 导入 JSON 还原（含逗号、引号的描述）与导入原始目录恢复；
- 本地服务器模式：**临时副本**写回后校验字节、镜像与 `catalog-data.js` 同步、刷新后保留、服务端 400 拒绝非法目录、校验失败时按钮禁用；
- 真实工程 `catalog.json` 与镜像不被验证过程改动；
- 截图输出到 `.tools/catalog-editor-evidence/screenshots/`，验证结果摘要输出到 `.tools/catalog-editor-evidence/`。

`verify-logic.cjs --csharp` 会把网站的 EFC、精确值、固定价值区间、形态期望、升级成本常量与 .NET 纯逻辑输出逐项交叉比对。

## 注意

- 写回目标默认为工程 `../../Assets/Resources/Catalog/catalog.json`（相对本目录）；测试/演示可传 `--catalog <临时路径>` 避免改动正式文件。
- 游戏内升级 `UpgradeDefs` 与存档无关；本页面只编辑藏品目录，不写玩家存档，也不改 `PlayerPrefs`。
- `catalog-data.js` 与 `tools/catalog-editor/catalog.json` 是同步产物，请通过 `serve.py` 保存/同步，不要手工只改其中一个。
