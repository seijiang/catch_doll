# Unity 项目自动刷新（2026-12-27）

## 1. 问题/根因

用户：在 Unity 项目里要按 Ctrl+R 才会更新，希望自动更新。

排查到两层原因：

1. **本机 Unity Editor 的全局 Auto Refresh 被关了**：`HKCU\Software\Unity Technologies\Unity Editor 5.x` 中 `kAutoRefreshMode = 0`（Unity 2022.2+：`0=Disabled`、`1=Enabled`、`2=Enabled Outside Playmode`），旧键 `kAutoRefresh` 不存在。因此外部修改脚本/场景/资源后，Unity 不会在窗口获得焦点时自动 Refresh + 重编译，必须 Ctrl+R。
2. **项目原有的 `ConfigAutoRefresh.cs` 只监听 3 个配表 JSON**（`catalog.json` / `game-config.json` / `localization.json`，0.35s 轮询，EditMode `ImportAsset`+`Refresh`，Play 中热重载配表）。它不监听 `.cs`、`.unity`、`.mat`、图片等其它 `Assets` 资源——这些之前完全依赖 Unity 全局 Auto Refresh；它被关后，脚本/场景等改动就只能 Ctrl+R。

## 2. 处理

### 2.1 开启 Unity Editor 的全局 Auto Refresh（用户级偏好）

通过正在运行的 Unity Editor 的 `EditorPrefs`（MCP `execute_code`）修改并读回：

- 改前：`kAutoRefreshMode=0`，`kAutoRefresh` 未设置（False）
- 改后：`kAutoRefreshMode=1`（Enabled），旧键 `kAutoRefresh=true`；域重载后仍为 `mode=1 legacy=True`；注册表实际值 `kAutoRefreshMode_h2874646975=1`、`kAutoRefresh_h2404942332=1`

说明：这是 Unity 的**全局用户偏好**，不随仓库提交。界面上等价于 `Edit → Preferences → Asset Pipeline → Auto Refresh` 设为 **Enabled**（若不想在 Play 中触发刷新，可设为 **Enabled Outside Playmode**；Play 时配表热重载仍由 `ConfigAutoRefresh` 负责）。

### 2.2 新增项目级自动刷新监听 `Assets/Scripts/Editor/AssetsAutoRefresh.cs`

即便以后换机器/全局偏好又被关，项目自身也能自动更新：

- `[InitializeOnLoad]`，`EditorApplication.update` 每 **0.5s** 轮询 `Assets` 下全部非 `.meta` 文件（当前约 1822 个；三份配表 JSON 排除，仍由 `ConfigAutoRefresh` 负责以便 Play 中热重载）；按相对路径+mtime+length 合成签名；**0.35s 防抖**。
- 变化稳定后，在 **EditMode** 调 `AssetDatabase.Refresh()` → Unity 自动导入 + 重编译（不调用 `refresh_unity`、不需要窗口焦点、不需要 Ctrl+R）。
- **Play 中不刷新**（只保留旧基线）；退出 Play `/ EnteredEditMode` 后若 Assets 有变动会自动补一次刷新，避免打断 Play。
- `RefreshCount`/`LastStatus` 可诊断；无菜单/不写盘、不修改任何资源；只新增一个 Editor 脚本（不进玩家包）。
- 首次安装这个 Editor 脚本时执行了一次性的 MCP `refresh_unity` 让它编译加载；之后不再手动刷新。

## 3. 实机验证（用户正在运行的 Unity Editor，全程 `focused=null` 未抢焦点）

1. **临时资产自动导入**（`Assets/Resources/Config/_autorefresh_probe.txt`，外部 PowerShell 写入，不调用刷新接口）：3 秒后 `AssetDatabase.LoadAssetAtPath<TextAsset>` **loaded=True / meta=True**；`AssetsAutoRefresh.RefreshCount=1`，`LastStatus=已自动刷新（1822 个资源文件）19:44:01`。
2. **新增脚本自动编译**（`Assets/Scripts/Editor/AutoRefreshTempProbe.cs`，外部写入）：12 秒内 `Library/ScriptAssemblies/Assembly-CSharp-Editor.dll` mtime 自动从 `11:43:49Z` 变为 `11:44:31Z`（changed=True）；MCP 查询 `AutoRefreshTempProbe` 类型存在、`Token=AUTO_REFRESH_TEMP_PROBE_1934`、`.meta` 已生成；期间没有调用 `refresh_unity`/Ctrl+R，`focused=null`。
3. **删除自动清理/重编译**：外部删除上述临时脚本与临时资产 → 10 秒内 DLL mtime 再次变化（changed=True），`AutoRefreshTempProbe` 类型消失、临时资产 `assetLoaded=False`、两个 `.meta` 都不存在；无残留。
4. **域重载后再次验证**：临时资产 `_autorefresh_final_probe.txt` 3 秒内自动导入（loaded=True/meta=True，RefreshCount=1，19:45:38，focused=null），删除后 meta 自动清理。
5. `Editor.log` 有 `[AssetsAutoRefresh] 检测到外部文件改动，已自动 Refresh / 重编译（无需 Ctrl+R）` 日志；MCP `read_console types=error` 返回 0 条；最近 Editor.log 里只有域重载时 MCP-FOR-UNITY 的 WebSocket 重连噪声，无编译/自动刷新异常。
6. 原 `ConfigAutoRefresh` 类型仍在，未改其逻辑；两套监听分工：配表 JSON → ConfigAutoRefresh（含 Play 热重载），其它 Assets → AssetsAutoRefresh。

证据摘录：`autorefresh-verification.txt`。


## 5. 2026-12-28 更正：撤回全局 Auto Refresh，只保留 catch_doll 项目内自动刷新

用户反馈：全局自动刷新影响到了 `X:\PM02\client` 项目。复核确认：

- **Unity 的 Auto Refresh 是用户级（全局）Editor 偏好，不是项目级设置**；昨天通过 `EditorPrefs` 设的 `kAutoRefreshMode=1` / `kAutoRefresh=true` 会影响本机所有 Unity Editor 项目（包括 PM02）。这是这次处理不当的地方；`catch_doll` 的项目级 `AssetsAutoRefresh.cs` 本身不会影响 PM02。
- **`C:\Users\xuchaijun\Desktop\Unity.lnk` 没有被改**：LastWriteTime = 2026-12-17 16:49:39（早于本次改动），Target = `X:\PM02\unity\Editor\Unity.exe`，Arguments 为空。它只是 PM02 的 Unity 快捷方式，和自动刷新设置无关。
- **`X:\PM02\client` 里没有我们的脚本**：`Assets/Scripts/Editor/AssetsAutoRefresh.cs` / `ConfigAutoRefresh.cs`（以及 `Assets/Editor/...`）都不存在；PM02 受影响只来自全局 EditorPrefs。
- **已恢复全局偏好**：`kAutoRefreshMode_h2874646975` 从 `1` 改回 `0`（Disabled），并删除我新增的 `kAutoRefresh_h2404942332`（恢复为原先不存在）。5 秒后复查仍为 `mode=0`、旧键缺失。
- 现在：全局 Auto Refresh 关闭（PM02/client 恢复原来的手动 Ctrl+R 行为）；`catch_doll` 仍靠 **项目内** `Assets/Scripts/Editor/AssetsAutoRefresh.cs` 在 EditMode 自动 Refresh/重编译，靠原有 `ConfigAutoRefresh.cs` 做配表自动导入/Play 热重载。两个脚本都只存在于 catch_doll，不依赖全局偏好。
- 提醒：若 PM02 的 Unity 窗口在改回偏好后仍保留旧的内存状态，切回/重启一次 PM02 Unity 即可（当前注册表已是 Disabled）。项目级“自动刷新开/关”无法用 Unity 内置项目设置完成，只能由项目里的 Editor 脚本控制（本项目的 `AssetsAutoRefresh` 就是这种方式）。

## 4. 范围/限制

- 只改开发期 Editor：新增 `Assets/Scripts/Editor/AssetsAutoRefresh.cs`（+meta），改 Unity 用户级 EditorPrefs；**未改游戏运行时代码、未改版本号（仍 0.2.24）、未重打玩家包/未上传 latest**（Editor 脚本不进玩家包，不影响已发布的 0.2.24）。
- Play 模式的“延迟刷新”分支未做真实 Play 切换端到端验证（按 Unity 生命周期实现；EditMode 新增/删除资产与脚本已实测）。
- 全局 Auto Refresh 偏好改动影响本机所有 Unity 项目；如不希望影响其它项目，可在 Preferences 调回原 Disabled——本项目 `AssetsAutoRefresh` 仍能自动刷新 EditMode。
- 首次新增 Editor 脚本仍需 Unity 编译一次（本次由 MCP 一次性 refresh 完成）；之后外部改脚本/场景/配表/图片都不用再 Ctrl+R。
