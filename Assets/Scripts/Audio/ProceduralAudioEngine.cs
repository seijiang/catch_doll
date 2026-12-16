using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.Audio
{
    /// <summary>
    /// 零外部采样的运行时程序化音效引擎。
    /// 全部音色在 Awake 中按 44.1kHz 单声道一次性合成并缓存：以圆润的钟琴/木琴泛音、低频卷扬与短促金属件为骨架，
    /// 取代早期的纯正弦短哔。噪声与泛音只使用固定种子的 System.Random，绝不触碰 UnityEngine.Random（避免污染抽卡随机序列）。
    /// 公开方法与既有 clip 键保持兼容，另新增 release / latch / winch_start / deny 四个音色。
    /// </summary>
    public class ProceduralAudioEngine : MonoBehaviour
    {
        public static ProceduralAudioEngine Instance { get; private set; }

        private const int SampleRate = 44100;
        private const int SfxVoiceCount = 10;

        private static readonly string[] BurstKeys = { "burst_3", "burst_4", "burst_5", "burst_6" };
        private static readonly string[] FlipKeys = { "flip_3", "flip_4", "flip_5", "flip_6" };

        // 固定 10 个一次性声部：每个声部独立持有音高，互不串音，同时给出真正的并发声部上限。
        private readonly AudioSource[] _sfxVoices = new AudioSource[SfxVoiceCount];
        private readonly float[] _voiceEnds = new float[SfxVoiceCount];
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();
        private AudioSource _loopSource;
        private System.Random _variationRng;
        /// <summary>音效主音量 0–100；默认 80，可通过 ESC 菜单滑条调整并保存在本地。</summary>
        public const int DefaultMasterVolume = 80;
        public const string MasterVolumePrefKey = "CatchDoll_SfxVolume";
        private int _masterVolume = DefaultMasterVolume;
        private int _volumeBeforeMute = DefaultMasterVolume;

        public int MasterVolume => _masterVolume;
        public bool IsMuted => _masterVolume <= 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _masterVolume = Mathf.Clamp(PlayerPrefs.GetInt(MasterVolumePrefKey, DefaultMasterVolume), 0, 100);
            if (_masterVolume > 0) _volumeBeforeMute = _masterVolume;
            AudioListener.volume = _masterVolume / 100f;
            _variationRng = new System.Random(20261216);

            for (int i = 0; i < _sfxVoices.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                _sfxVoices[i] = src;
            }

            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.playOnAwake = false;
            _loopSource.loop = true;
            _loopSource.spatialBlend = 0f;
            _loopSource.volume = 0f;

            PrewarmClips();
        }

        /// <summary>设置音效主音量 0–100（0 为静音），立即生效并写入本地；默认 80。</summary>
        public void SetMasterVolume(int value)
        {
            int clamped = Mathf.Clamp(value, 0, 100);
            if (clamped > 0) _volumeBeforeMute = clamped;
            if (_masterVolume == clamped) { AudioListener.volume = clamped / 100f; return; }
            _masterVolume = clamped;
            PlayerPrefs.SetInt(MasterVolumePrefKey, _masterVolume);
            PlayerPrefs.Save();
            AudioListener.volume = _masterVolume / 100f;
            if (_masterVolume <= 0)
            {
                if (_loopSource != null) _loopSource.volume = 0f;
                // 立即静音正在播放的一次性音效：只把音量归零、不硬停，避免截断产生爆音；声部会在各自时长后自然释放。
                for (int i = 0; i < _sfxVoices.Length; i++)
                    if (_sfxVoices[i] != null) _sfxVoices[i].volume = 0f;
            }
        }

        /// <summary>兼容旧的静音开关：在 0 与上次非零音量（默认 80）之间切换。</summary>
        public void ToggleMute()
        {
            if (_masterVolume > 0) SetMasterVolume(0);
            else SetMasterVolume(_volumeBeforeMute > 0 ? _volumeBeforeMute : DefaultMasterVolume);
        }

        private void PrewarmClips()
        {
            _clipCache["click"] = BuildClickClip();
            _clipCache["drop"] = BuildDropClip();
            _clipCache["grab"] = BuildGrabClip();
            _clipCache["collect"] = BuildCollectClip();
            _clipCache["upgrade"] = BuildUpgradeClip();
            _clipCache["crit"] = BuildCritClip();
            _clipCache["victory"] = BuildVictoryClip();
            _clipCache["charge"] = BuildChargeClip();
            for (int rarity = 3; rarity <= 6; rarity++)
            {
                _clipCache[BurstKeys[rarity - 3]] = BuildBurstClip(rarity);
                _clipCache[FlipKeys[rarity - 3]] = BuildFlipClip(rarity);
            }
            _clipCache["release"] = BuildReleaseClip();
            _clipCache["latch"] = BuildLatchClip();
            _clipCache["winch_start"] = BuildWinchStartClip();
            _clipCache["deny"] = BuildDenyClip();
            _clipCache["motor"] = BuildMotorLoop();

            // 提前占好节流表的槽位，保证游戏内首次播放某个音色时也不再扩容分配。
            foreach (var key in _clipCache.Keys) _lastPlayed[key] = -999f;

            _loopSource.clip = _clipCache["motor"];
            _loopSource.Play();
        }

        public void SetMotorHum(float intensity)
        {
            if (_loopSource == null) return;
            float clamped = Mathf.Clamp01(intensity);
            float target = _masterVolume <= 0 ? 0f : clamped * 0.24f;
            _loopSource.volume = Mathf.Lerp(_loopSource.volume, target, Time.unscaledDeltaTime * 12f);
            _loopSource.pitch = Mathf.Lerp(0.85f, 1.32f, clamped);
        }

        public void PlayClick() => PlayClip("click", 0.78f, Jitter(0.97f, 1.04f));
        public void PlayDrop() => PlayClip("drop", 0.86f, 1f);
        public void PlayGrab() => PlayClip("grab", 0.90f, 1f);
        public void PlayCollect() => PlayClip("collect", 0.88f, Jitter(0.98f, 1.05f));
        public void PlayUpgrade() => PlayClip("upgrade", 0.92f, 1f);
        public void PlayCrit() => PlayClip("crit", 0.96f, 1f);
        public void PlayVictory() => PlayClip("victory", 0.96f, 1f);
        public void PlayCharge(float progress) => PlayClip("charge", 0.72f, Mathf.Lerp(0.85f, 1.65f, Mathf.Clamp01(progress)));
        public void PlayBurst(int rarity) => PlayClip(BurstKeys[Mathf.Clamp(rarity, 3, 6) - 3], 0.96f, 1f);
        public void PlayFlip(int rarity) => PlayClip(FlipKeys[Mathf.Clamp(rarity, 3, 6) - 3], 0.90f, Jitter(0.985f, 1.015f));

        // —— 新增音色：松爪泄压、锁扣咬合、卷扬起转、操作被拒绝 ——
        public void PlayRelease() => PlayClip("release", 0.86f, Jitter(0.97f, 1.03f));
        public void PlayLatch() => PlayClip("latch", 0.90f, Jitter(0.97f, 1.03f));
        public void PlayWinchStart() => PlayClip("winch_start", 0.86f, 1f);
        public void PlayDeny() => PlayClip("deny", 0.80f, 1f);

        /// <summary>仅用于表面音高的微小抖动（独立固定种子，与玩法随机序列完全隔离）。</summary>
        private float Jitter(float min, float max)
        {
            return Mathf.Lerp(min, max, (float)_variationRng.NextDouble());
        }

        private void PlayClip(string key, float volume, float pitch)
        {
            if (_masterVolume <= 0) return;
            if (!_clipCache.TryGetValue(key, out var clip) || clip == null) return;

            float now = Time.unscaledTime;
            // 每个音色有最短触发间隔，避免同一帧或连点叠成噪音墙；入仓琶音较长，限制为 0.08s 一次以免多只娃娃连续入仓时堆叠。
            float minInterval = key == "click" ? 0.03f
                : key == "collect" ? 0.08f
                : key.StartsWith("flip_", StringComparison.Ordinal) ? 0.035f : 0.045f;
            if (_lastPlayed.TryGetValue(key, out float last) && now - last < minInterval) return;

            // 选空闲声部；全忙时抢占最早结束的那个，保证并发不超过 SfxVoiceCount。
            int voiceIndex = 0;
            float soonestEnd = float.MaxValue;
            for (int i = 0; i < _sfxVoices.Length; i++)
            {
                if (_voiceEnds[i] <= now) { voiceIndex = i; break; }
                if (_voiceEnds[i] < soonestEnd) { soonestEnd = _voiceEnds[i]; voiceIndex = i; }
            }

            var voice = _sfxVoices[voiceIndex];
            if (voice == null) return;
            float safePitch = Mathf.Clamp(pitch, 0.5f, 2f);
            voice.Stop();
            voice.clip = clip;
            voice.pitch = safePitch;
            voice.volume = Mathf.Clamp01(volume);
            voice.Play();
            _voiceEnds[voiceIndex] = now + clip.length / safePitch;
            _lastPlayed[key] = now;
        }

        // =====================================================================
        // 音色构建：全部使用确定性算法，在 Awake 内一次性完成
        // =====================================================================

        /// <summary>轻快 UI 点击：极短下行的软“pop”+ 一点高亮小铃与纸面轻触。</summary>
        private AudioClip BuildClickClip()
        {
            var data = NewBuffer(0.09f);
            var rng = new System.Random(1101);
            AddSweep(data, 0f, 0.085f, 1040f, 700f, 0.62f, 0.0015f, 42f, 0.55f);
            AddNoise(data, 0f, 0.03f, 0.20f, 0.0005f, 120f, 4200f, 4200f, 1300f, rng);
            AddBell(data, 0.004f, 1568f, 0.09f, 55f, 0.40f, 0.20f);
            return FinalizeClip("click", data, 0.56f, 0.014f);
        }

        /// <summary>下爪：卷扬下降的电机低鸣与缆绳气流，0.30s 处短促落位（低频+金属咬合+小回弹）。</summary>
        private AudioClip BuildDropClip()
        {
            var data = NewBuffer(0.50f);
            var rng = new System.Random(1202);
            // 卷扬下降
            AddSweep(data, 0f, 0.43f, 250f, 96f, 0.46f, 0.012f, 4.2f, 0.42f, 8f, 0.010f, 9f, 0.12f);
            AddSweep(data, 0.015f, 0.36f, 500f, 192f, 0.12f, 0.02f, 5.5f, 0.50f, 15f, 0.006f);
            AddNoise(data, 0f, 0.40f, 0.12f, 0.025f, 5.0f, 1700f, 520f, 160f, rng);
            // 落位
            AddThump(data, 0.30f, 150f, 58f, 0.18f, 0.72f, 0.002f, 20f);
            AddMetalHit(data, 0.30f, 0.34f, 420f, 34f, 1f, 0.6f);
            AddNoise(data, 0.30f, 0.035f, 0.26f, 0.0005f, 115f, 3200f, 3000f, 900f, rng);
            AddThump(data, 0.355f, 112f, 60f, 0.11f, 0.18f, 0.002f, 26f);
            AddMetalHit(data, 0.355f, 0.12f, 610f, 46f, 1f, 0.6f);
            return FinalizeClip("drop", data, 0.72f, 0.03f);
        }

        /// <summary>夹紧：上扬伺服滑音 + 0.20s/0.275s 两段金属锁扣咬合与弹簧余响。</summary>
        private AudioClip BuildGrabClip()
        {
            var data = NewBuffer(0.46f);
            var rng = new System.Random(1303);
            // 伺服滑音
            AddSweep(data, 0f, 0.30f, 235f, 545f, 0.48f, 0.018f, 3.0f, 0.55f, 27f, 0.016f, 27f, 0.16f);
            AddSweep(data, 0.01f, 0.26f, 352f, 810f, 0.10f, 0.02f, 4.0f, 0.45f, 19f, 0.010f);
            AddNoise(data, 0f, 0.28f, 0.09f, 0.025f, 5.5f, 1100f, 2200f, 260f, rng);
            // 锁扣
            AddThump(data, 0.20f, 200f, 92f, 0.10f, 0.30f, 0.002f, 30f);
            AddMetalHit(data, 0.20f, 0.40f, 640f, 36f, 1f, 0.7f);
            AddNoise(data, 0.20f, 0.025f, 0.22f, 0.0005f, 130f, 3600f, 3400f, 1000f, rng);
            AddThump(data, 0.275f, 165f, 78f, 0.09f, 0.24f, 0.002f, 32f);
            AddMetalHit(data, 0.275f, 0.32f, 760f, 42f, 1f, 0.7f);
            AddBell(data, 0.285f, 940f, 0.10f, 15f, 0.35f, 0.30f);
            return FinalizeClip("grab", data, 0.76f, 0.03f);
        }

        /// <summary>入仓：B5-E6-G6-C7 金币钟琴琶音 + 起音“叮”与五粒小铃闪粉。</summary>
        private AudioClip BuildCollectClip()
        {
            var data = NewBuffer(0.74f);
            var rng = new System.Random(1404);
            float[] notes = { 987.77f, 1318.51f, 1567.98f, 2093.00f };
            for (int n = 0; n < notes.Length; n++)
            {
                bool last = n == notes.Length - 1;
                AddBell(data, 0.052f * n, notes[n], last ? 0.44f : 0.42f, last ? 9.0f : 13.5f, 0.95f, 0.75f);
            }
            AddNoise(data, 0f, 0.02f, 0.18f, 0.0005f, 140f, 5200f, 5200f, 2200f, rng);
            AddBell(data, 0f, 659.25f, 0.22f, 8.0f, 0.40f, 0.20f);
            AddSparkle(data, 0.10f, 0.42f, 5, 0.10f, rng);
            return FinalizeClip("collect", data, 0.76f, 0.035f);
        }

        /// <summary>强化/升级：C5-E5-G5-B5-D6-G6 上行大七和弦木琴琶音，带半频暖垫。</summary>
        private AudioClip BuildUpgradeClip()
        {
            var data = NewBuffer(0.92f);
            var rng = new System.Random(1505);
            float[] notes = { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f, 1567.98f };
            float[] starts = { 0f, 0.065f, 0.13f, 0.195f, 0.26f, 0.345f };
            for (int n = 0; n < notes.Length; n++)
            {
                bool last = n == notes.Length - 1;
                AddBell(data, starts[n], notes[n], last ? 0.58f : 0.44f, last ? 5.5f : 10.5f, 0.62f, 0.28f);
                AddSweep(data, starts[n], last ? 0.50f : 0.22f, notes[n] * 0.5f, notes[n] * 0.5f, last ? 0.16f : 0.10f, 0.008f, last ? 5.0f : 11f, 0.22f);
            }
            // 低音暖垫
            AddSweep(data, 0f, 0.86f, 130.81f, 130.81f, 0.16f, 0.03f, 4.0f, 0.28f);
            AddSweep(data, 0f, 0.84f, 196.00f, 196.00f, 0.08f, 0.04f, 4.2f, 0.22f);
            AddSparkle(data, 0.24f, 0.42f, 3, 0.07f, rng);
            return FinalizeClip("upgrade", data, 0.74f, 0.045f);
        }

        /// <summary>暴击：G5 起的明亮钟琴上行 + 轻冲击 + 空气尾/闪粉；高频泛音收敛，亮而不刺耳。</summary>
        private AudioClip BuildCritClip()
        {
            var data = NewBuffer(0.90f);
            var rng = new System.Random(1606);
            float[] notes = { 783.99f, 987.77f, 1174.66f, 1567.98f, 1975.53f, 2349.32f };
            for (int n = 0; n < notes.Length; n++)
                AddBell(data, n * 0.042f, notes[n], n >= 4 ? 0.28f : 0.38f, 11f - n * 0.5f, 0.95f, 0.75f);
            AddBell(data, 0.265f, 1567.98f, 0.48f, 4.8f, 0.85f, 0.60f);
            AddBell(data, 0.275f, 2093.00f, 0.30f, 5.2f, 0.80f, 0.60f);
            AddThump(data, 0f, 170f, 55f, 0.26f, 0.48f, 0.002f, 12f);
            AddNoise(data, 0f, 0.30f, 0.14f, 0.002f, 16f, 4800f, 1400f, 300f, rng);
            AddNoise(data, 0.22f, 0.55f, 0.07f, 0.03f, 6.5f, 5200f, 5200f, 2000f, rng);
            AddSparkle(data, 0.10f, 0.55f, 8, 0.11f, rng);
            return FinalizeClip("crit", data, 0.84f, 0.05f);
        }

        /// <summary>胜利：C 大调短乐句 C5-E5-G5-C6，E6-G6 回转，0.82s 落在 C 大和弦（C6/E6/G6/C7 + C4/G3 低音）上，带暖垫与小铃收尾。</summary>
        private AudioClip BuildVictoryClip()
        {
            var data = NewBuffer(1.62f);
            var rng = new System.Random(1707);
            float[] melodyFreq = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f };
            float[] melodyStart = { 0f, 0.115f, 0.23f, 0.345f, 0.545f, 0.66f };
            float[] melodyAmp = { 0.40f, 0.42f, 0.45f, 0.52f, 0.44f, 0.46f };
            float[] melodyDecay = { 5.2f, 5.2f, 5.0f, 4.6f, 5.2f, 4.6f };
            for (int n = 0; n < melodyFreq.Length; n++)
                AddBell(data, melodyStart[n], melodyFreq[n], melodyAmp[n], melodyDecay[n], 0.68f, 0.30f);
            // 终止和弦（0.82s 起）
            AddBell(data, 0.82f, 1046.50f, 0.36f, 3.6f, 0.65f, 0.35f);
            AddBell(data, 0.82f, 1318.51f, 0.34f, 3.6f, 0.65f, 0.35f);
            AddBell(data, 0.82f, 1567.98f, 0.42f, 3.3f, 0.68f, 0.35f);
            AddBell(data, 0.83f, 2093.00f, 0.22f, 4.2f, 0.55f, 0.25f);
            AddBell(data, 0.82f, 261.63f, 0.40f, 2.8f, 0.35f, 0.15f);
            AddBell(data, 0.82f, 392.00f, 0.26f, 2.9f, 0.35f, 0.15f);
            // 暖垫与空气感收尾
            AddSweep(data, 0f, 0.80f, 130.81f, 130.81f, 0.14f, 0.04f, 2.8f, 0.25f);
            AddSweep(data, 0.82f, 0.76f, 130.81f, 130.81f, 0.20f, 0.03f, 3.0f, 0.25f);
            AddSweep(data, 0.82f, 0.76f, 196.00f, 196.00f, 0.10f, 0.04f, 3.2f, 0.22f);
            AddNoise(data, 0.82f, 0.68f, 0.09f, 0.025f, 6.5f, 5400f, 5400f, 1900f, rng);
            AddSparkle(data, 0.78f, 0.66f, 9, 0.10f, rng);
            return FinalizeClip("victory", data, 0.84f, 0.11f);
        }

        /// <summary>短上行充能：0.22s 圆润上滑 + 渐亮空气噪音，可被 PlayCharge(progress) 抬高音高。</summary>
        private AudioClip BuildChargeClip()
        {
            var data = NewBuffer(0.24f);
            var rng = new System.Random(1808);
            AddSweep(data, 0f, 0.22f, 300f, 760f, 0.50f, 0.015f, 3.2f, 0.50f, 12f, 0.008f);
            AddSweep(data, 0.02f, 0.20f, 600f, 1520f, 0.10f, 0.02f, 4.0f, 0.35f);
            AddNoise(data, 0f, 0.22f, 0.07f, 0.04f, 6f, 800f, 3000f, 400f, rng);
            return FinalizeClip("charge", data, 0.56f, 0.02f);
        }

        /// <summary>爆娃：按 3/4/5/6 星递增能量与时长（0.42/0.56/0.74/0.96s）：低频冲击、爆裂噪声、分层钟琴和弦、闪粉与小铃。</summary>
        private AudioClip BuildBurstClip(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float[] durations = { 0.42f, 0.56f, 0.74f, 0.96f };
            float[] peaks = { 0.70f, 0.76f, 0.82f, 0.86f };
            var data = NewBuffer(durations[r]);
            var rng = new System.Random(2000 + rarity * 7919);

            // 低频冲击：品质越高越深沉
            AddThump(data, 0f, 165f - r * 10f, 52f, 0.24f + r * 0.04f, 0.62f + r * 0.09f, 0.002f, 13f - r * 1.2f);
            // 爆裂噪声：品质越高越亮、尾巴越长
            AddNoise(data, 0f, 0.16f + r * 0.05f, 0.30f + r * 0.04f, 0.001f, 24f - r * 2f, 3200f + r * 500f, 1800f + r * 300f, 220f, rng);
            if (rarity >= 5)
            {
                AddNoise(data, 0f, 0.18f, 0.10f, 0.05f, 5f, 900f, 5200f, 500f, rng);                    // 充能上扫
                AddNoise(data, 0.06f, 0.36f + r * 0.06f, 0.10f, 0.03f, 8f, 5600f, 5600f, 2400f, rng); // 空气尾
                AddSparkle(data, 0.08f, 0.30f + r * 0.06f, 4 + r * 2, 0.09f + r * 0.015f, rng);
            }

            // 分层钟琴和弦：3★ 两音 → 6★ 七音
            float[][] chords =
            {
                new[] { 659.25f, 783.99f },
                new[] { 783.99f, 987.77f, 1174.66f },
                new[] { 783.99f, 987.77f, 1174.66f, 1567.98f },
                new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f, 2093.00f }
            };
            float[] chord = chords[r];
            float step = 0.036f - r * 0.004f;
            float finalDecay = 9.0f - r * 1.25f;
            for (int n = 0; n < chord.Length; n++)
            {
                bool last = n == chord.Length - 1;
                float amp = (0.36f + r * 0.03f) + (last ? 0.12f : 0f);
                AddBell(data, 0.035f + n * step, chord[n], amp, last ? finalDecay : 11.5f - r * 0.6f, 0.55f + r * 0.11f, 0.25f + r * 0.13f);
            }
            if (rarity >= 4)
                AddBell(data, 0.02f, chord[0] * 0.5f, 0.26f, 4.5f, 0.35f, 0.15f);
            return FinalizeClip("burst_" + rarity, data, peaks[r], 0.035f + r * 0.012f);
        }

        /// <summary>翻牌：0.22/0.29/0.38/0.50s，品质越高音高越高、材质越亮（3★ 木质 → 6★ 玻璃小铃），5/6 星加闪粉与空气尾。</summary>
        private AudioClip BuildFlipClip(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float[] durations = { 0.22f, 0.29f, 0.38f, 0.50f };
            float[] peaks = { 0.64f, 0.70f, 0.76f, 0.82f };
            var data = NewBuffer(durations[r]);
            var rng = new System.Random(3000 + rarity * 7919);

            // 翻牌本身：纸/木牌面“啪”的一下，品质越高越清脆
            AddNoise(data, 0f, 0.022f, 0.16f + r * 0.02f, 0.0006f, 110f, 3000f + r * 500f, 3000f + r * 500f, 1100f, rng);
            AddMetalHit(data, 0f, 0.22f, 430f + r * 90f, 60f, 0.5f - r * 0.05f, 0.4f + r * 0.1f);

            // 摊牌音：按品质更换音高与材质
            float[][] chords =
            {
                new[] { 659.25f, 783.99f },
                new[] { 783.99f, 987.77f, 1174.66f },
                new[] { 1046.50f, 1318.51f, 1567.98f, 2093.00f },
                new[] { 1318.51f, 1567.98f, 1975.53f, 2349.32f, 2637.02f }
            };
            float[] decay = { 18f, 15f, 12.5f, 10.5f };
            float[] step = { 0.055f, 0.048f, 0.043f, 0.038f };
            float[] chord = chords[r];
            float bright = 0.42f + r * 0.16f;
            float inharmonic = 0.18f + r * 0.22f;
            for (int n = 0; n < chord.Length; n++)
            {
                bool last = n == chord.Length - 1;
                float amp = 0.40f - (r == 0 ? 0.06f : 0f) + (last ? 0.10f : 0f);
                AddBell(data, 0.035f + n * step[r], chord[n], amp, decay[r], bright, inharmonic);
            }
            if (rarity >= 5)
            {
                AddSparkle(data, 0.07f, 0.16f + r * 0.03f, 2 + r, 0.08f + r * 0.01f, rng);
                AddNoise(data, 0.04f, 0.28f + r * 0.04f, 0.05f, 0.03f, 9f, 5600f, 5600f, 2600f, rng);
            }
            return FinalizeClip("flip_" + rarity, data, peaks[r], 0.022f);
        }

        /// <summary>松爪/释放：气动泄压“嘶”+ 轻金属弹开 + 伺服回落 + 短促低频。</summary>
        private AudioClip BuildReleaseClip()
        {
            var data = NewBuffer(0.38f);
            var rng = new System.Random(1909);
            AddNoise(data, 0f, 0.30f, 0.30f, 0.004f, 13f, 3600f, 1200f, 700f, rng);
            AddSweep(data, 0f, 0.28f, 380f, 150f, 0.26f, 0.012f, 6.0f, 0.40f, 7f, 0.008f);
            AddMetalHit(data, 0.015f, 0.34f, 520f, 40f, 0.9f, 0.6f);
            AddBell(data, 0.03f, 1240f, 0.07f, 18f, 0.40f, 0.30f);
            AddThump(data, 0f, 150f, 72f, 0.14f, 0.30f, 0.002f, 24f);
            return FinalizeClip("release", data, 0.64f, 0.03f);
        }

        /// <summary>锁扣：两段金属咬合（0s / 0.075s）+ 低频到位 + 弹簧余响。</summary>
        private AudioClip BuildLatchClip()
        {
            var data = NewBuffer(0.32f);
            var rng = new System.Random(2010);
            AddThump(data, 0f, 190f, 88f, 0.10f, 0.32f, 0.002f, 30f);
            AddMetalHit(data, 0f, 0.42f, 620f, 38f, 1f, 0.7f);
            AddNoise(data, 0f, 0.02f, 0.20f, 0.0005f, 135f, 3600f, 3600f, 1000f, rng);
            AddThump(data, 0.075f, 160f, 76f, 0.10f, 0.28f, 0.002f, 30f);
            AddMetalHit(data, 0.075f, 0.36f, 800f, 44f, 1f, 0.7f);
            AddBell(data, 0.085f, 1180f, 0.08f, 16f, 0.35f, 0.30f);
            return FinalizeClip("latch", data, 0.72f, 0.03f);
        }

        /// <summary>卷扬启动：电机低鸣上扬（78→148Hz）+ 轻转子谐波 + 缆绳气流 + 四下渐密的棘轮轻响。</summary>
        private AudioClip BuildWinchStartClip()
        {
            var data = NewBuffer(0.42f);
            var rng = new System.Random(2111);
            AddSweep(data, 0f, 0.38f, 78f, 148f, 0.55f, 0.02f, 3.2f, 0.45f, 10f, 0.008f, 15f, 0.16f);
            AddSweep(data, 0.01f, 0.34f, 156f, 296f, 0.14f, 0.025f, 4.2f, 0.40f, 17f, 0.008f);
            AddNoise(data, 0f, 0.36f, 0.09f, 0.04f, 6.5f, 1200f, 900f, 180f, rng);
            float[] ticks = { 0.03f, 0.11f, 0.17f, 0.215f };
            for (int i = 0; i < ticks.Length; i++)
                AddMetalHit(data, ticks[i], 0.10f + i * 0.02f, 700f + i * 60f, 70f, 0.6f, 0.5f);
            return FinalizeClip("winch_start", data, 0.66f, 0.03f);
        }

        /// <summary>拒绝/空爪提示：两下短促下行“嘟-嘟”，柔和三角泛音、音量偏轻，不刺耳也不遮挡主音效。</summary>
        private AudioClip BuildDenyClip()
        {
            var data = NewBuffer(0.22f);
            var rng = new System.Random(2212);
            AddSweep(data, 0f, 0.09f, 392f, 330f, 0.55f, 0.004f, 16f, 0.42f);
            AddSweep(data, 0.10f, 0.105f, 330f, 247f, 0.55f, 0.004f, 15f, 0.42f);
            AddNoise(data, 0f, 0.03f, 0.07f, 0.001f, 100f, 2600f, 2600f, 900f, rng);
            return FinalizeClip("deny", data, 0.56f, 0.02f);
        }

        /// <summary>电机循环：1.0s 无缝循环，64Hz 基频 + 逐级衰减谐波 + 96Hz 轻转子层，带整数 Hz 的微抖频/脉动。</summary>
        private AudioClip BuildMotorLoop()
        {
            // 所有频率与调制频率均为整数 Hz：循环点相位回到起点，音量包络也回到起点，因此无需淡入淡出也不会“咔哒”。
            int count = SampleRate;
            float[] data = new float[count];
            double sr = SampleRate;
            double phase = 0.0;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / sr;
                // 6Hz/3Hz 微抖频：积分在一个周期内为 0，1 秒内基频相位正好走完 64 个整周期
                double wow = 1.0 + 0.012 * Math.Sin(2.0 * Math.PI * 6.0 * t) + 0.007 * Math.Sin(2.0 * Math.PI * 3.0 * t);
                phase += 64.0 * wow / sr;
                double ang = 2.0 * Math.PI * phase;
                // 低频基波 + 逐级衰减的机械谐波，圆润低鸣、不往高频钻（避免耳鸣感）
                double hum = Math.Sin(ang)
                    + 0.20 * Math.Sin(2.0 * ang)
                    + 0.085 * Math.Sin(3.0 * ang)
                    + 0.035 * Math.Sin(4.0 * ang)
                    + 0.015 * Math.Sin(5.0 * ang);
                // 96Hz 轻转子/齿轮层，带 12Hz 的轻微机械脉动
                double rotor = Math.Sin(2.0 * Math.PI * 96.0 * t) * (1.0 + 0.22 * Math.Sin(2.0 * Math.PI * 12.0 * t));
                double am = 1.0 + 0.07 * Math.Sin(2.0 * Math.PI * 3.0 * t) + 0.035 * Math.Sin(2.0 * Math.PI * 7.0 * t);
                data[i] = (float)((hum + 0.085 * rotor) * am);
            }
            float max = 0f;
            for (int i = 0; i < count; i++)
            {
                float a = data[i] < 0f ? -data[i] : data[i];
                if (a > max) max = a;
            }
            float scale = max > 1e-5f ? 0.34f / max : 1f;
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(data[i] * scale, -0.95f, 0.95f);
            var clip = AudioClip.Create("motor", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =====================================================================
        // 合成基础件
        // =====================================================================

        private static float[] NewBuffer(float duration)
        {
            return new float[Mathf.Max(64, Mathf.RoundToInt(duration * SampleRate))];
        }

        /// <summary>钟琴/木琴单音：基频 + 轻微失谐副振荡器 + 受控 2/3 次泛音 + 少量非谐分音；高频自动收敛泛音，保证明亮但不刺耳。</summary>
        private static void AddBell(float[] data, float start, float freq, float amp, float decay, float bright = 0.7f, float inharmonic = 0.3f)
        {
            int i0 = Mathf.RoundToInt(start * SampleRate);
            if (i0 < 0) i0 = 0;
            if (i0 >= data.Length) return;
            float tame = freq > 1300f ? 0.62f : (freq > 900f ? 0.82f : 1f);
            double h2 = bright * 0.26 * tame;
            double h3 = bright * 0.085 * tame * tame;
            double hInh = inharmonic * 0.12 * tame;
            double fInh = freq * 2.76;
            bool useInh = fInh < 10000.0;
            double sr = SampleRate;
            double step = 2.0 * Math.PI / sr;
            double w0 = step * freq;
            double wDetune = w0 * 1.0035;
            double w2 = w0 * 2.0;
            double w3 = w0 * 3.0;
            double wInh = w0 * 2.76;
            double d0 = Math.Exp(-decay / sr);
            double d1 = Math.Exp(-decay * 1.9 / sr);
            double d2 = Math.Exp(-decay * 2.9 / sr);
            double d3 = Math.Exp(-decay * 3.8 / sr);
            double atk = 0.0, atkCoef = 1.0 - Math.Exp(-300.0 / sr);
            double e0 = 1.0, e1 = 1.0, e2 = 1.0, e3 = 1.0;
            double a = 0.0, b = 0.0, c = 0.0, d = 0.0, e = 0.0;
            for (int i = i0; i < data.Length; i++)
            {
                atk += (1.0 - atk) * atkCoef;
                double s = Math.Sin(a) + 0.40 * Math.Sin(b);
                s += h2 * e1 * Math.Sin(c) + h3 * e2 * Math.Sin(d);
                if (useInh) s += hInh * e3 * Math.Sin(e);
                data[i] += (float)(s * e0 * atk * amp);
                e0 *= d0; e1 *= d1; e2 *= d2; e3 *= d3;
                a += w0; b += wDetune; c += w2; d += w3; e += wInh;
                if (e0 < 0.00025) break; // 衰减到 -72dB 以下后提前收尾，省启动耗时
            }
        }

        /// <summary>音调/滑音层：加法合成（基频 + 2/3/4 次泛音），可带轻微抖频与音量脉动，用于电机、伺服、充能与提示音。</summary>
        private static void AddSweep(float[] data, float start, float dur, float f0, float f1, float amp, float attack, float decay, float bright, float vibratoHz = 0f, float vibratoDepth = 0f, float ampModHz = 0f, float ampModDepth = 0f)
        {
            int i0 = Mathf.Max(0, Mathf.RoundToInt(start * SampleRate));
            int n = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), data.Length - i0);
            if (n <= 0) return;
            double sr = SampleRate;
            double atk = 0.0, atkCoef = 1.0 - Math.Exp(-1.0 / (Math.Max(attack, 0.0005f) * sr));
            double envD = 1.0, envCoef = Math.Exp(-decay / sr);
            double curF = f0, fStep = f1 != f0 ? Math.Pow(f1 / f0, 1.0 / n) : 1.0;
            double h2 = bright * 0.30, h3 = bright * 0.12, h4 = bright * 0.045;
            double vibPhase = 0.0, vibStep = 2.0 * Math.PI * vibratoHz / sr;
            double ampPhase = 0.0, ampStep = 2.0 * Math.PI * ampModHz / sr;
            double phase = 0.0;
            int releaseCount = Mathf.Min(n, Mathf.RoundToInt(0.015f * SampleRate));
            for (int k = 0; k < n; k++)
            {
                double f = curF;
                if (vibratoDepth > 0f) f *= 1.0 + vibratoDepth * Math.Sin(vibPhase);
                phase += f / sr;
                curF *= fStep;
                atk += (1.0 - atk) * atkCoef;
                double env = atk * envD;
                int remain = n - k;
                if (remain < releaseCount) { double u = (double)remain / releaseCount; env *= u * u; }
                double ang = 2.0 * Math.PI * phase;
                double s = Math.Sin(ang) + h2 * Math.Sin(2.0 * ang) + h3 * Math.Sin(3.0 * ang) + h4 * Math.Sin(4.0 * ang);
                if (ampModDepth > 0f) s *= 1.0 + ampModDepth * Math.Sin(ampPhase);
                data[i0 + k] += (float)(s * env * amp);
                envD *= envCoef;
                if (vibratoDepth > 0f) vibPhase += vibStep;
                if (ampModDepth > 0f) ampPhase += ampStep;
            }
        }

        /// <summary>带通/低通扫频噪声层：一阶低通 + 一阶高通，用于气流、爆裂、纸面轻触与空气尾。</summary>
        private static void AddNoise(float[] data, float start, float dur, float amp, float attack, float decay, float lpStart, float lpEnd, float hp, System.Random rng)
        {
            int i0 = Mathf.Max(0, Mathf.RoundToInt(start * SampleRate));
            int n = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), data.Length - i0);
            if (n <= 0) return;
            double sr = SampleRate;
            double atk = 0.0, atkCoef = 1.0 - Math.Exp(-1.0 / (Math.Max(attack, 0.0004f) * sr));
            double envD = 1.0, envCoef = Math.Exp(-decay / sr);
            double lpA = 1.0 - Math.Exp(-2.0 * Math.PI * Mathf.Clamp(lpStart, 20f, 9000f) / sr);
            double lpB = 1.0 - Math.Exp(-2.0 * Math.PI * Mathf.Clamp(lpEnd, 20f, 9000f) / sr);
            double hpA = hp > 0f ? 1.0 - Math.Exp(-2.0 * Math.PI * Mathf.Clamp(hp, 20f, 9000f) / sr) : 0.0;
            double lp = 0.0, hpState = 0.0;
            int releaseCount = Mathf.Min(n, Mathf.RoundToInt(0.015f * SampleRate));
            for (int k = 0; k < n; k++)
            {
                double u = n > 1 ? (double)k / (n - 1) : 0.0;
                double white = rng.NextDouble() * 2.0 - 1.0;
                lp += (lpA + (lpB - lpA) * u) * (white - lp);
                double filtered = lp;
                if (hpA > 0.0) { hpState += hpA * (lp - hpState); filtered = lp - hpState; }
                atk += (1.0 - atk) * atkCoef;
                double env = atk * envD;
                int remain = n - k;
                if (remain < releaseCount) { double r = (double)remain / releaseCount; env *= r * r; }
                data[i0 + k] += (float)(filtered * env * amp);
                envD *= envCoef;
            }
        }

        /// <summary>低频冲击：正弦下滑（带一点二次谐波增暖），用于落位、爆裂与“咚”的体感。</summary>
        private static void AddThump(float[] data, float start, float f0, float f1, float dur, float amp, float attack = 0.002f, float decay = 12f)
        {
            int i0 = Mathf.Max(0, Mathf.RoundToInt(start * SampleRate));
            int n = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), data.Length - i0);
            if (n <= 0) return;
            double sr = SampleRate;
            double atk = 0.0, atkCoef = 1.0 - Math.Exp(-1.0 / (Math.Max(attack, 0.0005f) * sr));
            double envD = 1.0, envCoef = Math.Exp(-decay / sr);
            double curF = f0, fStep = f1 != f0 ? Math.Pow(f1 / f0, 1.0 / n) : 1.0;
            double phase = 0.0;
            int releaseCount = Mathf.Min(n, Mathf.RoundToInt(0.02f * SampleRate));
            for (int k = 0; k < n; k++)
            {
                phase += curF / sr;
                curF *= fStep;
                atk += (1.0 - atk) * atkCoef;
                double env = atk * envD;
                int remain = n - k;
                if (remain < releaseCount) { double r = (double)remain / releaseCount; env *= r * r; }
                double ang = 2.0 * Math.PI * phase;
                double s = Math.Sin(ang) + 0.18 * Math.Sin(2.0 * ang);
                data[i0 + k] += (float)(s * env * amp);
                envD *= envCoef;
            }
        }

        /// <summary>金属件轻击：略非谐分音比 1 / 1.59 / 2.31 / 3.05，高次分音衰减更快，听感是锁扣/落位而不是蜂鸣。</summary>
        private static void AddMetalHit(float[] data, float start, float amp, float baseFreq, float decay, float inharmonic = 1f, float bright = 0.7f)
        {
            int i0 = Mathf.Max(0, Mathf.RoundToInt(start * SampleRate));
            if (i0 >= data.Length) return;
            double sr = SampleRate;
            double step = 2.0 * Math.PI / sr;
            double[] ratio = { 1.0, 1.59, 2.31, 3.05 };
            double[] weight = { 1.0, 0.55 * inharmonic, 0.30 * inharmonic * bright, 0.14 * inharmonic * bright };
            double[] phase = new double[ratio.Length];
            double[] phaseStep = new double[ratio.Length];
            double[] env = new double[ratio.Length];
            double[] envStep = new double[ratio.Length];
            for (int p = 0; p < ratio.Length; p++)
            {
                phaseStep[p] = step * baseFreq * ratio[p];
                env[p] = 1.0;
                envStep[p] = Math.Exp(-decay * (1.0 + p * 0.55) / sr);
            }
            double atk = 0.0, atkCoef = 1.0 - Math.Exp(-1.0 / (0.0012 * sr));
            for (int i = i0; i < data.Length; i++)
            {
                atk += (1.0 - atk) * atkCoef;
                double s = 0.0;
                for (int p = 0; p < ratio.Length; p++)
                {
                    if (baseFreq * ratio[p] < 8000.0) s += weight[p] * env[p] * Math.Sin(phase[p]);
                    phase[p] += phaseStep[p];
                    env[p] *= envStep[p];
                }
                data[i] += (float)(s * atk * amp);
                if (env[0] < 0.0003) break;
            }
        }

        /// <summary>随机小铃闪粉：在 [start, start+span] 内撒 count 粒 2k-3.6kHz 短促小铃，由固定种子 rng 决定位置/音高。</summary>
        private static void AddSparkle(float[] data, float start, float span, int count, float amp, System.Random rng)
        {
            for (int k = 0; k < count; k++)
            {
                float at = start + (float)rng.NextDouble() * span;
                float freq = 2000f + (float)rng.NextDouble() * 1600f;
                float a = amp * (0.55f + 0.45f * (float)rng.NextDouble());
                AddBell(data, at, freq, a, 24f + (float)rng.NextDouble() * 16f, 0.45f, 0.40f);
            }
        }

        /// <summary>收尾：去直流、统一峰值归一化（保证 -1..1 内且不削波）、首尾淡入淡出到严格的 0，再生成 44.1kHz 单声道 clip。</summary>
        private AudioClip FinalizeClip(string name, float[] data, float peak, float fadeOut = 0.018f, float fadeIn = 0.0015f)
        {
            int count = data.Length;
            double sum = 0.0;
            for (int i = 0; i < count; i++) sum += data[i];
            float mean = (float)(sum / count);
            float max = 0f;
            for (int i = 0; i < count; i++)
            {
                float v = data[i] - mean;
                data[i] = v;
                float a = v < 0f ? -v : v;
                if (a > max) max = a;
            }
            int inCount = Mathf.Min(count, Mathf.Max(1, Mathf.RoundToInt(fadeIn * SampleRate)));
            int outCount = Mathf.Min(count / 2, Mathf.Max(1, Mathf.RoundToInt(fadeOut * SampleRate)));
            float scale = max > 1e-5f ? peak / max : 1f;
            for (int i = 0; i < count; i++)
            {
                float v = data[i] * scale;
                if (i < inCount) { float u = (float)i / inCount; v *= u * u; }
                int fromEnd = count - 1 - i;
                if (fromEnd < outCount) { float u = (float)fromEnd / outCount; v *= u * u; }
                data[i] = Mathf.Clamp(v, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
