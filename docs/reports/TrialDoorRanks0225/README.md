# v0.2.25：试炼室四扇门号 01–04 → 03–06，数字使用对应星级主色

日期：2026-12-30。隔离 QA 工程 `Logs/TrialCut`（产品名 `TrialCutQA_1227`）；正式 Release `0.2.25`。

## 1. 用户需求与改动范围

把结尾进入另一个房间（冷青灰试炼室）后的四扇门编号从 **01–04** 改为 **03–06**，分别对应 3★/4★/5★/6★，并让门牌数字颜色对应星级颜色；**只改数字和数字颜色**，不加入任何文字/预示。

改动只在 `Assets/Scripts/World/TrialChamber.cs`（+ 版本号与 QA 探针）：

- `Build()` 的门号来源由 `i + 1` 改为 `DoorRanks = { 3, 4, 5, 6 }`；仍按 `TrialDoor_0..3` 顺序挂四面门，保留原来的两位钢印格式（左侧 `0` + 右侧门号），所以实际显示为 **03 / 04 / 05 / 06**。
- 新增 `DoorTint(i)`：直接取 `GachaVisualStyle.Accent((RarityTier)DoorRanks[i])`（游戏内星级主色）转成顶点 RGB，**两位数字（含前导 0）都使用该星级色**：
  - 03 → 3★ 薄荷 `#74D6C4`
  - 04 → 4★ 葡萄紫 `#AA9CEC`
  - 05 → 5★ 奶黄金 `#F6BE4F`
  - 06 → 6★ 草莓红 `#F0526B`
- 原 `Digit` 的七段遮罩只写到 0–4（默认 `102` 是 4）；本轮补全 **5 = 109、6 = 125**（`DigitMask`：0=63、3=79、4=102、5=109、6=125），否则 05/06 会画成 04 的形状。
- 去掉原来统一的米白数字色 `Paint = 0xD3D5C3`；`TrialChamber` 的其它墙体、门体、黄黑条、红灯、顶灯、地面、镜头时间线、持枪、蓝兔对白、片尾及配表/本地化/存档/玩法**均未改**；没有新增任何文本。
- 镜头沿用的墙面访问顺序不变：现在依次入镜 **06 → 03 → 04 → 05**（原来 04 → 01 → 02 → 03），最后停在 05 门前。

改动文件：`Assets/Scripts/World/TrialChamber.cs`；`ProjectSettings/ProjectSettings.asset` 与 `Logs/TrialCut/Assets/Editor/FairgroundBuild.cs` 的版本号 `0.2.24 → 0.2.25`；QA `.tools/cinema/TrialProbe.cs`（仅探针断言/截图命名，随 QA 包，不进正式包）。

## 2. 实机验收（`TrialProbe`，1600×900，0.2.25 QA）

完整结尾 **50 PASS / 0 FAIL**（`ending-results.txt`）——原 47 项 + 本轮 3 项新断言：

- `试炼室门号 03/04/05/06 对应 3/4/5/6 星`：`TrialChamber.DoorRanks == 3,4,5,6`
- `门牌数字=3★薄荷/4★葡萄紫/5★奶黄金/6★草莓红 74D6C4,AA9CEC,F6BE4F,F0526B`：`DoorTint(0..3)` 与 `GachaVisualStyle.Accent` 逐项一致
- `0/3/4/5/6 七段数字遮罩`：63 / 79 / 102 / 109 / 125
- 原有四门入镜：`door06`（0.43,0.50）、`door03`（0.48,0.48）、`door04`（0.55,0.53）、`door05`（0.51,0.58）均 PASS（相机访问同一批 `TrialDoor` 墙，截图名同步新门号）。
- 实拍截图（在 1600×900 全屏画面截取）：`door03.png` 显示薄荷绿 **03**、`door04.png` 紫色 **04**、`door05.png` 金色 **05**、`door06.png` 草莓红 **06**、`room.png` 首帧左侧 **06**（右侧边缘露出 03 的 0）。数字清晰、无新增文字/解说、无溢出；`runtimeErrors=0`，退出码 0。
- 对比：`before-room-01to04.png`（0.2.24 原 `room.png`：左侧 04 米白） vs `room.png`（0.2.25：左侧 06 草莓红）；`before-after-room.png` 拼图；`door-ranks-grid-03-06.png` 四门 2×2 星级色总览。
- 回归（同一 0.2.25 QA 包，1600×900）：`gachaTrial` **62/0**（原 59 + 同样 3 项试炼室断言，`gacha-results.txt`）；`GachaShowcaseProbe` **44/0**（`showcase-results.txt`）。
- 未重跑物理/世界账本/配表工坊 verify（本轮未改这些模块）；未做真人鼠标试玩（结尾为不可交互电影演出，通过真实流程的 QA 截图验证）；仅 1600×900 窗口截图，Release 做 1920×1080 默认全屏冒烟。

## 3. Release / 包 / latest / 上传

- Release：``Succeeded errors=0 warnings=0 bytes=183624062 time=00:00:09.3277856``；`Logs/TrialCut/Release/PlushReserve_Data/Managed/Assembly-CSharp.dll` 含 `DoorRanks` / `DoorTint` / `DigitMask` / `TrialChamber`，不含 `GachaShowcaseProbe` / `TrialProbe` / `FairgroundBuild`。
- 默认全屏冒烟：``title=巨型娃娃屋 responding=True rect=0,0,1920,1080 closed=True exit=0；Player.log 无 Exception/Error``。
- 版本包：`Builds/PlushReserve-v0.2.25-Windows-20261230.zip`；`**63,067,239 字节**，161 条目，SHA256 `86e6c33881be1113f4190c9f11b083aa1ccc6add2a4d082100429df39dc6b0bc``；161 条目、`testzip=None`、无 QA/构建脚本、含 `ThirdPartyNotices`；包内 `使用说明.md` 与 `docs/晴空游园会.md` 同字节（首行 0.2.25、无占位符）。
- **latest**：`Builds/PlushReserve-latest-Windows.zip` = 0.2.25 同字节/同 SHA256。
- **FileZilla**：`home.ustc.edu.cn:/public_html/PlushReserve-latest-Windows.zip` 覆盖上传（`FileZilla 显示「文件传输成功，传输了 63,067,239 字节（用时69秒）」；远端 `/public_html/PlushReserve-latest-Windows.zip` 大小 63,067,239、修改时间 2026/12/30 22:07；覆盖确认「覆盖(O)」→确定；队列空；旧 v0.2.0 包保留`）；截图 `filezilla-upload-0225.png`。公开 URL `http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`；`HTTP 200 / Content-Length 63067239 / Last-Modified 2026-12-30 22:07:54+08:00；完整下载 63,067,239 字节（395.9 秒）SHA-256 与本地一致`。旧远端 v0.2.0 包与本地旧版本包保留。
- 说明：旧 0.2.24 latest 被本轮 0.2.25 覆盖；本轮未改配表/概率/价格/存档/物理；`docs/晴空游园会.md` 当前试炼室描述已从 01–04 更新为 03–06 并写明星级色与新的镜头读序；历史段（如 v0.2.16）保留当时记录。
