# 入仓品质区分 + 单入口礼盒（按Tab打开商店）+ 面板「打开娃娃/能力强化」+ 操作说明 Tab · 修订记录（2026-12-16）

## 一、用户反馈与落实

### 1）不同品质娃娃入仓的动效与 UI 区分
- 按 `StashedDoll.tier`（0 普通 / 1 优质 / 2 稀有）分档；混批按最高品质做动效，文案按批次内容列出：

| 批次 | 文案 | Toast accent | token（从传送门飞向礼盒） | 入口脉冲/光环 |
|---|---|---|---|---|
| 仅普通 | `入仓 +N 只` | Mint | 1–4 枚奶油金币（根 44、币 34、光晕 Butter 76、★ StrawberryDeep） | Peach 光晕 + StrawberryLight 环，放大 1.12，0.55s（原手感） |
| 含优质（无稀有） | `入仓 +N 只（含优质娃娃）` | Sky | 2–5 枚暖金圆币（根 48、币 38、Sky 光晕 86、★ Sky 17） | Sky 光晕 + Sky 环，放大 1.16，0.72s |
| 含稀有（无优质） | `入仓 +N 只（含稀有娃娃）` | Strawberry | 5–6 枚金色星形（根 52、星 46、草莓内星 32、双星光、StrawberryLight 光晕 100） | Strawberry 光晕 + Butter 环 + 外圈扩散 `BoxRingOuter`（StrawberryLight α0.55），放大 1.20，0.90s |
| 优质+稀有 | `入仓 +N 只（含优质、稀有娃娃）` | Strawberry（最高=稀有） | 稀有动效（如 3 只 → 6 枚） | 稀有 |

- 保留：token 只从传送门飞向 `BoxEntry`、到点按品质触发脉冲、`PendingTokenCount`、2.6s Toast、最多 2 条、脉冲结束回常驻待机呼吸（Peach/StrawberryLight/无外圈/缩放 1）；Toast 深边奶油底结构不变（仅 accent 条换色）。`LastCollectTier/Title/Accent/TokenCount/PulseDuration` 供诊断；`NotifyDollsCollectedForTests(List<StashedDoll>)` 供验收。
- 实拍：`collect_01_normal.png`（+1 只，Mint 条）、`collect_02_premium.png`（含优质娃娃，Sky 条+蓝光金 token）、`collect_03_rare.png`（含稀有娃娃，草莓条+星形 token/星光/外圈）、`collect_04_mixed.png`（2 只稀有 → 含稀有娃娃）。

### 2）合并商店/开盒为单入口 + Tab 快捷键
- 右下只保留礼盒 `BoxEntry`；删除 `ShopEntry`/`ShopEntryLabelBg`/`ShopEntryLabel` 及购物车入口节点/引用（`GachaVisualStyle.ShopIcon` 精灵保留未用）；标签改 **「按Tab打开商店」**（`BoxEntryLabelBg`/`BoxEntryLabel` 172×32、深可可 Pill α0.90 + 奶油字 KuaiLe 20、不接射线、不挡图标/摇杆/下爪/KeyBadge，1920/1024 在画布内，居中于图标正下方 y=-137）。
- 点击礼盒 → `SetBoxShopOpen(true, 0)`，面板停在 **「打开娃娃」**；**Tab** → `HandleTabShortcut()`：面板未开时 `SetBoxShopOpen(true, 1)` 打开 **「能力强化」**，已开在「打开娃娃」时切到「能力强化」；不关闭面板；仅 `_started && !_paused && !_gateSequence`、非 gacha、无 confirm/collection/help/audio/victory/settings/藏品详情；自由区/抓取区/通关后可用；开始页/暂停/大门序列/其它弹层/gacha 忽略。`Update` 接 `Input.GetKeyDown(KeyCode.Tab)`。
- 面板顶部 Tab：`TabOpen`「开盒」→**打开娃娃**（.035–.215）、`TabShop`「商店」→**能力强化**（.23–.41），字号 28、宽 268/232，不挤不溢出；内容（单抽/十连/全开、8 行商品原地刷新、滚动保持、`SetBoxShopOpen(open, tab)`）不变。
- 实拍：`entry_01_single_roam.png`（单礼盒 +「按Tab打开商店」深底白字）、`panel_01_open_dolls.png`（打开娃娃）、`panel_02_ability.png`（能力强化）。

### 3）操作说明同步加 Tab
- `HelpModal` 由 2×4 扩为 **2 列×5 行 9 格**：`HelpCell_0..8`，左下第 9 格 `KeyTab` 键帽「Tab」→ 描述「打开商店」；其余 8 格键帽/图标/文案不变；开始页设置与暂停里的操作说明同一模态；关闭/ESC 回来源、暂停 timeScale=0、层级等保持。实拍 `help_01_tab.png`（9 格、Tab→打开商店、不挤）。

## 二、验收与修正（仅测试脚本）

- 全新 Play：`setup-100 → check-run` **97 PASS / 0 FAIL**（`.tools/ui-base-check.txt`）；`check-menu-run` **23 PASS / 0 FAIL**（`.tools/ui-menu-check.txt`）；`check-collect-run` **11 PASS / 0 FAIL**（`.tools/ui-collect-check.txt`）；`check-shop-run` **12 PASS / 0 FAIL**（`.tools/ui-shop-check.txt`）；`check-roam-run` **17 PASS / 0 FAIL**（`.tools/ui-roam-check.txt`）；合计 **160 PASS / 0 FAIL**。
- 测试脚本修正（产品/实拍不受影响）：
  1. 入口/标签命中区改按入口、摇杆、下爪、KeyBadge 自身 Rect（`hitBounds`）——原先把柔光/外圈/徽标等装饰子物体算进去，导致单礼盒外圈 150px 与 172 宽标签“重叠”误报；`check-run`/`check-roam` 同步修正。
  2. 操作说明 9 格布局改用世界四角换算到格子 `[0,w]×[0,h]` 判断 Desc/Keys/文字是否在格内；原 `CalculateRelativeRectTransformBounds` 枢轴口径导致误报。
  3. `check-collect` 中 `flyLayer.InverseTransformPoint(boxEntryRt.position)` 返回 `Vector3`，与 `Vector2.zero` 三元类型不一致导致 execute_code 编译失败；显式转 `(Vector2)`。
- Play 实测：`check-collect` 覆盖普通/优质/稀有/混合（0+1+2）/稀有+普通：文案、accent、token 数量/尺寸/颜色/星光、入口光晕/环/外圈、放大、脉冲时长、仓库/徽标、token 飞行目标/起点错开/计数；脉冲结束回常驻；`check-roam` 覆盖自由区/抓取区/通关后 Tab、暂停/开始/帮助/图鉴/gacha/大门/结算忽略；`check-menu` 覆盖 9 格布局/KeyTab；`check-shop` 保持原地刷新/不重建。
- 物理 8/8、世界账本 7/7。

## 三、产物

- **构建**：首次构建 1 条“uncompiled code changes”警告；刷新/编译后重建 **Succeeded，0 错误 0 警告**，**112,903,116 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 35572、工作集 316.3MB、非黑 1.0、洋红 0、正常关闭退出码 0。
- **注意事项**：构建时你有一个游戏窗口（`Builds/Windows/PlushReserve.exe`，PID 61952，20:14 启动）仍在运行，**我没有结束它**；`globalgamemanagers` 被该进程占用导致直接压缩失败，于是把构建目录复制后压缩。已核对副本 exe 与构建目录 exe SHA256 完全一致（`059C313352892718…`），`Assembly-CSharp.dll` 为 20:49:29 新构建；复制过程中文件读取成功。建议关闭旧窗口后重新从 `Builds/Windows/PlushReserve.exe` 或新 zip 启动，才是本次新版本。
- **交付包**：`Builds/PlushReserve-Windows-QualityEntry-20261216.zip`，**56,809,526 字节**，SHA256 `F6DB017E75A7568393847420BD3D31EF10890C44EFE9D699FB4D4DFE8F35074B`。
- **场景**：本轮未重建/未保存，`MainGame.unity` mtime 仍 19:01:27；Main Camera 仍为用户 `(0,4.4,-0.5)/yaw 0`、位置 (0,28.25,-38.66)。
- **存档**：用户最新 **1,296,952 资金 / 28 抓获 / 28 开卡 / 0 仓库 / escaped=False / 世界 27 个 ID（新增 719、1043）**；备份 `.tools/round10-*`，测试后恢复并核对一致。

## 四、未验证 / 边界

1. 真实键盘 `Input.GetKeyDown(KeyCode.Tab)` 未由人工/自动化真实按键验证；`HandleTabShortcut()` 逻辑与 `Update` 的单行接线通过脚本（直接调用）和代码复核；没有其他系统占用 Tab。建议你在游戏里按一次 Tab 确认。
2. 入仓区分全部在 HUD 层（飞入 token、入口光晕/光环/外圈、Toast、文案、徽标）；场景传送门/娃娃本体/音效未改。「看动效/颜色分出稀有」通过 token 尺寸/数量/形状/星光、入口颜色、脉冲时长与 Toast accent 共同体现；未逐帧录屏。
3. 实拍混合批次 `collect_04_mixed.png` 是 2 只稀有（文案含稀有娃娃）；优质+稀有混合的 `（含优质、稀有娃娃）`、普通+优质+稀有（3 只）由 `check-collect` 断言覆盖，未单独截图。
4. 1024 未另拍截图；帮助 9 格/单入口/标签/面板 Tab 的 1920 实拍已读图，1024 由 check 的画布内/不溢出断言覆盖（帮助 9 格布局按 1920 实测几何）。
5. `ShopIcon` 精灵与旧 `ShopEntry` 相关字段/诊断已清理引用；`.tools` 下旧临时脚本（`ui-final-check.csx` 等）未更新、未提交。
6. 本轮构建期间你的游戏进程仍在运行旧版本；新 zip 是从构建目录副本压缩的，内容与构建目录当前文件一致；请用新包/重新启动确认新功能。
