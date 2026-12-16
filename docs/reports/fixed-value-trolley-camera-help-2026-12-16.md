# 固定价值开卡 + 仅去长横梁/恢复小车 + 抓取相机可调 + 键位图标 · 修订记录（2026-12-16）

## 一、用户反馈与落实

### 1）「普通形态、稀有形态是什么？不同娃娃只影响物品等级范围，其他不变；简单点，相同物品价值一样」
- **形态解释**：形态是娃娃的档位（普通/优质/稀有），只决定抽到物品的**星级下限**（3-6★/4-6★/5-6★）；不是物品属性，不改变价格/权重/表现。本轮开卡端全部去掉了形态展示，只在抓取时由娃娃档位过滤星数池。
- **固定物品价值（数据/经济）**：48 件藏品 `basePrice` 重算为固定价值（由旧随机定价的期望折算）：3★ 4,660–10,204 / 4★ 25,250–51,738 / 5★ 141,423–290,803 / 6★ 1,049,348–2,419,948，严格不重叠。`finalPrice = baseRolledPrice = round(basePrice × valueMult)`；成色（condition）与行情抖动（jitter）的随机和定价全部移除；`PullResult.condition` 保留中性占位（`id="fixed"`、空 label）；暴击整批加价、保底、抽卡顺序、存档键、形态星级下限不变。
- **经济**：ExpectedFullClearBase **166,153,129**（改版前 166,153,232，差约 103）；全升级 39,504,887；1 亿+全升级 139,504,887；覆盖比 **1.19102**（≥1.15）。形态单件期望：普通 67,107.47 / 优质 173,516.59 / 稀有 481,465.27。
- **UI**：抽卡卡面/详情/图鉴详情/爪机提示/出货横幅不再出现形态、品相/成色（「普通/优质/稀有形态」「全新品」等字样 0）；翻牌时长只按星级 0.30/0.44/0.62/0.82；卡面配色/光环/卡背/特效/轻震/粒子只按星级；十连/百连只留 星级/名称/价格；单开保留 类别 + 完整描述；详情：整行加宽星级药丸 + 类别 + 描述 + 成交价 + 关闭；横幅只按星级（如「6★ 神话出货！」）。

### 2）「开卡时仓库空了这个按钮是不是冗余了」
- `RefreshFooter`：`remain<=0` 时隐藏 `btnOpenAgain`（不再显示「仓库空了」），「收钱离场」从原再拆位置加宽补位（锚点 .57–.975）；`remain>0` 仍显示「再拆 N 件」+ 右侧收钱离场。实测抽完 40 件后：再拆隐藏、仓库 0、收钱离场 .57–.975 可用；点收钱离场可正常关闭舞台。截图 `final_06_empty.png`。

### 3）「抓娃娃时的摄像头配置在哪调整，我要在编辑器里调一下」
- `Assets/Scripts/World/OrbitCameraController.cs` 的 8 个机位参数已做成 **Inspector 可编辑序列化字段**（中文 Header/Tooltip，已序列化到 `Main Camera`）：
  - 默认全景（俯瞰抓取）：`overviewFocus=(4.5,4.4,-0.5)`、`overviewYaw=-14`、`overviewPitch=32`、`overviewDistance=45`；
  - 爪尖跟随：`clawFollowPitch=48`、`clawFollowDistance=26`；
  - 顶视瞄准：`topDownPitch=82`、`topDownDistance=31`。
- **编辑器步骤**：
  1. 打开 `Assets/Scenes/MainGame.unity`，Hierarchy 选 **`Main Camera`**（Camera + `OrbitCameraController`）。
  2. Inspector → **Orbit Camera Controller** 组件 → 三组标题字段里改。
  3. 非 Play 时改 `Overview *` 字段，Scene 相机预览立即按新机位摆好（`OnValidate`）；Play 后从字段值启动；Play 中改 `Overview *` 会平滑跟过去；`Claw Follow`/`Top Down` 字段按 C 切视角时生效；FOV 在 Camera 组件上改（默认 46）。
  4. 改完 **Ctrl+S 保存场景**；**不要再用菜单「重建真实抓取主场景」**（会把 8 个字段与相机位置恢复默认）。想永久改默认值需写回代码常量/构建器。
  5. 恢复默认：组件齿轮 → Reset。
- **验证**：编辑模式下用反射把 `overviewPitch` 32→28 并调用 `OnValidate`：相机 (13.73,28.25,-37.53)→(14.11,25.53,-39.05)，高度 -2.72m；恢复 32 后相机回到原位置。场景重建后字段核对为默认值、初始相机 (13.73,28.25,-37.53)。C/拖拽/滚轮/锁定/FOV 冲量不变。

### 4）「夹子挂的那个小的长方体也去掉了？我只是去掉最长的长条」
- `移动横梁`（主结构/饰带/灯带）仍移除，只保留空 Transform；`轨道电动小车` 6 个可见件恢复：小车机身/金边/散热格栅/编号「01」/车灯 L/R；吊索顶端恢复为小车下方 `RailY-0.7≈18.9`（保存态 pos (9,18.05,0)、scale (0.06,0.85,0.06)）；夹爪挂在吊索下。侧墙蓝轨/玻璃竖梃/物理/坐标/Chute 不变。重建后：小车子物体 6、横梁子物体 0；`final_01_claw.png` 已读图：顶栏下可见粉色小长方体（01/格栅/车灯），无长横梁，吊索连到夹爪。

### 5）「鼠标/拖拽/滚轮为什么不放一起？建议相邻、用图标；操作说明里的开盒、商店直接去掉」
- HelpModal 8 格 2×4：左列 WASD→移动（自由区/天车）、鼠标图标→环视、拖拽图标→转动视角、滚轮图标→缩放（三项相邻）；右列 F→接管/退出操控台、空格→下爪/停止、C→切换视角、ESC→暂停/继续。
- 新增程序化图标 `MouseIcon`/`DragIcon`/`WheelIcon`（96×96，奶油/蜜桃键帽底、可可描边、草莓强调；带 20px 标签「鼠标/拖拽/滚轮」）；WASD/F/空格/C/ESC 仍为键帽；**开盒/商店整项及拆娃娃/买强化文案全部移除**。关闭/ESC 回暂停、timeScale=0 不变。实拍 1920/1024/1600×720 对齐不挤。

## 二、改动文件

- 数据/经济：`Assets/Scripts/Data/CollectibleDatabase.cs`、`GameStore.cs`（仅注释）、`Assets/Resources/Catalog/catalog.json`、`tools/catalog-editor/**`、`.tools/economy-tests/Program.cs`、`.tools/catalog-editor-evidence/**`、`docs/reports/economy-2026-12-16-fixed-value.md`。
- UI：`Assets/Scripts/UI/HoloCardItem.cs`、`CardDetailOverlay.cs`、`GachaPresentationFX.cs`、`GachaStageUI.cs`、`GachaVisualStyle.cs`、`GameHUDController.cs`、`.tools/ui-boutique/check.csx`、`check-run.csx`、`make-check-run.py`、`single-detail.csx`。
- 场景/相机：`Assets/Scripts/Editor/GiantDollSceneBuilder.cs`、`Assets/Scripts/World/OrbitCameraController.cs`、`Assets/Scripts/World/CraneController.cs`（Lead：吊索 top 恢复 18.9 并更新注释）、`Assets/Scenes/MainGame.unity`。
- 未改：抓取物理/碰撞/经济目标/升级价格/保底/暴击加价/存档键/场景布局/角色/音效/入口/圆角与暂停滑条。

## 三、验收与产物

- **UI 验收**：全新 Play → `setup-100 → check-run.csx`：**89 PASS / 0 FAIL**（`.tools/ui-final-check.txt`）；原 85 项 + 新增 4 项（无形态/品相卡面、横幅/爪机提示无形态、翻牌时长纯星级、空仓隐藏再拆/收钱离场补位）。
- **Play 实测**：4000 次 `RollItem` 覆盖 48 件，价格不唯一物品 **0**；`condition` 仅 `fixed:`；EFC 166,153,129。抽空后：批次 40、仓库 0、再拆显示 False、收钱离场锚点 .57–.975 且可用。抽卡前仓库 40 时：再拆显示、收钱 .78–.975。编辑模式相机字段联动见上。
- **数据/经济**（data-economy 本地 + Lead 独立复跑 `catalog-run.ps1 -SkipBrowser`）：C# 回归 **34/34**、目录一致/加载/回退 4/4、网站纯逻辑 **99/99**、无头浏览器 58/58；离线编译 0 错 0 警；网站截图 6 张已读图。证据 `.tools/catalog-editor-evidence/`、[固定价值经济记录](economy-2026-12-16-fixed-value.md)。
- **物理/账本**：`PhysicsAcceptance.Run()` 8/8、`RunWorldAccounting()` 7/7。
- **构建**：Succeeded，**0 错误 0 警告**，**112,962,096 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 20604、工作集 311.0MB、非黑 1.0、洋红 0、退出码 0。
- **截图（均读图）**：`final_01_claw.png`（小车恢复，无长横梁）、`final_02_help.png`/`final_03_help_1024.png`/`final_04_help_1600x720.png`（键位图标表）、`final_05_100.png`（百连无形态/固定价/再拆 40 件）、`final_06_empty.png`（空仓隐藏再拆/收钱离场加宽）、`final_07_single.png`（单开类别+描述+固定价）、`final_08_detail.png`（详情无形态/品相）。
- **交付包**：`Builds/PlushReserve-Windows-FixedValue-20261216.zip`，**56,849,402 字节**，SHA256 `8B3FD3BC1473C1B96E63D71D12DF203A6BB6206A11530833BE3EE36820E6FEC7`（含更新后的 `使用说明.md`）。
- **存档**：用户正式存档保持 **150,955 资金 / 19 抓获 / 13 开卡 / 6 仓库 / 世界 17 个 ID**；备份 `.tools/round5-*`，测试后恢复核对一致；音量偏好 80 保持。

## 四、未验证 / 边界

1. 用户实机观感（固定价/无数值成色后的手感、空仓底部按钮、图标键位表、恢复的小车）待确认；音效仍无法试听。
2. 相机 Inspector 调整：编辑模式 `OnValidate` 已实测即时预览与恢复；拖拽 pitch 下限/滚轮/切视角逻辑未改；`爪尖/顶视` 只暴露 pitch/distance，焦点仍由夹爪/固定高度决定；`Overview` 焦点/角度/距离完整可调。重建场景会覆盖手调值（已在说明中提示）。
3. 旧存档 `CollectionRecord.bestCond` 保留旧字符串；新记录为空串，UI 已不展示；未做迁移。
4. `check.csx` 68,977 字节 > MCP 50K 上限；本轮执行用同断言的紧凑版 `.tools/ui-boutique/check-run.csx`（39,513 字符）；修改 `check.csx` 后运行 `make-check-run.py` 重新生成。
5. 形态：抓娃娃里的娃娃外观/光效仍按档位；开卡端不再展示/参与价格与表现；如也想让抓娃娃里的档位外观统一，需另行说明。
6. 旧 round 的部分 `.csx` 探针仍写死旧价格/成色断言（不在自动回归范围）；当前自动回归以 `.tools/economy-tests` + 网站脚本 + `.tools/ui-boutique/check-run.csx` 为准。
7. 固定价值方案：`basePrice` 本身即固定价值（重算到期望不变，3/4/5/6★ 严格带）；目录/网站/卡片一致；暴击仍是整批加价，不改变单件面价。
