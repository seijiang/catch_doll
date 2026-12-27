# v0.2.24：一键全翻/跳过时弹「面价最贵」的 5★/6★（不再弹最高星第一张）

日期：2026-12-27。QA 隔离工程 `Logs/TrialCut`（产品名 `TrialCutQA_1227`）；正式 Release `0.2.24`。

## 1. 用户问题与旧逻辑

> 直接全翻的话，如果有五星六星，是会弹出最高星级的第一个对吧？不应该弹出价格最贵的吗？

**确认旧逻辑确实如此**（`Assets/Scripts/UI/GachaStageUI.cs`，0.2.23）：

- `RevealAllCards()`（一键全翻 / 跳过演出 / 封口态全翻）只挑一张弹出：`CelebrateRare(BestRareCard())`。
- `BestRareCard()` 只在可庆祝的 5★/6★ 里找，比较的是 `RankOf(result) = (int)result.rarity`，且只在**严格更高星**时替换 → 有 6★ 时固定选**第一张 6★**，没有 6★ 时固定选**第一张 5★**；同星后面更贵的永远不弹。
- `CelebrateRare` 还有 `RankOf(card) <= _bannerRank` 的守卫：若逐张翻时已庆祝过同星/更高星，再点全翻时即使找到更贵卡也会直接 return，不重新弹。
- 另外 `PresentCards` 百连收尾兜底也调用 `BestRareCard()`。

结论：用户直觉对——旧逻辑按“星级优先、同星卡序第一”，不是按价格。本轮改为**面价最贵**。

## 2. 修复（仅 `GachaStageUI.cs`）

- 新增 `PreferShowcase(candidate, current)` 与 `BestShowcaseCard()`（替换 `BestRareCard`）：
  - 只在 `IsCelebratable`（5★/6★）里选；
  - **优先 `finalPrice`（卡片面价，含 valueMult/固定价；不含整批加价）最大**；
  - 同价再比星级（6★ 优先）；同价同星保留原卡序靠前的；
  - 没有 5★/6★ 时返回 null（与旧版一样不弹出货）。
- `CelebrateRare(HoloCardItem card, bool tail=false, bool force=false)` 增加 `force`：强制弹出并被选中；只在更高星时更新 `_bannerRank`。
- `RevealAllCards()`：`CelebrateRare(BestShowcaseCard(), false, true)` → **一键全翻/跳过**必弹整批面价最贵的 5★/6★，即使之前已逐张庆祝过同/更高星也会强制切到最贵卡。
- `PresentCards` 收尾兜底：`BestShowcaseCard()`。
- 未改：卡片原始顺序、星级/物品概率与价格、保底、金额/整批加价、卡面/RareFocus 价格显示、逐张翻牌节奏与每张高星各自的聚光/音效、顶部“本批最高星”横幅在逐张模式下的更新规则、商店/存档/设置/场景。
- 说明：当前配表 6★ 最低价 1,049,348 > 5★ 最高价 290,803，所以有 6★ 时“整批最贵”一定是 6★；多张 6★ 时现在按面价挑最贵的 6★（以前挑第一张 6★）。同价时才按 6★ > 5★、再按先出现。

## 3. 实机验收（`GachaShowcaseProbe`，1600×900）

新增 `.tools/cinema/GachaShowcaseProbe.cs`（QA `Assets/QA/`），真实开卡舞台 `hud.OpenGacha` + 真实按钮 `onClick.Invoke()`（拆开/一键全翻），用可控 seed 与 10 个`tier=2`稀有娃娃（或 2 连低星）构造批次。**44 PASS / 0 FAIL**（`showcase-results.txt`）：

- **PhaseA 封口态拆开同帧→一键全翻（10 连全 5★）**：找到“旧逻辑最高星第一张 ≠ 面价最贵”的批次 seed=1：
  - 最贵 = `#7 金龙盘玉传国印 ¥275,403`；旧逻辑会弹第一张 `#0 百克拉艳彩黄钻 ¥261,543`；
  - 实测弹出 `金龙盘玉传国印 / ¥275,403`，横幅也是它；全翻前 `RevealedCardCount=0/10`，拆开后“一键全翻”可点，全翻后 10/10；不再是 `#0`；批次顺序/价格未重排。截图 `A-revealall-most-expensive.png`。
- **PhaseB 先逐张翻出第一张高星，再一键全翻（同批 10 连 5★）**：第一张 `#0 百克拉艳彩黄钻 ¥261,543` 已触发出货横幅/RareFocus（`已翻1/10`），整批最贵 `#7 金龙盘玉传国印 ¥275,403`；点“一键全翻”→ **强制切到 `#7 ¥275,403`**（第一张与最贵卡同星，旧逻辑会因 `_bannerRank` 跳过；现在 force 生效）；10/10 翻开。截图 `B-partial-then-revealall-most-expensive.png`。
- **PhaseC 无 5★/6★ 的 2 连回退**：10 连第 10 张有 5★ 保底，所以用 2 连（tier0）找全 3★/4★ 批次（seed=1：`深海蓝托帕石 ¥9,049`、`霓虹唱片黑胶 ¥6,893`）；拆开→一键全翻 2/2 翻开，**不弹 RareFocus**、横幅不显示出货。截图 `C-no-high-full-reveal.png`。
- **PhaseD 多张 6★ 的 10 连（覆盖 6★ 场景）**：seed=1，第一张 6★ `#0 绯红星核红宝石 ¥1,049,348`（旧逻辑会弹它），后段 `#5 亿万密室逃生钥 ¥2,419,948` 最贵；拆开同帧一键全翻 → 弹出 `#5 亿万密室逃生钥 ¥2,419,948`，不是第一张 6★；横幅同样；10/10 翻开。截图 `D-revealall-most-expensive-6star.png`。
- 全程 `runtimeErrors=0`、`PASS=44 FAIL=0`、探针退出码 0；`results.txt` 另记录进入 Phase 前后与 `_bannerRank` 相关行为（已翻前弹的卡、全翻后弹的卡）。

回归（同 0.2.24 QA 包，1600×900 窗口启动）：

- `TrialProbe` 完整结尾：**47 PASS / 0 FAIL**（`ending-results.txt`）。
- `TrialProbe -gachaTrial`：**59 PASS / 0 FAIL**（`gacha-results.txt`）。
- 未重跑物理/世界账本/配表工坊 verify（本轮未改这些模块）；逐张正常翻牌的最终横幅选择规则未改（只在全翻/跳过/收尾收口按价格）；UI 交互通过真实 `Button.onClick.Invoke()`（非 OS 物理鼠标）；仅 1920×1080 显示器/1600×900 窗口验证。

## 4. Release / 包 / latest / 上传

- Release：``Succeeded errors=0 warnings=0 bytes=183623550 time=00:00:10.1813795``；`Release/Assembly-CSharp.dll` 源码符号核对（UTF-8 元数据）：新 `BestShowcaseCard` / `PreferShowcase` 存在，旧 `BestRareCard` 不存在；无 `GachaShowcaseProbe`/`TrialProbe`/`FairgroundBuild`。
- 冒烟：`title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0 Player.log 无 Exception/Error`；默认全屏启动（0.2.23 分辨率下拉保留）。
- 版本包：`Builds/PlushReserve-v0.2.24-Windows-20261227.zip`，**63,066,493 字节**，161 条目，`testzip=None`，SHA256 `15c8d736dbff40ddec21d8d2b7d13cccaaff5f9d58268373d0a7066a26c9177f`；无 QA/构建脚本；含 `ThirdPartyNotices`；包内 `使用说明.md` 与 `docs/晴空游园会.md` 同字节（首行 0.2.24、无占位符）。
- **latest**：`Builds/PlushReserve-latest-Windows.zip` = 0.2.24 同字节/同 SHA256（`tools/release/make-latest.ps1`）。
- **FileZilla**：`home.ustc.edu.cn:/public_html/PlushReserve-latest-Windows.zip` 覆盖上传成功（`FileZilla 显示「文件传输成功，传输了 63,066,493 字节（用时156秒）」、远端 `/public_html/PlushReserve-latest-Windows.zip` 大小 63,066,493（覆盖对话框「覆盖(O)」→确定；队列空；旧 v0.2.0 包保留）；公开 URL 返回 HTTP 200 / Content-Length 63066493；从 URL 完整下载 63,066,493 字节（171.3 秒）SHA-256 与本地完全一致（`15c8d736dbff40ddec21d8d2b7d13cccaaff5f9d58268373d0a7066a26c9177f`）`）；截图 `filezilla-upload-0224.png`。公开 URL `http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`（`HTTP 200 / Content-Length 63066493 / Last-Modified 2026-12-27 19:32:42+08:00；完整下载 63,066,493 字节 SHA-256 与本地一致`）。旧远端 0.2.0 包与本地旧版本包保留。
- 说明：旧 0.2.23 版本包保留原样（其 latest 已被本轮 0.2.24 覆盖）。
