using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.Editor
{
    /// <summary>
    /// 编辑器专用测试工具（不会进入 Windows 包体）：直接给仓库加普通 / 稀有 / 珍品娃娃。
    /// 菜单：CatchDoll/测试工具/仓库娃娃；Play 中写入当前运行存档并刷新 HUD，非 Play 时写入 Editor 的 PlayerPrefs 存档（下次 Play/重新打开生效）。
    /// 口径与开盒票面一致：普通=tier0（3★ 起）；稀有=tier1（4★ 起）；珍品=tier2（5★ 起）。
    /// </summary>
    public sealed class StashTestToolWindow : EditorWindow
    {
        private const string SaveKey = "BigCatchDoll_UnitySave_v1";
        private const string MenuPath = "CatchDoll/测试工具/仓库娃娃";
        private static readonly string[] Label = { "普通娃娃（3★ 起）", "稀有娃娃（4★ 起）", "珍品娃娃（5★ 起）" };
        private static readonly int[] Theme = { 4, 4, 7 };
        private string _status = "";

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var w = GetWindow<StashTestToolWindow>("仓库测试工具");
            w.minSize = new Vector2(420f, 300f);
            w.Show();
        }

        /// <summary>当前是运行中（Play 且 GameBootstrap 已就绪），否则为编辑模式 PlayerPrefs。</summary>
        public static bool RuntimeReady => EditorApplication.isPlaying && GameBootstrap.Instance != null && GameBootstrap.Instance.Store != null;

        public static int[] Counts()
        {
            int c0 = 0, c1 = 0, c2 = 0;
            if (RuntimeReady)
            {
                var stash = GameBootstrap.Instance.Store.State.dollStash;
                if (stash != null) foreach (var d in stash) { if (d == null) continue; if (d.tier <= 0) c0++; else if (d.tier == 1) c1++; else c2++; }
            }
            else
            {
                var data = LoadPrefsSave();
                if (data != null && data.dollStash != null) foreach (var d in data.dollStash) { if (d == null) continue; if (d.tier <= 0) c0++; else if (d.tier == 1) c1++; else c2++; }
            }
            return new[] { c0, c1, c2 };
        }

        public static void Add(int tier, int amount)
        {
            if (amount <= 0) return;
            tier = Mathf.Clamp(tier, 0, 2);
            string name = tier == 0 ? "测试·普通娃娃" : (tier == 1 ? "测试·稀有娃娃" : "测试·珍品娃娃");
            if (RuntimeReady)
            {
                var b = GameBootstrap.Instance;
                var stash = b.Store.State.dollStash;
                if (stash == null) { stash = new List<StashedDoll>(); b.Store.State.dollStash = stash; }
                for (int i = 0; i < amount; i++) stash.Add(new StashedDoll { tier = tier, themeIndex = Theme[tier], name = name });
                b.Store.Notify();
                if (b.HUD != null) b.HUD.RefreshHUD();
                return;
            }
            var data = LoadPrefsSave();
            if (data == null) data = new SaveData();
            if (data.dollStash == null) data.dollStash = new List<StashedDoll>();
            for (int i = 0; i < amount; i++) data.dollStash.Add(new StashedDoll { tier = tier, themeIndex = Theme[tier], name = name });
            SavePrefsSave(data);
        }

        public static void Clear()
        {
            if (RuntimeReady)
            {
                var b = GameBootstrap.Instance;
                b.Store.State.dollStash?.Clear();
                b.Store.Notify();
                if (b.HUD != null) b.HUD.RefreshHUD();
                return;
            }
            var data = LoadPrefsSave();
            if (data == null) data = new SaveData();
            if (data.dollStash == null) data.dollStash = new List<StashedDoll>();
            data.dollStash.Clear();
            SavePrefsSave(data);
        }

        private static SaveData LoadPrefsSave()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new SaveData();
            try { return JsonUtility.FromJson<SaveData>(json) ?? new SaveData(); }
            catch { return new SaveData(); }
        }

        private static void SavePrefsSave(SaveData data)
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("仓库测试工具（仅编辑器，不进包体）", EditorStyles.boldLabel);
            bool runtime = RuntimeReady;
            EditorGUILayout.HelpBox(runtime
                ? "当前：Play 中 → 直接写入运行中的仓库并刷新 HUD（立即生效）。"
                : (EditorApplication.isPlaying
                    ? "当前：Play 中但 GameBootstrap 尚未就绪 → 暂写入 Editor PlayerPrefs（对当前运行无效）。"
                    : "当前：编辑模式 → 写入 Editor PlayerPrefs 存档（下次 Play / 重新打开时生效）。"),
                runtime ? MessageType.Info : MessageType.None);
            EditorGUILayout.Space(4f);
            var counts = Counts();
            for (int tier = 0; tier < 3; tier++)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(Label[tier], GUILayout.Width(170f));
                GUILayout.Label("× " + counts[tier], GUILayout.Width(60f));
                if (GUILayout.Button("+1", GUILayout.Width(46f))) { Add(tier, 1); _status = "已加 1 只 " + Label[tier]; }
                if (GUILayout.Button("+10", GUILayout.Width(50f))) { Add(tier, 10); _status = "已加 10 只 " + Label[tier]; }
                if (GUILayout.Button("+100", GUILayout.Width(56f))) { Add(tier, 100); _status = "已加 100 只 " + Label[tier]; }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("刷新", GUILayout.Width(80f))) { _status = "已刷新"; }
            if (GUILayout.Button("清空仓库", GUILayout.Width(100f))) { Clear(); _status = "已清空仓库"; }
            if (GUILayout.Button("关闭", GUILayout.Width(80f))) Close();
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, MessageType.None);
            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox("普通=tier0（开卡 3★ 起）；稀有=tier1（开卡 4★ 起）；珍品=tier2（开卡 5★ 起）。所有改动都会保存；测试完可点「清空仓库」。", MessageType.None);
            Repaint();
        }
    }
}
