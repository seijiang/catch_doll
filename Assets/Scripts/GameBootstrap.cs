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

        public GameStore Store { get; private set; }
        public GameHUDController HUD { get; private set; }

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

            var hudGo = new GameObject("GameHUDRoot");
            HUD = hudGo.AddComponent<GameHUDController>();
            HUD.Initialize(Store, dollRoom, craneController, cameraController);
        }

        private System.Collections.IEnumerator Start()
        {
            var loading = new GameObject("展厅整备遮罩", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = loading.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = loading.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600,900);
            var background = new GameObject("背景",typeof(RectTransform),typeof(UnityEngine.UI.Image)); background.transform.SetParent(loading.transform,false);
            var rect = background.GetComponent<RectTransform>(); rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            background.GetComponent<UnityEngine.UI.Image>().color=new Color(0.035f,0.075f,0.105f,1);
            var title = new GameObject("标题",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));title.transform.SetParent(loading.transform,false);
            var titleRect=title.GetComponent<RectTransform>();titleRect.anchorMin=titleRect.anchorMax=new Vector2(0.5f,0.5f);titleRect.anchoredPosition=new Vector2(0,45);titleRect.sizeDelta=new Vector2(700,90);
            var titleText=title.GetComponent<TMPro.TextMeshProUGUI>();titleText.text="THE PLUSH RESERVE";titleText.fontSize=32;titleText.alignment=TMPro.TextAlignmentOptions.Center;titleText.color=new Color(0.84f,0.75f,0.56f);
            var caption=new GameObject("进度",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));caption.transform.SetParent(loading.transform,false);
            var captionRect=caption.GetComponent<RectTransform>();captionRect.anchorMin=captionRect.anchorMax=new Vector2(0.5f,0.5f);captionRect.anchoredPosition=new Vector2(0,-35);captionRect.sizeDelta=new Vector2(700,70);
            var captionText=caption.GetComponent<TMPro.TextMeshProUGUI>();captionText.fontSize=18;captionText.alignment=TMPro.TextAlignmentOptions.Center;captionText.color=new Color(0.73f,0.80f,0.80f);
            yield return null;
            int warmed = 0;
            CollectibleIconFactory.GetCardBackSprite();
            // 每帧只生成一幅藏品图稿，避免首次百连集中生成图稿造成近一秒停顿。
            while ((dollRoom != null && dollRoom.IsSettling) || warmed < CollectibleDatabase.AllItems.Count)
            {
                if (warmed < CollectibleDatabase.AllItems.Count) CollectibleIconFactory.GetIcon(CollectibleDatabase.AllItems[warmed++]);
                float worldProgress = dollRoom == null ? 1f : (dollRoom.IsSettling ? dollRoom.SettlingProgress : 1f);
                float progress = worldProgress * 0.85f + warmed / (float)CollectibleDatabase.AllItems.Count * 0.15f;
                captionText.text="正在整备娃娃展厅  ·  "+Mathf.RoundToInt(progress*100)+"%";
                yield return null;
            }
            if (dollRoom != null) dollRoom.ApplyPendingBlessings(Store);
            captionText.text="展厅已就绪";
            yield return new WaitForSecondsRealtime(0.25f);
            Destroy(loading);
        }
    }
}
