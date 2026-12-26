# 0.2.11 验收：巨型娃娃屋图片字标重生成、道具描述硬编码修复、QA 去旧品牌硬编码

日期：2026-12-26。HEAD（改动前）=`414f001 道具表更新描述`；origin 同。真实数据 50 件 / 310 本地化；品牌 巨型娃娃屋 / Giant Dollhouse。

## 1. Unity 自动更新到底有没有生效

**有。** 用户重启后主 Unity 进程（pid 80012，-projectpath `D:\Own\unity_project\catch_doll`）的：

- `Library/ScriptAssemblies/Assembly-CSharp-Editor.dll` = **2026/12/26 22:19:40**，含 `ConfigAutoRefresh`；`Assembly-CSharp.dll` 含 `ReloadFromResources`。
- `%LOCALAPPDATA%\Unity\Editor\Editor.log` 里有多次：
  - `Start importing Assets/Resources/Catalog/catalog.json …`、`…/game-config.json …`、`…/localization.json …`
  - `[ConfigAutoRefresh] 配表已自动导入 Unity；EditMode 下次 Play 生效（无需 Ctrl+R）。`（来自 `Tick()`；另有手动 `MenuForceReload` 记录）
- 所以保存确实被 Unity 自动检测/导入；此前没看到更新，不是 watcher 没工作，而是 **414f001 改的道具描述在运行时被硬编码覆盖**：

`GameHUDController.RefreshShopContentInPlace()` 原代码：

```csharp
if (row.Effect != null) row.Effect.text = targets > 0
    ? $"从上往下升级普通娃\n1-24只，本次升{targets}只" : def.desc;
```

`gold_bless` 只要有点金目标就显示旧模板，永远不显示 `def.desc`。用户把 `gold_bless` 的 `desc` 在网页改为「升级24只普通娃娃」并保存，数据/导入都成功，但商店有效果目标时仍显示旧模板，所以看起来「Unity 项目还是没更新」。

**修复**：所有道具效果文本始终 `row.Effect.text = def.desc`；`targets` 仅用于「使用」按钮的可用性。本地化由 `LocalizedText` 走 `localization.json` 的 zh/en（新 en `Upgrade 24 normal dolls`）。QA 商店日志（`shop-effect-lines-0211.txt`）显示 `效果行=1 升级24只普通娃娃`，旧模板不再出现。现在在 Unity Play 中保存，watcher 会从 `ReloadInPlay` 重载 config/localization 并重建商店行；EditMode 下一次 Play 也会读新描述。

## 2. 开始页标题是生成图片，不是纯字体

- 原 `Assets/Resources/FairgroundUI/Marquee.png` 是 1200×420 的烘焙字标「亿万娃娃屋」；0.2.8 起的逻辑是「品牌 ≠ 稳定键就隐藏 Marquee、显示文字回退（IsBrandCustomized）」——对用户改名为「巨型娃娃屋」来说就变成纯字体，不是用户要的同风格图片。
- 0.2.11：
  - 修改 `tools/Fairground/illustrate.py` 的 `marquee()`：读取 `localization.json` 中品牌稳定键 `亿万娃娃屋` 的 `zh`（当前=巨型娃娃屋），按字符数自适应居中排字（4 字仍沿用同样的高-低-低-高节奏、微旋转、粉/黄/薄荷/天蓝/草莓渐变、奶白描边+深靛挤出、星芒）；生成新的 **`Assets/Resources/FairgroundUI/Marquee.png`（1200×420 RGBA，206,397 字节）**；写 `Assets/Resources/Config/brand-logo.txt`=`巨型娃娃屋`；新增 `--marquee` 只重生成字标不重画其它美术：`python tools/Fairground/illustrate.py --marquee`。
  - 运行时新增 `GameLocalization.BakedBrand`（读 `Resources/Config/brand-logo.txt`）与 `IsBakedLogoCurrent`（BrandChinese == BakedBrand）；`GameHUDController.RefreshBrandVisuals()` 与 `EndingSequenceUI` 改用它：匹配时显示新图片字标，只有以后配表又改成别的文字才回退字体。`ReloadConfigOverrides()` 清 `_bakedBrand` 以在 hot reload 时重新读取。
  - 以后改品牌：网页改文字保存 → 运行 `--marquee` 重生成字标与 brand-logo.txt → Unity 切回导入，重新进入 Play 显示新图（字标资源本身不在三份 JSON watcher 内，不承诺 Play 中实时换图；配表文字热重载照常）。
- 证据：
  - `new-marquee-giant-dollhouse.png`（新字标原图）、`brand-start-0211.png`（开始页实际显示新图片字标，1600×900，Logo 图可见）、`brand-start-en-0211.png`。
  - `python tools/Fairground/check_art.py`：`主视觉图层尺寸、透明、边缘与 8 个商品格均通过`。
  - 0.2.11 品牌探针（`brand-probe-1600-log.txt`）：`开始页 Logo图active=True 文字回退active=False 文本=巨型娃娃屋`；`品牌探针 中文=巨型娃娃屋 英文=巨型娃娃屋 customized=True 场景字数=2 窗口标题=巨型娃娃屋`；`场景品牌文字 招牌主标题=巨型娃娃屋 | 门头品牌字=巨型娃娃屋`；`英文品牌 当前=Giant Dollhouse … 窗口标题=Giant Dollhouse`；进入后顶栏 Brand=巨型娃娃屋。  
    对比 0.2.10 品牌探针曾是 `Logo图active=False 文字回退active=True` —— 现在已恢复图片字标。

## 3. 两条旧品牌 QA 硬编码已改

- QA 源码 `Logs/LocalQA/QA-disabled/Regression.cs`（及 `Logs/LocalQA/Assets/QA/Regression.cs`）：
  - `startBrandOk`：不再要求 `titleArt.sprite.name=="Marquee"` 固定；改为 `GameLocalization.IsBakedLogoCurrent ? （新 Marquee 图 active）: 文字回退含 BrandChinese`；`titleArt` 查找用 `GameLocalization.BrandKey`。
  - `startArtOk` / `startLookOk` / `startSafe`：`Marquee` 要求仅在 `IsBakedLogoCurrent` 时成立；否则接受文字回退 Logo（`BrandChinese`）；不再用硬编码「亿万娃娃屋」。
- 运行时 `UIAcceptanceDiagnostics.startClean` 同样改为按 `BrandKey/IsBakedLogoCurrent/BrandChinese` 判定（默认 48 品牌不变时仍走原逻辑）。
- 结果：0.2.11 跑 QA 时，原先两条 `开始页：品牌+tagline保留…` / `游园会首页…独立字标…` FAIL 已消失；新的 `Logo图active=True` 满足 Marquee 图条件。
- **诚实说明**：为了同步 QA 源码，本轮把较旧的 `Regression.cs` 底本覆盖回 `Test021/Assets/QA`，这次 0.2.11 QA 1600 汇总为 **142 PASS / 18 FAIL / 0 WARN**；18 条是该旧底本的历史暂停/音效/键位/KeyBadge 断言（要求 PauseAudio/PauseSound 等旧 UI 节点），与当前 UI 不符、不是本改动引入，我没有逐条修这些旧用例。本次改动另用品牌探针（PASS）与商店效果行日志（PASS）做 targeted 验收；不声称 0.2.11 全量 175 通过。0.2.8–0.2.10 的全量数据仍为历史证据（0.2.10 173/175，其中 2 条即本次已修的旧品牌断言）。

## 4. Release / 包（0.2.11）

- HEAD 改动前 `414f001`；本次提交后见最终回复；真实 50 件 / 310 本地化与 414f001 数据未改；真实服务 0.2.10 pid 63920（serve.py 本轮未改）。 
- Release：`Succeeded errors=0 warnings=0 bytes=183381614 time=00:00:11.6659973`（`Release-build-0211.txt`）。
- 默认全屏冒烟：**`Release0.2.11 smoke: title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 playerErrors=0`**（`release-0211.txt`）。
- 包：`Builds/PlushReserve-v0.2.11-Windows-20261226.zip`；**62,872,323 字节**；SHA256 **`0e2d3634e4dc1395b28ec9a06ee739907f542e1d5c8abf524ecf5cda357abf3e`**；168 entries、`testzip=None`、无 QA/构建脚本、`使用说明.md` 与 `docs/晴空游园会.md` 字节一致（0.2.11）、ThirdPartyNotices 保留；包含新 Marquee 图、brand-logo.txt、最新 50 件/巨型娃娃屋/篮球图标。
- 注意：主 Unity 进程已重启并编译 0.2.8+ 的 `ConfigAutoRefresh`；本次 0.2.11 的 C# 改动（新 Marquee/brand-logo 判定、gold_bless 描述）需要 Unity 再自动刷新编译一次（切回 Unity 窗口即可；若正在 Play 需退出本次 Play 让它编译后再 Play）。之后保存的普通配表改动会自动热重载。
