using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.Audio
{
    /// <summary>
    /// 零外部音频文件的商业级实时合成音效系统（复刻并增强原 Web Audio 的五声调式钟琴与冲击爆破声场）
    /// </summary>
    public class ProceduralAudioEngine : MonoBehaviour
    {
        public static ProceduralAudioEngine Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _loopSource;
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();
        private const int SampleRate = 44100;
        private bool _muted;

        public bool IsMuted => _muted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _muted = PlayerPrefs.GetInt("CatchDoll_Muted", 0) == 1;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.playOnAwake = false;
            _loopSource.loop = true;
            _loopSource.spatialBlend = 0f;
            _loopSource.volume = 0f;

            PrewarmClips();
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            PlayerPrefs.SetInt("CatchDoll_Muted", _muted ? 1 : 0);
            PlayerPrefs.Save();
            if (_muted) _loopSource.volume = 0f;
            else PlayClick();
        }

        private void PrewarmClips()
        {
            _clipCache["click"] = BuildToneClip("click", 0.08f, t =>
                Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(920f, 520f, t / 0.08f) * t) * Mathf.Exp(-t * 48f) * 0.45f);

            _clipCache["drop"] = BuildToneClip("drop", 0.35f, t =>
            {
                float f = Mathf.Lerp(420f, 130f, t / 0.35f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.25f) * Mathf.Exp(-t * 7f) * 0.4f;
            });

            _clipCache["grab"] = BuildToneClip("grab", 0.22f, t =>
            {
                float click = Mathf.Sin(2f * Mathf.PI * 190f * t) * Mathf.Exp(-t * 25f);
                float latch = t > 0.06f ? Mathf.Sin(2f * Mathf.PI * 680f * (t - 0.06f)) * Mathf.Exp(-(t - 0.06f) * 32f) : 0f;
                return (click * 0.55f + latch * 0.4f) * 0.65f;
            });

            _clipCache["collect"] = BuildArpeggioClip("collect", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.055f, 0.32f, 0.42f);
            _clipCache["upgrade"] = BuildArpeggioClip("upgrade", new[] { 440f, 554.37f, 659.25f, 880f, 1108.73f }, 0.055f, 0.38f, 0.48f);
            _clipCache["crit"] = BuildArpeggioClip("crit", new[] { 587.33f, 783.99f, 1046.5f, 1318.5f, 1567.98f }, 0.05f, 0.55f, 0.58f);
            _clipCache["victory"] = BuildArpeggioClip("victory", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1567.98f, 2093f }, 0.08f, 0.9f, 0.6f);

            _clipCache["burst_3"] = BuildBurstClip("burst_3", 3);
            _clipCache["burst_4"] = BuildBurstClip("burst_4", 4);
            _clipCache["burst_5"] = BuildBurstClip("burst_5", 5);
            _clipCache["burst_6"] = BuildBurstClip("burst_6", 6);

            _clipCache["flip_3"] = BuildArpeggioClip("flip_3", new[] { 587.33f, 880f }, 0.04f, 0.25f, 0.35f);
            _clipCache["flip_4"] = BuildArpeggioClip("flip_4", new[] { 659.25f, 987.77f, 1318.5f }, 0.045f, 0.32f, 0.42f);
            _clipCache["flip_5"] = BuildArpeggioClip("flip_5", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.045f, 0.52f, 0.52f);
            _clipCache["flip_6"] = BuildArpeggioClip("flip_6", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1567.98f, 2093f }, 0.042f, 0.72f, 0.62f);

            _clipCache["charge"] = BuildToneClip("charge", 0.14f, t =>
                Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 620f, t / 0.14f) * t) * Mathf.Exp(-t * 14f) * 0.3f);

            _clipCache["motor"] = BuildToneClip("motor", 0.5f, t =>
                (Mathf.Sin(2f * Mathf.PI * 112f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 224f * t) * 0.2f) * 0.18f);

            _loopSource.clip = _clipCache["motor"];
            _loopSource.Play();
        }

        public void SetMotorHum(float intensity)
        {
            if (_loopSource == null) return;
            float target = _muted ? 0f : Mathf.Clamp01(intensity) * 0.24f;
            _loopSource.volume = Mathf.Lerp(_loopSource.volume, target, Time.unscaledDeltaTime * 12f);
            _loopSource.pitch = Mathf.Lerp(0.85f, 1.32f, Mathf.Clamp01(intensity));
        }

        public void PlayClick() => PlayClip("click", 0.8f, UnityEngine.Random.Range(0.96f, 1.05f));
        public void PlayDrop() => PlayClip("drop", 0.85f, 1f);
        public void PlayGrab() => PlayClip("grab", 0.9f, 1f);
        public void PlayCollect() => PlayClip("collect", 0.9f, UnityEngine.Random.Range(0.97f, 1.06f));
        public void PlayUpgrade() => PlayClip("upgrade", 0.95f, 1f);
        public void PlayCrit() => PlayClip("crit", 1.0f, 1f);
        public void PlayVictory() => PlayClip("victory", 1.0f, 1f);
        public void PlayCharge(float progress) => PlayClip("charge", 0.7f, Mathf.Lerp(0.85f, 1.65f, progress));
        public void PlayBurst(int rarity) => PlayClip($"burst_{Mathf.Clamp(rarity, 3, 6)}", 1.0f, 1f);
        public void PlayFlip(int rarity) => PlayClip($"flip_{Mathf.Clamp(rarity, 3, 6)}", 0.9f, 1f);

        private void PlayClip(string key, float volume, float pitch)
        {
            if (_muted || _sfxSource == null) return;
            if (!_clipCache.TryGetValue(key, out var clip) || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
        }

        private AudioClip BuildToneClip(string name, float duration, Func<float, float> sampleFunc)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = Mathf.Clamp(sampleFunc(t), -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip BuildArpeggioClip(string name, float[] freqs, float step, float tailDur, float gain)
        {
            float totalDur = freqs.Length * step + tailDur;
            int count = Mathf.RoundToInt(totalDur * SampleRate);
            float[] data = new float[count];
            for (int n = 0; n < freqs.Length; n++)
            {
                float start = n * step;
                int startIdx = Mathf.RoundToInt(start * SampleRate);
                float freq = freqs[n];
                for (int i = startIdx; i < count; i++)
                {
                    float dt = (float)(i - startIdx) / SampleRate;
                    float env = Mathf.Min(1f, dt / 0.008f) * Mathf.Exp(-dt * (5.5f / Mathf.Max(0.25f, tailDur)));
                    float wave = Mathf.Sin(2f * Mathf.PI * freq * dt) * 0.72f + Mathf.Sin(2f * Mathf.PI * freq * 2f * dt) * 0.22f;
                    data[i] += wave * env * gain * 0.55f;
                }
            }
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip BuildBurstClip(string name, int rarity)
        {
            float dur = rarity >= 6 ? 1.15f : rarity == 5 ? 0.85f : 0.55f;
            int count = Mathf.RoundToInt(dur * SampleRate);
            float[] data = new float[count];
            var rng = new System.Random(rarity * 7919);

            float[] chord = rarity >= 6
                ? new[] { 261.63f, 329.63f, 392.00f, 523.25f, 659.25f, 1046.5f }
                : rarity == 5
                    ? new[] { 293.66f, 440.00f, 587.33f, 880.00f }
                    : rarity == 4
                        ? new[] { 329.63f, 493.88f, 659.25f }
                        : new[] { 392.00f, 587.33f };

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                // 低频次声冲击波
                float subF = Mathf.Lerp(150f, 38f, Mathf.Clamp01(t / 0.28f));
                float sub = Mathf.Sin(2f * Mathf.PI * subF * t) * Mathf.Exp(-t * 9f) * (rarity >= 5 ? 0.65f : 0.45f);
                // 爆裂噪声脉冲
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 22f) * 0.35f;
                // 钟琴光柱和弦
                float chime = 0f;
                for (int k = 0; k < chord.Length; k++)
                {
                    float dt = t - k * 0.025f;
                    if (dt > 0f)
                        chime += Mathf.Sin(2f * Mathf.PI * chord[k] * dt) * Mathf.Exp(-dt * (3.2f / dur)) * 0.18f;
                }
                data[i] = Mathf.Clamp(sub + noise + chime, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
