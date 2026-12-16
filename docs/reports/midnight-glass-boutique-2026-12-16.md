# 午夜玻璃珍品店 · 本轮修订记录（2026-12-16）

> 后续变更（2026-12-16 晚）：物品定价已改为**固定价值**——同一物品在任何形态/批次下同价，成色（condition）与行情抖动（jitter）随机已移除，`catalog.json` 的 `basePrice` 即固定价值；本记录中「成色/行情」「旧价格带 [3,360,13,440]…」「EFC 166,153,232 / 33/33」等描述为改版前口径，**当前口径、数值与验证以 [固定价值经济记录](<economy-2026-12-16-fixed-value.md>) 为准**（EFC 166,153,129、覆盖比 1.1910、C# 34/34）。

## 一、用户提出的问题与本轮落实

| 用户反馈 | 本轮处理 | 实测 |
|---|---|---|
| 下爪中提前停止，收爪后还会往下再探一段 | 停止瞬间清零垂直速度；`Closing/Ascending/Releasing/Idle` 都不再继承下探速度 | `docs/reports/stop-descent-check.txt`：停止后最大继续下探 **0.000m**（阈值 0.08m），PASS |
| 抓到出货口会卡住，希望出口处不能下夹 | 新增出口禁夹区；`Idle` 且 `IsOverChute` 时 `TryStartDrop` 拒绝、空格拒绝、按钮显示酒红「出口禁夹」并禁用；离开自动恢复 | `docs/reports/chute-block-check.txt`：出口上方 `TryStartDrop=False`、保持 `Idle`；移出后正常下爪，PASS |
| 强化后无法多抓、最多三个、经常一个抓不到 | 爪的真实容量来自爪瓣；`clawSize` Lv4 起 3 瓣→6 瓣，配合夹持/承托增强；`GetFingerCount` 上限 6；成长系数收敛为爪径 +5%/级、夹持 +8%/级；9 瓣实测闭合不稳定，弃用 | `docs/reports/upgrade-catch-check.txt`（真实物理爪、4 倍时间、每档 6 轮、自定义统计驱动、不改商店）：基础 3 瓣 2/6、最高 1；6 瓣 Lv4 9/6、最高 2；6 瓣 Lv8 9/6、最高 3；6 瓣 Lv12 7/6、最高 3。升级后平均抓取约为基础 3–4 倍 |
| 房间应是一扇门进入、玻璃罩住的大抓娃娃区 + 自由活动区；娃娃出舱改成传送门 | 第一人称自由前厅（入口门、木地板、陈列柜、红毯）+ 玻璃幕墙后的抓取区；出口改为青绿光柱/刻度环/光尘传送门「珍品入仓」；走到操控台按 F 接管，再按 F 退出 | 实际运行：开始页→开始→第一人称（PlayerCamera，玩家 WASD 可移动）→真实 VK_F 进抓取（Claw、Main Camera、操作员 operating=True）→真实 VK_F 回自由区；ESC 暂停/恢复、重开确认→取消均通过 |
| 操控台：摇杆控方向、按钮抓取；简单角色动画配合输入 | 玻璃前有带摇杆/大按钮的操控台；第一人称有左右手臂（休闲态收在两侧、靠近操控台恢复手扶摇杆/按钮构图）；抓取俯瞰里操作员在操控台推摇杆/按按钮；抓取时镜头仍为俯瞰 | 实际读取 `boutique_16_birth_v4`、`boutique_17_console_v4`、`boutique_18_claw_v4`；俯瞰左下空档可见操作员/摇杆/按钮（约 40×80px@1080p，偏小是已知边界） |
| 娃娃分三个形态：普通 3–6★、优质 4–6★、稀有 5–6★（只影响下限与特效） | 新增 `Forms`：普通/优质/稀有，`minRarity` 分别 3/4/5；不改变价格、成色、暴击或权重；提示与特效按形态区分 | 数据层 .NET 回归覆盖；抽卡卡片显示形态标签；100 连验收 80/15/5 形态 |
| 全抓完应比 1 亿 + 全部升级更值钱，可动态调整；抓完未达成目标再生成娃娃 | 经济重算：期望全清 **166,153,232**、全升级 **39,504,887**、1 亿+全升级 **139,504,887**、覆盖比 **1.1910**；主世界清空后自动补货 360 只（新 ID、累计生成键 `BigCatchDoll_PhysicalWorld_v3_generated`） | C# 回归 33/33；Unity 隔离补货验收（6 只小房间→清空→补货）：ID 6..11、`TotalGenerated=12`、生成键 12，通过；真实 1800 只主世界“抓空→自动补货”未做整轮 Unity 实玩（见边界） |
| 按开卡顺序显示，不按价值排序；不同卡动效不同，高等级更慢更华丽 | 移除 `_batch.Sort`；卡片顺序严格等于 `ExecuteGachaPull` 结果；翻牌时长 3★0.30s / 4★0.44s / 5★0.62s / 6★0.82s，优质 +0.08s、稀有 +0.16s；5★/6★/高形态有粒子和轻震，每批只庆祝一次 | 隔离 HUD 百连验收：100 张卡顺序==开卡顺序、描述==`item.desc`、形态标签齐全、溢出 0、滚到底最后一张完整可见；截图 `boutique_20_100top.png`、`boutique_21_ten.png`、`boutique_22_single.png` |
| 品质高必须价格高，不要例外；每件要有描述；配表用本地网站可编辑+导出；更商业、美观简约、去 AI 味 | 星级价格带严格不重叠（3★ 3,360–13,440 / 4★ 19,040–67,200 / 5★ 106,400–378,000 / 6★ 728,000–3,220,000）；暴击改为整批加价，不改单件面价；48 件 41–63 字中文描述；`catalog.json` 运行时优先加载，失败回退内置默认；`tools/catalog-editor/` 离线编辑站支持搜索/筛选/校验/导出 JSON/CSV/导入/本地保存 | 数据层：C# 33/33、目录默认一致/运行时加载/坏 JSON 回退均通过；网站纯逻辑 85/85、无头浏览器 54/54（证据在 `.tools/catalog-editor-evidence/`）；已实际读取 100 连/十连/单开/商店/图鉴/1024 截图 |
| 审美更接近商业级 | 午夜玻璃视觉系统：墨绿/黄铜/奶油/酒红/铜绿，黄铜细线框，奶油档案卡（墨绿图窗 + 轻纹理），品牌/金额用站酷小薇；场景改为门厅+玻璃幕墙+珍品柜+传送门；俯瞰机位清理前景梁与遮挡，吊爪静止位移到 (9,0) 不挡招牌；高形态光环缩小调淡 | 已实际读图：`boutique_15_start_v4`、`16_birth_v4`、`17_console_v4`、`18_claw_v4`、`20_100top`、`21_ten`、`22_single`、`23_shop`、`24_collection`、`25_ten_1024` |

## 二、关键修复说明

### 1. 提前收爪后继续下探
根因：`Descending` 阶段累积的负 `_verticalVelocity` 在切到 `Closing/Ascending` 后仍被 `Update` 应用。修复：新增 `ZeroVerticalVelocity()`，停止时与 `EnterState(Closing/Releasing/Idle)` 清零。探针 `stop-probe.csx` 在真实爪下探约 0.35s 后停止，跟踪到 `Ascending` 后 0.55s，最大继续下探 0.000m。

### 2. 出口禁夹
`CraneController.IsOverChute` 使用 `GiantDollRoom.IsInsideChuteExclusion`；`TryStartDrop` 在 `Idle` 且 `IsOverChute` 时返回 false；HUD 按钮在 `Idle && IsOverChute` 时显示「出口禁夹」、酒红、禁用、隐藏空格键帽。探针 `chute-block-probe.csx` 把天车真实移动到出口上方与出口外，验证拒绝/恢复。

### 3. 升级多抓与 6 瓣上限
真实多抓能力来自物理爪瓣，而不是假的“容量数字”。`PhysicalClawRig` 支持 3/6/9 瓣，但 9 瓣在闭合路径上大垫片互相顶死，实机出现整轮 0 抓（且不同闭合角试验 4–10 只/12 轮不稳定）；因此最终把 `GetFingerCount` 收敛为 Lv0–3=3 瓣、Lv4+=6 瓣，并把爪径/夹持成长收敛到机械稳定区间（满级 1.60 / 1.96）。同时 9 瓣/超大爪的垫片互不碰撞逻辑保留，但正常升级不再进入该域。最终升级效果仍明显：基础平均 0.33 只/次，6 瓣升级后 1.17–1.50 只/次，单次最高 3 只（6 轮样本；非概率保证）。`clawSize` 商店文案同步改为「3→6 瓣」，`.tools/economy-tests` 的旧 3/6/9 断言已更新为 3/6。

### 4. 站酷小薇「回」字形缺陷
站酷小薇原始 TTF 的「回」轮廓填充异常，直接渲染为实心方块。已确认其余展示字正常；展示字体文案两处改为「关闭」「收钱离场」，正文中的「回」由 Noto 回退。未修改字体文件，许可保留。

## 三、最终验证结果

- **编译**：Unity `refresh_unity` 0 错误；最终构建 0 错误 1 警告（构建器警告，详见 `docs/reports/windows-build-result.txt`）。
- **物理红线**：5/5 通过；**世界账本**：7/7 通过（`PhysicsAcceptance.Run()` / `RunWorldAccounting()`）。
- **流**：真实 VK_F 进入/退出、真实 VK_ESC 暂停/恢复、重开确认与取消、W 前进、自由区到操控台提示均实测通过。取消重开后 0.5s 内玩家控制与光标恢复（`Locked`）。
- **抽卡/UI**：隔离 HUD 验收全部通过（首轮验收记录：`.tools/ui-boutique-check.txt` 为最终重跑结果；重跑顺序为「全新 Play→setup-100→check」）。1920×1080 与 1024×768 截图已读图检查；最终截图已用「关闭」「收钱离场」版本覆盖。
- **经济/数据**：`dotnet run --project .tools/economy-tests` **33/33** 通过（`.tools/economy-regression-v2.txt`）；目录默认一致、运行时加载与坏 JSON 回退由数据层验证；网站 85/85、浏览器 54/54 由数据层验证并留证。
- **构建与原生**：Windows x64 非开发 Mono 构建 **Succeeded，0 错误 1 警告，108,572,708 字节**；原生启动 1600×900、进程 86632、工作集 321.3MB、响应、非黑 1.0、错误着色器洋红 0、正常关闭退出码 0；原生启动截图 `docs/reports/windows-player-startup.png` 已读图确认是新开始页（站酷小薇标题、黄铜细线、底部操作提示）。
- **存档**：测试前发现正式存档已有用户进度（资金 582,437、抓获 8、开卡 6、仓库 2、世界 ID 8 个），已备份到 `.tools/round2-*` 并在所有测试后恢复；当前正式存档与备份一致，测试未替用户清档。测试中曾因 HUD 自动保存写入测试抓取，已从备份恢复并复核；其余探针使用自定义统计/隔离房间，不写真实商店。
- **最终包**：`Builds/PlushReserve-Windows-MidnightGlass-20261216.zip`，**56,388,812 字节**，SHA256 `51AB8A6122B774003FD5FABFC6CF9A360FEE37834FC3475BC23964A84F651990`；包内含 `ThirdPartyNotices/ZCOOLXiaoWei-OFL.txt` 与更新后的 `使用说明.md`。

## 四、最终截图

- 开始页：`Assets/Screenshots/boutique_15_start_v4.png`
- 自由区出生：`Assets/Screenshots/boutique_16_birth_v4.png`
- 操控台前（F 提示）：`Assets/Screenshots/boutique_17_console_v4.png`
- 抓取俯瞰（操作员/传送门/吊爪静止位）：`Assets/Screenshots/boutique_18_claw_v4.png`
- 百连：`Assets/Screenshots/boutique_20_100top.png`
- 十连：`Assets/Screenshots/boutique_21_ten.png`
- 单开：`Assets/Screenshots/boutique_22_single.png`
- 商店：`Assets/Screenshots/boutique_23_shop.png`
- 图鉴：`Assets/Screenshots/boutique_24_collection.png`
- 1024×768 十连：`Assets/Screenshots/boutique_25_ten_1024.png`
- 原生开始页：`docs/reports/windows-player-startup.png`

## 五、未验证项与诚实边界

1. **音效未试听**：音乐/音效仍不能由当前环境试听，手感与听感舒适度需你实机确认。
2. **补货整轮未在 Unity 主世界跑完**：Unity 中以隔离小房间验证了「初始生成→清空→补货」的 ID 区间、`TotalGenerated`、生成键与不重叠；数据层 .NET 回归覆盖了 `PrepareWorld`/补货读档/清零语义。真实 1800 只抓空后自动补货 360 只的整轮流程没有实机从 0 抓到 0（时间成本过高），上线前建议你实际玩到空场确认一次。
3. **9 瓣上限被弃用**：因为闭合不稳定，满级同样是 6 瓣；这是为了“升级后真的能抓”的取舍，不是漏做。满级 6 轮 7 只、最高 3 只，样本量仍小；长样本/不同落点的分布未认证。
4. **操作员在俯瞰中较小**：位于 HUD 左下空档（约 40×80px@1080p），能看清推摇杆/按钮，但不是特写；若你希望更醒目，需要再调机位或做画中画。
5. **网站/编辑器**：离线站点与本地保存已由数据层用 Chrome 无头验证 54/54；未经过你本机浏览器人工操作。截图与日志在 `.tools/catalog-editor-evidence/`。
6. **模型限制**：没有调用任何外部图像/音频模型；视觉审查使用对 Unity 截图的直接读图。截图/日志检查不等于你已认可最终审美与手玩体验。
