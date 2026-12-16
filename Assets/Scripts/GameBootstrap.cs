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

        private void Awake()
        {
            Instance = this;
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

            if (dollRoom == null) dollRoom = FindObjectOfType<GiantDollRoom>();
            if (craneController == null) craneController = FindObjectOfType<CraneController>();
            if (cameraController == null) cameraController = FindObjectOfType<OrbitCameraController>();
            if (firstPersonPlayer == null) firstPersonPlayer = FindObjectOfType<FirstPersonPlayerController>();
            if (consoleOperator == null) consoleOperator = FindObjectOfType<ConsoleOperatorController>();
            if (portalVisual == null) portalVisual = FindObjectOfType<PortalVisualController>();

            Store.Save();
            if (dollRoom != null)
            {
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
            background.GetComponent<UnityEngine.UI.Image>().color = CollectibleDatabase.Hex("#0B1412");
            var warm = new GameObject("暖色舞台光", typeof(RectTransform), typeof(UnityEngine.UI.Image)); warm.transform.SetParent(loading.transform, false);
            var warmRect = warm.GetComponent<RectTransform>(); warmRect.anchorMin = warmRect.anchorMax = new Vector2(0.5f, 0.5f); warmRect.anchoredPosition = new Vector2(-280, 40); warmRect.sizeDelta = new Vector2(1200, 1000);
            var warmImage = warm.GetComponent<UnityEngine.UI.Image>(); warmImage.sprite = GachaVisualStyle.Disc; warmImage.color = new Color(0.79f, 0.64f, 0.36f, 0.26f); warmImage.raycastTarget = false;
            var cool = new GameObject("冷色舞台光", typeof(RectTransform), typeof(UnityEngine.UI.Image)); cool.transform.SetParent(loading.transform, false);
            var coolRect = cool.GetComponent<RectTransform>(); coolRect.anchorMin = coolRect.anchorMax = new Vector2(0.5f, 0.5f); coolRect.anchoredPosition = new Vector2(300, -30); coolRect.sizeDelta = new Vector2(1200, 1000);
            var coolImage = cool.GetComponent<UnityEngine.UI.Image>(); coolImage.sprite = GachaVisualStyle.Disc; coolImage.color = new Color(0.31f, 0.61f, 0.53f, 0.20f); coolImage.raycastTarget = false;
            var title = new GameObject("标题",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));title.transform.SetParent(loading.transform,false);
            var titleRect=title.GetComponent<RectTransform>();titleRect.anchorMin=titleRect.anchorMax=new Vector2(0.5f,0.5f);titleRect.anchoredPosition=new Vector2(0,45);titleRect.sizeDelta=new Vector2(1000,110);
            var titleText=title.GetComponent<TMPro.TextMeshProUGUI>();titleText.text="亿万娃娃屋";titleText.fontSize=64;titleText.fontStyle=TMPro.FontStyles.Normal;titleText.alignment=TMPro.TextAlignmentOptions.Center;titleText.color=CollectibleDatabase.Hex("#F2E7D3");
            ArcadeFonts.Apply(titleText);
            var accent = new GameObject("副标题",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));accent.transform.SetParent(loading.transform,false);
            var accentRect=accent.GetComponent<RectTransform>();accentRect.anchorMin=accentRect.anchorMax=new Vector2(0.5f,0.5f);accentRect.anchoredPosition=new Vector2(0,-8);accentRect.sizeDelta=new Vector2(900,50);
            var accentText=accent.GetComponent<TMPro.TextMeshProUGUI>();accentText.text="午夜玻璃珍品店";accentText.fontSize=26;accentText.alignment=TMPro.TextAlignmentOptions.Center;accentText.color=CollectibleDatabase.Hex("#C9A35B");
            var caption=new GameObject("进度",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));caption.transform.SetParent(loading.transform,false);
            var captionRect=caption.GetComponent<RectTransform>();captionRect.anchorMin=captionRect.anchorMax=new Vector2(0.5f,0.5f);captionRect.anchoredPosition=new Vector2(0,-80);captionRect.sizeDelta=new Vector2(800,60);
            var captionText=caption.GetComponent<TMPro.TextMeshProUGUI>();captionText.fontSize=19;captionText.alignment=TMPro.TextAlignmentOptions.Center;captionText.color=GachaVisualStyle.Muted;
            yield return null;
            int warmed = 0;
            CollectibleIconFactory.GetCardBackSprite();
            // 每帧只生成一幅藏品图稿，避免首次百连集中生成图稿造成近一秒停顿。
            while ((dollRoom != null && dollRoom.IsSettling) || warmed < CollectibleDatabase.AllItems.Count)
            {
                if (warmed < CollectibleDatabase.AllItems.Count) CollectibleIconFactory.GetIcon(CollectibleDatabase.AllItems[warmed++]);
                float worldProgress = dollRoom == null ? 1f : (dollRoom.IsSettling ? dollRoom.SettlingProgress : 1f);
                float progress = worldProgress * 0.85f + warmed / (float)CollectibleDatabase.AllItems.Count * 0.15f;
                captionText.text="正在点亮珍品橱窗 · "+Mathf.RoundToInt(progress*100)+"%";
                yield return null;
            }
            if (dollRoom != null) dollRoom.ApplyPendingBlessings(Store);
            captionText.text="珍品橱窗已就绪";
            yield return new WaitForSecondsRealtime(0.25f);
            Destroy(loading);
        }
    }
}
