using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>由Lead在execute_code调用的只读入口。不抽卡、不购买、不生成测试存档。</summary>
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
            lines.Add($"INFO 图标分辨率={CollectibleIconFactory.IconResolution} 缓存={CollectibleIconFactory.CachedIconCount} 分辨率={Screen.width}×{Screen.height}");
            lines.Add("INFO 这是结构诊断，不代表视觉质量或交互实测通过。");
            return string.Join("\n", lines);
        }
    }
}
