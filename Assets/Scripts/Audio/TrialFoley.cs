using UnityEngine;

namespace CatchDoll.Audio
{
    /// <summary>片尾的非音乐声效。以同一条时间轴触发，沿用 AudioListener 的主音量。</summary>
    public sealed class TrialFoley : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip wind, bolt, click;
        private float roomAt, gunAt, cutAt;
        private int cue;

        public void Begin(float room, float gun, float cut)
        {
            roomAt = room; gunAt = gun; cutAt = cut;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            wind = Noise("门后气流", 2.6f, .032f, 1.55f);
            bolt = Noise("重门落锁", 1.45f, .15f, .004f);
            click = Noise("金属轻响", .22f, .91f, .002f);
        }

        public void Sample(float t)
        {
            if (cue == 0 && t >= roomAt-1.6f) { source.PlayOneShot(wind,.86f); cue++; }
            if (cue == 1 && t >= roomAt+2.65f) { source.PlayOneShot(bolt,.46f); cue++; }
            if (cue == 2 && t >= roomAt+5.04f) { source.PlayOneShot(bolt); cue++; }
            if (cue == 3 && t >= gunAt+.44f) { source.PlayOneShot(click,.52f); cue++; }
            if (cue == 4 && t >= gunAt+1.24f) { source.PlayOneShot(click,.74f); cue++; }
            if (cue == 5 && t >= cutAt-.08f) { source.PlayOneShot(bolt,.88f); cue++; }
        }

        private static AudioClip Noise(string name, float length, float cutoff, float attack)
        {
            const int rate = 24000;
            var random = new System.Random(127);
            var samples = new float[(int)(length*rate)];
            var clip = AudioClip.Create(name,samples.Length,1,rate,false);
            float low=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate;
                low += cutoff*((float)random.NextDouble()*2-1-low);
                float envelope=Mathf.Min(1,t/attack)*Mathf.Exp(-6*Mathf.Max(0,t-attack)/(length-attack));
                float sample=low*(cutoff<.1f?1.7f:.56f);
                if (attack<.01f)
                {
                    sample += .39f*Mathf.Sin(t*(430-65*t))*Mathf.Exp(-4*t);
                    sample += .14f*Mathf.Sin(t*1456)*Mathf.Exp(-14*t);
                }
                samples[i] = sample*envelope;
            }
            clip.SetData(samples,0);
            return clip;
        }

        void OnDestroy()
        {
            if(wind) Destroy(wind);
            if(bolt) Destroy(bolt);
            if(click) Destroy(click);
        }
    }
}
