# 商店原地刷新（消除按钮闪烁）+ 提示卡高对比 · 修订记录（2026-12-16）

## 一、用户反馈与落实

### 1）「商店给某个东西升级，为什么其他无法升级/已升满的按钮会闪一下」
- **根因**：`GameStore.Notify() → HUD.RefreshHUD()`；`RefreshHUD` 在商店 Tab 打开时每次都 `RebuildShopContent()`（`GalleryUI.Clear(_shopContent)` 后整列重新创建行与按钮）。点一次升级就会把 8 行全部销毁重建，禁用/已满级按钮因此在重建瞬间闪一下。
- **修复**：商店 8 行（6 升级 + 2 道具）只创建一次，缓存 `_shopRows`（`Tag/Effect/BuyLabel/Price/PriceGo/Buy` 等引用）；`RefreshHUD` 改调 `RefreshShopContentInPlace()`，原地更新 `_shopMoney`、等级、当前→下一级效果、按钮文案（升级/已满级/使用）、价格文本与显隐、`interactable`（升级：!maxed && money>=cost；道具：money>=cost && gold_bless 有可点金目标，每次刷新重算）；只有首次/切到商店 Tab 且尚未构建时才 `RebuildShopContent()`；之后升级/买道具/切 Tab 不再 Clear、不建节点、不 Reflow、不跳滚动位置。满级行的 `Price` 节点仍存在但隐藏，子物体数恒定。
- **Play 实测（用户存档 1,236,915）**：打开商店，8 个 `Purchase` 按钮实例 ID 为 `-5393764 / -5393876 / -5393988 / -5394100 / -5394212 / -5394324 / -5394424 / -5394524`；点「顶级拍卖行渠道」升级（-540 万 → 资金 1,184,227）后，8 个实例 ID 与点击前逐一相同；已满级的「涡轮龙门电机」仍同实例禁用、`巨型钛金爪` 余额不足仍禁用；`已强化 · 顶级拍卖行渠道` 提示正常。`check-shop` 覆盖：原地刷新实例/子物体/层级不变；升满同一项同实例变「已满级」+Price 隐藏+禁用、再点不扣款；连续升级多项；买道具；滚动位置保持（0.50→升级→切 Tab→0.50）；钱不足全禁用且点击不生效；无重建、无闪烁。

### 2）「弹出来的比如已强化XX给一点底色边框；同颜色背景下看不到弹出来的框」
- **根因**：Toast 只是纯 `CreamWhite` 面板，无边框、无投影，在奶油/浅粉商店/HUD 背景上糊在一起。
- **修复**：所有 `ShowToast` 统一为高对比实体卡片：`Notice`（容器高 58，LayoutElement）→ `NoticeShadow`（`Shadow` 柔投影，左右外扩 8、下移 5、Cocoa α0.28，最底层、不接射线）→ `NoticeFrame`（深可可 `#4B3630`，Pill Sliced + `RoundedSliceFitter`）→ `NoticeBody`（奶油白 `#FFFCF8` 实底，四边内缩 2.5px）→ `Accent`（左侧强调色条）+ `Message`（Noto 粗体 19 可可字，约 11:1 对比）；所有 Graphic `raycastTarget=false`；仍最多 2 条、2.6s 后销毁，调用点/文案不变。旧提示若 Noto 子集缺字自动回退快乐体，不再出现缺字框。
- **实拍**：`shop_02_toast.png` 中「已强化 · 顶级拍卖行渠道」为深可可边 + 奶油实底 + 明显投影 + 左侧草莓色条，在浅色商店上清晰；`check-shop` 断言结构/几何/颜色/不接射线/Message 在 Body 内/不溢出/在商店之上可见。

### 3）检查脚本坐标基准修正（仅测试）
- 提示卡几何断言原按 `[0,w]` 使用 `RectTransformUtility.CalculateRelativeRectTransformBounds` 的居中局部坐标，导致误报（投影外扩/在 Body 内）；`check-shop.csx` 的 `rel` 改为偏移 `-rect.xMin/-rect.yMin` 对齐到 `[0,w]×[0,h]`，实测投影外扩 8.0/8.0、下移 -5.0、Body inset 2.5、Message 在 Body 内、不溢出；非产品问题。

## 二、改动文件

- UI：`Assets/Scripts/UI/GameHUDController.cs`、`UIAcceptanceDiagnostics.cs`；`.tools/ui-boutique/check-shop.csx`（新）、`check-shop-run.csx`（新）、`make-check-run.py`；`check*.csx` 头注释同步（逻辑未变）。
- 未改：场景/Main Camera（本轮未重建，仍为用户 `(0,4.4,-0.5)/yaw 0`，场景 mtime 19:01:27）、商店行数量/文案/价格/升级数值、Data/定价、开盒/抽卡/入口/设置/自由区/钥匙/大门流程、存档键。

## 三、验收与产物

- **UI 验收**：`setup-100 → check-run` **98 PASS / 0 FAIL**（`.tools/ui-base-check.txt`）；`check-menu-run` **22 PASS / 0 FAIL**（`.tools/ui-menu-check.txt`）；`check-shop-run` **12 PASS / 0 FAIL**（`.tools/ui-shop-check.txt`）；`check-roam-run` **17 PASS / 0 FAIL**（`.tools/ui-roam-check.txt`）；合计 **149 PASS / 0 FAIL**。
- **Play 实测**：主存档打开商店 → 记录 8 个按钮实例 ID → 点升级 → 8 个 ID 全部不变、已满级/余额不足按钮状态不变、余额从 1,236,915 变 1,184,227、提示卡出现；测试后恢复存档。
- **物理/账本**：8/8、7/7。
- **构建**：首次构建 1 条“uncompiled code changes”警告；刷新/编译后重建 **Succeeded，0 错误 0 警告**，**112,899,020 字节**（`docs/reports/windows-build-result.txt`）；原生启动 1600×900、进程 18780、工作集 307.9MB、非黑 1.0、洋红 0、正常关闭退出码 0；场景 mtime 仍 19:01:27（未重建/未保存）。
- **截图（均读图）**：`shop_01_before.png`（商店：禁用/满级按钮状态）、`shop_02_toast.png`（升级后提示卡）。
- **交付包**：`Builds/PlushReserve-Windows-ShopToast-20261216.zip`，**56,805,892 字节**，SHA256 `18240DCBF3246B4F7811CBFA6C65F929578156C2FADF9AE4E47B9AF89AD250C7`（含更新后的 `使用说明.md`）。
- **存档**：用户最新正式存档 **1,236,915 资金 / 26 抓获 / 25 开卡 / 1 仓库 / escaped=False / 世界 25 个 ID（新增 1047）**；备份 `.tools/round9-*`，测试后恢复并核对一致。

## 四、未验证 / 边界

1. 无闪烁通过「不重建（实例 ID/子物体数/层级不变）」证明，未逐帧采样渲染；实拍单帧与 Play 操作正常。
2. Toast：`Shop` 上的「已强化」实拍清晰；其他背景（自由区、抽卡等）由同一结构/颜色保证，未逐背景实拍；2.6s 自动销毁沿用旧协程，未专门等待验证；最多 2 条已由 `check-shop` 断言。
3. `gold_bless` 目标可用性：隔离 HUD `_room=null` 只能验证「无目标→禁用且同实例」；真实房间内有点金目标时的启用/禁用沿旧判定每次刷新重算，未单独在真实场景里点金验证。
4. 1024 未另拍截图；商店/提示卡按同一归一化布局，`check-shop` 的几何断言在 1920 Play 下通过。
5. 旧临时脚本（`.tools/ui-final-check.csx` 等）未更新、未提交；自动验收入口为四份 `*-run.csx`。
