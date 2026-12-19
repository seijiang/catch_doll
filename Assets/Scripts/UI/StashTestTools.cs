using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 测试工具：直接向「待开启仓库」添加普通/稀有/珍品娃娃（仅用于测试，不参与正式玩法）。
    /// 入口：标题页右下角「测试工具」按钮，或游戏中按 F9；F9/ESC 关闭。
    /// 映射与开盒票面一致：普通=tier0；稀有=tier1（开卡 4★ 起）；珍品=tier2（开卡 5★ 起）。
    /// </summary>
    public sealed class StashTestTools : MonoBehaviour
    {
        private GameStore _store;
        private GameHUDController _hud;
        private Func<bool> _canOpen;
        private Transform _parent;
        private GameObject _root;
        private TMP_Text _totalText, _count0, _count1, _count2;
        private bool _open;

        public bool IsOpen => _open;

        public void Initialize(Transform parent, GameStore store, GameHUDController hud, Func<bool> canOpen)
        {
            _parent = parent;
            _store = store; _hud = hud; _canOpen = canOpen;
            Build();
            _root.SetActive(false);
        }

        private void Update()
        {
            if (_root == null) return;
            if (Input.GetKeyDown(KeyCode.F9))
            {
                if (_open) Close();
                else if (_canOpen == null || _canOpen()) Open();
            }
        }

        public void Open()
        {
            if (_root == null) return;
            _open = true;
            _root.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            _open = false;
            if (_root != null) _root.SetActive(false);
        }

        private void Build()
        {
            var rootTf = GalleryUI.Node(_parent, "StashTestTools");
            GalleryUI.Stretch(rootTf);
            _root = rootTf.gameObject;
            var overlay = GalleryUI.Panel(rootTf, "TestOverlay", GalleryUI.A(GachaVisualStyle.MaskWarm, 0.46f), true);
            overlay.sprite = null; overlay.type = Image.Type.Simple; GalleryUI.Stretch(overlay.rectTransform);
            overlay.gameObject.AddComponent<CandyFadeIn>();
            var frame = GalleryUI.Panel(overlay.transform, "TestFrame", GachaVisualStyle.PinkMid, true);
            { var pop = frame.gameObject.AddComponent<CandyIntro>(); pop.fromScale = 0.94f; pop.duration = 0.16f; }
            GalleryUI.Place(frame.rectTransform, 0.28f, 0.12f, 0.72f, 0.88f);
            var sheet = GalleryUI.Panel(frame.transform, "TestSheet", GalleryUI.CreamWhite, true);
            GalleryUI.Stretch(sheet.rectTransform, 4, 4, 4, 4);
            GalleryUI.ArtLayer(sheet.transform, "TestSheetGloss", GachaVisualStyle.GlossBand, new Color(1f, 0.97f, 0.93f, 0.55f), 0.01f, 0.55f, 0.99f, 0.995f);
            GalleryUI.ArtLayer(sheet.transform, "TestSheetShade", GachaVisualStyle.ShadeBand, new Color(0.34f, 0.19f, 0.15f, 0.12f), 0.01f, 0.01f, 0.99f, 0.30f);

            var title = GalleryUI.Text(sheet.transform, "Title", "测试工具", 42, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(title.rectTransform, 0.08f, 0.885f, 0.92f, 0.985f);
            var sub = GalleryUI.Text(sheet.transform, "Sub", "直接添加待开启仓库娃娃（仅测试用）", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, false, false);
            GalleryUI.Place(sub.rectTransform, 0.06f, 0.815f, 0.94f, 0.885f);
            _totalText = GalleryUI.Text(sheet.transform, "Total", "当前仓库：× 0", 26, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true, false);
            GalleryUI.Place(_totalText.rectTransform, 0.08f, 0.735f, 0.92f, 0.805f);

            BuildRow(sheet.transform, 0, "普通娃娃", "（开卡 3★ 起）", new Color(0.36f, 0.32f, 0.28f, 1f), 0.565f, 0.695f, out _count0);
            BuildRow(sheet.transform, 1, "稀有娃娃", "（开卡 4★ 起）", new Color(0.48f, 0.28f, 0.78f, 1f), 0.405f, 0.535f, out _count1);
            BuildRow(sheet.transform, 2, "珍品娃娃", "（开卡 5★ 起）", new Color(0.72f, 0.49f, 0.06f, 1f), 0.245f, 0.375f, out _count2);

            var note = GalleryUI.Text(sheet.transform, "Note", "点击 + 后立即刷新仓库并写入存档；开盒票面与入仓统计会同步更新。", 16, GalleryUI.CocoaSoft, TextAlignmentOptions.Center, false, false);
            GalleryUI.Place(note.rectTransform, 0.06f, 0.180f, 0.94f, 0.240f);
            var clear = GalleryUI.Button(sheet.transform, "ClearStash", "清空仓库", false, 24, true);
            GalleryUI.Place((RectTransform)clear.transform, 0.12f, 0.060f, 0.47f, 0.165f);
            clear.onClick.AddListener(ClearStash);
            var close = GalleryUI.Button(sheet.transform, "CloseTestTools", "关闭（F9）", true, 24, true);
            GalleryUI.Place((RectTransform)close.transform, 0.53f, 0.060f, 0.88f, 0.165f);
            close.onClick.AddListener(Close);
        }

        private void BuildRow(Transform parent, int tier, string label, string hint, Color ink, float y0, float y1, out TMP_Text count)
        {
            var row = GalleryUI.Panel(parent, "TestRow" + tier, GalleryUI.A(GalleryUI.Cream, 0.82f), false, true);
            GalleryUI.Place(row.rectTransform, 0.05f, y0, 0.95f, y1);
            var labelText = GalleryUI.Text(row.transform, "Label", label + hint, 22, ink, TextAlignmentOptions.MidlineLeft, true, false);
            GalleryUI.Place(labelText.rectTransform, 0.035f, 0.10f, 0.46f, 0.90f);
            count = GalleryUI.Number(row.transform, "Count", "× 0", 26, ink, TextAlignmentOptions.MidlineLeft, false);
            GalleryUI.Place(count.rectTransform, 0.47f, 0.10f, 0.585f, 0.90f);
            AddButton(row.transform, tier, 1, 0.60f, 0.715f, false);
            AddButton(row.transform, tier, 10, 0.725f, 0.84f, false);
            AddButton(row.transform, tier, 100, 0.85f, 0.975f, true);
        }

        private void AddButton(Transform parent, int tier, int amount, float x0, float x1, bool primary)
        {
            var button = GalleryUI.Button(parent, "Add_T" + tier + "_" + amount, "+" + amount, primary, 20, true);
            GalleryUI.Place((RectTransform)button.transform, x0, 0.14f, x1, 0.86f);
            button.onClick.AddListener(() => Add(tier, amount));
        }

        /// <summary>直接往仓库加 tier 娃娃；不加 totalCaught（纯测试库存），立即写入存档并刷新 HUD。</summary>
        public void Add(int tier, int amount)
        {
            if (_store == null || _store.State == null || amount <= 0) return;
            if (_store.State.dollStash == null) _store.State.dollStash = new List<StashedDoll>();
            tier = Mathf.Clamp(tier, 0, 2);
            string name = tier == 0 ? "测试·普通娃娃" : (tier == 1 ? "测试·稀有娃娃" : "测试·珍品娃娃");
            for (int i = 0; i < amount; i++)
                _store.State.dollStash.Add(new StashedDoll { tier = tier, themeIndex = tier == 2 ? 7 : 4, name = name });
            _store.Notify();
            _hud?.RefreshHUD();
            Refresh();
        }

        public void ClearStash()
        {
            if (_store == null || _store.State == null) return;
            _store.State.dollStash?.Clear();
            _store.Notify();
            _hud?.RefreshHUD();
            Refresh();
        }

        private void Refresh()
        {
            if (_store == null || _store.State == null) return;
            int c0 = 0, c1 = 0, c2 = 0;
            if (_store.State.dollStash != null)
                foreach (var d in _store.State.dollStash)
                {
                    if (d == null) continue;
                    if (d.tier <= 0) c0++;
                    else if (d.tier == 1) c1++;
                    else c2++;
                }
            int total = c0 + c1 + c2;
            if (_count0 != null) _count0.text = "× " + c0;
            if (_count1 != null) _count1.text = "× " + c1;
            if (_count2 != null) _count2.text = "× " + c2;
            if (_totalText != null) _totalText.text = "当前仓库：× " + total;
        }
    }
}
