# 0.2.3 暂停菜单精简与英文防溢出验收

日期：2026-12-26。版本 0.2.3。测试使用 QA 产品 `FairgroundCheck20261225`，不写正式玩家存档。

## 结论

- 暂停菜单现为：**继续游戏 / 设置 / 图鉴 / 重新开始 / 退出游戏**。
- `PauseSettings` 位于原 `PauseAudio` 的整行位置（anchor `.13–.87 × .515–.615`），`PauseAudio`、`PauseHelp` 节点已删除，图鉴整行居中。
- 暂停→设置→音效设置/操作说明均保持暂停、`timeScale=0`；`Esc` 按 操作说明/音效设置 → 设置 → 暂停 → 继续 逐层返回。
- 英文界面实拍覆盖开始页、设置、操作说明、抓取、图鉴、十连拆封、翻牌、单抽、商店、暂停、暂停设置；1024 与 1600 均无文字溢出。
- 中文 1024/1600/1920 各 **175 PASS / 0 FAIL / 0 WARN / 0 文字溢出 / `结束 错误=0`**。
- 物理 26/26，世界账本 7/7；Unity 编译 0 错误。

## 证据对应

- `cn-1024-log.txt`：`Logs/Final023d-1024`，175 PASS，`结束 错误=0`。
- `cn-1600-log.txt`：`Logs/Final023d-1600`，175 PASS，`结束 错误=0`。
- `cn-1920-log.txt`：`Logs/Final023f-1920`，重置 QA 注册表后单跑，175 PASS，`结束 错误=0`。重置前 1920 的两次运行因多轮 QA 存档消耗了房间娃娃，脚本内点金采样失败（UI 回归与溢出仍全过）；备份在 `Logs/QAreg-before-1920-reset.reg`，正式产品注册表未触碰。
- `english-1024-log.txt`、`english-1600-log.txt`：`Logs/EnglishFinal023d-*`，全程无「文字溢出」条目，无缺失按钮。
- `cn-*-check-menu.txt`：`check-menu` 输出，包含 PauseSettings 位于原音效设置位、旧按钮不存在、设置嵌套与 ESC 的断言。

## 截图

- 中文暂停：`pause-cn-1024.png`、`pause-cn-1600.png`、`pause-cn-1920.png`。
- 英文暂停/设置：`pause-en-1024.png`、`pause-settings-en-1024.png`。
- 英文抓取：`claw-en-1024.png`、`claw-en-1600.png`（`Drop`、`Space`、`Tab: Shop` 完整显示）。
- 英文图鉴/开盒：`collection-en-1024.png`、`collection-en-1600.png`、`gacha-ten-en-1024.png`、`gacha-ten-en-1600.png`、`gacha-single-en-1024.png`、`gacha-sealed-en-1024.png`。
- 英文其他：`start-en-1024.png`、`shop-en-1024.png`。

## 英文防溢出改动

- 下爪 `Drop Claw` → `Drop`；入口 `Press Tab for shop` → `Tab: Shop`；交互提示 `F  Use console` / `F  Use gate key`。
- 20 个超长藏品英文名缩短、22 个长分类精简；未解锁标题 `Undiscovered · …` → `Unknown · …`。
- `HoloCardItem` 卡名最小字号由 `max(12.5, size*.66)` 调整为英文可用 `max(12.5, size*.44)`（仅名称，不改变正常字号）；收藏 Record 行 `fontSizeMin` 调为 `max(12.5, 24*.58)`。
- 英文金额 `¥20.61万` / `¥1.05亿` 在翻译层转 K/M（如 `¥206.1K`），记录/最高成交匹配同步支持 `KMB`；抽卡横幅补上 `pull!`，4 条气氛文案缩短。

## 最终包

`PlushReserve-v0.2.3-Windows-20261226.zip`，SHA256 `6D24566AE3BF813A481CD9D9C210C924C89E216CBF3196A07274F23871774FDF`。
