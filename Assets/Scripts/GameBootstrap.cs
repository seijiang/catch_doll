using UnityEngine;
using UnityEngine.EventSystems;
using CatchDoll.Audio;
using CatchDoll.Data;
using CatchDoll.UI;
using CatchDoll.World;

namespace CatchDoll
{
    /// <summary>
    /// 整个《亿万娃娃屋》的游戏主入口引导器：
    /// 自动初始化经济存档、音频合成器、物理参数调优、有限娃娃房、物理天车、轨道相机与收藏展厅界面。
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        public GiantDollRoom dollRoom;
        public CraneController craneController;
        public OrbitCameraController cameraController;
        public FirstPersonPlayerController firstPersonPlayer;
        public ConsoleOperatorController consoleOperator;
        public PortalVisualController portalVisual;

        public GameStore Store { get; private set; }
        public GameHUDController HUD { get; private set; }
        public GameFlowController Flow { get; private set; }

        /// <summary>配表热重载完成后由 Editor 监听调用：刷新 HUD 缓存（图鉴/商店/本地化文本）。</summary>
        public void RefreshAfterConfigHotReload()
        {
            if (HUD != null)
            {
                HUD.RefreshAfterConfigHotReload();
                BrandRuntime.ApplyGoalTexts(HUD);
            }
        }

        private void Awake()
        {
            Instance = this;
            GameLocalization.Initialize();
            GameSettings.Initialize();
            Application.targetFrameRate = 60; // 编辑器建场景时的设置不会带入独立进程，运行时明确限帧。

            // 标准重力；夹持和滑落取决于关节力矩与接触，不额外修改娃娃重力。
            Physics.gravity = new Vector3(0f, -9.81f, 0f);
            Time.fixedDeltaTime = 1f / 60f;
            Time.maximumDeltaTime = 0.1f;
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 4;
            Physics.sleepThreshold = 0.025f;
            Physics.defaultContactOffset = 0.008f;
            Physics.reuseCollisionCallbacks = true; // 碰撞回调只即时读取，复用以减少大堆接触时的GC。

            // 确保 EventSystem 存在
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }

            // 确保实时合成音频引擎存在
            if (ProceduralAudioEngine.Instance == null)
            {
                var audioGo = new GameObject("ProceduralAudioEngine");
                audioGo.AddComponent<ProceduralAudioEngine>();
            }

            Store = new GameStore();
            bool clearedForFreeMode = Store.PrepareFreeModeOnLaunch();

            if (dollRoom == null) dollRoom = FindObjectOfType<GiantDollRoom>();
            if (craneController == null) craneController = FindObjectOfType<CraneController>();
            if (cameraController == null) cameraController = FindObjectOfType<OrbitCameraController>();
            if (firstPersonPlayer == null) firstPersonPlayer = FindObjectOfType<FirstPersonPlayerController>();
            if (consoleOperator == null) consoleOperator = FindObjectOfType<ConsoleOperatorController>();
            if (portalVisual == null) portalVisual = FindObjectOfType<PortalVisualController>();

            Store.Save();
            if (dollRoom != null)
            {
                FairgroundRoom.Dress(dollRoom);
                if (clearedForFreeMode)
                {
                    // 首次进自由模式：原通关世界的补货累计数与已移除 ID 账本也要清掉，从新房间重新开始。
                    PlayerPrefs.DeleteKey(GiantDollRoom.WorldSaveKey);
                    PlayerPrefs.DeleteKey(GiantDollRoom.GeneratedCountSaveKey);
                    PlayerPrefs.Save();
                }
                dollRoom.PrepareWorld(Store.State.totalCaught, Store.State.settledDollIds, Store.State.worldBlessings);
                dollRoom.RestoreVaultState(Store.State.escaped);
            }
            if (craneController != null)
            {
                craneController.Initialize(dollRoom, () => Store.GetComputedStats());
            }
            if (cameraController != null)
            {
                cameraController.crane = craneController;
            }
            // 夹紧/入仓等真实物理事件的短促镜头反馈；不改变镜头控制权，也不影响物理。
            if (craneController != null && cameraController != null) craneController.OnFeedback += cameraController.AddCameraImpulse;

            var hudGo = new GameObject("GameHUDRoot");
            HUD = hudGo.AddComponent<GameHUDController>();
            HUD.Initialize(Store, dollRoom, craneController, cameraController);
            HUD.ShowStartScreen();
            BrandRuntime.ApplyAll(HUD); // 配表品牌中文改名时同步场景招牌（后墙主标题/门头品牌字）与窗口标题
            var flowGo = new GameObject("GameFlow");
            Flow = flowGo.AddComponent<GameFlowController>();
            Flow.Initialize(this, HUD, cameraController, craneController);
        }

        private System.Collections.IEnumerator Start()
        {
            var loading = new GameObject("展厅整备遮罩", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = loading.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = loading.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600,900);
            var background = new GameObject("背景",typeof(RectTransform),typeof(UnityEngine.UI.Image)); background.transform.SetParent(loading.transform,false);
            var rect = background.GetComponent<RectTransform>(); rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            background.GetComponent<UnityEngine.UI.Image>().color = CollectibleDatabase.Hex("#FFF7EE");
            FairgroundArt.Sky(loading.transform, .60f);
            var mascot = GalleryUI.ArtLayer(loading.transform,"迎宾兔",GachaVisualStyle.PlushDollIcon,Color.white,.38f,.47f,.62f,.79f);
            mascot.preserveAspect=true;
            var track=GalleryUI.Panel(loading.transform,"进度槽",GalleryUI.CreamWhite,false,true);
            GalleryUI.Place(track.rectTransform,.37f,.359f,.63f,.386f);
            var fill=GalleryUI.Panel(track.transform,"进度芯",GalleryUI.Strawberry,false,true);
            GalleryUI.Place(fill.rectTransform,0,0,0,1);
            var caption=new GameObject("进度",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));caption.transform.SetParent(loading.transform,false);
            var captionRect=caption.GetComponent<RectTransform>();captionRect.anchorMin=captionRect.anchorMax=new Vector2(0.5f,0.5f);captionRect.anchoredPosition=new Vector2(0,-40);captionRect.sizeDelta=new Vector2(800,60);
            var captionText=caption.GetComponent<TMPro.TextMeshProUGUI>();captionText.fontSize=26;captionText.alignment=TMPro.TextAlignmentOptions.Center;captionText.color=GalleryUI.Cocoa;
            yield return null;
            int warmed = 0;
            CollectibleIconFactory.GetCardBackSprite();
            // 每帧只生成一幅藏品图稿，避免首次百连集中生成图稿造成近一秒停顿。
            while ((dollRoom != null && dollRoom.IsSettling) || warmed < CollectibleDatabase.AllItems.Count)
            {
                if (warmed < CollectibleDatabase.AllItems.Count) CollectibleIconFactory.GetIcon(CollectibleDatabase.AllItems[warmed++]);
                float worldProgress = dollRoom == null ? 1f : (dollRoom.IsSettling ? dollRoom.SettlingProgress : 1f);
                float progress = worldProgress * 0.85f + warmed / (float)CollectibleDatabase.AllItems.Count * 0.15f;
                captionText.text=GameLocalization.T("正在布置娃娃屋")+" · "+Mathf.RoundToInt(progress*100)+"%";
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress),1);
                if (!CandyMotion.Reduced) mascot.rectTransform.localRotation = Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*4)*6);
                yield return null;
            }
            if (dollRoom != null) dollRoom.ApplyPendingBlessings(Store);
            captionText.text=GameLocalization.T("娃娃屋已就绪");
            fill.rectTransform.anchorMax = Vector2.one;
            yield return new WaitForSecondsRealtime(0.25f);
            Destroy(loading);
            BrandRuntime.ApplyWindowTitle(); // 窗口句柄就绪后重试一次品牌标题
        }
    }
}
