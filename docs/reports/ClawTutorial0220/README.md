# 0.2.20 首次按 F 进入操控台：三步娃娃教学验收

日期：2026-12-27。隔离工程 `Logs/TrialCut`（`TrialCutQA_1227`，不碰正式存档）；QA 脚本 `.tools/cinema/TutorialProbe.cs` → `Assets/QA/`，随 `FairgroundBuild.Test` 构建。

## 1. 需求与文案

第一次从自由区按 **F** 进入操控台时，蓝兔娃娃依次蹦到对应操作控件旁，给三步教学；每步只能点「下一步」，最后一步有「知道了」和「再看一遍」。

| 步骤 | 文案（中文） | 对应操作按钮 | 娃娃/气泡位置 |
|---|---|---|---|
| 1 | `WASD或者滑动左下角轮盘选择抓取位置` | 左下 `MovementDock` 摇杆 | 娃娃站在摇杆右侧；气泡在娃娃右边、浮到下爪按钮上方（不遮下一步控件） |
| 2 | `按空格或者点击下方按钮开始抓取，可再按一次提前结束抓取` | 下方 `Drop`（下爪）按钮 | 娃娃站在下爪按钮右侧；气泡在下爪按钮正上方 |
| 3 | `按Tab或者点击右下角打开商店，可以抽卡或者进行强化` | 右下 `BoxEntry` 礼盒入口 | 娃娃站在礼盒左侧；气泡在娃娃左边、符在入口上方，不遮下爪按钮 |

- 第 2 步用户原句「可在按一次」按语义改为「可**再**按一次」；其余文案逐字采用。
- 每步显示 `1 / 3`、`2 / 3`、`3 / 3` 步骤胶囊与暖黄色目标高亮圈/柔光；娃娃、气泡、高亮圈全部按目标控件的**真实世界角点**定位，每帧在 Canvas 布局后重算（`LateUpdate`），支持 1024/1600/1920。
- 娃娃复用开场/结尾同一张蓝兔 `GachaVisualStyle.PlushDollIcon`，带回弹 pop 动画、轻摆；切换步骤/「再看一遍」会重新蹦出；气泡淡入、高亮圈呼吸。
- 前两步只有一个主按钮「下一步」；第 3 步显示「再看一遍」（次级）与「知道了」（主按钮）。最终步没有「下一步」。
- 「知道了」：关闭并**写入已看标记**；「再看一遍」：回到第 1 步，**不写已看**，可重新走完整流程。

## 2. 触发、持久化与输入锁

- **只走第一次 F 路径**：`GameFlow.Update` 自由区近操控台按 F 现在调用公开 `GameFlow.EnterClawMode()`（与原先 `EnterClawModeInternal` 等价 + 教学）；`EnterClawMode()` 在 `_hud.TryShowClawTutorial()` 中检查 `Store.State.clawTutorialSeen`。
  - 老存档无字段 → 反序列化默认 `false` → 首次 F 会看一次；完成后写 `true`。
  - `ForceStartClawForTests` / `EnterClawModeInternal` 仍绕过教学（旧 QA 流程、`TrialProbe -gachaTrial` 等不会莫名被教学挡住）；已实测。
  - 在自由区未按 F 不会弹；教学不占用开场/自由区。
- **持久化**：`SaveData.clawTutorialSeen`（bool，默认 false）；`GameStore.MarkClawTutorialSeen()` 写盘；`RestartProgress(bool)` 保留「已看」标记（重新开始/首启自由模式清理不重复教学）；删除存档/全新存档重新从 false 开始。未新增 PlayerPrefs key，不改变 `Tools/删除存档` 的键列表。
- **教学期间全锁**：
  - `HUD.IsClawTutorialActive` 纳入 `IsBlockingOverlayOpen` 与 `LockInputs` → `CraneController.SetInputLocked(true)`（WASD/方向键/空格/下爪/相机输入全锁）；`OrbitCameraController` 同锁。
  - 全屏半透明 backdrop `raycastTarget=true` 拦截鼠标/触控点击（摇杆、下爪、礼盒、HUD 其余可点控件都在其下）；气泡自身按钮在上层可点。
  - `PauseGame` / `HandleEscape` 在教学期间直接返回（ESC 不关教学也不暂停）；`HandleTabShortcut`、`OpenGacha`、`SetBoxShopOpen` 被拒绝；`TryStartEndingSequence` 不在教学期间抢触发；`UpdateDropButtonState` 强制 `_dropButton.interactable=false`。
  - 结束（`OnClawTutorialClosed(true)`）：`_clawTutorial=null` → 解锁 `LockInputs`、重置 `_shownCraneState/-1` 并 `UpdateDropButtonState()` 恢复下爪按钮；`CraneController._inputLocked=false` 实测。组件销毁时整层（ backdrop/娃娃/气泡/高亮）一并回收（组件自身就是全屏 Canvas 层）。
  - 兜底：`EnterFreeRoam` 若仍有教学会 `Cancel()`（不写已看）；正常 Flow 下 F/暂停/开盒被锁，不会触发。

## 3. 实机验收（`TutorialProbe`，最终源码）

每档 **57 PASS / 0 FAIL**，四档合计 **228 PASS / 0 FAIL**：

| 运行 | 结果 | 说明 |
|---|---|---|
| 1024×768 中文 | **57 / 0** | `1024-step1/2/3.png` |
| 1600×900 中文 | **57 / 0** | `1600-step1/2/3.png`、`1600-replay-step1.png`、`1600-second-entry-no-tutorial.png` |
| 1920×1080 中文 | **57 / 0** | `1920-step1.png`、`1920-step3.png` |
| 1024×768 英文 | **57 / 0** | `en1024-step1/2/3.png`（英文文案无溢出：`Next` / `Got it` / `Show again`） |

每档覆盖（均通过）：

- 新档进入自由区：未弹教学、`clawTutorialSeen=false`。
- `ForceStartClawForTests()`（非 F）不弹教学；退出后首次 `EnterClawMode()`（F 分支入口）弹出第 1 步。
- 第 1/2/3 步：`CurrentStep`、正文（中/英）、`1 / 3` 胶囊、高亮目标名（`MovementDock` → `Drop` → `BoxEntry`）、按钮组合与按钮文案、无 `TMP isTextOverflowing/isTextTruncated`、娃娃到目标中心 local 距离（1600：**206.6 / 331.6 / 170.5**；1024、1920 同量级，均 < 430 阈值）、高亮圈激活；实拍截图。
- 教学期间：`IsBlockingOverlayOpen=true`；`PauseGame()` 不暂停；`HandleEscape()` 不改状态；`OpenGacha(1)` 不打开；`CraneController.TryStartDrop()` 返回 false 且保持 `Idle`；`CraneController._inputLocked=true`。
- 「再看一遍」：回到第 1 步，正文/目标/娃娃位置回到摇杆旁，`clawTutorialSeen` 仍 false。
- 末步「知道了」：层关闭并销毁、`Store.State.clawTutorialSeen=true`、重新 `new GameStore()` 仍为 true、回到 Claw 可操作、`IsBlockingOverlayOpen=false`、`_inputLocked=false`、下爪按钮恢复 `interactable=true`。
- 退出再进（第二次 F）：不再弹，无 overlay；截图 `second-entry-no-tutorial.png`。
- `RestartProgress(false)`（重新开始）：保留 `clawTutorialSeen=true`，之后再进操控台不重复教学。
- 英文：教学 3 句正文、`Next`/`Got it`/`Show again` 按钮均按英文显示；无溢出。

回归（同一 QA 包）：

- `PriceProbe -priceQA` 1024×768：**24 PASS / 0 FAIL**（0.2.19 完整价/固定折扇仍正常）。
- `TrialProbe -gachaTrial` 1600×900：**59 PASS / 0 FAIL**（旧流程绕过教学，翻牌→收钱离场→结尾完整结束）。

## 4. 本地化与配表工坊

- 新增 6 条通用词条：3 句教学文案 + `下一步` / `知道了` / `再看一遍`；`GameLocalization.Exact`、`localization.json`、`builtin-keys.json`、`translation-memory.json`、fixture `base48-categories/.../localization.json` 同步。
  - 真实：**278 本地化（表内 120 绑定 + 通用 158）/ 内置 158 / 翻译记忆 318**；fixture：**270 loc（绑定 112 + 通用 158）/ 158 / 318**。
  - `serve.py --check` 通过（52 件 / 49 类 / 4 星 / 6 强化 / 2 道具 / 预期 1 亿 / 本地化 278）；`extract-localization.py --check` 通过（278 条覆盖 317 条代码精确词条 + 48 条旧记忆；内置 158 齐全）。
  - `verify.cjs` 的 0.2.19 计数（264/152/312 等）再次同步 +6（270/158/318；删除/新增物品后的 268→266 等 loc 断言也同步）；纯文案新增，无新工坊逻辑。
- `verify --no-browser：**749 通过 / 0 失败 / 3 跳过**（总 752；跳过 3 项无头浏览器流程；`verify-report.json` 已更新；浏览器全量未运行）`；浏览器全量流程本次未运行（`--no-browser`，跳过 3 项）。

## 5. Release / 包

- 正式 Release：``Succeeded errors=0 warnings=0 bytes=183648734 time=00:00:09.14``；全屏冒烟 `title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0、Player.log 无 Exception/Error`。
- 包：`Builds/PlushReserve-v0.2.20-Windows-20261227.zip`，`**63,064,673 字节**，161 个文件，`testzip=None`，无 QA/测试脚本，包内 `使用说明.md` 与 `docs/晴空游园会.md` 同文；SHA256 `36523d3bc76485ba8cdaf7f5021afb9c52ad376ceca364a887f2c51329d66185``；`使用说明.md` 首行 0.2.20 且与 `docs/晴空游园会.md` 同文。
- 0.2.19 及更早 zip 保留不动。

## 6. 边界 / 说明

- 触发路径：`TutorialProbe` 调用的 `Flow.EnterClawMode()` 就是 `GameFlow.Update` 中「近操控台按 F」分支现在调用的同一方法；**没有用 OS 物理键盘注入 F**，也未做真人长时试玩/真实鼠标触控滑动。已用真实按钮 `onClick.Invoke()`、真实输入锁/下爪状态、真实存档读写验证。
- 教学必须点教学按钮：F/ESC/Tab/空格/WASD/鼠标点击其他控件在教学期间被锁；未做「跳过教学」按钮（需求未要求，只给最后一步「再看一遍」）。
- 「第一次」= 该存档首次按 F 进入操控台；`知道了` 后永久记住（重新开始/首启自由模式保留），删除存档后新档会重新教。旧档没这个字段 → 下次首次 F 会看一次。
- 文案修正一处错别字（「可在按一次」→「可再按一次」），未改用户给出的另外两句。
- 没有改 `ForceStartClawForTests`/`EnterClawModeInternal` 的既有行为；旧结尾/价格 QA 回归全过。
