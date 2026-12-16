# 2026-12-16 界面与手感修订计划

1. 直接用 Unity GameView 截图读图审查主界面、开始页、抽卡、商店、图鉴与重置确认，列出冗余/遮挡 → 截图为证。
2. 精简 HUD、抽卡、商店与后墙重复文案；单开/十连隐藏无用滑条与进度；全翻后收起按钮；抽卡时隐藏 toast → 1920/1024 截图与 TMP 溢出检查。
3. 增加开始游戏页与 ESC 暂停菜单（继续/重新开始/退出），不在游戏内提示 ESC；处理暂停时时间冻结、输入锁、按钮联动 → 真实 ESC 键与按钮点击验证。
4. 下探时按钮切「停止」并即时提前收爪；夹紧/上升/运送/放下阶段按钮显示状态 → 截图与状态断言。
5. 松爪：固定 3 秒改为动态等待（0.5–1.9 秒），加绿色光束、出口扩散环、薄荷爪灯与「放下中」按钮 → 12 轮基础爪回归、计数完整、正式档干净。
6. 重新生成展示字体 SDF、扫描缺字；重建场景、构建 Windows、原生启动验证；更新文档、压缩包并推送 GitHub。

证据：`docs/reports/ui-menu-feel-2026-12-16.md`、`docs/reports/ui-menu-feel-evidence.txt`、`docs/reports/physical-playtest-live.txt`、`docs/reports/windows-build-result.txt`、`docs/reports/windows-runtime-check.txt`。
