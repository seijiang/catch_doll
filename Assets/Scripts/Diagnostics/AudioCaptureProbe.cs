using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CatchDoll.Diagnostics
{
    /// <summary>
    /// 开发/验收用音频采集器：在 Play 中挂到带 AudioListener 的物体上（或任意有 OnAudioFilterRead 的节点），
    /// Begin(name) → 触发游戏音效 → End(name)，把主混音录成 16-bit 立体声 WAV 写到 Assets/Screenshots/audio/。
    /// 用于给独立评审提供「实际听感」证据（文件/时长/峰值/RMS）。只在验收时手动添加，不参与运行逻辑。
    /// </summary>
    public class AudioCaptureProbe : MonoBehaviour
    {
        private readonly List<float> _samples = new List<float>(48000 * 8);
        private readonly object _lock = new object();
        private bool _recording;
        private int _channels = 2;

        public void Begin()
        {
            lock (_lock) { _samples.Clear(); _recording = true; }
        }

        public string End(string name)
        {
            lock (_lock) { _recording = false; }
            float[] data;
            lock (_lock) { data = _samples.ToArray(); }
            int channels = Mathf.Max(1, _channels);
            int sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            int frames = data.Length / channels;
            float peak = 0f; double sumSq = 0;
            for (int i = 0; i < data.Length; i++) { float a = Mathf.Abs(data[i]); if (a > peak) peak = a; sumSq += data[i] * data[i]; }
            float rms = data.Length > 0 ? Mathf.Sqrt((float)(sumSq / data.Length)) : 0f;
            string dir = Path.Combine(Application.dataPath, "Screenshots", "audio");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".wav");
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int dataBytes = data.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)channels);
                bw.Write(sampleRate);
                bw.Write(sampleRate * channels * 2);
                bw.Write((short)(channels * 2));
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < data.Length; i++)
                {
                    float v = Mathf.Clamp(data[i], -1f, 1f);
                    bw.Write((short)Mathf.RoundToInt(v * 32767f));
                }
            }
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}: {1:F2}s {2}ch {3}Hz peak={4:F3} ({5:F1} dBFS) rms={6:F4} ({7:F1} dBFS) path={8}",
                name, frames / (float)sampleRate, channels, sampleRate, peak, 20f * Mathf.Log10(Mathf.Max(1e-6f, peak)), rms, 20f * Mathf.Log10(Mathf.Max(1e-6f, rms)), path);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_recording) return;
            _channels = channels;
            lock (_lock)
            {
                if (!_recording) return;
                for (int i = 0; i < data.Length; i++)
                {
                    if (_samples.Count >= 48000 * 2 * 20) break;
                    _samples.Add(data[i]);
                }
            }
        }
    }
}
