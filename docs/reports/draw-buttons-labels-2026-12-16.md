# 开盒「单抽/十连/全开」+ 十连不足变暗 + 入口标签深底浅字 · 修订记录（2026-12-16）

## 一、用户反馈与落实

| 反馈 | 落实 | 验证 |
|---|---|---|
| 改成「单抽、十连、全开」 | 开盒 Tab 三按钮：`OpenOne`「单开」→**单抽**、`OpenTen`「十连」、`OpenHundred`「百开」→**全开**；节点名不变。**全开 = 一次开完点击时仓库全部**（`OpenGacha(_store.State.dollStash.Count)`；140 只 → 140 张；`OpenBatch` 用实际数 clamp；`_mode`=实际全部数；>100 走 6 列滚动、`01-12 / 140`、收钱离场加宽、无「再拆」）；爪机徽标「单开拆封」→「单抽拆封」。 | 读图 `box_03_pending10.png`、`box_04_all140.png`（140 张结果、`01-12 / 140`、收钱离场单键）；Play 实测：10 只时十连可点；140 只点全开 → `Cards=140`、仓库 0、无再拆、`Diagnostic PASS`；`check-menu` 覆盖 0/1/9/10/12/140 只。 |
| 没有十连时十连按钮应该暗着 | `RefreshHUD`：`available = pending>0 && started && !paused && !gateSequence`；`_open1.interactable = available`、`_open10.interactable = available && pending>=10`、`_open100.interactable = available`；三个按钮各挂 `CanvasGroup`，`ApplyOpenButtonState` 设 `interactable` + `alpha`（可用 1 / 禁用 **0.45**）+ `CanvasGroup.interactable`。`OpenGacha(10)` 在 `pending<10` 时直接拒绝（即使绕过按钮/直接调 API 也不开卡）。空仓三按钮全禁用变暗；暂停/大门序列禁用；自由区/抓取区一致。 | 读图 `box_02_pending9.png`：9 只时「十连」明显灰暗、单抽/全开正常；`box_03_pending10.png`：10 只时十连恢复草莓红/可点；`check-menu`：空仓全禁用+暗、pending=1/9 十连禁用+α≈0.45 且直接触发不开卡、pending=10 恢复、暂停/大门序列禁用、全开 9/12/140 全部打开；`check-roam`：自由区 pending=2 时十连暗、单抽/全开亮。 |
| 右下角开盒/商店文字没底色，有些背景看不清 | 给两个标签加深可可圆角胶囊底 + 奶油白字：新增 `BoxEntryLabelBg`/`ShopEntryLabelBg`（Pill Sliced + `RoundedSliceFitter`，96×30，`#4B3630` α0.90，`raycastTarget=false`），位于图标正下方（y≈-137，与标签同中心）；`BoxEntryLabel`/`ShopEntryLabel` 字色改 Cream `#FFF7EE`，KuaiLe 20 不变；层序 bg < label；`RefreshEntryVisual` 不再改标签颜色（待开启高亮只改徽标/图标/光晕）；不接射线、不挡图标/入口点击/摇杆/下爪/KeyBadge；对比度约 10.6:1。 | 读图 `box_01_roam_labels.png`（自由区）：右下「商店」「开盒」均为深底白字，在木地板/奶油/粉背景上清晰；`check-run` 新断言：深色底 α0.90、96×30、KuaiLe20 奶油字、对比 ≥4.5、位于图标正下方、字在底内、bg 在 label 之前、不挡点击。 |

## 二、改动文件

- UI：`Assets/Scripts/UI/GameHUDController.cs`、`GachaStageUI.cs`、`UIAcceptanceDiagnostics.cs`；`.tools/ui-boutique/check.csx`、`check-menu.csx`、`check-roam.csx`、`empty-state.csx`、`make-check-run.py`、三份 `*-run.csx`。
- 检查修正：入口标签断言原先把图标子物体（柔光/徽标）计入点击区，导致 `图标下方=False/不挡点击=False` 误报；改为 `hitBounds` 按入口/摇杆/下爪/KeyBadge 自身 Rect 计算命中区（不含子物体视觉光环），断言与实拍一致。
- 未改：场景/Main Camera（本轮未重建，仍为用户 `(0,4.4,-0.5)/yaw 0`，场景 mtime 19:01:27）、定价/卡片/再拆/收钱逻辑、设置菜单、自由区/钥匙/大门流程、存档键。

## 三、验收与产物

- **UI 验收**：`setup-100 → check-run`：**96 PASS / 0 FAIL**（`.tools/ui-base-check.txt`）；`check-menu-run`：**22 PASS / 0 FAIL**（`.tools/ui-menu-check.txt`）；`check-roam-run`：**17 PASS / 0 FAIL**（`.tools/ui-roam-check.txt`）；合计 **135 PASS / 0 FAIL**。
- **Play 实测**：主存档临时加到 9 只 → 打开开盒 Tab：十连不可点、单抽/全开可点；加到 10 只：十连恢复可点；加到 140 只：点全开 → 卡片 140、仓库 0、再拆隐藏、收钱离场加宽、`Diagnostic PASS`、滚动进度 `01-12 / 140`；测试后恢复存档。入口标签实拍深底白字可读。
- **物理/账本**：8/8、7/7。
- **构建**：首次构建出现 1 条“uncompiled code changes”警告；刷新/编译后重建 **Succeeded，0 错误 0 警告**，**112,893,388 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 65704、工作集 307.5MB、非黑 1.0、洋红 0、正常关闭退出码 0。
- **截图（均读图）**：`box_01_roam_labels.png`、`box_02_pending9.png`、`box_03_pending10.png`、`box_04_all140.png`。
- **交付包**：`Builds/PlushReserve-Windows-DrawLabels-20261216.zip`，**56,801,878 字节**，SHA256 `382C2E8FB58F94B203D31D450CFD85BE16252A35AF4B7931B4AB76B67A65A99B`（含更新后的 `使用说明.md`）。
- **存档**：用户最新正式存档 **1,640,090 资金 / 25 抓获 / 25 开卡 / 0 仓库 / escaped=False / 世界 24 个 ID（新增 1562）**；备份 `.tools/round8-*`，测试后恢复核对一致。

## 四、未验证 / 边界

1. 1024 本轮未另拍截图；新标签/按钮布局的 `inCanvas`/不重叠/不挡点击由 check 断言覆盖（实拍为 1920）。
2. 全开 140 张只做过一次性能/滚动实测（Play 内可完成、诊断 PASS、末张可见由 check 的 140 只用例覆盖）；更大批量（>140）未测。
3. 十连禁用视觉为 `CanvasGroup.alpha=0.45`（按钮与文字整体变淡），实拍清晰；未做悬停/长按特殊反馈（禁用即 `interactable=false` + `CanvasGroup.interactable=false`，不触发点击）。
4. 音效仍无法试听；入口标签对比度按颜色计算约 10.6:1，已在木/奶油/粉背景实拍确认；暗背景未单独实拍。
5. 旧临时脚本（`.tools/ui-final-check.csx`、`volume-check.csx` 等）仍可能引用旧节点/旧文案，未更新、未提交；自动验收入口为三份 `*-run.csx`。
