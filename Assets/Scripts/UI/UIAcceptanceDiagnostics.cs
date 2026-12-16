using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 由Lead在execute_code调用的只读入口。不抽卡、不购买、不生成测试存档。
    /// 覆盖：EventSystem、HUD 结构、开卡顺序/整批加价诊断、展示字体与缺字、开始页提示。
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
                bool hasFHint = false, hasEscHint = false;
                // 操作说明面板按用户要求明确列出「ESC 暂停」，是帮助正文，不属于界面上的 ESC 按键提示；
                // 其它 UI 文本仍不得出现 ESC 提示。
                var helpRoot = hud.transform.Find("GalleryHUDCanvas/MenuRoot/HelpModal");
                foreach (var text in hud.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text == null || text.font == null) continue;
                    string raw = text.text ?? string.Empty;
                    bool inHelp = helpRoot != null && text.transform.IsChildOf(helpRoot);
                    if (raw.Contains("接管") && raw.Contains("F")) hasFHint = true;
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
                lines.Add(hasFHint ? "PASS 开始页含第一人称/F接管提示" : "FAIL 开始页缺少 F 接管提示");
                lines.Add(!hasEscHint ? "PASS UI无ESC文案提示（操作说明面板内的 ESC 说明除外）" : "FAIL UI仍含ESC提示文案");
                lines.Add(hud.IsStartScreenVisible ? "INFO 当前在开始页" : "INFO 当前不在开始页");
            }
            lines.Add($"INFO 图标分辨率={CollectibleIconFactory.IconResolution} 缓存={CollectibleIconFactory.CachedIconCount} 分辨率={Screen.width}×{Screen.height}");
            lines.Add("INFO 这是结构诊断，不代表视觉质量或交互实测通过。");
            return string.Join("\n", lines);
        }
    }
}
