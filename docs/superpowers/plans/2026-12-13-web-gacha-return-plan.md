# 抽卡回归网页版实施计划

> **执行方式：** 本会话依次实施舞台与演出，同级独立代理只修改卡面与共享视觉工具；Lead独占Unity。无Git仓库，保留已有源码与旧运行包，不初始化Git。

**目标：** 恢复已获用户确认的爆娃—翻牌—收钱流程，百连完整卡片加明显滑条。

**架构：** 保留GameStore.ExecuteGachaPull的单次原子结算。GameHUDController.BuildGacha只重组抽卡覆盖层，GachaStageUI只管展示状态机；HoloCardItem只管卡面/翻转；GachaVisualStyle提供品质色和缓存精灵，GachaPresentationFX只产生短生命周期UI冲击波/彩屑。

**技术：** Unity2022.3、uGUI、TMP；不引入包、不改物理或概率。

## 任务与验证

- [x] 创建 `.tools/web-gacha-check.csx` 并实跑旧版：爆娃图像/底部金额/24像素滑条/深色卡面4项FAIL，全量100卡和排序2项PASS。
- [x] 修改 `Assets/Scripts/UI/GameHUDController.cs` 的BuildGacha：以深色舞台+毛绒图像入口、固定底部金额栏替代展签布局；滑条宽24以上、滑块高对比。保留ScrollRect、完整Grid与已有对外引用。
- [x] 修改 `Assets/Scripts/UI/GachaStageUI.cs`：删除额外特别展品阶段；爆开立即切换卡阵，单开可翻、十连全翻、百连快速错峰揭晓全量；0.58秒滚动金额仅显示，不写钱。
- [x] 修改 `Assets/Scripts/UI/HoloCardItem.cs` 并新增 `GachaVisualStyle.cs`：恢复蓝紫金红框、深色卡面、图稿为主、清晰售价、翻牌弹出，不改网格占位与销毁清理。
- [x] 新增 `Assets/Scripts/UI/GachaPresentationFX.cs`：圆环、少量彩屑、轻震；使用不影响经济随机序列的独立随机源，所有Graphic不拦截点击，关闭时清理。
- [x] 完成一批C#改动后触发refresh_unity并读取error控制台，编译零错误再继续。
- [x] 用隔离111娃娃重跑红测转绿；100张排序、实际滑块拖到底、底部第100件存在、100卡全部揭晓且资金只变一次。另测1/10/100与1024/1920窗口文字溢出、跳过和重入。
- [x] 构建Windows新包，独立启动截图/日志/退出码验证；新压缩包保留旧包，记录功能验证与模型未看图的边界。

## 自检

覆盖所有已批准范围；不改全局GalleryUI风格以免影响商店/图鉴。全量结果不能退化为Top6或汇总。演出通过独立FX随机源，不能改变开卡结果。已先实跑失败基线，没有依赖新代码测试旧行为。
