# 2026-12-16 午夜玻璃珍品店大改版计划

设计见 `docs/superpowers/specs/2026-12-16-midnight-glass-boutique-design.md`。

1. Lead：CraneController 修复提前收爪竖向速度残留；PhysicalClawRig 支持 3/6/9 瓣与握力承托垫；出口禁夹 `IsOverChute` 与瞄准警示；升级抓取物理回归。
2. data-economy：48 件描述、形态星数下限、严格星级价格带、整批暴击加价、期望全抓完校验、升级成本下调、补货持久化、Catalog JSON 与本地配表网站。
3. ui-gacha：午夜玻璃珍品店主题、ZCOOL XiaoWei 展示字体、HUD/开始页/暂停/商店/图鉴/卡片重做；抽卡按开卡顺序、星级+形态翻牌动效、描述/形态标签、整批加价显示。
4. scene-avatar：玻璃罩抓取区、门厅自由区/入口门、黄铜操控台、第一人称控制器与角色、传送门与入仓反馈、新灯光/材质/玩偶色板。
5. Lead：模式整合（开始页→自由区→F 接管→退出第一人称、暂停/光标/相机切换、自由区提示、补货触发）；更新测试与加载遮罩；重建场景、Unity 编译/Play/读图迭代、物理与经济回归、构建、文档、压缩包、推送。

约束：队友不运行 Unity Editor/Play/构建；Lead 是所有 Unity 操作与最终提交的唯一执行者。模型红线：不使用其他/更高级模型。
