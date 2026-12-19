using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CatchDoll.Diagnostics
{
    /// <summary>
    /// 轻量运行时帧时间探针（开发/验收用，不参与玩法、不改任何模拟状态）。
    /// 在 Play 中手动 AddComponent 后调用 Begin(phase)/End(phase) 读取真实帧时间分布：
    /// 平均/中位/P95/P99/最差帧、>33ms/>50ms 帧数、采样帧数、GC 次数。
    /// 只读采样 Time.unscaledDeltaTime，不申请 GC 以外资源；每帧一次 List.Add。
    /// </summary>
    public class RuntimePerfProbe : MonoBehaviour
    {
        private sealed class PhaseStats
        {
            public string name;
            public int frames;
            public float seconds;
            public float avgMs, p50Ms, p95Ms, p99Ms, maxMs;
            public int over33, over50, toolPauses;
            public int gc0, gc1, gc2;
        }

        private readonly List<float> _samples = new List<float>(1024);
        private readonly List<PhaseStats> _finished = new List<PhaseStats>();
        private string _phase;
        private float _phaseStart;
        private int _gc0, _gc1, _gc2;
        private bool _recording;

        public void BeginPhase(string name)
        {
            _samples.Clear();
            _phase = name;
            _phaseStart = Time.realtimeSinceStartup;
            _gc0 = System.GC.CollectionCount(0);
            _gc1 = System.GC.CollectionCount(1);
            _gc2 = System.GC.CollectionCount(2);
            _recording = true;
        }

        public string EndPhase()
        {
            _recording = false;
            var s = new PhaseStats { name = _phase ?? "?", frames = _samples.Count, gc0 = System.GC.CollectionCount(0) - _gc0, gc1 = System.GC.CollectionCount(1) - _gc1, gc2 = System.GC.CollectionCount(2) - _gc2 };
            s.seconds = Mathf.Max(0.0001f, Time.realtimeSinceStartup - _phaseStart);
            // 通过 Unity MCP 执行代码/截图时，编辑器主线程会被调试器暂停 0.3~0.9s，产生单帧长暂停，不是游戏卡顿。
            // 统计时把 >200ms 的帧单列 toolPauses（工具暂停），不混入 avg/p95/p99/max；其余真实帧全部计入。
            var kept = new List<float>(_samples.Count);
            foreach (float dt in _samples) { if (dt > 0.2f) s.toolPauses++; else kept.Add(dt); }
            if (kept.Count > 0)
            {
                var sorted = new List<float>(kept);
                sorted.Sort();
                double sum = 0;
                for (int i = 0; i < kept.Count; i++)
                {
                    float ms = kept[i] * 1000f; sum += ms;
                    if (ms > 33f) s.over33++;
                    if (ms > 50f) s.over50++;
                }
                s.avgMs = (float)(sum / kept.Count);
                s.p50Ms = sorted[Mathf.Clamp(Mathf.RoundToInt(sorted.Count * 0.50f) - 1, 0, sorted.Count - 1)] * 1000f;
                s.p95Ms = sorted[Mathf.Clamp(Mathf.RoundToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)] * 1000f;
                s.p99Ms = sorted[Mathf.Clamp(Mathf.RoundToInt(sorted.Count * 0.99f) - 1, 0, sorted.Count - 1)] * 1000f;
                s.maxMs = sorted[sorted.Count - 1] * 1000f;
            }
            _finished.Add(s);
            return Format(s);
        }

        private static string Format(PhaseStats s)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "{0}: frames={1} sec={2:F2} avg={3:F2}ms p50={4:F2}ms p95={5:F2}ms p99={6:F2}ms max={7:F2}ms >33ms={8} >50ms={9} GC={10}/{11}/{12} toolPauses={13}",
                s.name, s.frames - s.toolPauses, s.seconds, s.avgMs, s.p50Ms, s.p95Ms, s.p99Ms, s.maxMs, s.over33, s.over50, s.gc0, s.gc1, s.gc2, s.toolPauses);
        }

        public string GetAllReports()
        {
            var lines = new List<string>();
            for (int i = 0; i < _finished.Count; i++) lines.Add(Format(_finished[i]));
            return string.Join("\n", lines);
        }

        public void Clear()
        {
            _finished.Clear();
            _samples.Clear();
            _recording = false;
        }

        private void Update()
        {
            if (_recording) _samples.Add(Time.unscaledDeltaTime);
        }
    }
}
