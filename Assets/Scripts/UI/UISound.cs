using System;
using System.Collections.Generic;
using System.Reflection;
using CatchDoll.Audio;

namespace CatchDoll.UI
{
    /// <summary>
    /// UI → 音频层新方法的反射桥（audio-feel 冻结 API：PlayHover/PlayFlipSoft/PlayCoin/PlayCoinTick/PlayCountTick/
    /// PlayStageRise/PlayRareStinger/PlayStart/PlayButtonBack/SetBgmMood）。引擎未升级时自动静默，不影响编译与旧行为。
    /// 仅事件/翻牌/结算时调用，不在每帧调用；参数与 audio-feel 合同一致。
    /// </summary>
    public static class UISound
    {
        private static readonly Dictionary<string, MethodInfo> _methods = new Dictionary<string, MethodInfo>();
        private static Type _engineType;
        private static Type _bgmType;
        private static bool _resolved;

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            _engineType = typeof(ProceduralAudioEngine);
            try { _bgmType = _engineType.Assembly.GetType("CatchDoll.Audio.BgmMood"); } catch { _bgmType = null; }
        }

        private static MethodInfo Find(string name)
        {
            Resolve();
            if (_engineType == null) return null;
            if (_methods.TryGetValue(name, out var m)) return m;
            try { m = _engineType.GetMethod(name, BindingFlags.Public | BindingFlags.Instance); } catch { m = null; }
            _methods[name] = m;
            return m;
        }

        public static bool Has(string name) { return Find(name) != null; }

        private static bool Call(string name, params object[] args)
        {
            var engine = ProceduralAudioEngine.Instance;
            if (engine == null) return false;
            var m = Find(name);
            if (m == null) return false;
            try { m.Invoke(engine, args); return true; } catch { return false; }
        }

        public static void Hover() { Call("PlayHover"); }
        /// <summary>轻量翻牌（十连/全开每张）；按引擎 bool 返回值判定是否真的已播（被限流/静音返回 false → 调用方回退完整 PlayFlip）。</summary>
        public static bool FlipSoft(int rarity)
        {
            var engine = ProceduralAudioEngine.Instance;
            if (engine == null) return false;
            var m = Find("PlayFlipSoft");
            if (m == null) return false;
            try
            {
                var r = m.Invoke(engine, new object[] { rarity });
                return r is bool b && b;
            }
            catch { return false; }
        }
        public static void Coin() { Call("PlayCoin"); }
        public static void CoinTick() { Call("PlayCoinTick"); }
        public static void CountTick() { Call("PlayCountTick"); }
        public static void StageRise() { Call("PlayStageRise"); }
        public static void RareStinger(int rarity) { Call("PlayRareStinger", rarity); }
        public static void Start() { Call("PlayStart"); }
        public static void ButtonBack() { Call("PlayButtonBack"); }
        /// <summary>BGM 场景：0 Off / 1 Title / 2 Roam / 3 Claw / 4 Gacha（引擎未提供 BgmMood 时静默）。</summary>
        public static void Bgm(int mood)
        {
            Resolve();
            if (_bgmType == null) return;
            var m = Find("SetBgmMood");
            if (m == null) return;
            var engine = ProceduralAudioEngine.Instance;
            if (engine == null) return;
            try { m.Invoke(engine, new object[] { Enum.ToObject(_bgmType, mood) }); } catch { }
        }
    }
}
