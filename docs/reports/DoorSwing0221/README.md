# v0.2.21：结尾开门改为推拉门（绕外侧门轴朝门外推开）+ latest 包 / FileZilla 上传

日期：2026-12-27。隔离 QA 工程 `Logs/TrialCut`（`TrialCutQA_1227`，不碰玩家存档）；正式 Release 为 `0.2.21`。

## 1. 需求与设计选择

> 用户：结束动画开门那里，门不应往两边移动，而是按门本身设计**往前或往后推开**，是推拉的门。

- 入口是**双开门**：门扇宽 1.14m、关闭时门扇中心在 x=±0.60、外侧门框沿在 x=±1.17（门扇根到外沿 0.57m），两个把手靠近中缝（x≈±0.13）。
- 因此按门自身设计：**左/右门扇各绕外侧竖门轴旋转**（不是整扇横移）；选择**朝门外（世界 −Z，远离玩家/镜头）推开**——把手在门厅内侧、门后是门外暖光，结尾镜头从门厅向门外推进；朝外推不会扫到镜头/玩家，也符合「推门出去」的方向。
- 开角约 **102°**（略过 90°，完全让出门洞且读作“推开”）；时长 0.9s（原时长不变），SmoothStep 缓动。
- 门框/门头/门槛/门头灯与字不动；门板、嵌板、把手、把手珠、门缝铜线随各自门扇根绕轴转；暖光面与点光源仍随进度渐亮，`EndingSequenceUI` 时间轴（DoorAt=4.9s → 白场 → 试炼室 → 自动退出 25.6s）未改。
- 读档恢复/重开/自由区按 F 开门共用同一 `EntranceDoorController.Open()/SetOpenImmediate()`；读档为已通关时直接是推开完成态，重开清档复位关闭。

## 2. 代码改动

- `Assets/Scripts/World/EntranceDoorController.cs`：
  - 去掉 `openDistance=1.18` 左右平移；新增 `hingeInset=0.57`、`openAngle=102`、`openDuration=0.9`（`EffectiveHingeInset/EffectiveOpenAngle` 旧场景缺字段回退）。
  - `ApplySwing()`：`hingeLocal = restPos ± inset`；`leaf.localPosition = hingeLocal + Quaternion.Euler(0, ±yaw, 0)*(restPos − hingeLocal)`；`leaf.localRotation = swing * restRot`。左门 `+Y`（自由边由 +X 转向 −Z）、右门 `−Y`（自由边由 −X 转向 −Z）。
  - `Open/IsOpen/IsOpening/OpenProgress/SetOpenImmediate/ResetDoor` 行为与暖光/灯光渐亮保持；`Awake/OnEnable/Start` 缓存关闭位 `localPosition/localRotation`。
- `Assets/Scripts/Editor/GiantDollSceneBuilder.cs`：`BuildEntranceDoor` 注释与控制器字段改为 `hingeInset/openAngle/openDuration`；门扇根/门板几何位置不变。
- 场景 `MainGame.unity` **不需要重建**：旧序列化字段 `openDistance` 被忽略，新字段缺省用代码默认 0.57 / 102° / 0.9s（QA/Release 都实测生效）。
- 未改 `EndingSequenceUI` 时间轴、门光、音效、试炼室、UI 文案。
- 文档：`docs/晴空游园会.md`（0.2.21 玩家说明 + 当前结尾流程文案「绕外侧门轴朝门外推开」）、`docs/交付说明.md`、`tools/release/README.md`、`.tools/cinema/README.md`。

## 3. 实机验收（`DoorProbe`，新增）

**1600×900、1024×768 各 24 PASS / 0 FAIL**（`door-1600-results.txt` / `door-1024-results.txt`；`DoorProbe.cs.txt`）。

1600 关键数据（`DoorProbe` 实时采样）：

| 时刻 | 进度 | 左/右转角 | 门扇中心 dz | 自由边 dz | 铰链误差 |
|---|---|---|---|---|---|
| 4.82s（开门前） | 0 | 0° / 0° | 0 | 0 | — |
| 5.03s | .130 | +4.7° / −4.7° | −0.05 | −0.09 | 0.0000m |
| 5.17s | .293 | +21.2° / −21.2° | −0.21 | −0.41 | 0.0000m |
| 5.31s | .440 | +41.8° / −41.8° | −0.38 | −0.76 | 0.0000m |
| 5.45s | .603 | +66.5° / −66.5° | −0.52 | −1.05 | 0.0000m |
| 5.58s | .744 | +85.4° / −85.4° | −0.57 | −1.14 | 0.0000m |
| 5.72s | .901 | +99.2° / −99.2° | −0.56 | −1.13 | 0.0000m |
| 6.43s（全开） | 1.000 | **+102.0° / −102.0°** | **−0.56** | **−1.12** | **0.0000m** |

- 铰链点全程固定；两扇镜像旋转（左正/右负）；中间态门扇中心/自由边都朝门外 −Z；门把手随门扇外转。
- 与旧滑门对比：全开时中心 dx **−0.69 / +0.69m** + dz **−0.56m**（旧滑门会 dx −1.18/+1.18、dz 0）；不是左右平移。全开角度/位置与 `SetOpenImmediate(true)` 一致；`SetOpenImmediate(false)` 复位回关闭位与 0°。
- 截图：`1600-door-ending-before.png`、`1600-door-ending-swing-25/50/75/late/95.png`、`1024-*`、`ending-full-door.png`、`door-swing-contact-sheet.png`（闭门→21°→42°→66°→85°→99° 接触印样）。视觉上外沿固定在门框、内沿向门外退开；不是两扇向左右平移。

回归：

- `TrialProbe -trialQA` 1600×900 完整结尾（开场→1 亿→推拉门→白场→试炼室→蓝兔→敬请期待→自动退出）：**47 PASS / 0 FAIL**（`ending-full-1600-results.txt`；`ending-full-door.png` 即完整流程的 door 阶段截图）。
- `TrialProbe -gachaTrial` 1600×900（翻牌→收钱离场→结尾全流程）：**59 PASS / 0 FAIL**（`gacha-1600-results.txt`）。
- 与推拉门无关的 0.2.20 三步教学/0.2.19 价格功能未改；上一轮证据仍有效（未重跑教学/价格探针，本轮 QA 包含这些功能，完整 `TrialProbe` 对照通过）。

## 4. Release / 包 / latest / FileZilla

- Release：`Succeeded errors=0 warnings=0 bytes=183649766 time=00:00:09.49`（`release-build.txt`）。
- DLL 对比 0.2.20：`EffectiveHingeInset/EffectiveOpenAngle/hingeInset/openAngle` 新增；`openDistance` 移除；无 `DoorProbe/TrialProbe/TutorialProbe/FairgroundBuild`；0.2.20 教学/价格符号仍在。
- 冒烟：`title=巨型娃娃屋、responding=True、rect=0,0,1920,1080、closed=True、exit=0、Player.log 无 Exception/Error`（`release0221-smoke.txt`）。
- 版本包：`Builds/PlushReserve-v0.2.21-Windows-20261227.zip`，**63,065,874 字节**，161 个文件，`testzip=None`，无 QA/构建脚本，包内 `使用说明.md` 首行 0.2.21 且与 `docs/晴空游园会.md` 同文；SHA256 **`c821676a0c765703fd17a56eca6acdc3f9251d941c5ee35e5173508d8c6c8ce7`**。
- **latest 包（新固定规则）**：`Builds/PlushReserve-latest-Windows.zip` = 同字节/同 SHA256；由 `tools/release/make-latest.ps1` 生成并校验（复制→SHA-256 一致→161 条目含 `PlushReserve.exe`、`使用说明.md`）。以后每次打包都必须产出 latest；流程见 `tools/release/README.md`。
- **FileZilla 上传**：已通过已连接的 FileZilla（`angels@home.ustc.edu.cn`，FTP 21，远端 `/public_html`）上传 `PlushReserve-latest-Windows.zip`（`FileZilla 显示「文件传输成功，传输了 63,065,874 字节（用时141秒）」、远端 `/public_html/PlushReserve-latest-Windows.zip` 大小 63,065,874（队列空，旧 v0.2.0 包保留）；公开 URL 返回 HTTP 200 / Content-Length 63065874；从 URL 完整下载的 63,065,874 字节文件 SHA-256 与本地完全一致（`c821676a0c765703fd17a56eca6acdc3f9251d941c5ee35e5173508d8c6c8ce7`）`）；远端大小与本地 63,065,874 一致；URL：`http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`（`HTTP 200 / Content-Length 63065874 / Last-Modified 2026-12-27 15:57:42+08:00；完整下载 SHA-256 与本地一致`）。旧远端 `PlushReserve-v0.2.0-Windows-20261225.zip` 保留未动。
- 0.2.20/0.2.19 等本地旧包保留；0.2.20 没有 latest 副本（规则从本轮开始）。

## 5. 边界 / 说明

- 未改碰撞/可行走区域；门本来就是纯视觉，玩家不能穿过入口墙；朝外推开超出墙外空间，无相机/玩家碰撞风险。
- 推拉方向选择**朝门外（−Z）**：若想朝门厅内侧（朝镜头）拉/推，只需把 `EntranceDoorController.ApplyProgress` 中左/右 `degrees` 符号取反（或设 negative `openAngle`）；本轮按“推门出去 + 不扫镜头”实现。
- 门动画是程序化绕轴旋转（无物理铰链/无额外碰撞）；开门过程为 0.9s SmoothStep；102° 略过 90°，门扇在门外略过垂直。
- 验收通过真实 `EndingSequenceUI`/`EntranceDoorController` 运行采样与截图；UI 阶段截图有帧时序近似（时间已在 SNAP 行记录），未做 OS 物理键鼠或真人试玩。FileZilla 上传通过 GUI 操作并核对远端大小/URL。
