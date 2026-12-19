using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.Audio
{
    /// <summary>BGM 场景情绪：标题 / 自由区 / 抓取 / 开卡（同一套合成器生成的不同循环）。</summary>
    public enum BgmMood
    {
        Off = 0,
        Title = 1,
        Roam = 2,
        Claw = 3,
        Gacha = 4
    }

    /// <summary>
    /// 零外部采样的运行时程序化音效引擎（第二版：开卡爽感增强）。
    /// 全部音色在 Awake 中按 44.1kHz 一次性合成并缓存：以圆润的钟琴/木琴泛音、纸卡/金属件、低频冲击为骨架，
    /// 再经“轻微立体声 + 短混响 + 轻压缩/软限幅”的母带阶段，输出立体声 44.1kHz clip（峰值全部 ≤0.9，绝不削波）。
    /// 运行时另有主总线 DSP（OnAudioFilterRead，对引擎物体上全部声部的混合结果做链接立体声轻压缩 + 软膝限幅），
    /// 并在 AudioListener 物体上自动挂一个无状态软膝限幅器（AudioMasterLimiter）对最终主混音兜底，叠音再多也不削波。
    /// 噪声/闪粉只用固定种子的 System.Random，绝不触碰 UnityEngine.Random（避免污染抽卡随机序列）。
    /// 旧公开方法与旧 clip 键全部保留；新增 hover / coin / flip_soft / rare_5..6 / stage_rise / start / count_tick /
    /// button_back / coin_tick 及最简版程序化 BGM。
    /// </summary>
    public class ProceduralAudioEngine : MonoBehaviour
    {
        public static ProceduralAudioEngine Instance { get; private set; }

        private const int SampleRate = 44100;
        private const int SfxVoiceCount = 14;

        // 主总线（运行时 OnAudioFilterRead）：轻压缩阈值/比率 + 软膝限幅天花板，叠加声部再多也不会削波。
        private const float MasterThreshold = 0.60f;
        private const float MasterRatio = 2.4f;
        private const float MasterKnee = 0.70f;
        private const float MasterCeiling = 0.92f;
        // 单个 clip 母带阶段的软膝（归一化目标峰值 ≤0.90，软膝 0.78→0.94 仅兜底）。
        private const float ClipKnee = 0.78f;
        private const float ClipCeiling = 0.94f;
        // 短混响（Schroeder：4 路梳状 + 2 级全通；反馈 0.62、阻尼 0.28 → RT60 约 0.45s 的糖果小屋短空间）。
        private const float RoomFeedback = 0.62f;
        private const float RoomDamp = 0.28f;
        private static readonly int[] CombL = { 1117, 1277, 1429, 1597 };
        private static readonly int[] CombR = { 1139, 1291, 1453, 1613 };
        private static readonly int[] AllpassL = { 225, 556 };
        private static readonly int[] AllpassR = { 241, 579 };

        private static readonly string[] BurstKeys = { "burst_3", "burst_4", "burst_5", "burst_6" };
        private static readonly string[] FlipKeys = { "flip_3", "flip_4", "flip_5", "flip_6" };
        private static readonly string[] FlipSoftKeys = { "flip_soft_3", "flip_soft_4", "flip_soft_5", "flip_soft_6" };

        // 固定 14 个一次性声部：每个声部独立持有音高，互不串音，并给出真正的并发声部上限。
        private readonly AudioSource[] _sfxVoices = new AudioSource[SfxVoiceCount];
        private readonly float[] _voiceEnds = new float[SfxVoiceCount];
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();
        private AudioSource _loopSource;
        private AudioSource _bgmSource;
        private System.Random _variationRng;

        // 连续翻牌时的“上行链”：短时间内的第 2、3… 张牌音高逐级微升，像一串上行小铃；间隔 >0.55s 自动重置。
        private int _flipChain;
        private float _flipChainTime = -10f;
        private int _flipSoftChain;
        private float _flipSoftChainTime = -10f;

        /// <summary>音效主音量 0–100；默认 80，可通过 ESC/设置菜单滑条调整并保存在本地。</summary>
        public const int DefaultMasterVolume = 80;
        public const string MasterVolumePrefKey = "CatchDoll_SfxVolume";
        private int _masterVolume = DefaultMasterVolume;
        private int _volumeBeforeMute = DefaultMasterVolume;

        public int MasterVolume => _masterVolume;
        public bool IsMuted => _masterVolume <= 0;

        // BGM 状态：目标情绪、正在播放的循环键、淡入淡出与自动压低（ducking）。
        private BgmMood _bgmMood = BgmMood.Off;
        private string _bgmLoadedKey = string.Empty;
        private float _bgmFade;
        private float _bgmDuck = 1f;
        private float _bgmDuckUntil;
        private float _bgmDuckLevel = 0.45f;
        public BgmMood CurrentBgmMood => _bgmMood;

        // 主总线 DSP 状态：仅音频线程读写（_masterFilterActive / _outputSampleRate 在 Awake 写好后只读）。
        private int _outputSampleRate = 48000;
        private float _masterEnv;
        private float _masterGain = 1f;
        private volatile bool _masterFilterActive = true;
        // 最终保险：在 AudioListener 所在物体上挂一个无状态软膝限幅器（AudioMasterLimiter），对最终主混音再兜底一次。
        private bool _masterLimiterAttached;
        private float _limiterRetryTimer;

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
            _outputSampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;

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

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = 0f;

            PrewarmClips();
            EnsureMasterLimiter();
        }

        /// <summary>在场景的 AudioListener 物体上挂 AudioMasterLimiter（若尚未挂载），作为最终主混音的软膝限幅保险。</summary>
        private void EnsureMasterLimiter()
        {
            var listeners = FindObjectsOfType<AudioListener>();
            for (int i = 0; i < listeners.Length; i++)
            {
                var listener = listeners[i];
                if (listener == null) continue;
                if (listener.gameObject.GetComponent<AudioMasterLimiter>() == null)
                    listener.gameObject.AddComponent<AudioMasterLimiter>();
                _masterLimiterAttached = true;
            }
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
                if (_bgmSource != null) _bgmSource.volume = 0f;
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

        /// <summary>设置 BGM 情绪（Off / Title / Roam / Claw / Gacha）。切换自动淡出旧曲再淡入新曲；受 MasterVolume 控制。</summary>
        public void SetBgmMood(BgmMood mood)
        {
            if (_bgmMood == mood) return;
            _bgmMood = mood;
        }

        private static string BgmKeyFor(BgmMood mood)
        {
            switch (mood)
            {
                case BgmMood.Title:
                case BgmMood.Roam:
                case BgmMood.Claw:
                    return "bgm_cozy";
                case BgmMood.Gacha:
                    return "bgm_gacha";
                default:
                    return null;
            }
        }

        private static float BgmBaseVolume(BgmMood mood)
        {
            switch (mood)
            {
                case BgmMood.Title: return 0.40f;
                case BgmMood.Roam: return 0.36f;
                case BgmMood.Claw: return 0.34f;
                case BgmMood.Gacha: return 0.38f;
                default: return 0f;
            }
        }

        private void Update()
        {
            // 若 AudioListener 比引擎晚创建，则每秒重试挂载最终限幅器，挂上后不再查询。
            if (!_masterLimiterAttached)
            {
                _limiterRetryTimer -= Time.unscaledDeltaTime;
                if (_limiterRetryTimer <= 0f) { _limiterRetryTimer = 1f; EnsureMasterLimiter(); }
            }
            UpdateBgm(Time.unscaledDeltaTime);
        }

        /// <summary>BGM 淡入淡出、情绪切换（先淡出再换曲）、关键音效期间自动压低；全部使用 unscaledDeltaTime，暂停/慢镜不影响。</summary>
        private void UpdateBgm(float dt)
        {
            if (_bgmSource == null) return;
            if (dt < 0f) dt = 0f;
            string wantKey = BgmKeyFor(_bgmMood);
            bool wantAudible = _bgmMood != BgmMood.Off && !string.IsNullOrEmpty(wantKey);

            if (!wantAudible)
            {
                _bgmFade = Mathf.MoveTowards(_bgmFade, 0f, dt / 0.30f);
                if (_bgmFade <= 0.0005f && _bgmSource.isPlaying)
                {
                    _bgmSource.Stop();
                    _bgmLoadedKey = string.Empty;
                }
            }
            else if (_bgmLoadedKey != wantKey)
            {
                if (_bgmSource.isPlaying && _bgmFade > 0.001f)
                {
                    _bgmFade = Mathf.MoveTowards(_bgmFade, 0f, dt / 0.28f); // 先淡出旧曲
                }
                else if (_clipCache.TryGetValue(wantKey, out var bgmClip) && bgmClip != null)
                {
                    _bgmSource.Stop();
                    _bgmSource.clip = bgmClip;
                    _bgmSource.loop = true;
                    _bgmSource.volume = 0f;
                    _bgmSource.time = 0f;
                    _bgmSource.Play();
                    _bgmLoadedKey = wantKey;
                    _bgmFade = 0f;
                }
            }
            else
            {
                _bgmFade = Mathf.MoveTowards(_bgmFade, 1f, dt / 0.55f);
            }

            float duckTarget = Time.unscaledTime < _bgmDuckUntil ? _bgmDuckLevel : 1f;
            _bgmDuck = Mathf.MoveTowards(_bgmDuck, duckTarget, dt * 2.4f);
            float baseVol = BgmBaseVolume(_bgmMood);
            float targetVol = _masterVolume <= 0 ? 0f : _bgmFade * _bgmDuck * baseVol;
            _bgmSource.volume = Mathf.Clamp01(targetVol);
        }

        /// <summary>关键音效（stinger / burst / victory / crit / start）期间自动压低 BGM，避免盖住主反馈。</summary>
        private void DuckBgmFor(string key)
        {
            if (key == "rare_6") { _bgmDuckLevel = 0.22f; _bgmDuckUntil = Mathf.Max(_bgmDuckUntil, Time.unscaledTime + 1.7f); }
            else if (key == "rare_5") { _bgmDuckLevel = 0.28f; _bgmDuckUntil = Mathf.Max(_bgmDuckUntil, Time.unscaledTime + 1.1f); }
            else if (key == "victory") { _bgmDuckLevel = 0.25f; _bgmDuckUntil = Mathf.Max(_bgmDuckUntil, Time.unscaledTime + 1.6f); }
            else if (key.StartsWith("burst_", StringComparison.Ordinal)) { _bgmDuckLevel = 0.45f; _bgmDuckUntil = Mathf.Max(_bgmDuckUntil, Time.unscaledTime + 0.7f); }
            else if (key == "crit" || key == "upgrade" || key == "start" || key == "stage_rise") { _bgmDuckLevel = 0.62f; _bgmDuckUntil = Mathf.Max(_bgmDuckUntil, Time.unscaledTime + 0.5f); }
        }

        /// <summary>
        /// 主总线 DSP（音频线程）：对本引擎全部声部（音效 + 电机 + BGM）的混合结果做链接立体声轻压缩与软膝限幅。
        /// 只做浮点运算，不调用 Unity API、不分配内存；首个瞬态由软膝兜底，持续大音量由轻压缩收紧，最终绝对值恒 &lt; 0.92。
        /// </summary>
        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (data == null || channels <= 0 || !_masterFilterActive) return;
            int frames = data.Length / channels;
            if (frames <= 0) return;
            float sr = _outputSampleRate > 0 ? _outputSampleRate : 48000f;
            float attack = 1f - (float)Math.Exp(-1.0 / (0.004 * sr));
            float release = 1f - (float)Math.Exp(-1.0 / (0.180 * sr));
            float env = _masterEnv;
            float gain = _masterGain;
            for (int f = 0; f < frames; f++)
            {
                int b = f * channels;
                float l = data[b];
                float r = channels > 1 ? data[b + 1] : l;
                float al = l < 0f ? -l : l;
                float ar = r < 0f ? -r : r;
                float peak = al > ar ? al : ar;
                env += (peak - env) * (peak > env ? attack : release);
                float desired = env > MasterThreshold ? (MasterThreshold + (env - MasterThreshold) / MasterRatio) / env : 1f;
                gain += (desired - gain) * (desired < gain ? attack : release);
                data[b] = SoftKnee(data[b] * gain, MasterKnee, MasterCeiling);
                if (channels > 1) data[b + 1] = SoftKnee(data[b + 1] * gain, MasterKnee, MasterCeiling);
            }
            _masterEnv = env;
            _masterGain = gain;
        }

        private void PrewarmClips()
        {
            _clipCache["click"] = BuildClickClip();
            _clipCache["hover"] = BuildHoverClip();
            _clipCache["button_back"] = BuildButtonBackClip();
            _clipCache["coin"] = BuildCoinClip();
            _clipCache["coin_tick"] = BuildCoinTickClip();
            _clipCache["count_tick"] = BuildCountTickClip();
            _clipCache["drop"] = BuildDropClip();
            _clipCache["grab"] = BuildGrabClip();
            _clipCache["collect"] = BuildCollectClip();
            _clipCache["upgrade"] = BuildUpgradeClip();
            _clipCache["crit"] = BuildCritClip();
            _clipCache["victory"] = BuildVictoryClip();
            _clipCache["charge"] = BuildChargeClip();
            _clipCache["stage_rise"] = BuildStageRiseClip();
            _clipCache["start"] = BuildStartClip();
            for (int rarity = 3; rarity <= 6; rarity++)
            {
                _clipCache[BurstKeys[rarity - 3]] = BuildBurstClip(rarity);
                _clipCache[FlipKeys[rarity - 3]] = BuildFlipClip(rarity);
                _clipCache[FlipSoftKeys[rarity - 3]] = BuildFlipSoftClip(rarity);
            }
            _clipCache["release"] = BuildReleaseClip();
            _clipCache["latch"] = BuildLatchClip();
            _clipCache["winch_start"] = BuildWinchStartClip();
            _clipCache["deny"] = BuildDenyClip();
            _clipCache["rare_5"] = BuildRareStingerClip(5);
            _clipCache["rare_6"] = BuildRareStingerClip(6);
            _clipCache["bgm_cozy"] = BuildBgmLoop(false);
            _clipCache["bgm_gacha"] = BuildBgmLoop(true);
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

        // =====================================================================
        // 公开播放入口（旧签名/语义保持不变；内部音量、音高抖动与节流按新版混音调整）
        // =====================================================================

        public void PlayClick() => PlayClip("click", 0.76f, Jitter(0.97f, 1.04f));
        public void PlayHover() => PlayClip("hover", 0.34f, Jitter(0.98f, 1.04f));
        public void PlayButtonBack() => PlayClip("button_back", 0.58f, Jitter(0.97f, 1.03f));
        public void PlayCoin() => PlayClip("coin", 0.62f, Jitter(0.98f, 1.04f));
        public void PlayCoinTick() => PlayClip("coin_tick", 0.55f, Jitter(0.96f, 1.06f));
        public void PlayCountTick() => PlayClip("count_tick", 0.50f, Jitter(0.94f, 1.06f));
        public void PlayDrop() => PlayClip("drop", 0.84f, 1f);
        public void PlayGrab() => PlayClip("grab", 0.86f, 1f);
        public void PlayCollect() => PlayClip("collect", 0.86f, Jitter(0.98f, 1.05f));
        public void PlayUpgrade() => PlayClip("upgrade", 0.88f, 1f);
        public void PlayCrit() => PlayClip("crit", 0.92f, 1f);
        public void PlayVictory() => PlayClip("victory", 0.94f, 1f);
        public void PlayCharge(float progress) => PlayClip("charge", 0.74f, Mathf.Lerp(0.85f, 1.65f, Mathf.Clamp01(progress)));
        public void PlayStageRise() => PlayClip("stage_rise", 0.78f, 1f);
        public void PlayStart() => PlayClip("start", 0.82f, 1f);
        public void PlayBurst(int rarity) => PlayClip(BurstKeys[Mathf.Clamp(rarity, 3, 6) - 3], 0.93f, 1f);

        /// <summary>完整翻牌：0.29/0.37/0.47/0.59s，4 档音高/材质；连续调用自动逐张微升调并做音高抖动。</summary>
        public void PlayFlip(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float now = Time.unscaledTime;
            _flipChain = now - _flipChainTime > 0.55f ? 0 : Mathf.Min(_flipChain + 1, 5);
            _flipChainTime = now;
            float pitch = Jitter(0.975f, 1.025f) * (1f + 0.02f * _flipChain);
            PlayClip(FlipKeys[r], 0.88f, pitch);
        }

        /// <summary>
        /// 轻量翻牌（十连/全开每张连续调用）：0.155/0.185/0.225/0.27s，纸卡“唰”+短促摊牌音；限流 0.045s、连续调用自动微升调。
        /// 返回 true 表示本次确实已触发播放；被限流/静音/未缓存时返回 false（UI 反射桥可据此回退完整 PlayFlip）。
        /// </summary>
        public bool PlayFlipSoft(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float now = Time.unscaledTime;
            _flipSoftChain = now - _flipSoftChainTime > 0.55f ? 0 : Mathf.Min(_flipSoftChain + 1, 5);
            _flipSoftChainTime = now;
            float pitch = Jitter(0.97f, 1.03f) * (1f + 0.022f * _flipSoftChain);
            return PlayClip(FlipSoftKeys[r], 0.84f, pitch);
        }

        /// <summary>5★/6★ 专属 stinger：rarity ≤5 用 5★（约 1.15s），≥6 用 6★（约 1.8s）；限流 0.15s，并自动压低 BGM。</summary>
        public void PlayRareStinger(int rarity) => PlayClip(rarity >= 6 ? "rare_6" : "rare_5", 0.97f, 1f);

        public void PlayRelease() => PlayClip("release", 0.84f, Jitter(0.97f, 1.03f));
        public void PlayLatch() => PlayClip("latch", 0.86f, Jitter(0.97f, 1.03f));
        public void PlayWinchStart() => PlayClip("winch_start", 0.84f, 1f);
        public void PlayDeny() => PlayClip("deny", 0.78f, 1f);

        /// <summary>仅用于表面音高的微小抖动（独立固定种子，与玩法随机序列完全隔离）。</summary>
        private float Jitter(float min, float max)
        {
            return Mathf.Lerp(min, max, (float)_variationRng.NextDouble());
        }

        private static float MinIntervalFor(string key)
        {
            if (key == "click") return 0.03f;
            if (key == "hover") return 0.05f;
            if (key == "button_back") return 0.04f;
            if (key == "collect") return 0.08f;
            if (key == "coin") return 0.05f;
            if (key == "coin_tick") return 0.03f;
            if (key == "count_tick") return 0.018f;
            if (key.StartsWith("flip_soft_", StringComparison.Ordinal)) return 0.045f;
            if (key.StartsWith("flip_", StringComparison.Ordinal)) return 0.04f;
            if (key == "rare_5" || key == "rare_6") return 0.15f;
            if (key == "stage_rise" || key == "start") return 0.20f;
            if (key == "deny") return 0.08f;
            return 0.045f;
        }

        /// <summary>触发一个已缓存 clip；返回 true 表示确实已开始播放（未静音、未命中限流、找到声部）。</summary>
        private bool PlayClip(string key, float volume, float pitch)
        {
            if (_masterVolume <= 0) return false;
            if (!_clipCache.TryGetValue(key, out var clip) || clip == null) return false;

            float now = Time.unscaledTime;
            // 每个音色有最短触发间隔，避免同一帧或连点叠成噪音墙；入仓琶音较长，限制为 0.08s 一次。
            float minInterval = MinIntervalFor(key);
            if (_lastPlayed.TryGetValue(key, out float last) && now - last < minInterval) return false;

            // 选空闲声部；全忙时抢占最早结束的那个，保证并发不超过 SfxVoiceCount（主总线限幅兜底）。
            int voiceIndex = 0;
            float soonestEnd = float.MaxValue;
            for (int i = 0; i < _sfxVoices.Length; i++)
            {
                if (_voiceEnds[i] <= now) { voiceIndex = i; break; }
                if (_voiceEnds[i] < soonestEnd) { soonestEnd = _voiceEnds[i]; voiceIndex = i; }
            }

            var voice = _sfxVoices[voiceIndex];
            if (voice == null) return false;
            float safePitch = Mathf.Clamp(pitch, 0.5f, 2f);
            voice.Stop();
            voice.clip = clip;
            voice.pitch = safePitch;
            voice.volume = Mathf.Clamp01(volume);
            voice.Play();
            _voiceEnds[voiceIndex] = now + clip.length / safePitch;
            _lastPlayed[key] = now;
            DuckBgmFor(key);
            return true;
        }

        // =====================================================================
        // 音色构建：全部使用确定性算法，在 Awake 内一次性完成
        // 每个 Build 先写干声（单声道 float[]），再由 FinalizeClip 做立体声/短混响/轻压缩/归一化/软限幅。
        // =====================================================================

        /// <summary>轻快 UI 点击：极短下行的软“pop”+ 一点高亮小铃与纸面轻触。</summary>
        private AudioClip BuildClickClip()
        {
            var data = NewBuffer(0.085f);
            var rng = new System.Random(1101);
            AddSweep(data, 0f, 0.08f, 1040f, 700f, 0.62f, 0.0015f, 42f, 0.55f);
            AddNoise(data, 0f, 0.03f, 0.20f, 0.0005f, 120f, 4200f, 4200f, 1300f, rng);
            AddBell(data, 0.004f, 1568f, 0.09f, 55f, 0.40f, 0.20f);
            return FinalizeClip("click", data, 0.56f, 0.014f, 0.0015f, 0.03f, 0.12f, 0.025f);
        }

        /// <summary>悬停轻点：很轻的短促“嗒”，输出峰值约 0.12（0.062s），不打扰。</summary>
        private AudioClip BuildHoverClip()
        {
            var data = NewBuffer(0.05f);
            var rng = new System.Random(1102);
            AddSweep(data, 0f, 0.045f, 1650f, 1980f, 0.55f, 0.0012f, 85f, 0.30f);
            AddNoise(data, 0f, 0.016f, 0.22f, 0.0005f, 190f, 4600f, 4600f, 1900f, rng);
            AddBell(data, 0.002f, 2349.32f, 0.16f, 75f, 0.30f, 0.20f);
            return FinalizeClip("hover", data, 0.34f, 0.010f, 0.001f, 0f, 0.08f, 0.012f);
        }

        /// <summary>返回/关闭/取消：柔和的两音下行轻音。</summary>
        private AudioClip BuildButtonBackClip()
        {
            var data = NewBuffer(0.10f);
            var rng = new System.Random(1103);
            AddSweep(data, 0f, 0.092f, 640f, 420f, 0.52f, 0.003f, 26f, 0.42f);
            AddNoise(data, 0f, 0.03f, 0.12f, 0.001f, 90f, 2600f, 1800f, 700f, rng);
            AddBell(data, 0.006f, 1046.5f, 0.10f, 40f, 0.30f, 0.20f);
            return FinalizeClip("button_back", data, 0.44f, 0.02f, 0.0015f, 0.05f, 0.20f, 0.035f);
        }

        /// <summary>单枚金币轻点：高频金属“叮”+ 微小纸石底噪，0.07s。</summary>
        private AudioClip BuildCoinTickClip()
        {
            var data = NewBuffer(0.05f);
            var rng = new System.Random(1104);
            AddNoise(data, 0f, 0.012f, 0.20f, 0.0004f, 200f, 6200f, 5600f, 2200f, rng);
            AddBell(data, 0f, 2637.02f, 0.55f, 62f, 0.80f, 0.90f);
            AddBell(data, 0.002f, 3520f, 0.20f, 80f, 0.70f, 0.80f);
            AddThump(data, 0f, 320f, 240f, 0.03f, 0.15f, 0.001f, 90f);
            return FinalizeClip("coin_tick", data, 0.46f, 0.012f, 0.001f, 0.04f, 0.22f, 0.02f);
        }

        /// <summary>数字滚动每档轻点：短促木/数字“嗒”（约 0.042s），很轻。</summary>
        private AudioClip BuildCountTickClip()
        {
            var data = NewBuffer(0.03f);
            var rng = new System.Random(1105);
            AddSweep(data, 0f, 0.03f, 900f, 680f, 0.55f, 0.001f, 95f, 0.35f);
            AddNoise(data, 0f, 0.012f, 0.16f, 0.0005f, 180f, 2600f, 2000f, 700f, rng);
            AddThump(data, 0f, 190f, 140f, 0.025f, 0.22f, 0.001f, 110f);
            return FinalizeClip("count_tick", data, 0.36f, 0.008f, 0.001f, 0f, 0.08f, 0.012f);
        }

        /// <summary>金币入袋：E6-B6 → G6-D7-G7 两连“叮”+ 软“噗”入袋 + 两枚余币 + 闪粉。</summary>
        private AudioClip BuildCoinClip()
        {
            var data = NewBuffer(0.26f);
            var rng = new System.Random(1106);
            // 第一枚金币
            AddBell(data, 0f, 1318.51f, 0.42f, 16f, 0.95f, 0.80f);
            AddBell(data, 0.004f, 1975.53f, 0.34f, 18f, 0.90f, 0.80f);
            AddNoise(data, 0f, 0.02f, 0.16f, 0.0005f, 150f, 6000f, 5600f, 2400f, rng);
            // 第二枚更高更亮
            AddBell(data, 0.062f, 1567.98f, 0.40f, 13f, 1.0f, 0.85f);
            AddBell(data, 0.065f, 2349.32f, 0.30f, 15f, 0.95f, 0.80f);
            AddBell(data, 0.068f, 3135.96f, 0.14f, 20f, 0.80f, 0.70f);
            AddNoise(data, 0.062f, 0.02f, 0.14f, 0.0005f, 150f, 6200f, 5800f, 2600f, rng);
            // 入袋：软“噗”与布料摩擦
            AddThump(data, 0.075f, 190f, 88f, 0.11f, 0.32f, 0.003f, 30f);
            AddNoise(data, 0.072f, 0.09f, 0.12f, 0.004f, 38f, 1400f, 600f, 180f, rng);
            AddSparkle(data, 0.085f, 0.10f, 2, 0.07f, rng);
            return FinalizeClip("coin", data, 0.60f, 0.03f, 0.0015f, 0.14f, 0.36f, 0.07f);
        }

        /// <summary>下爪：卷扬下降电机 + 棘轮轻响 + 缆绳气流 + 0.30s 机械落位（低频 + 金属咬合 + 回弹）。</summary>
        private AudioClip BuildDropClip()
        {
            var data = NewBuffer(0.45f);
            var rng = new System.Random(1202);
            // 卷扬下降
            AddSweep(data, 0f, 0.40f, 250f, 96f, 0.46f, 0.012f, 4.2f, 0.42f, 8f, 0.010f, 9f, 0.12f);
            AddSweep(data, 0.015f, 0.34f, 500f, 192f, 0.12f, 0.02f, 5.5f, 0.50f, 15f, 0.006f);
            AddNoise(data, 0f, 0.38f, 0.12f, 0.025f, 5.0f, 1700f, 520f, 160f, rng);
            // 棘轮/齿轮轻响
            float[] ticks = { 0.055f, 0.125f, 0.19f, 0.245f };
            for (int i = 0; i < ticks.Length; i++)
                AddMetalHit(data, ticks[i], 0.06f + i * 0.01f, 620f + i * 40f, 80f, 0.5f, 0.45f);
            // 落位
            AddThump(data, 0.30f, 150f, 58f, 0.18f, 0.74f, 0.002f, 20f);
            AddMetalHit(data, 0.30f, 0.36f, 420f, 34f, 1f, 0.6f);
            AddNoise(data, 0.30f, 0.035f, 0.28f, 0.0005f, 115f, 3200f, 3000f, 900f, rng);
            AddThump(data, 0.355f, 112f, 60f, 0.11f, 0.20f, 0.002f, 26f);
            AddMetalHit(data, 0.355f, 0.14f, 610f, 46f, 1f, 0.6f);
            AddBell(data, 0.318f, 330f, 0.08f, 25f, 0.30f, 0.20f);
            return FinalizeClip("drop", data, 0.74f, 0.035f, 0.0015f, 0.14f, 0.32f, 0.11f);
        }

        /// <summary>夹紧：上扬伺服滑音 + 两段金属锁扣咬合（0.185s / 0.26s）+ 弹簧余响。</summary>
        private AudioClip BuildGrabClip()
        {
            var data = NewBuffer(0.42f);
            var rng = new System.Random(1303);
            // 伺服滑音
            AddSweep(data, 0f, 0.28f, 235f, 545f, 0.48f, 0.018f, 3.0f, 0.55f, 27f, 0.016f, 27f, 0.16f);
            AddSweep(data, 0.01f, 0.24f, 352f, 810f, 0.10f, 0.02f, 4.0f, 0.45f, 19f, 0.010f);
            AddNoise(data, 0f, 0.26f, 0.09f, 0.025f, 5.5f, 1100f, 2200f, 260f, rng);
            // 第一段咬合
            AddThump(data, 0.185f, 200f, 92f, 0.10f, 0.32f, 0.002f, 30f);
            AddMetalHit(data, 0.185f, 0.42f, 640f, 36f, 1f, 0.7f);
            AddNoise(data, 0.185f, 0.025f, 0.22f, 0.0005f, 130f, 3600f, 3400f, 1000f, rng);
            // 第二段咬合
            AddThump(data, 0.26f, 165f, 78f, 0.09f, 0.26f, 0.002f, 32f);
            AddMetalHit(data, 0.26f, 0.34f, 760f, 42f, 1f, 0.7f);
            AddNoise(data, 0.26f, 0.022f, 0.18f, 0.0005f, 140f, 3800f, 3600f, 1100f, rng);
            AddBell(data, 0.27f, 940f, 0.10f, 15f, 0.35f, 0.30f);
            return FinalizeClip("grab", data, 0.78f, 0.035f, 0.0015f, 0.14f, 0.32f, 0.12f);
        }

        /// <summary>入仓：B5-E6-G6-C7 金币钟琴琶音 + 起音“叮”+ 入袋软“噗”/余币/小铃闪粉。</summary>
        private AudioClip BuildCollectClip()
        {
            var data = NewBuffer(0.66f);
            var rng = new System.Random(1404);
            float[] notes = { 987.77f, 1318.51f, 1567.98f, 2093.00f };
            for (int n = 0; n < notes.Length; n++)
            {
                bool last = n == notes.Length - 1;
                AddBell(data, 0.052f * n, notes[n], last ? 0.46f : 0.42f, last ? 10.0f : 11.5f, 0.95f, 0.80f);
            }
            AddNoise(data, 0f, 0.02f, 0.20f, 0.0005f, 140f, 6000f, 5600f, 2200f, rng);
            AddBell(data, 0f, 659.25f, 0.20f, 8.0f, 0.40f, 0.20f);
            AddNoise(data, 0.052f, 0.018f, 0.14f, 0.0005f, 150f, 6200f, 5800f, 2600f, rng);
            AddBell(data, 0.052f, 2637.02f, 0.16f, 30f, 0.70f, 0.60f);
            // 金币入袋：软“噗”+布料 + 两枚余币
            AddThump(data, 0.17f, 200f, 86f, 0.14f, 0.36f, 0.004f, 26f);
            AddNoise(data, 0.17f, 0.14f, 0.14f, 0.006f, 28f, 1500f, 550f, 160f, rng);
            AddBell(data, 0.20f, 1975.53f, 0.14f, 22f, 0.80f, 0.80f);
            AddBell(data, 0.25f, 2637.02f, 0.10f, 26f, 0.80f, 0.80f);
            AddSparkle(data, 0.08f, 0.34f, 5, 0.09f, rng);
            return FinalizeClip("collect", data, 0.80f, 0.035f, 0.0015f, 0.16f, 0.42f, 0.14f);
        }

        /// <summary>强化/升级：C5-E5-G5-B5-D6-G6 上行大七琶音 + 半频暖垫 + 高八度轻铃。</summary>
        private AudioClip BuildUpgradeClip()
        {
            var data = NewBuffer(0.86f);
            var rng = new System.Random(1505);
            float[] notes = { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f, 1567.98f };
            float[] starts = { 0f, 0.065f, 0.13f, 0.195f, 0.26f, 0.345f };
            for (int n = 0; n < notes.Length; n++)
            {
                bool last = n == notes.Length - 1;
                AddBell(data, starts[n], notes[n], last ? 0.58f : 0.44f, last ? 6.2f : 10.5f, 0.62f, 0.28f);
                AddSweep(data, starts[n], last ? 0.50f : 0.22f, notes[n] * 0.5f, notes[n] * 0.5f, last ? 0.16f : 0.10f, 0.008f, last ? 5.0f : 11f, 0.22f);
            }
            // 低音暖垫
            AddSweep(data, 0f, 0.82f, 130.81f, 130.81f, 0.16f, 0.03f, 4.0f, 0.28f);
            AddSweep(data, 0f, 0.80f, 196.00f, 196.00f, 0.08f, 0.04f, 4.2f, 0.22f);
            AddSparkle(data, 0.24f, 0.42f, 4, 0.07f, rng);
            AddBell(data, 0.345f, 3135.96f, 0.10f, 8.0f, 0.50f, 0.40f);
            return FinalizeClip("upgrade", data, 0.76f, 0.045f, 0.0015f, 0.16f, 0.42f, 0.12f);
        }

        /// <summary>暴击：G5 起明亮钟琴上行 + 保持 G6/C7 + 轻冲击/空气尾/闪粉；高频泛音收敛，亮而不刺耳。</summary>
        private AudioClip BuildCritClip()
        {
            var data = NewBuffer(0.86f);
            var rng = new System.Random(1606);
            float[] notes = { 783.99f, 987.77f, 1174.66f, 1567.98f, 1975.53f, 2349.32f };
            for (int n = 0; n < notes.Length; n++)
                AddBell(data, n * 0.042f, notes[n], n >= 4 ? 0.28f : 0.38f, 11f - n * 0.5f, 0.95f, 0.75f);
            AddBell(data, 0.265f, 1567.98f, 0.48f, 4.8f, 0.85f, 0.60f);
            AddBell(data, 0.275f, 2093.00f, 0.30f, 5.2f, 0.80f, 0.60f);
            AddBell(data, 0.265f, 783.99f, 0.22f, 5.0f, 0.45f, 0.30f);
            AddThump(data, 0f, 170f, 55f, 0.26f, 0.48f, 0.002f, 12f);
            AddNoise(data, 0f, 0.30f, 0.14f, 0.002f, 16f, 4800f, 1400f, 300f, rng);
            AddNoise(data, 0.22f, 0.55f, 0.07f, 0.03f, 6.5f, 5200f, 5200f, 2000f, rng);
            AddSparkle(data, 0.10f, 0.55f, 8, 0.11f, rng);
            return FinalizeClip("crit", data, 0.86f, 0.05f, 0.0015f, 0.18f, 0.48f, 0.13f);
        }

        /// <summary>胜利：C 大调短乐句 C5-E5-G5-C6、E6-G6，0.82s 落在终止和弦上，加半频/低音/琶音伴奏与星芒收尾（约 1.8s）。</summary>
        private AudioClip BuildVictoryClip()
        {
            var data = NewBuffer(1.60f);
            var rng = new System.Random(1707);
            float[] melodyFreq = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f };
            float[] melodyStart = { 0f, 0.115f, 0.23f, 0.345f, 0.545f, 0.66f };
            float[] melodyAmp = { 0.40f, 0.42f, 0.45f, 0.52f, 0.44f, 0.46f };
            float[] melodyDecay = { 5.2f, 5.2f, 5.0f, 4.6f, 5.2f, 4.6f };
            for (int n = 0; n < melodyFreq.Length; n++)
            {
                AddBell(data, melodyStart[n], melodyFreq[n], melodyAmp[n], melodyDecay[n], 0.68f, 0.30f);
                // 旋律下方半频暖木琴，增加厚度
                AddSweep(data, melodyStart[n], 0.32f, melodyFreq[n] * 0.5f, melodyFreq[n] * 0.5f, 0.10f, 0.006f, 6.5f, 0.30f);
            }
            // 终止和弦（0.82s 起）
            AddBell(data, 0.82f, 1046.50f, 0.36f, 3.6f, 0.65f, 0.35f);
            AddBell(data, 0.82f, 1318.51f, 0.34f, 3.6f, 0.65f, 0.35f);
            AddBell(data, 0.82f, 1567.98f, 0.42f, 3.3f, 0.68f, 0.35f);
            AddBell(data, 0.83f, 2093.00f, 0.22f, 4.2f, 0.55f, 0.25f);
            AddBell(data, 0.82f, 261.63f, 0.40f, 2.8f, 0.35f, 0.15f);
            AddBell(data, 0.82f, 392.00f, 0.26f, 2.9f, 0.35f, 0.15f);
            AddBell(data, 0.82f, 523.25f, 0.24f, 3.2f, 0.55f, 0.30f);
            AddBell(data, 0.82f, 659.25f, 0.22f, 3.2f, 0.55f, 0.30f);
            AddBell(data, 0.82f, 783.99f, 0.24f, 3.0f, 0.55f, 0.30f);
            // 低音与暖垫
            AddSweep(data, 0f, 0.80f, 130.81f, 130.81f, 0.14f, 0.04f, 2.8f, 0.25f);
            AddSweep(data, 0.82f, 0.76f, 130.81f, 130.81f, 0.20f, 0.03f, 3.0f, 0.25f);
            AddSweep(data, 0.82f, 0.76f, 196.00f, 196.00f, 0.10f, 0.04f, 3.2f, 0.22f);
            AddSweep(data, 0.82f, 0.74f, 65.41f, 65.41f, 0.24f, 0.02f, 3.0f, 0.22f);
            // 空气感与小铃收尾
            AddNoise(data, 0.82f, 0.74f, 0.09f, 0.025f, 6.5f, 5400f, 5400f, 1900f, rng);
            AddSparkle(data, 0.78f, 0.70f, 9, 0.10f, rng);
            return FinalizeClip("victory", data, 0.88f, 0.12f, 0.0015f, 0.22f, 0.55f, 0.20f);
        }

        /// <summary>两段上行充能（约 0.57s）：低鸣能量积蓄 → 更亮的上扬 + 渐密上行脉冲，可被 PlayCharge(progress) 抬高音高。</summary>
        private AudioClip BuildChargeClip()
        {
            var data = NewBuffer(0.50f);
            var rng = new System.Random(1808);
            // 第一段：低鸣能量积蓄（0–0.27s）
            AddSweep(data, 0f, 0.27f, 150f, 320f, 0.46f, 0.02f, 1.6f, 0.45f, 8f, 0.006f, 12f, 0.10f);
            AddSweep(data, 0f, 0.25f, 75f, 160f, 0.22f, 0.03f, 2.0f, 0.30f);
            // 第二段：更亮的上扬（0.22–0.52s）
            AddSweep(data, 0.22f, 0.30f, 300f, 880f, 0.46f, 0.02f, 2.4f, 0.55f, 10f, 0.008f);
            AddSweep(data, 0.24f, 0.26f, 600f, 1760f, 0.12f, 0.025f, 3.4f, 0.40f);
            AddNoise(data, 0f, 0.50f, 0.10f, 0.10f, 3.0f, 600f, 4200f, 300f, rng);
            // 加速上行脉冲
            float[] pulseT = { 0.29f, 0.34f, 0.385f, 0.42f, 0.448f };
            for (int i = 0; i < pulseT.Length; i++)
                AddBell(data, pulseT[i], 880f + i * 160f, 0.16f + i * 0.03f, 30f, 0.60f, 0.40f);
            AddSparkle(data, 0.34f, 0.16f, 3, 0.06f, rng);
            return FinalizeClip("charge", data, 0.62f, 0.03f, 0.006f, 0.12f, 0.35f, 0.07f);
        }

        /// <summary>开卡舞台/盲盒出现：上扬气流 + 两段上行能量 + 上行铃串 + 星粉（约 0.78s，柔和不抢 burst）。</summary>
        private AudioClip BuildStageRiseClip()
        {
            var data = NewBuffer(0.62f);
            var rng = new System.Random(3106);
            AddNoise(data, 0f, 0.56f, 0.16f, 0.12f, 2.2f, 280f, 5200f, 200f, rng);
            AddSweep(data, 0f, 0.42f, 98f, 196f, 0.34f, 0.12f, 2.4f, 0.35f, 5f, 0.004f, 6f, 0.10f);
            AddSweep(data, 0.10f, 0.42f, 196f, 523f, 0.22f, 0.12f, 2.8f, 0.45f, 6f, 0.004f);
            float[] ns = { 659.25f, 783.99f, 987.77f, 1318.51f, 1567.98f };
            for (int n = 0; n < ns.Length; n++)
                AddBell(data, 0.12f + n * 0.075f, ns[n], 0.26f + n * 0.02f, 7.5f, 0.50f + n * 0.06f, 0.30f);
            AddSparkle(data, 0.25f, 0.30f, 5, 0.08f, rng);
            AddNoise(data, 0.40f, 0.20f, 0.06f, 0.04f, 9f, 5600f, 5600f, 2400f, rng);
            return FinalizeClip("stage_rise", data, 0.58f, 0.06f, 0.012f, 0.20f, 0.50f, 0.16f);
        }

        /// <summary>开始游戏：C5-E5-G5-C6 上行铃音 + G6 收束 + 暖垫 + 星粉（约 0.82s）。</summary>
        private AudioClip BuildStartClip()
        {
            var data = NewBuffer(0.68f);
            var rng = new System.Random(3107);
            AddPad(data, 0f, 0.62f, 261.63f, 0.16f, 0.06f, 0.25f);
            AddPad(data, 0f, 0.62f, 392.00f, 0.10f, 0.08f, 0.25f);
            AddPad(data, 0f, 0.60f, 130.81f, 0.18f, 0.05f, 0.25f);
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            float[] starts = { 0f, 0.09f, 0.18f, 0.27f };
            for (int n = 0; n < notes.Length; n++)
            {
                bool last = n == notes.Length - 1;
                AddBell(data, starts[n], notes[n], last ? 0.58f : 0.44f, last ? 5.0f : 9.0f, 0.65f, 0.30f);
            }
            AddBell(data, 0.30f, 1567.98f, 0.26f, 6.0f, 0.65f, 0.30f);
            AddSparkle(data, 0.28f, 0.26f, 5, 0.08f, rng);
            AddNoise(data, 0.26f, 0.18f, 0.05f, 0.03f, 8f, 5200f, 5200f, 2200f, rng);
            return FinalizeClip("start", data, 0.68f, 0.08f, 0.006f, 0.16f, 0.45f, 0.14f);
        }

        /// <summary>爆娃：按 3/4/5/6 星递增能量与时长（0.46/0.61/0.79/0.98s）：低冲击（5/6★双低频）+ 爆裂噪声/空气尾/上扫 + 2→8 音钟琴和弦 + 低音支撑 + 闪粉。</summary>
        private AudioClip BuildBurstClip(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float[] dryLengths = { 0.36f, 0.46f, 0.60f, 0.74f };
            float[] peaks = { 0.74f, 0.80f, 0.86f, 0.90f };
            var data = NewBuffer(dryLengths[r]);
            var rng = new System.Random(2000 + rarity * 7919);

            // 低频冲击：品质越高越深沉
            AddThump(data, 0f, 165f - r * 10f, 52f, 0.24f + r * 0.04f, 0.66f + r * 0.09f, 0.002f, 12f - r * 1.1f);
            if (rarity >= 5)
                AddThump(data, 0.02f, 95f, 38f, 0.30f + r * 0.03f, 0.30f + r * 0.06f, 0.004f, 8f - r * 0.8f);
            // 爆裂噪声：品质越高越亮、尾巴越长
            AddNoise(data, 0f, 0.16f + r * 0.05f, 0.34f + r * 0.04f, 0.001f, 24f - r * 2f, 3400f + r * 500f, 1800f + r * 300f, 220f, rng);
            if (rarity >= 4)
                AddNoise(data, 0.04f, 0.26f + r * 0.06f, 0.07f + r * 0.01f, 0.03f, 8f, 5600f, 5600f, 2500f, rng);
            if (rarity >= 5)
                AddNoise(data, 0f, 0.16f, 0.10f + r * 0.02f, 0.06f, 5f, 800f, 5200f, 500f, rng); // 充能上扫

            // 分层钟琴和弦：3★ 两音 → 6★ 八音
            float[][] chords =
            {
                new[] { 659.25f, 783.99f },
                new[] { 783.99f, 987.77f, 1174.66f },
                new[] { 783.99f, 987.77f, 1174.66f, 1567.98f, 1975.53f },
                new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f, 1975.53f, 2093.00f }
            };
            float[] chord = chords[r];
            float step = 0.036f - r * 0.003f;
            float finalDecay = 9.0f - r * 1.25f;
            for (int n = 0; n < chord.Length; n++)
            {
                bool last = n == chord.Length - 1;
                float amp = (0.36f + r * 0.03f) + (last ? 0.12f : 0f);
                AddBell(data, 0.035f + n * step, chord[n], amp, last ? finalDecay : 11.5f - r * 0.6f, 0.55f + r * 0.11f, 0.25f + r * 0.13f);
            }
            if (rarity >= 4)
                AddBell(data, 0.02f, chord[0] * 0.5f, 0.28f, 4.5f, 0.35f, 0.15f);
            AddSparkle(data, 0.06f, 0.20f + r * 0.06f, 3 + r * 2, 0.07f + r * 0.015f, rng);
            return FinalizeClip("burst_" + rarity, data, peaks[r], 0.04f + r * 0.012f, 0.0015f, 0.12f + r * 0.02f, 0.34f + r * 0.045f, 0.10f + r * 0.045f);
        }

        /// <summary>完整翻牌：纸卡翻转“唰/啪”+ 金属箔片（5/6★）+ 4 档摊牌和弦（3★ 木质 → 6★ 玻璃）；0.29/0.37/0.47/0.59s。</summary>
        private AudioClip BuildFlipClip(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float[] dryLengths = { 0.24f, 0.30f, 0.38f, 0.48f };
            float[] peaks = { 0.64f, 0.68f, 0.74f, 0.80f };
            var data = NewBuffer(dryLengths[r]);
            var rng = new System.Random(3000 + rarity * 7919);

            // 纸卡质感：高频纸面摩擦 + 纸板“啪”+ 极短脆响
            AddPaperFlick(data, 0f, 0.75f + r * 0.07f, 0.30f + r * 0.20f, rng);
            if (rarity >= 5)
                AddMetalHit(data, 0.004f, 0.10f + r * 0.03f, 900f + r * 180f, 60f, 0.7f, 0.7f);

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
            float bright = 0.45f + r * 0.16f;
            float inharmonic = 0.20f + r * 0.22f;
            for (int n = 0; n < chord.Length; n++)
            {
                bool last = n == chord.Length - 1;
                float amp = 0.44f - (r == 0 ? 0.05f : 0f) + (last ? 0.10f : 0f);
                AddBell(data, 0.035f + n * step[r], chord[n], amp, decay[r], bright, inharmonic);
            }
            if (rarity >= 4)
                AddSparkle(data, 0.05f, 0.08f + r * 0.03f, 1 + r, 0.06f + r * 0.01f, rng);
            if (rarity >= 5)
                AddNoise(data, 0.03f, 0.22f + r * 0.03f, 0.04f + r * 0.01f, 0.03f, 9f, 5600f, 5600f, 2600f, rng);
            return FinalizeClip("flip_" + rarity, data, peaks[r], 0.025f, 0.0015f, 0.08f + r * 0.025f, 0.28f + r * 0.045f, 0.05f + r * 0.02f);
        }

        /// <summary>轻量翻牌（十连/全开每张）：纸卡轻响 + 短促摊牌单/双/三音，4 档递进；0.155/0.185/0.225/0.27s。</summary>
        private AudioClip BuildFlipSoftClip(int rarity)
        {
            int r = Mathf.Clamp(rarity, 3, 6) - 3;
            float[] dryLengths = { 0.12f, 0.14f, 0.17f, 0.20f };
            float[] peaks = { 0.44f, 0.48f, 0.54f, 0.60f };
            var data = NewBuffer(dryLengths[r]);
            var rng = new System.Random(3200 + rarity * 131);

            AddPaperFlick(data, 0f, 0.55f + r * 0.05f, 0.25f + r * 0.20f, rng);

            float[][] chords =
            {
                new[] { 659.25f, 783.99f },
                new[] { 783.99f, 987.77f, 1174.66f },
                new[] { 1046.50f, 1318.51f, 1567.98f },
                new[] { 1318.51f, 1567.98f, 1975.53f, 2349.32f }
            };
            float[] step = { 0.030f, 0.028f, 0.026f, 0.024f };
            float[] decay = { 36f, 32f, 28f, 24f };
            float[] chord = chords[r];
            float bright = 0.38f + r * 0.14f;
            float inharmonic = 0.20f + r * 0.16f;
            for (int n = 0; n < chord.Length; n++)
            {
                bool last = n == chord.Length - 1;
                float amp = 0.42f + (last ? 0.08f : 0f);
                AddBell(data, 0.018f + n * step[r], chord[n], amp, decay[r], bright, inharmonic);
            }
            if (rarity >= 5)
                AddSparkle(data, 0.03f, 0.06f, 2 + r, 0.06f, rng);
            return FinalizeClip("flip_soft_" + rarity, data, peaks[r], 0.02f, 0.0015f, 0.05f + r * 0.02f, 0.22f + r * 0.03f, 0.035f + r * 0.012f);
        }

        /// <summary>松爪/释放：气动泄压“嘶”+ 轻金属弹开 + 伺服回落 + 短促低频 + 空气尾。</summary>
        private AudioClip BuildReleaseClip()
        {
            var data = NewBuffer(0.33f);
            var rng = new System.Random(1909);
            AddNoise(data, 0f, 0.28f, 0.30f, 0.004f, 13f, 3600f, 1200f, 700f, rng);
            AddSweep(data, 0f, 0.26f, 380f, 150f, 0.26f, 0.012f, 6.0f, 0.40f, 7f, 0.008f);
            AddMetalHit(data, 0.015f, 0.36f, 520f, 40f, 0.9f, 0.6f);
            AddBell(data, 0.03f, 1240f, 0.07f, 18f, 0.40f, 0.30f);
            AddThump(data, 0f, 150f, 72f, 0.14f, 0.32f, 0.002f, 24f);
            AddNoise(data, 0.02f, 0.10f, 0.10f, 0.008f, 22f, 900f, 500f, 180f, rng);
            return FinalizeClip("release", data, 0.68f, 0.035f, 0.0015f, 0.12f, 0.32f, 0.11f);
        }

        /// <summary>锁扣：两段金属咬合（0s / 0.075s）+ 低频到位 + 弹簧余响。</summary>
        private AudioClip BuildLatchClip()
        {
            var data = NewBuffer(0.26f);
            var rng = new System.Random(2010);
            AddThump(data, 0f, 190f, 88f, 0.10f, 0.32f, 0.002f, 30f);
            AddMetalHit(data, 0f, 0.44f, 620f, 38f, 1f, 0.7f);
            AddNoise(data, 0f, 0.02f, 0.20f, 0.0005f, 135f, 3600f, 3600f, 1000f, rng);
            AddThump(data, 0.075f, 160f, 76f, 0.105f, 0.28f, 0.002f, 30f);
            AddMetalHit(data, 0.075f, 0.38f, 800f, 44f, 1f, 0.7f);
            AddNoise(data, 0.075f, 0.018f, 0.16f, 0.0005f, 140f, 3800f, 3600f, 1100f, rng);
            AddBell(data, 0.085f, 1180f, 0.08f, 16f, 0.35f, 0.30f);
            return FinalizeClip("latch", data, 0.74f, 0.03f, 0.0015f, 0.11f, 0.30f, 0.10f);
        }

        /// <summary>卷扬启动：电机低鸣上扬（78→148Hz）+ 轻转子谐波 + 缆绳气流 + 四下渐密的棘轮轻响。</summary>
        private AudioClip BuildWinchStartClip()
        {
            var data = NewBuffer(0.36f);
            var rng = new System.Random(2111);
            AddSweep(data, 0f, 0.34f, 78f, 148f, 0.55f, 0.02f, 3.2f, 0.45f, 10f, 0.008f, 15f, 0.16f);
            AddSweep(data, 0.01f, 0.30f, 156f, 296f, 0.14f, 0.025f, 4.2f, 0.40f, 17f, 0.008f);
            AddNoise(data, 0f, 0.32f, 0.09f, 0.04f, 6.5f, 1200f, 900f, 180f, rng);
            float[] ticks = { 0.03f, 0.10f, 0.155f, 0.20f };
            for (int i = 0; i < ticks.Length; i++)
                AddMetalHit(data, ticks[i], 0.10f + i * 0.02f, 700f + i * 60f, 70f, 0.6f, 0.5f);
            return FinalizeClip("winch_start", data, 0.68f, 0.035f, 0.0015f, 0.12f, 0.34f, 0.11f);
        }

        /// <summary>拒绝/空爪提示：两下短促下行“嘟-嘟”，柔和泛音 + 轻低频，不刺耳也不遮挡主音效。</summary>
        private AudioClip BuildDenyClip()
        {
            var data = NewBuffer(0.20f);
            var rng = new System.Random(2212);
            AddSweep(data, 0f, 0.085f, 392f, 330f, 0.55f, 0.004f, 16f, 0.42f);
            AddSweep(data, 0.095f, 0.10f, 330f, 247f, 0.55f, 0.004f, 15f, 0.42f);
            AddNoise(data, 0f, 0.03f, 0.07f, 0.001f, 100f, 2600f, 2600f, 900f, rng);
            AddThump(data, 0.095f, 120f, 80f, 0.09f, 0.18f, 0.003f, 40f);
            return FinalizeClip("deny", data, 0.56f, 0.025f, 0.0015f, 0.06f, 0.20f, 0.06f);
        }

        /// <summary>
        /// 5★/6★ 专属 stinger：5★ 金铃上行 + G 大调保持和弦 + 暖垫 + 星芒尾（约 1.15s）；
        /// 6★ 深低频冲击 + 两段上升 whoosh + 七音上行 + C 大调大和弦 + 低频/暖垫 + 星尘尾（约 1.8s，更宏大）。
        /// </summary>
        private AudioClip BuildRareStingerClip(int rarity)
        {
            bool six = rarity >= 6;
            var data = NewBuffer(six ? 1.50f : 0.95f);
            var rng = new System.Random(six ? 7106 : 7105);
            if (!six)
            {
                // 上升气声/光扫
                AddNoise(data, 0f, 0.30f, 0.11f, 0.06f, 5f, 700f, 5200f, 500f, rng);
                AddSweep(data, 0f, 0.28f, 196f, 783.99f, 0.34f, 0.03f, 3.0f, 0.45f, 8f, 0.008f);
                AddThump(data, 0.20f, 150f, 60f, 0.26f, 0.48f, 0.002f, 11f);
                // 上行铃音 G5 B5 D6 G6 B6
                float[] rise = { 783.99f, 987.77f, 1174.66f, 1567.98f, 1975.53f };
                for (int n = 0; n < rise.Length; n++)
                    AddBell(data, 0.20f + n * 0.046f, rise[n], 0.40f + n * 0.02f, 9.5f, 0.86f, 0.65f);
                // 保持和弦 G major add9：G5 D6 G6 B6 D7
                AddBell(data, 0.46f, 783.99f, 0.34f, 3.8f, 0.70f, 0.35f);
                AddBell(data, 0.46f, 1174.66f, 0.30f, 3.8f, 0.72f, 0.35f);
                AddBell(data, 0.46f, 1567.98f, 0.48f, 3.4f, 0.78f, 0.40f);
                AddBell(data, 0.46f, 1975.53f, 0.32f, 3.8f, 0.75f, 0.40f);
                AddBell(data, 0.47f, 2349.32f, 0.22f, 4.2f, 0.70f, 0.35f);
                // 暖垫（在干声结束前收完：0 + 0.90 = 0.90 ≤ 0.95）
                AddPad(data, 0f, 0.90f, 196.00f, 0.20f, 0.12f, 0.30f);
                AddPad(data, 0f, 0.90f, 293.66f, 0.12f, 0.14f, 0.30f);
                AddPad(data, 0f, 0.90f, 98.00f, 0.18f, 0.10f, 0.30f);
                AddNoise(data, 0.44f, 0.48f, 0.09f, 0.03f, 6.5f, 5600f, 5600f, 2300f, rng);
                AddSparkle(data, 0.34f, 0.52f, 10, 0.10f, rng);
                return FinalizeClip("rare_5", data, 0.88f, 0.12f, 0.002f, 0.22f, 0.55f, 0.20f);
            }

            // 6★：深低频冲击 + 两段上升 whoosh + 上行琶音 + 大和弦 + 星尘尾
            AddThump(data, 0f, 120f, 36f, 0.50f, 0.78f, 0.004f, 6.5f);
            AddThump(data, 0.34f, 150f, 48f, 0.40f, 0.52f, 0.002f, 9f);
            AddNoise(data, 0f, 0.42f, 0.16f, 0.10f, 4.5f, 500f, 6000f, 400f, rng);
            AddSweep(data, 0f, 0.40f, 130.81f, 1046.50f, 0.40f, 0.05f, 2.6f, 0.50f, 9f, 0.01f, 8f, 0.10f);
            AddSweep(data, 0.06f, 0.34f, 261.63f, 1567.98f, 0.16f, 0.06f, 3.6f, 0.40f);
            // 上行琶音 C5 E5 G5 C6 E6 G6 B6
            float[] riseSix = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f, 1975.53f };
            for (int n = 0; n < riseSix.Length; n++)
                AddBell(data, 0.28f + n * 0.042f, riseSix[n], 0.36f + n * 0.012f, 9.0f, 0.82f, 0.60f);
            // 大和弦（0.62s 起）：C 大调加九
            float[] chFreq = { 130.81f, 196.00f, 523.25f, 783.99f, 1046.50f, 1318.51f, 1567.98f, 1975.53f, 2349.32f, 2093.00f };
            float[] chAmp = { 0.42f, 0.26f, 0.36f, 0.36f, 0.42f, 0.38f, 0.48f, 0.32f, 0.22f, 0.26f };
            float[] chDecay = { 2.4f, 2.6f, 3.0f, 3.0f, 3.2f, 3.2f, 3.0f, 3.4f, 3.8f, 3.6f };
            for (int n = 0; n < chFreq.Length; n++)
                AddBell(data, 0.62f + (n % 3) * 0.012f, chFreq[n], chAmp[n], chDecay[n], 0.72f, 0.40f);
            // 暖垫（0.40 + 1.05 = 1.45 ≤ 1.50）
            AddPad(data, 0.40f, 1.05f, 261.63f, 0.18f, 0.15f, 0.45f);
            AddPad(data, 0.40f, 1.05f, 329.63f, 0.12f, 0.16f, 0.45f);
            AddPad(data, 0.40f, 1.05f, 392.00f, 0.14f, 0.15f, 0.45f);
            AddPad(data, 0.40f, 1.05f, 130.81f, 0.20f, 0.12f, 0.45f);
            AddNoise(data, 0.60f, 0.88f, 0.10f, 0.04f, 5.0f, 6000f, 6000f, 2200f, rng);
            AddSparkle(data, 0.50f, 0.85f, 16, 0.10f, rng);
            AddSparkle(data, 0.70f, 0.65f, 10, 0.06f, rng);
            return FinalizeClip("rare_6", data, 0.90f, 0.14f, 0.002f, 0.24f, 0.60f, 0.30f);
        }

        /// <summary>
        /// 轻量程序化 BGM（4.8s 无缝循环，100 BPM，4 个和弦）：
        /// 非 gacha = 柔和 card 音乐盒 + 暖垫（Cmaj7 / Am7 / Fmaj7 / G6，标题/自由区/抓取共用）；
        /// gacha = 更闪亮的开卡循环（Fmaj7 / G6 / Em7 / Am7）。所有音符尾巴 wrap 回循环开头，混响取稳态第二圈，接缝无“咔哒”。
        /// </summary>
        private AudioClip BuildBgmLoop(bool gacha)
        {
            float[] data = NewBuffer(4.8f);
            var rng = new System.Random(gacha ? 9102 : 9101);
            if (!gacha)
            {
                float[][] pads =
                {
                    new[] { 261.63f, 329.63f, 392.00f, 493.88f },
                    new[] { 220.00f, 261.63f, 329.63f, 392.00f },
                    new[] { 174.61f, 220.00f, 261.63f, 329.63f },
                    new[] { 196.00f, 246.94f, 293.66f, 329.63f }
                };
                float[] roots = { 130.81f, 110.00f, 87.31f, 98.00f };
                for (int c = 0; c < 4; c++)
                {
                    float start = c * 1.2f;
                    for (int n = 0; n < pads[c].Length; n++)
                        AddPad(data, start, 1.35f, pads[c][n], n == 0 ? 0.20f : 0.14f, 0.42f, 0.55f, true);
                    AddPad(data, start, 1.40f, roots[c], 0.24f, 0.10f, 0.50f, true);
                }
                float[] chimes =
                {
                    659.25f, 783.99f, 987.77f, 783.99f, 880.00f, 659.25f, 523.25f, 659.25f,
                    698.46f, 880.00f, 1046.50f, 880.00f, 783.99f, 987.77f, 1174.66f, 987.77f
                };
                float[] chimeAmp =
                {
                    0.20f, 0.16f, 0.22f, 0.15f, 0.20f, 0.15f, 0.17f, 0.16f,
                    0.19f, 0.16f, 0.22f, 0.15f, 0.20f, 0.17f, 0.22f, 0.16f
                };
                for (int k = 0; k < chimes.Length; k++)
                    AddBell(data, k * 0.3f, chimes[k], chimeAmp[k], 2.8f, 0.45f, 0.25f, true, true);
                AddSparkle(data, 0.15f, 4.5f, 6, 0.05f, rng, true);
            }
            else
            {
                float[][] pads =
                {
                    new[] { 174.61f, 220.00f, 261.63f, 329.63f },
                    new[] { 196.00f, 246.94f, 293.66f, 329.63f },
                    new[] { 164.81f, 196.00f, 246.94f, 293.66f },
                    new[] { 220.00f, 261.63f, 329.63f, 392.00f }
                };
                float[] roots = { 87.31f, 98.00f, 82.41f, 110.00f };
                for (int c = 0; c < 4; c++)
                {
                    float start = c * 1.2f;
                    for (int n = 0; n < pads[c].Length; n++)
                        AddPad(data, start, 1.35f, pads[c][n], n == 0 ? 0.19f : 0.13f, 0.40f, 0.55f, true);
                    AddPad(data, start, 1.40f, roots[c], 0.22f, 0.10f, 0.50f, true);
                }
                float[] chimes =
                {
                    698.46f, 880.00f, 1046.50f, 1318.51f, 783.99f, 987.77f, 1174.66f, 1318.51f,
                    659.25f, 783.99f, 987.77f, 1174.66f, 880.00f, 1046.50f, 1318.51f, 1567.98f
                };
                float[] chimeAmp =
                {
                    0.17f, 0.15f, 0.20f, 0.16f, 0.18f, 0.16f, 0.20f, 0.18f,
                    0.17f, 0.15f, 0.19f, 0.17f, 0.18f, 0.17f, 0.21f, 0.17f
                };
                for (int k = 0; k < chimes.Length; k++)
                    AddBell(data, k * 0.3f, chimes[k], chimeAmp[k], 2.6f, 0.55f, 0.45f, true, true);
                AddSparkle(data, 0.10f, 4.5f, 10, 0.055f, rng, true);
                // 轻微的高空闪烁长音（1.25Hz 颤音，4.8s 内整 6 个周期，循环无缝）
                AddPad(data, 0f, 4.8f, 1567.98f, 0.05f, 1.6f, 1.6f, true, 1.25f);
                AddPad(data, 0f, 4.8f, 2093.00f, 0.035f, 1.8f, 1.8f, true, 1.25f);
            }
            return FinalizeLoop(gacha ? "bgm_gacha" : "bgm_cozy", data, gacha ? 0.58f : 0.60f, 0.22f, 0.55f);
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

        private static int Wrap(int i, int len)
        {
            i %= len;
            if (i < 0) i += len;
            return i;
        }

        private static float Early(float[] mono, int n, int delay, bool wrap)
        {
            int idx = n - delay;
            if (idx < 0)
            {
                if (!wrap) return 0f;
                idx += mono.Length;
                if (idx < 0) return 0f;
            }
            return mono[idx];
        }

        /// <summary>钟琴/木琴单音：基频 + 轻微失谐副振荡器 + 受控 2/3 次泛音 + 少量非谐分音；高频自动收敛泛音，保证明亮但不刺耳。wrap=true 时尾巴绕回开头（BGM 无缝循环），light=true 走 3 振荡器轻量版。</summary>
        private static void AddBell(float[] data, float start, float freq, float amp, float decay, float bright = 0.7f, float inharmonic = 0.3f, bool wrap = false, bool light = false)
        {
            int total = data.Length;
            if (total <= 0) return;
            int i0 = Mathf.RoundToInt(start * SampleRate);
            if (wrap) { i0 %= total; if (i0 < 0) i0 += total; }
            else { if (i0 < 0) i0 = 0; if (i0 >= total) return; }
            float tame = freq > 1300f ? 0.62f : (freq > 900f ? 0.82f : 1f);
            double h2 = bright * 0.26 * tame;
            double h3 = light ? 0.0 : bright * 0.085 * tame * tame;
            double hInh = light ? 0.0 : inharmonic * 0.12 * tame;
            double fInh = freq * 2.76;
            bool useInh = !light && fInh < 10000.0;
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
            int idx = i0;
            int limit = wrap ? total * 3 : total;
            for (int k = 0; k < limit; k++)
            {
                atk += (1.0 - atk) * atkCoef;
                double s = Math.Sin(a) + 0.40 * Math.Sin(b);
                s += h2 * e1 * Math.Sin(c);
                if (!light) { s += h3 * e2 * Math.Sin(d); if (useInh) s += hInh * e3 * Math.Sin(e); }
                data[idx] += (float)(s * e0 * atk * amp);
                e0 *= d0; e1 *= d1; e2 *= d2; e3 *= d3;
                a += w0; b += wDetune; c += w2; d += w3; e += wInh;
                if (e0 < 0.00025) break; // 衰减到 -72dB 以下后提前收尾，省启动耗时
                idx++;
                if (idx >= total) { if (!wrap) break; idx = 0; }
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

        /// <summary>随机小铃闪粉：在 [start, start+span] 内撒 count 粒 2k-3.6kHz 短促小铃，由固定种子 rng 决定位置/音高；wrap=true 时绕回循环开头。</summary>
        private static void AddSparkle(float[] data, float start, float span, int count, float amp, System.Random rng, bool wrap = false)
        {
            for (int k = 0; k < count; k++)
            {
                float at = start + (float)rng.NextDouble() * span;
                float freq = 2000f + (float)rng.NextDouble() * 1600f;
                float a = amp * (0.55f + 0.45f * (float)rng.NextDouble());
                AddBell(data, at, freq, a, 24f + (float)rng.NextDouble() * 16f, 0.45f, 0.40f, wrap, false);
            }
        }

        /// <summary>纸卡质感：高频纸面“唰”摩擦 + 纸板中频“啪”+ 极短脆响 + 低频纸板轻顶；brightness 越高越清脆。</summary>
        private static void AddPaperFlick(float[] data, float start, float amp, float brightness, System.Random rng)
        {
            float b = Mathf.Clamp01(brightness);
            // 纸面摩擦（高频带通噪声，快速衰减）
            AddNoise(data, start, 0.028f, 0.55f * amp, 0.0006f, 110f, 4200f + b * 1600f, 2600f + b * 1200f, 1200f, rng);
            // 纸板“啪”（中频噪声）
            AddNoise(data, start + 0.004f, 0.045f, 0.40f * amp, 0.0012f, 70f, 1900f, 800f, 260f, rng);
            // 纸板轻顶（低频短脉冲）
            AddThump(data, start + 0.002f, 175f, 82f, 0.07f, 0.45f * amp, 0.002f, 48f);
            // 极短脆响
            AddNoise(data, start, 0.010f, 0.22f * amp, 0.0004f, 240f, 6200f, 5000f, 2400f, rng);
        }

        /// <summary>暖垫/长音：3 振荡器（基频 + 微失谐 + 2 次泛音）平滑起落；wrap=true 时越过循环尾部的部分绕回开头；可带整数 Hz 颤音。</summary>
        private static void AddPad(float[] data, float start, float dur, float freq, float amp, float attack, float release, bool wrap = false, float tremoloHz = 0f)
        {
            int total = data.Length;
            if (total <= 0) return;
            int len = Mathf.Max(8, Mathf.RoundToInt(dur * SampleRate));
            int i0 = Mathf.RoundToInt(start * SampleRate);
            if (wrap) i0 = Wrap(i0, total); else { if (i0 < 0) i0 = 0; if (i0 >= total) return; }
            double sr = SampleRate;
            double w = 2.0 * Math.PI / sr;
            double inc1 = w * freq, inc2 = w * freq * 1.0034, inc3 = w * freq * 2.0;
            double p1 = 0.0, p2 = 0.0, p3 = 0.0;
            double tremPhase = 0.0, tremInc = 2.0 * Math.PI * tremoloHz / sr;
            for (int k = 0; k < len; k++)
            {
                int idx = i0 + k;
                if (idx >= total) { if (wrap) idx -= total; else break; }
                double t = (double)k / sr;
                double a = attack <= 0f ? 1.0 : Math.Min(1.0, t / attack);
                a = a * a * (3.0 - 2.0 * a);
                double r = release <= 0f ? 1.0 : (dur - t) / release;
                if (r < 0.0) r = 0.0; else if (r > 1.0) r = 1.0;
                r = r * r * (3.0 - 2.0 * r);
                p1 += inc1; p2 += inc2; p3 += inc3;
                double s = Math.Sin(p1) + 0.55 * Math.Sin(p2) + 0.14 * Math.Sin(p3);
                if (tremoloHz > 0f) { tremPhase += tremInc; s *= 1.0 + 0.18 * Math.Sin(tremPhase); }
                data[idx] += (float)(s * a * r * amp);
            }
        }

        // =====================================================================
        // 母带阶段：立体声/短混响 + 轻压缩 + 软膝限幅 + 归一化 + 首尾淡化
        // =====================================================================

        private static float SoftKnee(float x, float knee, float ceiling)
        {
            float ax = x < 0f ? -x : x;
            if (ax <= knee) return x;
            float span = ceiling - knee;
            float y = knee + span * (float)Math.Tanh((ax - knee) / span);
            return x < 0f ? -y : y;
        }

        /// <summary>短混响：4 路梳状（带阻尼反馈）+ 2 级全通扩散，输入/输出长度一致；左右用不同的延迟组合获得立体声尾音。</summary>
        private static void ApplyRoom(float[] input, out float[] wetL, out float[] wetR)
        {
            int n = input.Length;
            wetL = new float[n];
            wetR = new float[n];
            RenderSchroeder(input, wetL, CombL, AllpassL);
            RenderSchroeder(input, wetR, CombR, AllpassR);
        }

        private static void RenderSchroeder(float[] input, float[] output, int[] combDelays, int[] allpassDelays)
        {
            int n = input.Length;
            float[] sum = new float[n];
            float combScale = (1f - RoomFeedback) / combDelays.Length;
            for (int c = 0; c < combDelays.Length; c++)
            {
                int d = combDelays[c];
                float[] buf = new float[d];
                int idx = 0;
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float delayed = buf[idx];
                    lp = delayed * (1f - RoomDamp) + lp * RoomDamp;
                    buf[idx] = input[i] + lp * RoomFeedback;
                    if (++idx == d) idx = 0;
                    sum[i] += delayed * combScale;
                }
            }
            // 两级全通串联扩散（原地交替缓冲，不产生额外分配）
            float[] current = sum;
            float[] next = new float[n];
            const float g = 0.5f;
            for (int ap = 0; ap < allpassDelays.Length; ap++)
            {
                int d = allpassDelays[ap];
                float[] buf = new float[d];
                int idx = 0;
                for (int i = 0; i < n; i++)
                {
                    float delayed = buf[idx];
                    float y = -g * current[i] + delayed;
                    buf[idx] = current[i] + g * y;
                    if (++idx == d) idx = 0;
                    next[i] = y;
                }
                float[] tmp = current; current = next; next = tmp;
            }
            Array.Copy(current, output, n);
        }

        /// <summary>轻压缩（链接立体声）：输入先归一到峰值 1.0，再按 0.55 阈值、2:1 比率收紧峰值（attack 5ms / release 130ms），让主体更饱满而不改变音色。</summary>
        private static void CompressStereo(float[] stereo, int frames)
        {
            const float threshold = 0.55f, ratio = 2.0f;
            float sr = SampleRate;
            float atk = 1f - (float)Math.Exp(-1.0 / (0.005 * sr));
            float rel = 1f - (float)Math.Exp(-1.0 / (0.130 * sr));
            float env = 0f, gain = 1f;
            for (int n = 0; n < frames; n++)
            {
                int i = n * 2;
                float l = stereo[i], r = stereo[i + 1];
                float al = l < 0f ? -l : l;
                float ar = r < 0f ? -r : r;
                float p = al > ar ? al : ar;
                env += (p - env) * (p > env ? atk : rel);
                float desired = env > threshold ? (threshold + (env - threshold) / ratio) / env : 1f;
                gain += (desired - gain) * (desired < gain ? atk : rel);
                stereo[i] = l * gain;
                stereo[i + 1] = r * gain;
            }
        }

        /// <summary>一次性的立体声成品收尾：轻压缩 → 目标峰值归一化 → 首尾淡化 → 软膝兜底 → 生成 44.1kHz 立体声 clip。</summary>
        private AudioClip FinishStereo(string name, float[] stereo, int frames, float peak, float fadeOut, float fadeIn)
        {
            int len = frames * 2;
            float max = 0f;
            for (int i = 0; i < len; i++) { float a = stereo[i] < 0f ? -stereo[i] : stereo[i]; if (a > max) max = a; }
            if (max < 1e-6f) max = 1f;
            float inv = 1f / max;
            for (int i = 0; i < len; i++) stereo[i] *= inv;
            CompressStereo(stereo, frames);
            float max2 = 0f;
            for (int i = 0; i < len; i++) { float a = stereo[i] < 0f ? -stereo[i] : stereo[i]; if (a > max2) max2 = a; }
            float scale = max2 > 1e-6f ? peak / max2 : 1f;
            int inCount = Mathf.Min(frames, Mathf.Max(1, Mathf.RoundToInt(fadeIn * SampleRate)));
            int outCount = Mathf.Min(frames / 2, Mathf.Max(1, Mathf.RoundToInt(fadeOut * SampleRate)));
            for (int n = 0; n < frames; n++)
            {
                float fade = 1f;
                if (n < inCount) { float u = (float)n / inCount; fade *= u * u; }
                int fromEnd = frames - 1 - n;
                if (fromEnd < outCount) { float u = (float)fromEnd / outCount; fade *= u * u; }
                int i = n * 2;
                stereo[i] = SoftKnee(stereo[i] * scale * fade, ClipKnee, ClipCeiling);
                stereo[i + 1] = SoftKnee(stereo[i + 1] * scale * fade, ClipKnee, ClipCeiling);
            }
            var clip = AudioClip.Create(name, frames, 2, SampleRate, false);
            clip.SetData(stereo, 0);
            return clip;
        }

        /// <summary>
        /// 普通一次性音效的母带：干声去直流 + 末端 15ms 淡出 → 补 reverb 尾音长度 → 短混响（Schroeder）+ 轻量早期反射/立体声展宽
        /// → FinishStereo（轻压缩/归一化/淡入淡出/软膝）。干声 data 长度不含尾音；最终时长 = data.Length + tail。
        /// </summary>
        private AudioClip FinalizeClip(string name, float[] data, float peak, float fadeOut = 0.02f, float fadeIn = 0.0015f, float reverb = 0.10f, float width = 0.22f, float tail = 0.06f)
        {
            int dryFrames = data.Length;
            double sum = 0.0;
            for (int i = 0; i < dryFrames; i++) sum += data[i];
            float mean = (float)(sum / dryFrames);
            for (int i = 0; i < dryFrames; i++) data[i] -= mean;
            // 干声末端 15ms 淡出：避免干声截断产生爆音；混响尾音会继续自然衰减。
            int dryFade = Mathf.Min(dryFrames, Mathf.RoundToInt(0.015f * SampleRate));
            for (int i = dryFrames - dryFade; i < dryFrames; i++)
            {
                float u = (float)(dryFrames - 1 - i) / dryFade;
                data[i] *= u * u;
            }
            int tailFrames = Mathf.Max(0, Mathf.RoundToInt(tail * SampleRate));
            int frames = dryFrames + tailFrames;
            float[] mono = new float[frames];
            Array.Copy(data, mono, dryFrames);
            float[] wetL, wetR;
            ApplyRoom(mono, out wetL, out wetR);
            float[] stereo = new float[frames * 2];
            for (int n = 0; n < frames; n++)
            {
                float dry = mono[n];
                float eL = width * (0.16f * Early(mono, n, 271, false) + 0.11f * Early(mono, n, 607, false) + 0.07f * Early(mono, n, 941, false));
                float eR = width * (0.16f * Early(mono, n, 359, false) + 0.11f * Early(mono, n, 719, false) + 0.07f * Early(mono, n, 1051, false));
                stereo[2 * n] = dry * 0.90f + eL + reverb * wetL[n];
                stereo[2 * n + 1] = dry * 0.90f + eR + reverb * wetR[n];
            }
            return FinishStereo(name, stereo, frames, peak, fadeOut, fadeIn);
        }

        /// <summary>
        /// 循环 BGM 的母带：干声循环原样保留，混响跑两圈取第二圈（稳态、首尾连续），干声/早期反射按循环长度回绕；
        /// 不做淡入淡出，循环点无接缝。
        /// </summary>
        private AudioClip FinalizeLoop(string name, float[] mono, float peak, float reverb, float width)
        {
            int L = mono.Length;
            float[] doubled = new float[L * 2];
            Array.Copy(mono, 0, doubled, 0, L);
            Array.Copy(mono, 0, doubled, L, L);
            float[] wetL, wetR;
            ApplyRoom(doubled, out wetL, out wetR);
            float[] stereo = new float[L * 2];
            for (int n = 0; n < L; n++)
            {
                float dry = mono[n];
                float eL = width * (0.16f * Early(mono, n, 271, true) + 0.11f * Early(mono, n, 607, true) + 0.07f * Early(mono, n, 941, true));
                float eR = width * (0.16f * Early(mono, n, 359, true) + 0.11f * Early(mono, n, 719, true) + 0.07f * Early(mono, n, 1051, true));
                stereo[2 * n] = dry * 0.90f + eL + reverb * wetL[L + n];
                stereo[2 * n + 1] = dry * 0.90f + eR + reverb * wetR[L + n];
            }
            float max = 0f;
            for (int i = 0; i < stereo.Length; i++) { float a = stereo[i] < 0f ? -stereo[i] : stereo[i]; if (a > max) max = a; }
            float scale = max > 1e-6f ? peak / max : 1f;
            for (int i = 0; i < stereo.Length; i++) stereo[i] = Mathf.Clamp(stereo[i] * scale, -0.95f, 0.95f);
            var clip = AudioClip.Create(name, L, 2, SampleRate, false);
            clip.SetData(stereo, 0);
            return clip;
        }
    }

    /// <summary>
    /// 最终主混音保险（挂在 AudioListener 物体上，由 ProceduralAudioEngine 在 Awake/Update 自动添加）：
    /// 无状态软膝限幅，|x| ≤ 0.82 直通，超过后平滑逼近 0.93 天花板；任意声道数、无分配、无状态、音频线程安全。
    /// 它和引擎物体上的主总线轻压缩/软限幅（OnAudioFilterRead）一起，保证开卡叠音时最终输出也不会削波。
    /// </summary>
    public class AudioMasterLimiter : MonoBehaviour
    {
        private const float Knee = 0.82f;
        private const float Ceiling = 0.93f;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (data == null || channels <= 0) return;
            int len = data.Length;
            for (int i = 0; i < len; i++)
            {
                float x = data[i];
                float ax = x < 0f ? -x : x;
                if (ax <= Knee) continue;
                float span = Ceiling - Knee;
                float y = Knee + span * (float)Math.Tanh((ax - Knee) / span);
                data[i] = x < 0f ? -y : y;
            }
        }
    }
}
