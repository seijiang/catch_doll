# 0.2.2 验收证据

日期：2026-12-26。测试在独立测试副本（`FairgroundCheck20261225`）运行，不写正式玩家存档；正式 Release 另行构建与启动冒烟。

## 运行结果

- Unity 编译：0 错误，Console 0 error。
- 正式 Windows 构建：Succeeded，0 errors，0 warnings，183,200,750 字节原始输出；程序集不含 `PresentationTour`。
- 正式包：`PlushReserve-v0.2.2-Windows-20261226.zip`，63,188,132 字节，SHA256 `BB8F169362C057B97DDD76CE608B385ACA889FB0FD83A5878B7DF8AE2B240C90`。
- 1024×768 / 1600×900 / 1920×1080 各 175 项回归通过，0 FAIL，0 WARN，0 文字溢出（`final-*-log.txt`、`final-*-check-menu.txt`）。
- 物理回归 26/26；世界账本 7/7。
- 正式 Release 冒烟：启动稳定 15 秒，响应正常，关闭退出码 0。

## 开场

`opening-cn-log.txt`、`opening-en-log.txt` 记录各阶段时间、字幕与蓝兔可见状态：

- 0.13s 黑屏，蓝兔不可见。
- 1.66s “这是哪？” / “Where am I?”
- 2.96s “我怎么在这？” / “Why am I here?”
- 4.36s 蓝兔出现，欢迎字幕。
- 7.11s 目标字幕；9.40s 放行字幕；蓝兔在 4.0–10.7s 悬停。
- 10.80s 进入消失淡出；11.45s 完成，`mode=FreeRoam`、`control=True`、相机恢复。

`opening-skip-log.txt`：开场中调用与 Esc 相同的 `HandleEscape` 后 `opening=False paused=False mode=FreeRoam timeScale=1 control=True`。

## 全屏

- `fullscreen-default-log.txt`（测试包不带窗口参数，删除测试产品全屏偏好后启动）：初始 `Screen=True mode=FullScreenWindow`，按钮「全屏：开」；点击一次 → `Screen=False mode=Windowed`，按钮「全屏：关」；点击两次 → `Screen=True mode=FullScreenWindow`，按钮「全屏：开」。
- `fullscreen-windowed-log.txt`（`-screen-fullscreen 0` 启动）：初始窗口/按钮关；点击一次 → 全屏/按钮开；再点击 → 窗口/按钮关。
- 该探针同时覆盖开始页设置；`final-*-check-menu.txt` 覆盖暂停→设置→语言/全屏/操作说明嵌套及 ESC 返回，保持暂停和 `timeScale=0`。

## 本地化

- 中文/English 开场截图与日志；英文 UI 开始页、设置、操作说明、商店（1024/1600）、暂停、局内设置截图。
- `final-*-check-menu.txt` 包含语言切换即时刷新、PlayerPrefs 写盘、Steam 语言映射与回退测试。

## 附图

中文开场：`opening-black.png` → `opening-wake.png` → `opening-line1-cn.png` → `opening-line2-cn.png` → `opening-rabbit-cn.png` → `opening-goal-cn.png` → `opening-look-cn.png` → `opening-roam.png`。

英文开场：`opening-line1-en.png`、`opening-rabbit-en.png`、`opening-goal-en.png`。

设置/英文界面：`settings-cn-1024.png`、`settings-en-1024.png`、`start-en.png`、`help-en.png`、`shop-en-1024.png`、`pause-en.png`、`pause-settings-en.png`。
