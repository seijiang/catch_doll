// 只供独立经济测试使用；不引用 Unity、不访问注册表或正式 PlayerPrefs。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
namespace UnityEngine
{
    public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a=1) { this.r=r;this.g=g;this.b=b;this.a=a; } }
    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string s, out Color c)
        {
            c = new Color(0, 0, 0, 0);
            if (string.IsNullOrEmpty(s)) return false;
            string hex = s.Trim();
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            if (hex.Length == 3) hex = new string(new[]{ hex[0], hex[0], hex[1], hex[1], hex[2], hex[2] });
            if (hex.Length != 6 && hex.Length != 8) return false;
            if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v)) return false;
            if (hex.Length == 6) v = (v << 8) | 0xFF;
            c = new Color(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
            return true;
        }
        public static string ToHtmlStringRGB(Color c)
        {
            int r = Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f);
            int g = Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f);
            int b = Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f);
            return "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
        }
    }
    public static class Mathf
    {
        public static int Min(int a,int b)=>Math.Min(a,b);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static int Clamp(int a,int b,int c)=>Math.Clamp(a,b,c);
        public static float Clamp(float a,float b,float c)=>Math.Clamp(a,b,c);
        public static float Clamp01(float v)=>v<0f?0f:(v>1f?1f:v);
        public static int RoundToInt(float v)=>(int)Math.Round(v);
    }
    public static class Random
    {
        static System.Random rng = new System.Random(1);
        public static void InitState(int seed) { rng=new System.Random(seed); }
        public static float value=>(float)rng.NextDouble();
        public static int Range(int a,int b)=>rng.Next(a,b);
        public static float Range(float a,float b)=>a+(b-a)*value;
    }
    public static class PlayerPrefs
    {
        static readonly Dictionary<string,string> data=new Dictionary<string,string>();
        public static int Saves;
        public static bool HasKey(string k)=>data.ContainsKey(k);
        public static string GetString(string k,string fallback="")=>data.TryGetValue(k,out var s)?s:fallback;
        public static void SetString(string k,string s) { data[k]=s; }
        public static void DeleteKey(string k) { data.Remove(k); }
        public static void Save() { Saves++; }
        public static void Clear() { data.Clear(); Saves=0; }
    }
    public class TextAsset { public string text; }
    public static class Resources
    {
        // 由测试程序在首次访问 CollectibleDatabase 之前写入，用来模拟 Resources/Catalog/catalog.json。
        public static string CatalogText;
        public static string GameConfigText;
        public static T Load<T>(string path) where T : class
        {
            if (typeof(T) == typeof(TextAsset) && path == "Config/game-config")
                return GameConfigText != null ? new TextAsset { text = GameConfigText } as T : null;
            if (typeof(T) == typeof(TextAsset) && path == "Catalog/catalog" && CatalogText != null)
                return new TextAsset { text = CatalogText } as T;
            return null;
        }
    }
    public static class Debug
    {
        public static void LogWarning(object message) { Console.Error.WriteLine("[Warning] " + message); }
    }
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions opts=new JsonSerializerOptions { IncludeFields=true };
        public static bool SuppressSerialization;
        public static string ToJson(object obj)=>SuppressSerialization?"{}":JsonSerializer.Serialize(obj,opts);
        public static T FromJson<T>(string json)=>JsonSerializer.Deserialize<T>(json,opts);
    }
}
