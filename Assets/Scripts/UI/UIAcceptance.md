# 收藏展厅 UI 验收（由 Lead 执行）

本文件保留历史UI手动验收清单，不等于全部项目已实测。2026-12-16 已改为“夜晚糖果游乐厅”画风与展示字体，最新证据见[画风与手感改版记录](<D:/Own/unity_project/catch_doll/docs/reports/art-feel-2026-12-16.md>)；抽卡流程仍沿用回归网页版的方向，证据见[网页式抽卡实测](<D:/Own/unity_project/catch_doll/docs/reports/web-gacha-2026-12-13.md>)。没有将自动布局验证冒充看图审美验收。

## 先行回归与预期

- 未翻牌状态下 NEW 底板与文字应同时消失；非新藏品不应出现空标签。
- 不在 Mask 内的箔膜必须正常可见；进入 ScrollView 后必须被裁剪。
- 已打开舞台时再次调用 OpenBatch 必须返回 false，不应再次扣库存。
- Close 重复调用只通知一次；跳过、翻牌、重新开批不应重复发放回调。
- 百连一键揭晓应立即全部显示，不等待 100 个逐张协程。
- 清空旧网格时必须先 SetActive(false) 并脱离父节点，再延迟 Destroy。
- 所有网格按视口实际宽度计算列数/格宽，不固定 640/215 像素越界。

## Lead 编译后公开入口

在已运行且 HUD 已初始化的场景中执行：

```csharp
return CatchDoll.UI.UIAcceptanceDiagnostics.Run();
```

该方法只检查当前 UI 树、组件引用、排序、NEW、布局宽度与卡片数，不触发购买/抽卡/存档。返回字符串中 FAIL 项必须处理；没有已打开的抽卡批次时会明确 SKIP 抽卡检查。需要在打开各模态框后分别运行。

抽卡截图样例可在真实库存足够时由 Lead 执行（会消耗库存并使用正常经济接口，请备份测试存档）：

```csharp
var hud = UnityEngine.Object.FindObjectOfType<CatchDoll.UI.GameHUDController>();
hud.OpenGacha(100);
return hud.GachaStage.Diagnostic();
```

点击或调用 `TriggerDollBurst()` 进入展品结果；调用 `RevealAllCards()` 一次揭晓全部；调用 `DiagnosticScrollToEnd()` 移到底部，并在下一帧执行 Diagnostic 与截图。另分别覆盖 1 与 10。公开 `SkipPresentation()` 可从封签阶段直接进入已揭晓结果。

## 必须实际覆盖的交互

1. 1920×1080、1366×768、1280×720、1024×768；检查顶部资金/目标与底部三组控件互不重叠，主视野保持通透。
2. 单抽：高比例大卡完整在视口内；卡背细纹、翻转后图标名称价值清楚；图标不被全息遮白。
3. 十连：优先五列两行；低分辨率降列可滚动；所有十张仍在。
4. 百连：排序以最终价值降序、同价稀有度降序；显式拖条可拖到底；第100张真实可见；一键全部揭晓无需等待。
5. 封签页直接跳过、动画中跳过、连续点翻牌、重复 Close/OpenBatch、再开一批；检查库存与收入只结算一次，旧协程无残留。
6. 图鉴查看全部48件并滚到底；筛选后重新进入、未解锁剪影、解锁信息；独立图标的轮廓应可辨，不以同形不同色冒充。
7. 商店低宽度自动一列，滑到底仍能看到所有强化与消耗品；购买后没有一帧重叠的旧卡。
8. 图鉴重置和通关重开均先弹出确认；取消不改变存档；确认只执行一次。
9. 模态框打开时天车与镜头被锁；关闭后恢复；隐藏摇杆必须归零，避免持续移动。
10. 编译 Console 零错误、运行 Console 零游戏错误；UIHoloFoil 无 Mask/RectMask2D 两种场景都检查。

## 推荐截图

- 主玩法 HUD：天车与娃娃堆清晰可见，资金/目标/仓库一眼能读。
- 单抽卡背 + 揭晓大卡（优先6星）。
- 十连全阵、百连顶部和百连底部（可见100/100）。
- 图鉴全品类与商店窄屏、自适应后的重置确认。

## 交付实现与兼容性

- `GameHUDController.Initialize / GachaStage / RefreshHUD / OpenGacha / ShowToast` 签名保留。天车与存档事件仍使用原接口；状态监听改成可解绑的方法，重复初始化不累积订阅。
- `GachaStageUI.Initialize / OpenBatch / TriggerDollBurst / RevealAllCards / Close` 签名保留，旧公开字段保留。TriggerDollBurst 恢复为短促爆娃后进入完整翻牌，不再额外进入特别展品特写。`onMoneyAwarded` 仍是展示回调，经济只在 ExecuteGachaPull 内完成；Close/拆封不再重复通知。
- 新增 `SkipPresentation / Diagnostic / DiagnosticScrollToEnd / CompareResults` 与只读 `Cards / BatchCount / DisplayedCardCount / RevealedCardCount`。显式滚动采用真正 Scrollbar，旧 Slider 引用仍可选绑定。
- HoloCardItem 保留 Bind/RevealImmediate/TriggerFlip 及指针接口，新增整体 NEW 节点；翻转操作内部视觉层，不扰动布局占位；单抽文字随卡宽增大。
- VirtualJoystick 新增 ResetInput，模态框打断拖拽或隐藏时归零。
- 新增 GalleryUI 构建助手、GalleryResponsiveGrid 视口驱动排版、UIAcceptanceDiagnostics 只读检查入口。
- CollectibleIconFactory 的四个 Get 方法保留。48个图稿键全部各有专用case；图标384×384、卡背384×548，仅首次创建并缓存，Texture.Apply关闭CPU可读副本。约28MiB图标纹理显存（不含Unity开销），首次打开全图鉴的生成耗时仍需Lead实测。

## 本轮已执行的静态证据

- 旧版基线：重入保护、跳过入口、NEW底板同步、Mask关键字四项为False。
- 新版静态回归：上述四项、Close幂等、单次收据、脱离布局后销毁、双重重置确认、原API保留均通过源码断言。
- 目录48个glyph与48个图稿case一一覆盖；所有修改C#文件花括号结构快查通过（不是C#编译）。
- 按CanvasScaler公式计算1920×1080、1366×768、1280×720、1024×768下1/10/100张的卡阵宽度均未超视口；十连数学结果为五列两行，实际Canvas布局仍待Unity检查。
- 没有执行Unity MCP、编译、Play、构建或截图检查；不能据此宣称运行/视觉已通过。

诊断只提供结构证据，不等同于画面质量或交互实测通过。

## 2026-12-16 第二轮：开始页、ESC 菜单、停止按钮与松爪反馈

本轮已可直接读取 Unity GameView 截图并逐张检查；以下均已实际运行，截图见 [界面与手感修订记录](<D:/Own/unity_project/catch_doll/docs/reports/ui-menu-feel-2026-12-16.md>)。

- 启动显示开始页；点击「开始游戏」后进入 HUD（`timeScale` 由 0 恢复 1）。开始页与游戏内均无 ESC 提示文案。
- 真实 ESC 按键打开/关闭暂停菜单；暂停/继续、重新开始→确认→取消、退出游戏均实际执行；暂停时天车、镜头、时间冻结，退出后时间倍率恢复。
- 下探中按钮变粉色「停止」，再点即时进入 Closing；夹紧/上升/送回/放下阶段按钮禁用并显示对应状态。
- 松爪：空爪 0.5 秒可继续，有娃娃时等落入收集区（最长 1.9 秒）；绿色光束、出口扩散环、薄荷爪灯与「放下中」按钮可见；入仓 toast 与动态补记正常。
- 1920×1080 / 1024×768：主 HUD、十连、百连、单开、图鉴、暂停菜单实际截图检查；可见文字溢出 0（图鉴 0；暂停 1920 扫描 0、1024 目视正常）。百连真实拖条到底、第 100 张完整可见、不重付；单开/十连不显示滑条与进度；全部揭晓后「一键全翻」收起；抽卡时 toast 隐藏并在关闭后恢复。
- 字体重新生成后扫描 506 文本/3193 字符，缺字 0；构建 0 错误 0 警告；原生启动截图显示开始页，退出码 0。
- 边界：音效未试听；审美、听感与手玩舒适度仍需用户确认。该结论不把自动布局/像素统计当作审美验收。

