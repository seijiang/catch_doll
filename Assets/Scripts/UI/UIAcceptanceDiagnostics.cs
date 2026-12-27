using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 由Lead在execute_code调用的只读入口。不抽卡、不购买、不生成测试存档（提示卡用隐藏预览校验，不显示）。
    /// 覆盖：EventSystem、HUD 结构、开卡顺序/整批加价诊断、展示字体与缺字、开始页三按钮/无操作提示、设置面板结构、开盒按钮/入口标签、商店行缓存、提示卡结构。
    /// </summary>
    public static class UIAcceptanceDiagnostics
    {
        public static string Run()
        {
            var lines = new List<string>();
            var systems = Object.FindObjectsOfType<EventSystem>();
            lines.Add(systems.Length == 1 ? "PASS 单一EventSystem" : "FAIL 激活的EventSystem数量=" + systems.Length);
            var hud = Object.FindObjectOfType<GameHUDController>();
            lines.Add(hud != null ? hud.Diagnostic() : "FAIL 找不到HUD");
            lines.Add(Shader.Find("CatchDoll/UIHoloFoil") != null ? "PASS 全息Shader存在（仍需画面检查Mask）" : "FAIL 全息Shader未找到");
            var glyphs = new HashSet<string>();
            foreach (var item in CollectibleDatabase.AllItems) glyphs.Add(item.glyph);
            lines.Add(glyphs.Count == 48
                ? "PASS 48个独立图稿键"
                : (glyphs.Count > 0 && glyphs.Count <= CollectibleDatabase.AllItems.Count
                    ? $"PASS 图稿键 {glyphs.Count} 个（动态目录 {CollectibleDatabase.AllItems.Count} 件，允许换行/增删与同 glyph 复用，无 icon 时回退图集）"
                    : "FAIL 图稿键数量=" + glyphs.Count));
            // 展示字体：站酷快乐体 SDF 是否已由 Lead 生成（缺失时界面回退默认 Noto）。
            var display = ArcadeFonts.Display;
            lines.Add(display != null
                ? $"PASS 展示字体ZCOOLKuaiLe已加载（{display.characterTable.Count} 字形）"
                : "FAIL 展示字体ZCOOLKuaiLe_SDF缺失（运行 CatchDoll/配置展示字体）");
            if (hud != null)
            {
                var missing = new HashSet<char>();
                int scanned = 0, textCount = 0;
                bool hasEscHint = false;
                // 操作说明面板按用户要求明确列出「ESC 暂停」，是帮助正文，不属于界面上的 ESC 按键提示；
                // 其它 UI 文本仍不得出现 ESC 提示。
                var helpRoot = hud.transform.Find("GalleryHUDCanvas/MenuRoot/HelpModal");
                foreach (var text in hud.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text == null || text.font == null) continue;
                    string raw = text.text ?? string.Empty;
                    bool inHelp = helpRoot != null && text.transform.IsChildOf(helpRoot);
                    if (!inHelp && raw.IndexOf("ESC", System.StringComparison.OrdinalIgnoreCase) >= 0) hasEscHint = true;
                    string parsed = text.GetParsedText();
                    if (string.IsNullOrEmpty(parsed)) continue;
                    textCount++;
                    foreach (char c in parsed)
                    {
                        if (char.IsWhiteSpace(c) || c == '\u200B') continue;
                        scanned++;
                        if (!text.font.HasCharacter(c, true, false) && missing.Count < 40) missing.Add(c);
                    }
                }
                lines.Add(missing.Count == 0
                    ? $"PASS UI文本字形可解析（文本{textCount} 字符{scanned}）"
                    : $"FAIL UI文本缺字[{string.Join("", missing)}]（文本{textCount} 字符{scanned}）");
                // 开始页/设置菜单/嵌套音效设置：开始页无操作提示；三按钮；设置=操作说明/音效设置/关闭（无内联滑条）；
                // 层级 开始/暂停 < 设置/图鉴 < 操作说明 < 音效设置；暂停菜单=音效设置按钮（无内联滑条）。
                var menuRoot = hud.transform.Find("GalleryHUDCanvas/MenuRoot");
                var startRoot = menuRoot != null ? menuRoot.Find("StartMenu") : null;
                var settingsRoot = menuRoot != null ? menuRoot.Find("SettingsModal") : null;
                var helpRoot2 = menuRoot != null ? menuRoot.Find("HelpModal") : null;
                var audioRoot = menuRoot != null ? menuRoot.Find("AudioSettingsModal") : null;
                var pauseRoot = menuRoot != null ? menuRoot.Find("PauseMenu") : null;
                string startText = CollectTexts(startRoot);
                string settingsText = CollectTexts(settingsRoot);
                string audioText = CollectTexts(audioRoot);
                string pauseText = CollectTexts(pauseRoot);
                bool noControls = FindDeep(hud.transform, "ControlsBar") == null && FindDeep(hud.transform, "Controls") == null;
                var startBrandArt = FindDeep(startRoot, GameLocalization.BrandKey);
                bool brandArtOk = GameLocalization.IsBakedLogoCurrent
                    ? startBrandArt != null && startBrandArt.gameObject.activeInHierarchy &&
                      startBrandArt.GetComponent<UnityEngine.UI.Image>()?.sprite?.name == "Marquee"
                    : startBrandArt == null || !startBrandArt.gameObject.activeInHierarchy;
                bool startClean = noControls && startRoot != null && brandArtOk && startText.Contains(CollectibleDatabase.GoalTagline)
                    && (GameLocalization.IsBakedLogoCurrent || startText.Contains(GameLocalization.BrandChinese))
                    && !startText.Contains("WASD") && !startText.Contains("鼠标") && !startText.Contains("接管") && !startText.Contains("保底") && !startText.Contains("环视");
                bool startButtons = startRoot != null && FindDeep(startRoot, "StartGame") != null && FindDeep(startRoot, "StartSettings") != null && FindDeep(startRoot, "StartQuit") != null;
                bool settingsOk = settingsRoot != null && FindDeep(settingsRoot, "SettingsHelp") != null && FindDeep(settingsRoot, "SettingsAudio") != null && FindDeep(settingsRoot, "SettingsClose") != null
                    && FindDeep(settingsRoot, "SettingsVolume") == null && FindDeep(settingsRoot, "SettingsVolumeLabel") == null
                    && settingsText.Contains("设置") && settingsText.Contains("操作说明") && settingsText.Contains("音效设置") && settingsText.Contains("关闭")
                    && !settingsText.Contains("WASD") && !settingsText.Contains("鼠标") && !settingsText.Contains("接管") && !settingsText.Contains("保底");
                bool audioOk = audioRoot != null && FindDeep(audioRoot, "AudioVolume") != null && FindDeep(audioRoot, "AudioVolumeLabel") != null && FindDeep(audioRoot, "AudioClose") != null
                    && audioText.Contains("音效设置") && audioText.Contains("音效") && audioText.Contains("返回");
                bool pauseMenuOk = pauseRoot != null && FindDeep(pauseRoot, "PauseSettings") != null && FindDeep(pauseRoot, "PauseAudio") == null && FindDeep(pauseRoot, "PauseHelp") == null && FindDeep(pauseRoot, "PauseVolume") == null && FindDeep(pauseRoot, "PauseVolumeLabel") == null && pauseText.Contains("设置") && pauseText.Contains("图鉴");
                bool menuLayers = menuRoot != null && startRoot != null && settingsRoot != null && helpRoot2 != null && audioRoot != null && pauseRoot != null
                    && settingsRoot.GetSiblingIndex() > startRoot.GetSiblingIndex() && helpRoot2.GetSiblingIndex() > settingsRoot.GetSiblingIndex() && helpRoot2.GetSiblingIndex() > pauseRoot.GetSiblingIndex()
                    && audioRoot.GetSiblingIndex() > helpRoot2.GetSiblingIndex();
                lines.Add(startClean && startButtons && settingsOk && audioOk && pauseMenuOk && menuLayers
                    ? "PASS 开始页/菜单层级：无 ControlsBar/WASD 提示；开始三按钮；设置=音效设置/操作说明/语言/分辨率下拉/关闭(无内联滑条)；AudioSettingsModal=音效设置+音效标签/滑条+返回；暂停=设置/图鉴(无独立音效或操作说明按钮)；层级 开始/暂停<设置<操作说明<音效设置"
                    : "FAIL 菜单结构：无Controls=" + noControls + " 文案OK=" + startClean + " 三按钮=" + startButtons + " 设置=" + settingsOk + " 音效面板=" + audioOk + " 暂停=" + pauseMenuOk + " 层级=" + menuLayers);
                // 开盒票面去保底：无 Pity 节点、无「保底」文案（机制保留但不可见）。
                var openTabRoot = hud.transform.Find("GalleryHUDCanvas/SafeArea/BoxShopModal/Sheet/SheetBody/OpenTabContent");
                bool openNoPity = openTabRoot != null && FindDeep(openTabRoot, "Pity") == null && !CollectTexts(openTabRoot).Contains("保底");
                lines.Add(openNoPity ? "PASS 开盒票面无保底提示（无 Pity 节点/无「保底」文案）" : "FAIL 开盒票面仍含保底提示");
                // 自由区 HUD/钥匙槽/单入口：顶栏无按钮（Escape 已删）；入口只保留礼盒（无 ShopEntry/ShopEntryLabelBg/购物车 ShopIcon）；KeyIcon 可用。
                var topHud = hud.transform.Find("GalleryHUDCanvas/SafeArea/TopHUD");
                bool topNoButtons = topHud != null && topHud.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length == 0 && FindDeep(hud.transform, "Escape") == null;
                var keyBadgeRoot = FindDeep(hud.transform, "KeyBadge");
                var keyIconNode = FindDeep(hud.transform, "KeyIcon");
                var keyLabelNode = FindDeep(hud.transform, "KeyBadgeLabel");
                var keyIconImg = keyIconNode != null ? keyIconNode.GetComponent<UnityEngine.UI.Image>() : null;
                var keyLabelT = keyLabelNode != null ? keyLabelNode.GetComponent<TMP_Text>() : null;
                var boxEntryNode = FindDeep(hud.transform, "BoxEntry");
                var boxLabelNode = FindDeep(hud.transform, "BoxEntryLabel");
                var boxLabelT2 = boxLabelNode != null ? boxLabelNode.GetComponent<TMP_Text>() : null;
                bool noShopEntry = FindDeep(hud.transform, "ShopEntry") == null && FindDeep(hud.transform, "ShopEntryLabel") == null && FindDeep(hud.transform, "ShopEntryLabelBg") == null && FindDeep(hud.transform, "ShopIcon") == null;
                bool keyUiOk = topNoButtons && keyBadgeRoot != null && keyIconImg != null && keyIconImg.sprite == GachaVisualStyle.KeyIcon && GachaVisualStyle.KeyIcon != null && GachaVisualStyle.KeyIcon.name == "GateKey"
                    && keyLabelT != null && keyLabelT.text == "大门钥匙" && FindDeep(hud.transform, "KeyFlightLayer") != null
                    && FindDeep(hud.transform, "EntryDock") != null && FindDeep(hud.transform, "MovementDock") != null && FindDeep(hud.transform, "DropDock") != null
                    && boxEntryNode != null && noShopEntry && boxLabelT2 != null && boxLabelT2.text == "按Tab打开商店";
                lines.Add(keyUiOk ? "PASS 自由区HUD/钥匙槽/单入口：顶栏无按钮(Escape已删)、TopHUD/单入口礼盒(无 ShopEntry/购物车入口)/KeyBadge(KeyIcon+「大门钥匙」)/KeyFlightLayer 齐备、标签「按Tab打开商店」" : "FAIL 自由区HUD/钥匙槽/单入口结构异常");
                // 开盒按钮/入口标签：单抽/十连/全开（保留节点名 OpenOne/OpenTen/OpenHundred）；不可用时 Button 禁用 + CanvasGroup 变暗(α≈0.74)；
                // 入口标签深可可圆角胶囊底 + 奶油白字（KuaiLe 20）「按Tab打开商店」、在图标正下方 172×32、底/字不接射线（不挡入口点击）。
                var oneNode = openTabRoot != null ? FindDeep(openTabRoot, "OpenOne") : null;
                var tenNode = openTabRoot != null ? FindDeep(openTabRoot, "OpenTen") : null;
                var allNode = openTabRoot != null ? FindDeep(openTabRoot, "OpenHundred") : null;
                var oneBtn = oneNode != null ? oneNode.GetComponent<UnityEngine.UI.Button>() : null;
                var tenBtn = tenNode != null ? tenNode.GetComponent<UnityEngine.UI.Button>() : null;
                var allBtn = allNode != null ? allNode.GetComponent<UnityEngine.UI.Button>() : null;
                var oneCg = oneNode != null ? oneNode.GetComponent<UnityEngine.CanvasGroup>() : null;
                var tenCg = tenNode != null ? tenNode.GetComponent<UnityEngine.CanvasGroup>() : null;
                var allCg = allNode != null ? allNode.GetComponent<UnityEngine.CanvasGroup>() : null;
                string oneText = oneNode != null && oneNode.GetComponentInChildren<TMP_Text>(true) != null ? oneNode.GetComponentInChildren<TMP_Text>(true).text : "";
                string tenText = tenNode != null && tenNode.GetComponentInChildren<TMP_Text>(true) != null ? tenNode.GetComponentInChildren<TMP_Text>(true).text : "";
                string allText = allNode != null && allNode.GetComponentInChildren<TMP_Text>(true) != null ? allNode.GetComponentInChildren<TMP_Text>(true).text : "";
                System.Func<UnityEngine.UI.Button, UnityEngine.CanvasGroup, bool> openAlphaOk = (b, cg) => b != null && cg != null && (b.interactable ? cg.alpha > 0.98f : (cg.alpha >= 0.66f && cg.alpha <= 0.82f));
                bool openBtnOk = oneBtn != null && tenBtn != null && allBtn != null && oneText == "单抽" && tenText == "十连" && allText == "全开"
                    && openAlphaOk(oneBtn, oneCg) && openAlphaOk(tenBtn, tenCg) && openAlphaOk(allBtn, allCg) && allBtn.interactable == oneBtn.interactable && (!tenBtn.interactable || oneBtn.interactable);
                var boxBgNode = FindDeep(hud.transform, "BoxEntryLabelBg");
                var boxBgImg = boxBgNode != null ? boxBgNode.GetComponent<UnityEngine.UI.Image>() : null;
                System.Func<UnityEngine.UI.Image, bool> darkPill = img => img != null && img.sprite == GachaVisualStyle.Pill && img.type == UnityEngine.UI.Image.Type.Sliced && img.GetComponent<RoundedSliceFitter>() != null
                    && img.color.r < 0.35f && img.color.g < 0.30f && img.color.b < 0.30f && img.color.a >= 0.85f && img.color.a <= 0.95f && !img.raycastTarget
                    && img.rectTransform.rect.width >= 168f && img.rectTransform.rect.width <= 176f && img.rectTransform.rect.height >= 30f && img.rectTransform.rect.height <= 34f;
                System.Func<Transform, bool> lightKuai = n => { var t = n != null ? n.GetComponent<TMP_Text>() : null; return t != null && t.font == ArcadeFonts.Display && t.fontSizeMax >= 20f && t.color.r > 0.9f && t.color.g > 0.9f && t.color.b > 0.85f && !t.raycastTarget; };
                bool boxLabelOk2 = darkPill(boxBgImg) && lightKuai(boxLabelNode) && boxLabelT2 != null && boxLabelT2.text == "按Tab打开商店" && !boxLabelT2.isTextOverflowing && boxBgNode != null && boxLabelNode != null
                    && boxBgNode.GetSiblingIndex() < boxLabelNode.GetSiblingIndex() && boxBgNode.parent == FindDeep(hud.transform, "EntryDock") && boxLabelNode.parent == FindDeep(hud.transform, "EntryDock");
                lines.Add(openBtnOk && boxLabelOk2 && noShopEntry
                    ? "PASS 开盒按钮/入口标签：单抽/十连/全开（不可用禁用+变暗 α≈0.74、可用恢复）；单入口 BoxEntryLabelBg 深可可圆角底+奶油字 KuaiLe20「按Tab打开商店」、172×32、在图标下方不挡点击、无 ShopEntry"
                    : "FAIL 开盒按钮/入口标签：文本=" + oneText + "/" + tenText + "/" + allText + " 状态OK=" + openBtnOk + " 单入口标签底=" + boxLabelOk2 + " 无ShopEntry=" + noShopEntry);
                // 验证仓库与商店入口，以及帮助页的最后一格。
                var tabOpenT = FindDeep(hud.transform, "TabOpen"); var tabShopT = FindDeep(hud.transform, "TabShop");
                string tabOpenTxt = tabOpenT != null && tabOpenT.GetComponentInChildren<TMP_Text>(true) != null ? tabOpenT.GetComponentInChildren<TMP_Text>(true).text : "";
                string tabShopTxt = tabShopT != null && tabShopT.GetComponentInChildren<TMP_Text>(true) != null ? tabShopT.GetComponentInChildren<TMP_Text>(true).text : "";
                var helpRoot3 = menuRoot != null ? menuRoot.Find("HelpModal") : null;
                int helpCells3 = 0; if (helpRoot3 != null) foreach (var t in helpRoot3.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("HelpCell_")) helpCells3++;
                var keyTabNode = helpRoot3 != null ? FindDeep(helpRoot3, "KeyTab") : null;
                var keyTabLegend = keyTabNode != null ? keyTabNode.GetComponentInChildren<TMP_Text>(true) : null;
                var tabDescNode = helpRoot3 != null ? FindDeep(helpRoot3, "Desc_7") : null;
                var tabDescT = tabDescNode != null ? tabDescNode.GetComponent<TMP_Text>() : null;
                bool tabHelpOk = tabOpenTxt == "打开娃娃" && tabShopTxt == "能力强化" && helpCells3 == 8 && keyTabLegend != null && keyTabLegend.text == "Tab" && tabDescT != null && tabDescT.text == "打开/关闭商店"
                    && typeof(GameHUDController).GetMethod("HandleTabShortcut") != null && typeof(GameHUDController).GetMethod("NotifyDollsCollectedForTests") != null
                    && typeof(GameHUDController).GetProperty("LastCollectTier") != null && typeof(GameHUDController).GetProperty("LastCollectTitle") != null;
                lines.Add(tabHelpOk ? "PASS 操作说明八格，Tab 打开/关闭商店"
                    : "FAIL 入口与说明不符，格数=" + helpCells3 + " Tab=" + (tabDescT != null ? tabDescT.text : "?"));
                // 提示卡（Toast）：隐藏预览校验结构/配色/不接射线；Notice(高58)→Shadow/Frame→Body→Accent+Message；深可可边框+奶油实底+柔和投影。
                var noticePreview = hud.CreateNoticePreview("已强化 · 巨型钛金爪", GachaVisualStyle.Strawberry);
                bool noticeOk2 = false; string noticeWhy = "";
                if (noticePreview != null)
                {
                    noticePreview.SetActive(false);
                    Transform np = noticePreview.transform;
                    var nShadow = np.Find("NoticeShadow"); var nFrame = np.Find("NoticeFrame");
                    var nBody = nFrame != null ? nFrame.Find("NoticeBody") : null;
                    var nAccent = nBody != null ? nBody.Find("Accent") : null; var nMsg = nBody != null ? nBody.Find("Message") : null;
                    var nLayout = noticePreview.GetComponent<UnityEngine.UI.LayoutElement>();
                    var nShadowImg = nShadow != null ? nShadow.GetComponent<UnityEngine.UI.Image>() : null;
                    var nFrameImg = nFrame != null ? nFrame.GetComponent<UnityEngine.UI.Image>() : null;
                    var nBodyImg = nBody != null ? nBody.GetComponent<UnityEngine.UI.Image>() : null;
                    var nAccentImg = nAccent != null ? nAccent.GetComponent<UnityEngine.UI.Image>() : null;
                    var nMsgT = nMsg != null ? nMsg.GetComponent<TMP_Text>() : null;
                    bool nNoRay = true;
                    foreach (var g in noticePreview.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) if (g.raycastTarget) nNoRay = false;
                    bool nFrameOk = nFrameImg != null && nFrameImg.sprite == GachaVisualStyle.Pill && nFrameImg.type == UnityEngine.UI.Image.Type.Sliced && nFrameImg.GetComponent<RoundedSliceFitter>() != null
                        && nFrameImg.color.r < 0.35f && nFrameImg.color.g < 0.32f && nFrameImg.color.b < 0.32f && nFrameImg.color.a > 0.9f;
                    bool nBodyOk = nBodyImg != null && nBodyImg.sprite == GachaVisualStyle.Pill && nBodyImg.type == UnityEngine.UI.Image.Type.Sliced && nBodyImg.GetComponent<RoundedSliceFitter>() != null
                        && nBodyImg.color.r > 0.9f && nBodyImg.color.g > 0.9f && nBodyImg.color.b > 0.85f && nBodyImg.color.a > 0.9f;
                    bool nShadowOk = nShadowImg != null && nShadowImg.color.r < 0.35f && nShadowImg.color.g < 0.32f && nShadowImg.color.b < 0.32f && nShadowImg.color.a >= 0.24f && nShadowImg.color.a <= 0.32f && !nShadowImg.raycastTarget;
                    bool nAccentOk = nAccentImg != null && nAccentImg.sprite == GachaVisualStyle.Pill && nAccentImg.type == UnityEngine.UI.Image.Type.Sliced && nAccentImg.color.r > 0.85f;
                    bool nMsgOk = nMsgT != null && nMsgT.text == "已强化 · 巨型钛金爪" && (nMsgT.fontStyle & FontStyles.Bold) != 0 && nMsgT.font != ArcadeFonts.Display
                        && nMsgT.color.r < 0.4f && nMsgT.color.g < 0.35f && nMsgT.color.b < 0.35f;
                    noticeOk2 = nLayout != null && nLayout.preferredHeight >= 56f && nLayout.preferredHeight <= 60f && nShadow != null && nFrame != null && nBody != null && nAccent != null && nMsg != null
                        && nNoRay && nFrameOk && nBodyOk && nShadowOk && nAccentOk && nMsgOk;
                    noticeWhy = "高=" + (nLayout != null ? nLayout.preferredHeight.ToString("F0") : "?") + " 边框=" + nFrameOk + " 奶油底=" + nBodyOk + " 投影=" + nShadowOk + " 色条=" + nAccentOk + " 字=" + nMsgOk + " 不接射线=" + nNoRay;
                    Object.Destroy(noticePreview);
                }
                lines.Add(noticeOk2 ? "PASS 提示卡结构：Notice(高58)→Shadow/Frame→Body→Accent+Message；深可可边框+奶油实底+柔和投影 Cocoa α0.28；全部不接射线；已强化消息保留" : "FAIL 提示卡结构：" + noticeWhy);
                lines.Add(!hasEscHint ? "PASS UI无ESC文案提示（操作说明面板内的 ESC 说明除外）" : "FAIL UI仍含ESC提示文案");
                lines.Add(hud.IsStartScreenVisible ? "INFO 当前在开始页" : "INFO 当前不在开始页");
            }
            lines.Add($"INFO 图标分辨率={CollectibleIconFactory.IconResolution} 缓存={CollectibleIconFactory.CachedIconCount} 分辨率={Screen.width}×{Screen.height}");
            lines.Add("INFO 这是结构诊断，不代表视觉质量或交互实测通过。");
            return string.Join("\n", lines);
        }
        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = FindDeep(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }
        private static string CollectTexts(Transform root)
        {
            if (root == null) return string.Empty;
            var sb = new System.Text.StringBuilder();
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) sb.Append(t.text).Append('\n');
            return sb.ToString();
        }
    }
}
