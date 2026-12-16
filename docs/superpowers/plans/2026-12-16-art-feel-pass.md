# 2026-12-16 画风与手感改版计划

依据：`docs/ART_DIRECTION.md`；已安装的技能见 `.dsh/skills/THIRD_PARTY_SKILLS.md`。GitHub `seijiang/catch_doll` 已先推送 `627b869`。

## 文件归属（并行，避免重叠）

- task-1 / ui-art：Assets/Scripts/UI/{GameHUDController,GalleryUI,GachaVisualStyle,HoloCardItem,GachaStageUI,GachaPresentationFX,GalleryResponsiveGrid}.cs
- task-2 / world-art：Assets/Scripts/World/PlushMeshFactory.cs、Assets/Shaders/PlushFabric.shader、Assets/Scripts/Editor/GiantDollSceneBuilder.cs
- task-3 / audio-feel：Assets/Scripts/Audio/ProceduralAudioEngine.cs
- Lead：docs/ART_DIRECTION.md；字体与 ArcadeFonts.cs、DeliverySetup.cs；OrbitCameraController.cs、CraneController.cs、GameBootstrap.cs；Unity 导入/编译/场景重建/Play/构建/打包/Git。

## 步骤与验收

1. 字体：下载 ZCOOL KuaiLe（OFL），加入许可；生成 SDF 资源，缺字回退 Noto；展示字体仅用于标题/金额/按钮/横幅。
2. 世界：八主题糖果色玩偶+轮廓；PlushFabric 支持 URP 附加灯与实例化；GiantDollSceneBuilder 改成夜色霓虹游乐厅、中文品牌、适度 Bloom/ACES；不改物理、碰撞、存量与场景引用。
3. UI：统一糖果色板/圆润排版；抽卡卡面饱和品质渐变、更大更满、全量100张、明显滑条；保留既有API与测试节点名；不触碰经济与存档。
4. 手感：镜头指数平滑 + `AddCameraImpulse` 短促反馈（夹紧/入仓/松开），无输入接管；水平移动加速更快；准心/爪体灯反馈；音频层次提升；不动抓取物理参数、概率、价格。
5. 验证：编译零错误；Play 先测新旧镜头冲量回位、移动加速与停止；重建场景后检查新字体/灯光/着色器/Play错误；重跑物理5/5、账本7/7、经济25/25、抽卡单/十/百与真实拖条；多分辨率截图；独立 Windows 构建启动退出；只读审查；更新文档/压缩包，commit + push GitHub。

## 完成状态（2026-12-16）

- [x] 字体：ZCOOL KuaiLe + OFL 加入；Resources 展示字体 1343 字形，回退 Noto；实测 431 文本/2811 字符缺字 0。
- [x] 世界：八主题糖果色+独立轮廓+皇冠；PlushFabric 附加灯/sRGB 线性/绒边；场景重建为夜晚糖果游乐厅，保留物理边界与引用。
- [x] UI：糖果霓虹色板、展示字体、品质渐变卡、单开大卡/十连两行全见/百连100张全量+真实拖条；HUD/商店/图鉴/确认统一。
- [x] 手感：镜头指数平滑+冲量回位 PASS；水平 0.50s 到 6.20、松手 0.45s 归零；瞄准圈/爪灯/拒绝音/升级合成音已接入。
- [x] 验证：Unity 最终编译 0 错误；物理 5/5、账本 7/7、经济 25/25；正常 Play 单周期 18.94s；基础爪 12 轮 10/12；1920/1024 多状态截图与 0 溢出；Windows 构建 0 错误 0 警告；原生 1600×900 前台抓取、非黑 0.846、洋红 0、退出码 0。
- [x] 文档：ART_DIRECTION、art-feel 报告、交付说明、字体许可、技能来源许可、UIAcceptance 更新；新压缩包 `PlushReserve-Windows-CandyArcade-20261216.zip`。
- [x] 代码提交 a038b2a 已推送到 GitHub；随后补充 BuildDelivery 许可/说明自动拷贝与 Forward 构建守卫、稀有横幅最高品质优先修正、最终构建与原生复验、文档收尾，见 main 最新提交。独立只读审查未发现 P0/P1，3 项 P2 已全部处理。
- [x] 模型无法看图/试听与人工手玩边界已在文档写明。

## 回退

旧版本：`git 627b869`；旧构建压缩包 `Builds/PlushReserve-Windows-WebGacha-20261213.zip` 保留。场景重建前已由 Git 保存旧 MainGame.unity 与材质增量；新构建压缩包另起名，不静默覆盖旧包。
