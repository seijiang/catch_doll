# v0.2.22：移除娃娃屋里的「目标金库」

日期：2026-12-27。QA 隔离工程 `Logs/TrialCut`（`TrialCutQA_1227`）；正式 Release `0.2.22`。

## 1. 改动

> 用户：场景里的目标金库直接去掉，很奇怪；娃娃屋里面的那个门完全不需要。

**整棵 `目标金库` 子树从场景删除**（不是隐藏/禁用）：用 Unity 批处理打开 `Assets/Scenes/MainGame.unity`，找到 `目标金库`，`DestroyImmediate` 后保存场景；主工程与 `Logs/TrialCut` 场景同步。

- 删除统计：**61 个 Transform / 1 盏 Light / 3 个 TMP_Text / 58 个 Renderer**。
- 具体包含：`目标金库` 根、`左侧门扇`、`右侧门扇`、金库门上的 `门缝铜线`、`金库内衬金光`、`金库顶框`/`左框`/`右框`、`金库暖边左/右/上`、`金库锁轮`/`锁轮轮毂`/`锁轮辐条0-2`/`锁轮灯0-3`/`锁轮草莓`（含草莓叶片/果尖/果籽子节点）、`金库暖光`、`招牌底板`/`招牌金边_上/下`/`招牌铜边_左/右`、`招牌灯珠上0-10`/`下0-10`、`招牌主标题`（亿万娃娃屋）、`目标前缀`（逃离目标）、`目标金额`（¥100,000,000）。
- 场景节点名称对比：旧 896 → 新 835 个 GameObject；只有目标金库相关对象减少（含锁轮草莓的叶片/果尖/果籽 `8→7`、门缝铜线 `2→1` —— 入口双开门那条保留），没有任何其它场景对象被删。`MainGame.unity` 从 2,391,920 → 2,243,736 bytes。
- 现在娃娃堆后墙只露出原有 **`Panorama` 全景壁画**（蓝天/彩虹/游乐场/云朵/蓝兔），两侧圆点目标灯牌 **「抓空」「一亿」** 保留；顶栏 HUD 的 `逃离目标 ¥100,000,000 · x%` 照常。

## 2. 代码清理

- `Assets/Scripts/World/GiantDollRoom.cs`：删除 `vaultDoorLeft`/`vaultDoorRight`/`vaultGlowLight`、`_vaultOpened`/`_vaultAnim`、`Update()` 金库动画、`OpenVaultDoor`/`RestoreVaultState`/`ApplyVaultPose`，以及 `SpawnInitialSandpile` 中复位调用。
- `Assets/Scripts/GameBootstrap.cs`：删除 `dollRoom.RestoreVaultState(Store.State.escaped)`。
- `Assets/Scripts/UI/GameHUDController.cs`：`ShowEscapeVictory` 去掉 `_room?.OpenVaultDoor()`；重开确认去掉 `_room.RestoreVaultState(...)`。
- `Assets/Scripts/World/FairgroundRoom.cs`：`Hall()` 删除对 `目标金库` 的 `Paint`（原来会空引用），加入旧场景兜底：`root.Find("目标金库")` 若仍存在则 `Destroy`；后墙 `Print("Panorama", …)` 不变。
- `Assets/Scripts/Editor/GiantDollSceneBuilder.cs`：删除 `BuildVault` 方法（4,586 字符）与 `BuildVault(root, room, p)` 调用、`vaultGlowMat` 调色板项/材质创建及相关注释；未来重建场景不再生成目标金库。
- `Assets/Scripts/Editor/PhysicsAcceptance.cs`：删除 2 项金库门旧断言与对应测试门；世界账本断言 `7→5`。
- `Assets/Scripts/UI/BrandRuntime.cs`：`ApplyGoalTexts` 删除已不存在的 `目标金额` 分支（未使用 `money` 变量一并删除），仍同步圆形 `圆点灯牌字1`（一亿/5亿）。
- `Assets/Scripts/GameFlowController.cs`、`World/CraneController.cs`：仅更新「开金库/金库招牌」旧注释。
- `Assets/Scenes/MainGame.unity`：Unity 重新保存（移除了 61 个金库节点；`GiantDollRoom` 的 `vaultDoorLeft/right/vaultGlowLight` 引用也随字段删除消失）；`git diff` 分析：只减少目标金库相关名称，无新增场景对象名称。Unity 对剩余部分对象做了文件 ID 重编号，属重存的正常现象。
- 未改：入口推拉门（`EntranceDoorController`）、`EndingSequenceUI`、1 亿钥匙、HUD 目标、预期金额/圆形灯牌、抓取/商店/图鉴/价格/教学/配表。

## 3. 实机验收

**`VaultRemovalProbe`**（新增 `.tools/cinema/VaultRemovalProbe.cs`）：1600×900、1920×1080 各 **23 PASS / 0 FAIL**（`vault-1600-results.txt`、`vault-1920-results.txt`）：

- 场景中 18 个金库专属名称（`目标金库`/左右门扇/内衬/框/暖边/锁轮/轮毂/草莓/暖光/招牌底板/主标题/目标前缀/目标金额）全部无残留；`GameObject.Find("目标金库")==null`。
- `GiantDollRoom` 仍在，但已无 `vaultDoorLeft/vaultDoorRight/vaultGlowLight` 字段和 `OpenVaultDoor/RestoreVaultState/ApplyVaultPose` 方法。
- `门缝铜线` 场景中只剩 1 条且属于 `EntranceDoorController`（入口双开门），金库那条已删。
- 圆点灯牌 `圆点灯牌字1=一亿`、`圆点灯牌字-1=抓空` 仍在且文本正确；`门头品牌字` 保留；后墙/操控台/轮盘/下爪仍在。
- 进入自由区与接管操控台俯瞰截图：`after-no-vault-1600.png`、`after-no-vault-free-1600.png`；世界文字只剩 `珍品入仓/小车编号/一亿/陈列柜铭牌/操控台/门头品牌字/抓空` 等，**没有** `目标金额/目标前缀/招牌主标题`。
- 运行时错误 `runtimeErrors=0`；额外验证 `ShowEscapeVictory`（原 `OpenVaultDoor()` 调用点）在无金库时正常完成通关结算、无空引用；结算后场景仍无金库残留。
- 前后对比：`before-vault-1600.png`（0.2.20 时，娃娃堆后墙有「巨型娃娃屋」招牌/蓝门/¥100,000,000/锁轮）vs `after-no-vault-1600.png`（现在只有全景壁画）；合成 `vault-before-after.png`。

回归（同一 0.2.22 QA 包）：

- `TrialProbe` 1600×900 完整结尾（开场→1亿→钥匙→推拉门→白场→试炼室→蓝兔→敬请期待→自动退出）：**47 PASS / 0 FAIL**（`ending-1600-results.txt`）。
- `TrialProbe -gachaTrial` 1600×900：**59 PASS / 0 FAIL**（`gacha-1600-results.txt`）。
- `PhysicsAcceptance.RunWorldAccounting`：**5/5 通过**（`worldcheck-5of5.txt`；未结算恢复/新档不继承/旧档等量有限存量/点金凭据提交/点金品质重读；原 2 项只针对金库门的断言随金库移除；未重跑 `PhysicsAcceptance.Run()` 的机械/整场景套件）。
- 配表/本地化/价格/教学/推拉门未改；上一轮工坊 `verify --no-browser 756/0/3` 未重跑。

## 4. Release / 包 / latest / FileZilla

- Release：``Succeeded errors=0 warnings=0 bytes=183619454 time=00:00:09.43``；DLL 对比 0.2.21 确认 `vaultDoorLeft/Right/vaultGlowLight`、`OpenVaultDoor/RestoreVaultState/ApplyVaultPose` 等符号消失；无 QA 探针。
- 冒烟：`title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0、Player.log 无 Exception/Error`。
- 版本包：`Builds/PlushReserve-v0.2.22-Windows-20261227.zip`，`**63,062,768 字节**，161 条目，SHA256 `55b1fbdacab244566816822bafff1eeba6ec330f198620785e4e1ad129d6908d``；161 条目，无 QA/构建脚本，`使用说明.md` 与 `docs/晴空游园会.md` 同为 0.2.22。
- **latest 包**：`Builds/PlushReserve-latest-Windows.zip` = 与版本包同字节/同 SHA256（`tools/release/make-latest.ps1` 校验）。
- **FileZilla 上传**：`home.ustc.edu.cn:/public_html/PlushReserve-latest-Windows.zip` 覆盖上传成功（`FileZilla 显示「文件传输成功，传输了 63,062,768 字节（用时150秒）」、远端 `/public_html/PlushReserve-latest-Windows.zip` 大小 63,062,768（覆盖旧 latest；旧 v0.2.0 包保留；队列空）；公开 URL 返回 HTTP 200 / Content-Length 63062768；从 URL 完整下载 63,062,768 字节 SHA-256 与本地完全一致（`55b1fbdacab244566816822bafff1eeba6ec330f198620785e4e1ad129d6908d`）`）；公开 URL `http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`（`HTTP 200 / Content-Length 63062768 / Last-Modified 2026-12-27 16:13:54+08:00；完整下载 SHA-256 与本地一致`）。旧远端 `PlushReserve-v0.2.0-Windows-20261225.zip` 保留；本地旧版本包全部保留。

## 5. 边界 / 说明

- 只移除**目标金库**这一个展示区；入口大门与结尾推拉门是另一个对象，未受影响（完整结尾 47 项 & 推拉门截图仍过）。
- 目标进度/金额仍在顶栏 HUD 与两侧圆点灯牌；不再有世界空间里的 `逃离目标 ¥100,000,000` 文字/金库门/后墙主招牌。后墙全景 `Panorama` 原本就在金库后面，移除后完整露出，无需补画。
- 没有做真人长时试玩/OS 物理键鼠；使用真实场景加载、真实 `ShowEscapeVictory`、真实自由区/操控台/完整结尾 QA 运行与截图验证；FileZilla 通过 GUI 上传并核对远端大小 + 公网 URL 下载 SHA-256。
