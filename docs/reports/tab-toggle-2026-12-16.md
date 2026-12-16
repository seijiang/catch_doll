# Tab 改为开关（打开/关闭）、默认打开「打开娃娃」+ 操作说明同步 · 修订记录（2026-12-16）

## 一、用户反馈与落实

用户：「Tab能打开就也能关闭吧，当然ESC也正常按返回键逻辑也能关闭没问题。还有就是Tab打开改成默认是打开娃娃。」

- **`HandleTabShortcut()` 改为开关**：
  - 面板未开（且允许）→ `SetBoxShopOpen(true, 0)`，打开共享面板并停在 **「打开娃娃」** Tab（不再默认/直达「能力强化」）；
  - 面板已开（无论当前在「打开娃娃」还是「能力强化」）→ `SetBoxShopOpen(false)` **关闭**；不再执行「切到能力强化」；
  - 守卫不变：`_started && !_paused && !_gateSequence`、非 gacha 舞台、无 confirm/collection/help/audio/victory/settings/藏品详情；开始页、暂停、大门序列、gacha、重开确认（暂停→Restart 后确认框）、暂停中的帮助/图鉴、结算时 Tab 忽略；自由区、抓取区、通关后可用；`Update` 仍接 `Input.GetKeyDown(KeyCode.Tab)`。
- **ESC / 关闭按钮保持原逻辑**：面板开在「打开娃娃」或「能力强化」时 ESC 关闭面板、不误触继续/重开；抽卡舞台先关详情/舞台；「关闭」按钮仍关闭；Tab 不负责关其它弹层。点礼盒仍打开「打开娃娃」。
- **操作说明**：第 9 格 Tab 描述改为 **「打开/关闭商店」**（键帽 Tab、9 格/2×5 布局不变）；入口标签仍 **「按Tab打开商店」**（本轮用户未要求改标签；`按Tab` 提示表示可从该键打开面板）。
- 注释/`HUD.Diagnostic`/`UIAcceptanceDiagnostics` 中「Tab→打开能力强化」改为「Tab→打开/关闭商店（打开默认打开娃娃）」。

## 二、验收与产物

- 全新 Play：`setup-100 → check-run` **97 PASS / 0 FAIL**（`.tools/ui-base-check.txt`）；`check-menu-run` **23 PASS / 0 FAIL**（`.tools/ui-menu-check.txt`）；`check-collect-run` **11 PASS / 0 FAIL**（`.tools/ui-collect-check.txt`）；`check-shop-run` **12 PASS / 0 FAIL**（`.tools/ui-shop-check.txt`）；`check-roam-run` **17 PASS / 0 FAIL**（`.tools/ui-roam-check.txt`）；合计 **160 PASS / 0 FAIL**。新增/更新断言：关→Tab 打开「打开娃娃」（`IsBoxShopOpen`、`tab=0`、OpenTabContent 可见/ShopTabContent 隐藏）、再 Tab 关闭且不阻塞；切「能力强化」→Tab 关闭；点礼盒→打开娃娃；打开/能力强化下 ESC 均关闭；重开确认框打开时 Tab 忽略；暂停/操作说明/图鉴/开始页/大门/gacha/结算忽略；自由区/抓取区/通关后开关；操作说明 `KeyTab`→`Desc_8=打开/关闭商店`。旧断言全部保留。
- Play 实测（用户最新存档恢复后）：Tab 第 1 次 → 面板开且「打开娃娃」选中；第 2 次 → 关闭且不阻塞；再开→点「能力强化」→Tab 关闭；Tab 开→ESC 关闭；暂停中操作说明 9 格、`Desc_8=打开/关闭商店`、timeScale=0；实拍 `tab_01_open_dolls.png`、`help_02_toggle.png`。
- 物理 8/8、世界账本 7/7。
- **构建**：Succeeded，**0 错误 0 警告**，**112,903,116 字节**（`Assembly-CSharp.dll` 21:33:00，已核对 DLL 内含「打开/关闭商店」）；原生启动 1600×900、进程 18760、工作集 309.5MB、非黑 1.0、洋红 0、正常关闭退出码 0。本轮构建时 20:14 的旧游戏窗口已关闭，直接从构建目录压缩（同时核对副本 exe SHA256 一致）。
- **交付包**：`Builds/PlushReserve-Windows-TabToggle-20261216.zip`，**56,810,561 字节**，SHA256 `8761E720A52D329FCACCA2E80556FEEAAE45A323772A2818838D94971FA8D89A`。
- **场景**：未重建/未保存，`MainGame.unity` mtime 19:01:27；Main Camera 仍为用户 `(0,4.4,-0.5)/yaw 0`、位置 (0,28.25,-38.66)；`dirty=False`。
- **存档**：用户最新 **1,963,327 资金 / 31 抓获 / 31 开卡 / 0 仓库 / escaped=False / 世界 30 个 ID（最新新增 1553）**；备份 `.tools/round12-*`（用户退出 Play 后）、`.tools/round11-*`（Play 中备份，已作废）；测试后恢复 round12 并核对一致。

## 三、未验证 / 边界

1. 真实键盘 `Input.GetKeyDown(KeyCode.Tab)` 仍未物理按键验证；`HandleTabShortcut()` 逻辑、Play 内调用/开关/ESC 路径已实测，`Update` 的 Tab 单行接线为代码复核与既有写法；建议你在游戏里按一次 Tab 确认。
2. 入口标签仍为「按Tab打开商店」：Tab 现在同时可关闭；若希望标签也改成「按Tab打开/关闭」或「按Tab打开娃娃」可再改（本轮按用户先前指定的标签保持不变）。
3. 1024 未另拍；帮助 9 格与面板 Tab 的 1920 实拍已读图，1024 由布局断言覆盖。
4. 用户当前 Play 时我们有只读诊断；本轮正式编译前用户已退出 Play，并先备份其最新进度（31/31/0）；测试后已恢复，未丢失用户存档。
