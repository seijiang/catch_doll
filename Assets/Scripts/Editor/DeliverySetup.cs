using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CatchDoll.Editor
{
    /// <summary>为可分发构建准备开放许可字体，并保留原项目备份。</summary>
    public static class DeliverySetup
    {
        public static string ConfigureLicensedFont()
        {
            const string path = "Assets/Fonts/Licensed/NotoSansSC_SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Licensed/NotoSansSC-Regular.otf");
            if (font == null) return "字体尚未导入";
            var main = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (main == null)
            {
                main = TMP_FontAsset.CreateFontAsset(font,48,5,GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);
                main.name = "NotoSansSC_项目字形";
                AssetDatabase.CreateAsset(main,path);
                var chars = new HashSet<char>();
                for (char c=' ';c<='~';c++) chars.Add(c);
                foreach(var file in Directory.GetFiles("Assets/Scripts","*.cs",SearchOption.AllDirectories))
                    foreach(char c in File.ReadAllText(file)) if(c >= '\u3000' || c == '★' || c == '×' || c == '¥' || c == '→' || c == '·') chars.Add(c);
                main.TryAddCharacters(new string(new List<char>(chars).ToArray()),out string missing);
                foreach(var atlas in main.atlasTextures) if(atlas!=null && !AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas,main);
                if(!AssetDatabase.Contains(main.material)) AssetDatabase.AddObjectToAsset(main.material,main);
                main.atlasPopulationMode=AtlasPopulationMode.Static;
                EditorUtility.SetDirty(main);
            }
            const string fallbackPath="Assets/Fonts/Licensed/NotoSansSC_Fallback.asset";
            var fallback=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fallbackPath);
            if(fallback==null)
            {
                fallback=TMP_FontAsset.CreateFontAsset(font,48,5,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
                fallback.name="NotoSansSC_动态回退";AssetDatabase.CreateAsset(fallback,fallbackPath);
                foreach(var atlas in fallback.atlasTextures) if(atlas!=null&&!AssetDatabase.Contains(atlas))AssetDatabase.AddObjectToAsset(atlas,fallback);
                if(!AssetDatabase.Contains(fallback.material))AssetDatabase.AddObjectToAsset(fallback.material,fallback);
                var serialized=new SerializedObject(fallback);serialized.FindProperty("m_ClearDynamicDataOnBuild").boolValue=true;serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            main.fallbackFontAssetTable = new List<TMP_FontAsset>{fallback};
            var settings=new SerializedObject(TMP_Settings.instance);
            settings.FindProperty("m_defaultFontAsset").objectReferenceValue=main;
            var list=settings.FindProperty("m_fallbackFontAssets");list.arraySize=1;list.GetArrayElementAtIndex(0).objectReferenceValue=fallback;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(main);AssetDatabase.SaveAssets();
            return "开放字体已配置："+main.characterTable.Count+"字形，"+main.atlasTextures.Length+"图集；SIL OFL许可随字体保留。";
        }

        /// <summary>生成资源目录中的展示字体 SDF；缺字回退到已配置的 Noto Sans SC。</summary>
        [MenuItem("CatchDoll/配置展示字体")]
        public static string ConfigureDisplayFont()
        {
            const string sourcePath = "Assets/Fonts/Licensed/ZCOOLKuaiLe-Regular.ttf";
            const string assetPath = "Assets/Resources/Fonts/ZCOOLKuaiLe_SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (font == null) return "展示字体尚未导入，先让 Unity 导入 TTF";
            Directory.CreateDirectory("Assets/Resources/Fonts");
            var display = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (display == null)
            {
                display = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                display.name = "ZCOOLKuaiLe_项目展示字形";
                AssetDatabase.CreateAsset(display, assetPath);
                var chars = new HashSet<char>();
                for (char c = ' '; c <= '~'; c++) chars.Add(c);
                foreach (var file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
                    foreach (char c in File.ReadAllText(file))
                        if (c >= '\u3000' || c == '★' || c == '×' || c == '¥' || c == '→' || c == '·') chars.Add(c);
                display.TryAddCharacters(new string(new List<char>(chars).ToArray()), out string missing);
                foreach (var atlas in display.atlasTextures) if (atlas != null && !AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, display);
                if (!AssetDatabase.Contains(display.material)) AssetDatabase.AddObjectToAsset(display.material, display);
                display.atlasPopulationMode = AtlasPopulationMode.Static;
            }
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Licensed/NotoSansSC_Fallback.asset");
            if (fallback != null) display.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            EditorUtility.SetDirty(display);
            AssetDatabase.SaveAssets();
            return "展示字体已配置：" + display.characterTable.Count + " 字形，" + display.atlasTextures.Length + " 图集；SIL OFL 许可保留。";
        }
    }
}
