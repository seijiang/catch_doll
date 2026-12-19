using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CatchDoll.Diagnostics
{
    /// <summary>
    /// 开发/验收用自动取帧器：在 Play 中手动 AddComponent 后调用 StartSequence(prefix, count, interval, startDelay)，
    /// 以真实时间间隔调用 ScreenCapture.CaptureScreenshot 把连续帧写入 Assets/Screenshots/（文件名带帧序）。
    /// 只影响截图，不改玩法状态；用于给独立评审提供开卡/弹层/开始页的逐帧证据。
    /// </summary>
    public class ArtCaptureProbe : MonoBehaviour
    {
        public bool IsBusy { get; private set; }
        public string LastFolder { get; private set; }
        private readonly List<string> _files = new List<string>();

        public void StartSequence(string prefix, int count, float intervalSeconds, float startDelaySeconds = 0f)
        {
            if (IsBusy) return;
            StartCoroutine(Run(prefix, count, intervalSeconds, startDelaySeconds));
        }

        private IEnumerator Run(string prefix, int count, float interval, float startDelay)
        {
            IsBusy = true;
            LastFolder = Path.Combine(Application.dataPath, "Screenshots");
            Directory.CreateDirectory(LastFolder);
            if (startDelay > 0f) yield return new WaitForSecondsRealtime(startDelay);
            for (int i = 0; i < count; i++)
            {
                string path = Path.Combine(LastFolder, prefix + "_" + i.ToString("00") + ".png");
                ScreenCapture.CaptureScreenshot(path, 1);
                _files.Add(path);
                yield return new WaitForSecondsRealtime(interval);
            }
            IsBusy = false;
        }
    }
}
