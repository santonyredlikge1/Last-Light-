using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Sons provisoires générés par code (aucun son de porte dans les assets importés) :
    /// grincement d'ouverture, claquement de fermeture, poignée verrouillée, clé ramassée.
    /// À remplacer par de vrais enregistrements si l'équipe en trouve (mêmes noms de fichiers = rien à rebrancher).
    /// </summary>
    public static class ManoirSons
    {
        public const string Dir = "Assets/_Project/Audio/Generated";
        const int Rate = 44100;

        public static AudioClip Grincement => Get("SFX_Porte_Grincement", Creak);
        public static AudioClip Fermeture => Get("SFX_Porte_Fermeture", Slam);
        public static AudioClip Verrouillee => Get("SFX_Porte_Verrouillee", Rattle);
        public static AudioClip Cle => Get("SFX_Cle", Jingle);

        [MenuItem("Last Light/Manoir intérieur/Régénérer les sons")]
        public static void Regenerate()
        {
            foreach (var n in new[] { "SFX_Porte_Grincement", "SFX_Porte_Fermeture", "SFX_Porte_Verrouillee", "SFX_Cle" })
                AssetDatabase.DeleteAsset($"{Dir}/{n}.wav");
            _ = Grincement; _ = Fermeture; _ = Verrouillee; _ = Cle;
            Debug.Log("[Manoir] Sons générés dans " + Dir);
        }

        static AudioClip Get(string name, Func<float[]> synth)
        {
            string path = $"{Dir}/{name}.wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) return clip;
            Directory.CreateDirectory(Dir);
            WriteWav(path, synth());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // ------------------------------------------------------------------ synthèse
        static System.Random rng;
        static float Rand() => (float)(rng.NextDouble() * 2 - 1);

        /// <summary>Résonateur à deux pôles (filtre passe-bande simple).</summary>
        class Reso
        {
            readonly float a1, a2, g; float y1, y2;
            public Reso(float freq, float q) { float w = 2 * Mathf.PI * freq / Rate, r = Mathf.Exp(-Mathf.PI * freq / (q * Rate)); a1 = 2 * r * Mathf.Cos(w); a2 = -r * r; g = 1 - r; }
            public float Step(float x) { float y = g * x + a1 * y1 + a2 * y2; y2 = y1; y1 = y; return y; }
        }

        // grincement : frottement « stick-slip » = train d'impulsions de cadence irrégulière dans des résonances de bois
        static float[] Creak()
        {
            rng = new System.Random(7);
            int n = (int)(1.1f * Rate); var s = new float[n];
            var r1 = new Reso(520, 18); var r2 = new Reso(1150, 22); var r3 = new Reso(2300, 25);
            float phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float rate = 35 + 55 * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 2.1f + 1) + 30 * t; // cadence qui varie
                rate = Mathf.Max(18, rate + 8 * Rand());
                phase += rate / Rate;
                float x = 0; if (phase >= 1) { phase -= 1; x = 1 + 0.4f * Rand(); }
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f)) * (0.6f + 0.4f * Mathf.PerlinNoise(t * 12, 3));
                s[i] = env * (r1.Step(x) * 1.0f + r2.Step(x) * 0.6f + r3.Step(x) * 0.25f) * 6f + env * 0.01f * Rand();
            }
            return Normalize(s, 0.8f);
        }

        // fermeture : coup sourd du battant + clic du pêne
        static float[] Slam()
        {
            rng = new System.Random(11);
            int n = (int)(0.6f * Rate); var s = new float[n];
            var body = new Reso(95, 6); var wood = new Reso(260, 8); var click = new Reso(3200, 30);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float hit = t < 0.012f ? Rand() * (1 - t / 0.012f) : 0;
                float latchT = t - 0.07f;
                float latch = latchT >= 0 && latchT < 0.004f ? Rand() : 0;
                s[i] = body.Step(hit) * 3f + wood.Step(hit) * 1.5f + click.Step(latch) * 1.2f;
            }
            return Normalize(s, 0.9f);
        }

        // porte verrouillée : poignée secouée, trois chocs métalliques contre la gâche
        static float[] Rattle()
        {
            rng = new System.Random(23);
            int n = (int)(0.55f * Rate); var s = new float[n];
            var m1 = new Reso(1800, 35); var m2 = new Reso(2950, 40); var thud = new Reso(150, 7);
            float[] hits = { 0.02f, 0.17f, 0.30f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, x = 0;
                foreach (var h in hits) if (t >= h && t < h + 0.006f) x += Rand() * (1 - (t - h) / 0.006f);
                s[i] = m1.Step(x) * 1.2f + m2.Step(x) * 0.8f + thud.Step(x) * 2.5f;
            }
            return Normalize(s, 0.85f);
        }

        // clé ramassée : petit tintement métallique (partiels inharmoniques qui décroissent)
        static float[] Jingle()
        {
            rng = new System.Random(5);
            int n = (int)(0.7f * Rate); var s = new float[n];
            float[] f = { 2480, 3710, 5150, 6890 }; float[] a = { 1f, 0.6f, 0.4f, 0.2f };
            float[] starts = { 0f, 0.06f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, v = 0;
                foreach (var st in starts)
                {
                    float u = t - st; if (u < 0) continue;
                    for (int k = 0; k < f.Length; k++) v += a[k] * Mathf.Sin(2 * Mathf.PI * f[k] * (1 + st * 0.03f) * u) * Mathf.Exp(-u * (9 + 4 * k));
                    if (u < 0.003f) v += Rand() * 0.5f;
                }
                s[i] = v;
            }
            return Normalize(s, 0.6f);
        }

        static float[] Normalize(float[] s, float peak)
        {
            float m = 1e-6f; foreach (var v in s) m = Mathf.Max(m, Mathf.Abs(v));
            int fade = Rate / 200; // 5 ms de fondu à la fin (pas de clic)
            for (int i = 0; i < s.Length; i++) s[i] = s[i] / m * peak * Mathf.Clamp01((s.Length - 1 - i) / (float)fade);
            return s;
        }

        static void WriteWav(string path, float[] samples)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (var v in samples) w.Write((short)Mathf.Clamp(v * 32767f, -32768, 32767));
        }
    }
}
