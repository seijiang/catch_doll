# 发布收尾：latest 包 + FileZilla 上传（固定流程）

> **从 v0.2.21 起，每次打包都必须产出 `Builds/PlushReserve-latest-Windows.zip`，并通过 FileZilla 上传到 `home.ustc.edu.cn` 的 `/public_html`（覆盖旧 latest）。**
> 凭证由用户提供/在 FileZilla 最近站点里；**不要把密码写进任何文件、报告或提交**。

## 1. 版本包（保留）

按既有流程用 Release 目录组装：
`Builds/PlushReserve-v<版本>-Windows-<日期>.zip`（旧版本包保留，不删除）。

## 2. 生成 latest（必须）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/release/make-latest.ps1 -VersionedZip Builds/PlushReserve-v0.2.21-Windows-20261227.zip
# 不传 -VersionedZip 时自动取 Builds 下最新的 PlushReserve-v*-Windows-*.zip
```

脚本会：复制为 `Builds/PlushReserve-latest-Windows.zip` → 校验与版本包 SHA-256 完全一致 → 校验条目数且包含 `PlushReserve.exe` / `使用说明.md`。
**没有 latest 包 = 本次打包未完成。**

## 3. FileZilla 上传（必须）

- 打开 FileZilla（`D:\FileZilla FTP Client\filezilla.exe`）；最近服务器已有 `angels@home.ustc.edu.cn`（FTP，端口 21）。
- 主机 `home.ustc.edu.cn`、用户名 `angels`、密码由用户/站点管理器提供；连接后远端目录切到 `/public_html`。
- 本地目录切到仓库 `Builds`，把 **`PlushReserve-latest-Windows.zip`** 上传（覆盖旧 latest；若提示已存在，选择覆盖）。
- 等「队列: 空」且状态栏出现 `文件传输成功`；刷新远端列表确认大小 = 本地字节数。
- 如可访问外网，复核 URL（`HEAD` 大小/内容，必要时下载比对 SHA-256）：
  `http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`
- 上传后把 latest 的**字节数 + SHA-256 + 上传时间/URL** 写进当轮报告与 `docs/交付说明.md`；不要写密码。

## 4. 现行 latest（2026-12-30，v0.2.25）

- `Builds/PlushReserve-latest-Windows.zip` = `Builds/PlushReserve-v0.2.25-Windows-20261230.zip`：**63,067,239 字节**，161 条目，SHA256 `86e6c33881be1113f4190c9f11b083aa1ccc6add2a4d082100429df39dc6b0bc`。
- 已通过 FileZilla **覆盖上传** `home.ustc.edu.cn:/public_html/PlushReserve-latest-Windows.zip`（文件传输成功，69 秒；远端 63,067,239 字节，2026/12/30 22:07；队列空）。
- 公开 URL：`http://home.ustc.edu.cn/~angels/PlushReserve-latest-Windows.zip`（HTTP 200 / Content-Length 63067239 / Last-Modified 2026-12-30 22:07:54+08:00；完整下载 395.9 秒 SHA256 与本地一致）。
- 证据：`docs/reports/TrialDoorRanks0225/README.md`、`filezilla-upload-0225.png`、`upload-latest-0225.txt`、`latest-http-download-0225.txt`。
- 历史：0.2.24 的 latest（63,066,493 字节 / 15c8d736…）已被本轮覆盖；旧版本包与远端 0.2.0 保留。
