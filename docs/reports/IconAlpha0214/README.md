# 0.2.14 验收：DS 生成图标改透明底，并重生篮球/KPI冠军戒指/折扇

日期：2026-12-27。真实 HEAD（开工/验证守卫）`6fb1839`；真实数据 52 件 / 50 类别 / 265 本地化（你 08:54 前最新数据，含 KPI冠军戒指）。真实数据仅改 `catalog.json` 三个 `icon` 字段（git diff 3 行变化）。

## 1. 问题根因（为什么新图标都有背景）

检查 `Assets/Resources/Catalog/catalog.json` 有 `icon` 的 3 件：i313 篮球、i513 KPI冠军戒指、i613 折扇 — 解码后全是 **384×384、alpha 恒 255、透明 0%** 的不透明整图，背景是奶油/粉彩渐变+圆点/星星。对照原 48 个图集 `Assets/Resources/FairgroundIcons/Treasures.png`（3072×2304，8×6，每格 384）：每格 **alpha 0..255，透明像素约 34–41%**，是透明底主体贴纸（白色描边外全透明）。

旧 `tools/config-editor/serve.py`：

1. `AI_ICON_SYSTEM` 第 4 条原话 `背景必须用奶油/粉彩渐变`，模型自然画满整幅背景和星星/圆点等装饰；
2. `render_svg_to_png()` 的 HTML 样式 `html,body{...background:#FFF7EE}`，Chrome 截图就是不透明底；
3. 最后 `im.convert("RGB").resize((384,384)).quantize(256, MEDIANCUT, NONE)` 丢掉 alpha，输出没有透明通道的 PNG。  
→ 所以不是单个图标偶然翻车，是 0.2.7 以来 `/api/ai/icon` 的提示词+渲染链一直如此；旧 48 个是美术图集，不走这条 DS 链路，所以正常。 

## 2. 修复（只改 tools/config-editor/serve.py 的 AI 图标链路；C# 未改）

- **提示词**：改成「透明背景是硬性要求；只画物品主体这一枚独立贴纸图标；禁止铺整幅背景色/渐变/奶油底、背景大圆色块、光斑、圆点、星星、彩带、云、地面、投影、相框；根 svg 不要 background 样式；不要用覆盖画布的 rect/path 作底；四周留透明空白；主体居中约 80%」。风格只作用于主体本身（暖可可棕描边、粉彩、主体内部高光渐变）；用户提示也改为「透明背景的可爱贴纸风图标」。仍只用 deepseek-flash。
- **渲染**：HTML `html,body{...background:transparent}`，Chrome 加 `--default-background-color=00000000`（transparent page screenshot）；`im.convert("RGBA").resize((384,384),LANCZOS)`，`rgba.save(out_path,format="PNG",optimize=True)` **保留 alpha**；不再 RGB/quantize。
- **透明底校验（防回归）**：全透明 → AiError；四角任一 `alpha≥32` → AiError「deepseek-flash 图标仍带不透明背景（四角未透明）；只允许透明底主体图，请重试」；透明像素（alpha<16）占比 <5% → AiError；>512KB → AiError；返回 502 让用户重试，绝不写入带底图。 
- 测试：`verify.cjs` 的 SVG 渲染用例改为透明底主体 circle（原用例带全幅背景 rect 会被新 renderer 正确拒绝）；断言 PNG 384×384 RGBA、alpha 0..255、四角 0、透明 60.1%、主体不透明占比合理；新增不透明全幅背景/全透明被拒、AI_ICON_SYSTEM 透明要求断言；原 994 回归全过。纯 mock fixture 仍是占位、不走 renderer（README 已注明）。

## 3. 真实 3 个图标已用修复后的 deepseek-flash 重生（非 mock）

通过本机 61918 `/api/ai/icon`（真实网关、模型仅 deepseek-flash；i313/i513/i613 并行；i513 第一次失败后重试成功）→ 新 PNG 回写 catalog 三个 icon（old dataURL 精确替换；diff 仅 3 行）。`serve.py --check` 通过：52 件/50 类/265 本地化。逐图统计（`alpha-report-0214.json`、PNG 文件在同目录）：

| 物品 | 修改前 | 修改后 |
|---|---|---|
| i313 篮球 | 384×384 RGBA，alpha 255..255，透明 **0.0%**，四角255，64,089B | 384×384 **RGBA**，alpha 0..255，透明 **36.3%**，四角0，**84,841B**，dataURL 113,146 字符 |
| i513 KPI冠军戒指 | 透明 0.0%，四角255，69,010B | 透明 **73.9%**（戒圈内孔也透明），四角0，**40,675B**，dataURL 54,258 字符 |
| i613 折扇 | 透明 0.0%，四角255，91,088B | 透明 **73.9%**，四角0，**60,535B**，dataURL 80,738 字符 |

- 所有新图标 384×384、PNG 有效、base64 解码 <512KB；主体居中不裁切、轮廓/贴纸描边保留；无旧背景光斑/星星/地面投影。
- **对比图**：`icons-before-after-0214.png`（上排旧不透明背景，下排新透明底；下排叠在棋盘格上可见透底）。
- 单图：`before-i313.png` / `after-i313.png`、`before-i513.png` / `after-i513.png`、`before-i613.png` / `after-i613.png`。
- 真实 61918 页面 canvas 解码验证（不保存、不改数据）：i313 36.3%、i513 73.9%、i613 73.9% 透明，naturalWidth/Height=384，dataURL bytes 113146/54258/80738，`pageErrors=[]`；`real-page-iconprobe-0214.json`、页面截图 `real-page-newicons-0214.png`（当时未提交显示本地修改 3 = 三个 icon；提交后归 0）。 
- 数据守卫：catalog SHA256 `3f961ba72c90872a57fa36bf909de950a317f78ad615c6d620c2a4b8808568fe`（268,236 字节）；HEAD 6fb1839 未动。

## 4. 工坊验证（稳定数据后）

- **Chrome 全量：997 通过 / 0 失败 / 0 跳过 / 总 997**；`--no-browser`：**701 通过 / 0 失败 / 3 跳过 / 总 704**。
- `verify-report-0214.json`：version **0.2.14**，generatedAt **2026-12-27T01:11:49.269Z**，`browserEvidence` **17** 张（既有刷新，无新增）。本轮改的 5 个 SVG 透明检查全过（见上）；原 994 全回归。真实数据哈希守卫 701 绿（此前一次失败是运行开始早于主流程 08:54:21 图标回写结束，稳定后重跑全绿；未丢数据）。
- `serve.py --check` 真实工作区：**物品 52 / 类别 50 / 星级 4 / 强化 6 / 道具 2 / 本地化 265** 通过。
- 改动范围：`tools/config-editor/serve.py`（提示词/renderer/alpha 校验/版本文字 0.2.14）、`verify.cjs`、`README.md`、`verify-report.json`、`config-core.js`/`editor.js` 仅版本注释。未改 C#。

## 5. 运行时 / Release / 包

- 运行时 C# 未改；`CollectibleIconFactory.FromCustomIcon` 用 `Texture2D(…,RGBA32,false).LoadImage(bytes,false)` 保留透明通道，自定义图标优先于图集。 
- Release：`Succeeded errors=0 warnings=0 bytes=183534478 time=00:00:05.6877846`（`Release-build-0214.txt`）。
- 默认全屏冒烟：**`Release0.2.14 smoke: title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`**（`release-0214.txt`）。
- 最终包：`Builds/PlushReserve-v0.2.14-Windows-20261227.zip`；**62,912,298 字节**；SHA256 **`b3cc8ce3159f7d45633d18cbfbcaf8a58f51905fb75c0e99eebe905a7fb818e3`**；168 entries、`testzip=None`、无 QA/构建脚本、`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（0.2.14，无占位符）、ThirdPartyNotices 保留；含最新 52 件（KPI冠军戒指）/50 类/265 本地化、三个透明重生图标、巨型娃娃屋字标。
- 真实服务 61918 在本轮提示词/renderer 修改后已重启加载新代码；提交后再次重启为 0.2.14。真实页面刷新 Ctrl+F5 即可看到透明图标。本轮无 C# 改动，不需重新编译 Unity。
- 限制：真实 DS 图标重生用的是 deepseek-flash 真实网关，仅覆盖这 3 个新图标；以后点「DS 生成图标」会走同样透明链路与校验（可能因模型没遵循透明要求而 502 请重试，不会写入带底图）。
