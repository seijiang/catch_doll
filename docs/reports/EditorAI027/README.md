# 0.2.7 提交弹窗、行右键、deepseek-flash 翻译与图标验收

日期：2026-12-26。版本 **0.2.7**（基于 0.2.6 配表工坊 + 运行时自定义 icon）。

## 1. 模型红线：只用 deepseek-flash

- 本轮的英文翻译与图标生成**只调用 `deepseek-flash`**；没有调用 `gpt-image-2`、Gemini、豆包/Seedream、Kimi 或任何其他模型。
- 之前误测的 `gpt-image-2` 输出（`Logs/test_icon_gptimage*`）已删除，未写入工程、未进包、未用于图标。
- `deepseek-flash` 是文本/推理模型，不直接返回位图；图标方案是：让 `deepseek-flash` 用**充足推理、不设低 token 预算**写高质量 SVG（`max_tokens=96000`、`reasoning_effort=high`），本地无头 Chrome 渲染（支持渐变/裁切），PIL 压成 384×384 256 色 PNG，再作为 `icon` data URL 写入 `catalog.json`。生成失败时保留原图标，**不会回退到其他模型**。
- 密钥：环境变量 `DEEPSEEK_API_KEY` 优先，否则只读 `~/.dsh/.credentials.yaml`；服务端不打印/不落盘/不回传密钥。`/api/ai/translate` 使用同一模型、`max_tokens=32000`、`reasoning_effort=high`。

## 2. 真实 deepseek-flash 调用实测（临时服务，未改真实数据）

见 `live-ai-test.json`、`deepseek-flash-live-icon.png`：

| 请求 | 结果 | 耗时 |
|---|---|---|
| `/api/ai/translate` 中文「新物品 1」 | `{"ok":true,"en":"New Item 1","model":"deepseek-flash"}` | 1.1s |
| `/api/ai/translate` 长描述「一颗会发光的草莓星云水晶球…」 | `A glowing strawberry nebula crystal ball; shake it gently and stardust and tiny stars slowly swirl at its center.` | 1.3s |
| `/api/ai/icon` 「草莓星云水晶球」（5★，orb，完整描述） | `ok=true model=deepseek-flash kind=svg width=384 height=384 bytes=31470`，dataUrl 41,982 字符 | 114.6s |

- 第一张 deepseek-flash 样图（不限 token 的质量测试）：`deepseek-flash-icon-sample.svg`（14,341 字节，奶油草莓风渐变/星轨/底座），211.2s、39,055 completion tokens（其中 reasoning 33,080、text 5,974）；本地 Chrome 渲染 + 256 色压缩后 `deepseek-flash-icon-sample.png`（44,263 字节，384×384）。
- PyMuPDF 对渐变 SVG 渲染不正确（会变黑），已改用无头 Chrome；最终接口与样图都用 Chrome 渲染。
- 真实 61918 页面上，新加一行点英文 `↻`（未保存、只在浏览器内存）：toast `deepseek-flash 翻译完成：New Item 1`，`pageErrors=[]`；见 `real-page-ai-translate-027.png`。

## 3. 真实 61918 页面（用户已保存 49 件数据）

- 验证期间用户通过网页保存了新行 **`i613 · 折扇`**（6★、¥19,371,213、类别「历史遗物」、glyph `cassette`）+ `custom_1..3` 三条本地化；真实数据从 48/304 变成 **49/307**（表内 162 / 通用 145），`gitChange=16`（仅 `catalog.json` + `localization.json`，**未提交、保留为本地修改**）。
- 重启后的真实服务 pid 61244，`/api/health`：version 2 / schema 2 / builtinCount 145 / memoryCount 305 / aiModel `deepseek-flash`；真实数据 `items=49 rarities=4 loc=307`（表内 162 / 通用 145）；head `3622dfe`。
- 真实页面无头复核（`real-page-probe-027.json`，未保存任何改动）：
  - 校验=通过；已加载=`物品 49 · 强化 6 · 道具 2 · 星级 4 · 本地化 307（表内 162 / 通用 145）`；页签=`物品表 49 / 强化表 6 / 道具表 2 / 星级表 4 / 本地化文本 145`；49 个「DS 生成图标」按钮。
  - 把 i301 basePrice 4660→5000（只改内存）后：**侧栏仅 `物品表17`（表名+计数，note 数=0）**；点「提交到 Git…」弹窗：标题「提交到 Git」、1 个 checkbox（物品表）、17 项具体更改、提交说明默认 `配表更新 2026-12-26 19:14`、按钮可用；见 `real-page-commit-modal-027.png`/`real-page-items-027.png`。
  - 右键 `#` 行号菜单：`删除该行 / 插入下一行 / 插入到最后一行`；见 `real-page-…` 与工坊截图。
- `/api/data` 的 `loc` 字段：页面 load 统计=307（3 条新 custom 词条），`#tabs` 本地化文本只显示 145 通用。

## 4. 配表工坊（tools/config-editor，Chrome 全量实跑）

- **`verify-report.json`：通过 789 / 失败 0 / 跳过 0 / 总 789**（version 0.2.7；Chrome 实跑；`--no-browser` 626/0/2）。全程 **AI mock**（`CONFIG_EDITOR_AI_MOCK=1`，不触真实网关、不调用任何真实模型）；真实 deepseek-flash 由主流程单独实测（上节）。
- 新截图 8 张（`browserEvidence`）：`browser-commit-modal.png`、`browser-row-context-menu.png`、`browser-ai-translate.png`、`browser-ai-icon.png`、`browser-after-save.png`、`browser-committed.png`、`browser-localization.png`、`browser-rarity-table.png`；复制的文件在本目录同名。
- 功能覆盖（真实 Chrome）：侧栏只列逻辑表名+计数；提交弹窗按表分组（旧→新、icon 显示 PNG 字节数）、默认全选、只选物品表+星级表部分提交（`git show` 验证只含 items/绑定 loc/rarities/catalog 派生 accent-sub；未选强化/道具/通用词条保留为本地修改；`git status` 只剩未选文件；无关 staged/untracked 保留；再提交剩余；空选/无变更/校验失败报错且不提交）；任意物品可删（含原 48 件，共享类别保留，独占 loc 清理，删空星报校验错）；右键 `#` 行号三选项/焦点不变（mousedown preventDefault）；中文未命中记忆→mock translate→en 联动；mock fail 保留旧值并提示；DS 生成图标（mock 样图）→预览 `<img>`→未保存高亮→保存 catalog `icon` 位于 `sub` 之后→重载保留→恢复图集清空；生图失败保留旧 icon；`builtin-keys.json` 145 条通用内置、旧 304 校验更新；`builtin-item-ids.json` 删除/无内置物品保护。
- 真实 `deepseek-flash` 的 SVG→Chrome→PNG 逻辑另由无头服务实测（前面 live-ai-test.json）；mock 不是模型输出，只是验证时替代网络调用。

## 5. 运行时（Unity）验收

- 源码改动：`CollectibleDatabase`（`CatalogItemRecord.icon` / `CollectibleDef.icon`、`IsValidIconDataUrl`、Parse/Export/Validate 可选 `icon`；默认 48/无 icon 时仍 9 字段）、`CollectibleIconFactory.FromCustomIcon`（base64 PNG → `Texture2D.LoadImage` → 384 sprite，优先于 glyph 图集，失败回退）、`UIAcceptanceDiagnostics`（不再硬编码 48 个独立 glyph，动态目录也有 PASS；默认仍 48 文案）。
- **自定义 icon 探针**（测试副本 i301.icon=deepseek-flash 样图，`icon-runtime-1600-log.txt`）：`自定义icon 解码: sprite=True size=384x384 tex=CustomIcon_i301 384x384 spriteName=藏品_i301 dataLen=59042 校验=通过`；默认 `藏品_i302` 仍图集 384×384。
- **真实 49 件数据**（含用户 `i613 折扇`）全量 QA：`Final027-{1024,1600,1920}` 各 **175 PASS / 0 FAIL / 0 WARN / 0 溢出**（check0..6 汇总；`结束 错误=0`）；英文 `EnglishFinal027-{1024,1600}` **0 溢出**；`Ending027-1600` PASS；`Freemode027-1600` PASS。
- 说明：Ending027 第一次在连续测试后因 QA 专用存档 `HKCU\Software\Plush Reserve\FairgroundCheck20261225` 已 `escaped=true`（FreeMode）导致 `结尾触发=False`；备份并清除该 **QA** 存档后重跑 PASS（不动正式 `亿万娃娃屋` 存档）。证据：`Ending027-1600/log.txt` 为 PASS，首次失败留 `Ending027-1600-stale-save`。
- 纯 .NET 经济回归：用户 49 件数据之前（默认 48）为 **34 通过 / 1 失败**（既有 `critSell` 文案）；用户保存 `i613`（6★ ¥19,371,213）后为 **30 通过 / 5 失败**——除既有 `critSell` 外，4 条为旧断言按 48 件默认数据写死：`目录 48 件且完整校验通过: 应恰好 48 件`、`固定价值严格星级价格带…6★ 固定价值区间应为 [1,049,348,2,419,948]，实际 [1049348,19371213]`、`期望全抓完与全升级成本满足 1.15 余量…应为 161,157,343，实际 182915464`、`所有最高神话单件面价也不足直接通关…实际 [1049348,19371213]`（未改用户数据；证据 `economy-027.txt`）。配表页校验=通过；旧经济断言未按用户新价格重写，不能声称 49 件数据下经济断言通过。
- 版本：ProjectSettings/Test021/LocalQA bundleVersion 均 0.2.7。

## 6. 最终 Release / zip

- Release 构建：`Succeeded errors=0 warnings=0 bytes=183282126 time=00:00:10.7729760`（`Logs/Test021/Release-build.txt` / `release027.log`）；`Assembly-CSharp.dll` 含 `CollectibleIconFactory` / `FromCustomIcon` / `IsValidIconDataUrl`，不含 `PresentationTour` / `FairgroundBuild`；`app.info` = `Plush Reserve / 亿万娃娃屋`；版本 0.2.7。
- Release 冒烟（默认全屏）：`Release0.2.7 smoke: title=亿万娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`（`Logs/Release027.log` 复制为本目录 `release-027.txt`）。
- 最终包：`Builds/PlushReserve-v0.2.7-Windows-20261226.zip`；大小 **62,789,363 字节**；SHA256 **`4e45401079e020093c80f30dbf700ad725722783f2aa5cbfcf5bad8c1e50596e`**；168 entries、`testzip=None`、无 QA/构建脚本、无 `__pycache__`；`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（首行 `# 亿万娃娃屋 · 晴空绒绒游园会 0.2.7`）；原 `ThirdPartyNotices/` 8 个声明文件保留。
- 包内含用户已保存的 **49 件真实数据**（i613 折扇）；该数据改动是用户的本地工作区修改，**没有随本次功能 commit 提交**；本次提交只含代码/配表工坊/文档/版本。`Logs/Test021` 是带 QA 的测试副本（当前 QA 已移出），`Builds/Windows` 为最终 Release。
