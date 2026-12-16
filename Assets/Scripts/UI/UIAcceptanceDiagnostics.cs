using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 由Lead在execute_code调用的只读入口。不抽卡、不购买、不生成测试存档。
    /// 覆盖：EventSystem、HUD 结构、开卡顺序/整批加价诊断、展示字体与缺字、开始页三按钮/无操作提示、设置面板结构。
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
            lines.Add(glyphs.Count == 48 ? "PASS 48个独立图稿键" : "FAIL 图稿键数量=" + glyphs.Count);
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
                bool startClean = noControls && startRoot != null && startText.Contains("亿万娃娃屋") && startText.Contains("抓空娃娃山，凑齐一亿就逃跑")
                    && !startText.Contains("WASD") && !startText.Contains("鼠标") && !startText.Contains("接管") && !startText.Contains("保底") && !startText.Contains("环视");
                bool startButtons = startRoot != null && FindDeep(startRoot, "StartGame") != null && FindDeep(startRoot, "StartSettings") != null && FindDeep(startRoot, "StartQuit") != null;
                bool settingsOk = settingsRoot != null && FindDeep(settingsRoot, "SettingsHelp") != null && FindDeep(settingsRoot, "SettingsAudio") != null && FindDeep(settingsRoot, "SettingsClose") != null
                    && FindDeep(settingsRoot, "SettingsVolume") == null && FindDeep(settingsRoot, "SettingsVolumeLabel") == null
                    && settingsText.Contains("设置") && settingsText.Contains("操作说明") && settingsText.Contains("音效设置") && settingsText.Contains("关闭")
                    && !settingsText.Contains("WASD") && !settingsText.Contains("鼠标") && !settingsText.Contains("接管") && !settingsText.Contains("保底");
                bool audioOk = audioRoot != null && FindDeep(audioRoot, "AudioVolume") != null && FindDeep(audioRoot, "AudioVolumeLabel") != null && FindDeep(audioRoot, "AudioClose") != null
                    && audioText.Contains("音效设置") && audioText.Contains("音效") && audioText.Contains("返回");
                bool pauseMenuOk = pauseRoot != null && FindDeep(pauseRoot, "PauseAudio") != null && FindDeep(pauseRoot, "PauseVolume") == null && FindDeep(pauseRoot, "PauseVolumeLabel") == null && pauseText.Contains("音效设置");
                bool menuLayers = menuRoot != null && startRoot != null && settingsRoot != null && helpRoot2 != null && audioRoot != null && pauseRoot != null
                    && settingsRoot.GetSiblingIndex() > startRoot.GetSiblingIndex() && helpRoot2.GetSiblingIndex() > settingsRoot.GetSiblingIndex() && helpRoot2.GetSiblingIndex() > pauseRoot.GetSiblingIndex()
                    && audioRoot.GetSiblingIndex() > helpRoot2.GetSiblingIndex();
                lines.Add(startClean && startButtons && settingsOk && audioOk && pauseMenuOk && menuLayers
                    ? "PASS 开始页/菜单层级：无 ControlsBar/WASD 提示；开始三按钮；设置=操作说明/音效设置/关闭(无内联滑条)；AudioSettingsModal=音效设置+音效标签/滑条+返回；暂停=PauseAudio(无内联滑条)；层级 开始/暂停<设置<操作说明<音效设置"
                    : "FAIL 菜单结构：无Controls=" + noControls + " 文案OK=" + startClean + " 三按钮=" + startButtons + " 设置=" + settingsOk + " 音效面板=" + audioOk + " 暂停=" + pauseMenuOk + " 层级=" + menuLayers);
                // 开盒票面去保底：无 Pity 节点、无「保底」文案（机制保留但不可见）。
                var openTabRoot = hud.transform.Find("GalleryHUDCanvas/SafeArea/BoxShopModal/Sheet/SheetBody/OpenTabContent");
                bool openNoPity = openTabRoot != null && FindDeep(openTabRoot, "Pity") == null && !CollectTexts(openTabRoot).Contains("保底");
                lines.Add(openNoPity ? "PASS 开盒票面无保底提示（无 Pity 节点/无「保底」文案）" : "FAIL 开盒票面仍含保底提示");
                // 自由区 HUD/钥匙槽/商店图标：顶栏无按钮（Escape 已删）；自由区保留 TopHUD/EntryDock/KeyBadge，抓取控件按模式显隐；ShopIcon=购物车、KeyIcon 可用。
                var topHud = hud.transform.Find("GalleryHUDCanvas/SafeArea/TopHUD");
                bool topNoButtons = topHud != null && topHud.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length == 0 && FindDeep(hud.transform, "Escape") == null;
                var keyBadgeRoot = FindDeep(hud.transform, "KeyBadge");
                var keyIconNode = FindDeep(hud.transform, "KeyIcon");
                var keyLabelNode = FindDeep(hud.transform, "KeyBadgeLabel");
                var keyIconImg = keyIconNode != null ? keyIconNode.GetComponent<UnityEngine.UI.Image>() : null;
                var keyLabelT = keyLabelNode != null ? keyLabelNode.GetComponent<TMP_Text>() : null;
                var shopIconNode = FindDeep(hud.transform, "ShopIcon");
                var shopIconImg = shopIconNode != null ? shopIconNode.GetComponent<UnityEngine.UI.Image>() : null;
                bool keyUiOk = topNoButtons && keyBadgeRoot != null && keyIconImg != null && keyIconImg.sprite == GachaVisualStyle.KeyIcon && GachaVisualStyle.KeyIcon != null && GachaVisualStyle.KeyIcon.name == "钥匙图标"
                    && keyLabelT != null && keyLabelT.text == "大门钥匙" && FindDeep(hud.transform, "KeyFlightLayer") != null
                    && FindDeep(hud.transform, "EntryDock") != null && FindDeep(hud.transform, "MovementDock") != null && FindDeep(hud.transform, "DropDock") != null
                    && shopIconImg != null && shopIconImg.sprite == GachaVisualStyle.ShopIcon && GachaVisualStyle.ShopIcon != null && GachaVisualStyle.ShopIcon.name == "商店图标";
                lines.Add(keyUiOk ? "PASS 自由区HUD/钥匙槽/图标：顶栏无按钮(Escape已删)、TopHUD/EntryDock/KeyBadge(KeyIcon+「大门钥匙」)/KeyFlightLayer 齐备、ShopIcon=购物车" : "FAIL 自由区HUD/钥匙槽/图标结构异常");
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
