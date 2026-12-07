using UnityEngine;

namespace LastLight
{
    /// Builds simple sounds in code, used when no audio file is assigned.
    public static class ProceduralSfx
    {
        static AudioClip s_shot, s_empty, s_ricochet;

        public static AudioClip Shot => s_shot != null ? s_shot : (s_shot = Make("Gunshot", 0.45f, GenShot));
        public static AudioClip Empty => s_empty != null ? s_empty : (s_empty = Make("EmptyClick", 0.08f, Click));
        public static AudioClip Ricochet => s_ricochet != null ? s_ricochet : (s_ricochet = Make("Ricochet", 0.35f, Rico));

        delegate float Gen(float t, System.Random r);

        static AudioClip Make(string name, float seconds, Gen gen)
        {
            int rate = 44100;
            int n = Mathf.RoundToInt(seconds * rate);
            var data = new float[n];
            var rnd = new System.Random(name.GetHashCode());
            float max = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                data[i] = gen((float)i / rate, rnd);
                max = Mathf.Max(max, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < n; i++) data[i] = data[i] / max * 0.9f;
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float GenShot(float t, System.Random r)
        {
            float noise = (float)(r.NextDouble() * 2 - 1);
            float crack = noise * Mathf.Exp(-t * 55f);
            float body = noise * 0.5f * Mathf.Exp(-t * 9f);
            float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f);
            return crack + body + thump;
        }

        static float Click(float t, System.Random r)
        {
            float noise = (float)(r.NextDouble() * 2 - 1);
            return noise * Mathf.Exp(-t * 180f) + Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 90f) * 0.5f;
        }

        static float Rico(float t, System.Random r)
        {
            float f = Mathf.Lerp(3200f, 1400f, t / 0.35f);
            return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 9f) * 0.6f + (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-t * 60f) * 0.4f;
        }
    }
}
