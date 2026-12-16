# 午夜玻璃珍品店 · 第二轮大改版设计

> **后续变更（2026-12-16 晚，已实施）**：用户反馈「相同物品的价值一样即可」，物品定价由本设计第 3 节的「价格带内 0.55 位置 + 0.35 成色 + 0.10 行情抖动」改为**固定价值**：`basePrice` 即固定价值，`finalPrice = round(basePrice × valueMult)`，成色（condition）与行情抖动（jitter）随机/定价移除，`PullResult.condition` 仅保留中性占位（UI 不再展示品相）；3★–6★ 固定价值区间为 4,660–10,204 / 25,250–51,738 / 141,423–290,803 / 1,049,348–2,419,948，EFC 166,153,129、全升级成本 39,504,887、覆盖比 1.1910；形态仍只决定星数下限，暴击整批加价保留。详见 [固定价值经济记录](<../../reports/economy-2026-12-16-fixed-value.md>)。下文第 3 节与「成色/品相展示」描述为改版前设计，以固定价值记录为准。

日期：2026-12-16。用户已确认四项关键选择：
1. 场景要做第一人称自由区 + 玻璃罩抓取区 + 玻璃前操控台；F 进入/退出抓娃娃，退出回第一人称。操控台有摇杆与按钮，需要简单角色动画配合移动/操作。
2. 视觉选「午夜玻璃珍品店」：墨绿/酒红/黄铜/奶油白、暖射灯、玻璃与黄铜门框，减少霓虹与彩虹。
3. 三形态只是出货星数下限不同：普通 3–6 星、优质 4–6 星、稀有 5–6 星；其余（价格、机制）不因形态额外区别；形态加特效。
4. 经济按「无售价升级、无暴击时的期望全抓完总值 ≥ 1 亿 + 全部升级成本」；若抓完仍未达成目标，继续补货生成新娃娃。

## 一、核心规则

### 1. 抓取
- 提前停止：进入 Closing 时清零 `_verticalVelocity`，不得继续下降；测试记录停止后最小 clawY。
- 出口禁夹：`CraneController.IsOverChute`；在出口平台安全区（`GiantDollRoom.IsInsideChuteExclusion(x,z, margin)`）内不能下爪；键盘和按钮都给出拒绝反馈；瞄准圈变暗/警示色。
- 升级多抓：保持真实物理，不按配额送娃。`clawSize` 提升实际爪径/承托面，并在 Lv4、Lv8 增加爪瓣（3→6→9 瓣）；`clawGrip` 提升弹簧扭矩与承托垫摩擦/宽度；`PhysicalClawRig` 依据 `ComputedPlayerStats.fingerCount` 构建。目标：基础爪减少空抓，满级抓取明显多只；用真实自动抓取测试验证。
- 爪在出口上方时不能下夹（不是只有按钮禁用），返回 False，并播拒绝音。

### 2. 形态（Doll Form）
- tier 0/1/2 对应 普通 / 优质 / 稀有；世界生成与 `StashedDoll.tier`、`PullResult.dollTier` 沿用 0/1/2。
- 星数下限：3 / 4 / 5。`RollItem` 的稀有度池按 tier 下限过滤；不再因形态改价格、成色、暴击等。
- 世界娃：普通无额外特效；优质金色光环/微光；稀有酒红/金色光环与更明显粒子。保留现有皇冠与点金升级。
- 抽卡：卡片显示形态标签；优质/稀有有独立视觉强调；翻牌动效更强。

### 3. 价格与暴击
- 严格按星级分档：同一次售价倍率下，任何 4★ 最终单件价 > 任何 3★，5★ > 4★，6★ > 5★。形态不参与定价。
- 每档用目录中该星级 `basePrice` 的最小/最大值为价格带；抽到的价格由「物品档内位置 0.55 + 成色归一 0.35 + 行情抖动归一 0.10」映射到价格带内，天然不越档。`valueMult` 在价格带之后整体相乘（同一批/同一倍率下不破坏顺序）。验证 `bandMax[r] < bandMin[r+1]`。
- 取消单件暴击翻倍：`isCrit` 仍按原概率判定，但只产生 `PullResult.critBonus = finalPrice`，作为「富豪竞价加价」计入本批总额，不改变卡片面价。`ExecuteGachaPull` 返回的 `totalEarned` 包含加价；单件 `finalPrice` 保持价格带值。`bestPrice` 记录面价。
- 升级「富豪竞价暴击」文案改为「整批加价」；经济回归需更新相应断言。
- 48 件物品每件都要有 1–2 句完整描述；`desc` 在卡面/藏品详情可读。数据写入 `Assets/Resources/Catalog/catalog.json`，`CollectibleDatabase` 运行时优先加载，缺省回退内置列表。

### 4. 经济与补货
- 升级总成本下调并校验：`ExpectedFullClearBase`（无价值升级、无暴击，按平均成色/抖动/形态星数池）≥ 1.15 × (1 亿 + 全部升级成本)。具体数值由数据实现后计算并固定在代码/配表中；网站/编辑器显示校验结果。
- 抓完补货：`GiantDollRoom` 在全部娃娃被抓走且仓库为空、金额未达 1 亿时，可补一批（360 只，新 ID 连续递增），并持久化新增总数量（新 PlayerPrefs 键）；触发由 Lead 的 GameBootstrap/流程控制。达到 1 亿后不补货，可开金库。
- 所有升级成本/关卡仍走 `UpgradeDefs`；不改抓取物理约束来送钱。

### 5. 抽卡展示
- 不再按价值排序：`GachaStageUI.OpenBatch` 保留 `ExecuteGachaPull` 返回的开卡顺序，所有卡片展示/揭晓顺序与抽取顺序一致。移除 `_batch.Sort`；`Diagnostic` 改为检查顺序与保存的抽卡顺序一致（或不再检查价值排序）。现有网页回归脚本中的“降序”断言需更新。
- 翻牌动效按星级 + 形态：3★ 快而轻；4★ 中速；5★ 更慢带光效与轻震；6★ 最慢、金光/酒红爆发；优质/稀有在对应星级基础上叠加光环/粒子并略延长。一键全翻/跳过仍立即完成。百连前 12 张错峰按顺序翻开，其余展示保持开卡顺序。
- 卡面显示：名称、星级、形态、成色/类别、描述（可截断，单开完整）、价格；单开/十连/百连均可读到描述（若空间不足可点击卡片查看详情）。6★/稀有横幅保留并按形态增强。抽卡时隐藏入仓 toast。

### 6. 场景与第一人称
- 布局（z 轴）：入口门/门厅（自由活动区）→ 玻璃幕墙/黄铜框 → 玻璃罩抓取区（娃娃堆、轨道、金库门/品牌灯牌）→ 原后墙；原左前出口位置改为传送门装置（地板传送环 + 竖向导引/光柱），物理收集区位置不变。
- 自由区：墨绿/深色木地板、黄铜门框、酒红丝绒/黄铜陈设、暖色吊灯与壁灯；入口是一扇显眼的黄铜/深色门，门头有品牌字；玩家从门前进入自由区（第一人称出生朝玻璃与操控台）。
- 操控台：玻璃前正中的黄铜控制台，上有实体摇杆与大按钮。靠近显示「F 接管操控台」提示；按 F 进入抓娃娃（当前俯瞰镜头与 HUD 出现）；抓娃娃中按 F 退出回第一人称；ESC 仍开菜单（暂停/继续/重新开始/退出）。第一人称 WASD 移动、鼠标视角、CharacterController 碰撞；抓娃娃时角色在操控台旁（简单人形，手臂随摇杆/按钮输入动画）；第一人称显示简单手臂/手部摆动与操作动作。
- 玻璃罩：黄铜框架玻璃幕墙/玻璃顶棚；可看到内部娃娃堆与灯光；保证抓娃娃俯瞰镜头基本保持现有可读性和操作视野。
- 传送门：青绿/黄铜凹环 + 旋转刻度/粒子/光柱（可读、不过度霓虹）；娃娃入仓时脉冲/吸入；自由区侧可有接收装置；具体视觉由场景实现并用截图验收。
- 场景所有原物理边界/尺寸、抓取物理、娃娃数量、轨道高度不变；只改视觉+新增自由区/玩家/操控台/传送门/门。
- 模块：`FirstPersonPlayerController`（移动/视角/CharacterController/相机）、`ConsoleOperatorController`（操控台摇杆/按钮与简化角色/第一人称手臂动画）、`PortalVisualController`（传送门与入仓反馈）；Lead 负责 `GameFlow` 模式切换/HUD/暂停/光标/输入整合。

### 7. 审美与字体
- 色板：墨绿黑 `#0B1412`、松绿 `#12211D`、抬升 `#1B302A`、酒红 `#4C2028`、黄铜 `#C9A35B`、亮铜 `#E4C47E`、奶油 `#F2E7D3`、暖灰 `#A99E8A`、铜绿 `#4F9C88`、血红 `#8E3A44`、线 `#3A4A42`。星级色：3★ 玉青 `#6FA8A0`、4★ 暮紫 `#9A82B8`、5★ 黄铜 `#D8B25C`、6★ 绛红 `#C24C58`。
- 字体：新增 OFL 的 ZCOOL XiaoWei（站酷小薇，标题/品牌/按钮主字）；正文 Noto Sans SC；保留 ZCOOL KuaiLe 资产但不用于新界面。生成新 SDF 并扫描缺字；许可文件/第三方说明补齐。
- UI：去霓虹渐变/圆润糖果风；墨绿底、奶油字、黄铜细线与小印章、纸张/玻璃质感；按钮减少发光；卡片为奶油/墨绿档案卡+黄铜箔；动画克制。HUD 保持信息必要：品牌、资金、目标进度、图鉴、待开启、保底、开卡入口；不显示 ESC 提示。
- 场景：去粉/青霓虹条（或改成黄铜/暖光细线），用射灯、台灯、玻璃反射、材质层次、少量粒子；娃娃颜色收敛为奶油/莓红/松绿/芥末/雾蓝/梅子等统一色板；高形态金/红特效。

### 8. 本地配表网站
- `tools/catalog-editor/`：静态本地网页（无外网依赖），读取/内置当前 `catalog.json`；可搜索、按星级筛选、编辑 48 件物品的 id/name/category/rarity/basePrice/desc/glyph/accent/sub；实时校验：id 唯一、描述非空、价格带不重叠、星级≥3≤6、必填字段；实时显示 `ExpectedFullClearBase`、`Goal + 全部升级成本`、是否满足 1.15× 余量；导出 JSON（并支持导入 JSON 还原、导出 CSV）。附 `README.md` 说明如何打开/覆盖 `Assets/Resources/Catalog/catalog.json`。提供轻量本地服务器脚本（优先 PowerShell 或 Python），可直接把导出写回工程 catalog.json（可选，但至少下载导出可用）。用无头浏览器或脚本实际验证。
- 游戏 `CollectibleDatabase` 加载 `Resources/Catalog/catalog.json`；无文件时使用代码默认值；缺字/重复 id 校验。数据变更后重建/测试。

## 二、并行分工与写入范围

- **Lead**：`docs` 设计/计划、`CraneController.cs`、`PhysicalClawRig.cs`、`GameBootstrap.cs`、`GameFlowController.cs`（新）、`HUD` 模式接线（UI 完成后）、测试、场景重建/截图/构建/推送。
- **data-economy**：`Assets/Scripts/Data/CollectibleDatabase.cs`、`GameStore.cs`、`Assets/Scripts/World/GiantDollRoom.cs`（仅补货/持久化）、`Assets/Resources/Catalog/**`、`tools/catalog-editor/**`、数据相关 `.tools`/测试。
- **ui-gacha**：`Assets/Scripts/UI/**`、`Assets/Scripts/Editor/DeliverySetup.cs`（字体）、字体文件/OFL、`Assets/Resources/Fonts/**`（新 SDF 由 Lead 生成或脚本生成）；不改 `GameBootstrap`/`CraneController`/`GiantDollRoom`/场景脚本。
- **scene-avatar**：`Assets/Scripts/Editor/GiantDollSceneBuilder.cs`、`Assets/Scripts/World/FirstPersonPlayerController.cs`、`ConsoleOperatorController.cs`、`PortalVisualController.cs`、`OrbitCameraController.cs`、`PlushMeshFactory.cs`、`PlushDoll.cs`、新材质/着色器/场景资源；不改数据/UI/GameBootstrap。

所有队友不得运行 Unity Editor/Play/构建；由 Lead 编译、Play、截图和构建。队友可用 Node/Python 验证网站与纯逻辑。数据/UI 接口约定见下。

## 三、接口约定

- `CollectibleDatabase`：
  - `public static readonly DollFormDef[] Forms`；`DollFormDef { int tier; string name; RarityTier minRarity; string tag; Color accent; Color glow; }`；tier 0 普通/1 优质/2 稀有；minRarity 3/4/5。
  - `public static string GetFormName(int tier)`、`public static Color GetFormAccent(int tier)`。
  - `AllItems` 每项 `desc` 完整；`RollItem(float luckBonus, float valueMult, RarityTier? minRarity, int dollTier)` 语义保持，tier 只作星数下限；`PullResult.critBonus` 新增（long）。
  - `public static long ExpectedFullClearBase()`（或等效方法）与 `public static string ValidateCatalog()` 供网站/测试使用。
- `GameStore`：
  - `PullResult` 新增 `critBonus`，`finalPrice` 为面价（不含加价）；`ExecuteGachaPull` 元组签名不变；`earned` 含加价。
  - `ComputedPlayerStats` 新增 `fingerCount`（3/6/9 由 clawSize Lv≥4/≥8 决定），`clawGrip` 依旧控制握力；`UpgradeDefs` 的 costs/descriptions 相应更新；`maxCatchCount` 不再作为物理上限。
  - `GiantDollRoom`：`public int TotalGenerated`、`public void RestockWave(int count)`（新 ID 连续、持久化新总数、重置/读档兼容）；新 PlayerPrefs 键名由数据实现并在 AGENTS/交付说明记录；`SpawnInitialSandpile` 清除新键。
- `ui-gacha` 使用 `Result.dollTier`、`CollectibleDatabase.GetFormName/GetFormAccent`、`Result.item.desc`、`Result.critBonus`；保留 `GachaStageUI.OpenBatch/TriggerDollBurst/RevealAllCards/Close/Diagnostic` 等 API；`OpenBatch` 不排序。`GameHUDController` 保留 `Initialize/ShowStartScreen/BeginGame/OpenGacha/RefreshHUD/Diagnostic` 等；UI 完成后 Lead 接入第一人称/操控台模式与提示。
- `scene-avatar` 提供：
  - `FirstPersonPlayerController`：`SetControlEnabled(bool)`、`IsNearConsole`（或 `NearConsole`）、`Teleport(Vector3, float yaw)`、`PlayerCamera`；第一人称相机。
  - `ConsoleOperatorController`：`SetOperate(bool)`；内部读取移动/下爪输入或由 Lead 设置；角色/摇杆/按钮动画；暴露 `OperatorRoot`。
  - `PortalVisualController`：订阅 `CraneController` 的事件/状态或由 Lead 调用；入仓脉冲。
  - 场景对象名：`FreeArea`、`GlassPavilion`、`Console`、`Player`、`EntranceDoor`、`Portal`；Lead 用 `FindObjectOfType` 或场景构建赋值。`AudioListener` 保证任一时刻只有一个/或放独立对象。
- 游戏开始时 HUD 仍由 `GameBootstrap` 创建并 `ShowStartScreen()`；Lead 的 `GameFlowController` 负责 Start→FreeRoam、F→Claw/FreeRoam、相机切换、光标、玩家控制；暂停菜单由现有 HUD 提供，Lead 保证恢复时根据模式显示 HUD 或自由区。

## 四、验收

- 编辑模式编译 0 错；Play Console 0 错误。
- 停止后 clawY 不再下降（记录状态/最小 Y）；出口禁夹：出口上方下爪返回 false 且不进入状态；离开后正常。
- 基础/满级爪真实自动抓取对比：记录空抓率、平均入仓、最大单次入仓；至少证明 Lv4/Lv8 爪瓣真实可夹更多、不是强制。
- 全抓完经济：校验期望值 ≥ 1.15×(1 亿+全升级)；补货流程实跑；达到 1 亿后不补货。
- 48 件描述/价格带/形态下限/暴击批次加价的纯逻辑回归；本地网站无头截图/导出回读。
- 卡片按开卡顺序（与 `ExecuteGachaPull` 原始顺序一致）；不同星级/形态翻牌时长与特效；100 张仍全量、可拖到底、不重付、无溢出。
- 1920×1080 与 1024×768 截图检查第一人称自由区、玻璃罩抓取区、操控台、F 进出、暂停、HUD、开始页、抽卡/商店/图鉴；真正读图。
- 构建 0 错误 0 警告；原生启动截图/退出；更新说明、压缩包、推送 GitHub。
- 诚实边界：音效未试听；角色/场景为程序化简化美术，仍需用户确认审美与手感。

## 五、非目标

- 不做多人、不做移动端专门适配、不做存档云同步；不引入新物理约束来强制抓取成功；不为了价格排序改变成色/概率的随机性。
- 不重构全部经济模拟器；保留旧报告为历史，只更新必要回归。
