using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Scary sounds played at random around the player on every manor floor (scenes "Manor_..."),
    /// created automatically on scene load: whispers, breaking glass, knocks on a door.
    /// Clips: Resources/SonsAmbiants/&lt;Category&gt;/. In a category, IF some files start with "choix_"
    /// THEN only those are played, ELSE all the files of the folder are.
    /// All sounds are 3D (spatialBlend = 1), from 5-11 m away in a random direction; each part of a sound
    /// (each knock, each crash) comes from another direction.
    /// </summary>
    public class RandomScareSounds : MonoBehaviour
    {
        [System.Serializable]
        public class Category
        {
            public string folder;
            [Range(0f, 1f)] public float volume = 0.6f;
            public float minDistance = 3f, maxDistance = 8f;
            public float weight = 1f;
            [HideInInspector] public AudioClip[] clips;
        }

        [Header("Time between two sounds (s)")]
        public float minDelay = 18f;
        public float maxDelay = 40f;
        public float firstDelay = 10f;

        public Category[] categories =
        {
            new Category { folder = "Chuchotements", volume = 0.9f, minDistance = 5f, maxDistance = 9f, weight = 1f },
            new Category { folder = "Verre", volume = 1f, minDistance = 6f, maxDistance = 11f, weight = 1f },
            new Category { folder = "Coups_Porte", volume = 1f, minDistance = 6f, maxDistance = 11f, weight = 1f },
        };

        [Header("Parts of a sound (knocks...): each part comes from another place")]
        [Tooltip("A silence at least this long (s) separates two parts of a sound.")]
        public float partGap = 0.2f;
        [Tooltip("Below this level (0-1) the sound is considered silent.")]
        public float silenceLevel = 0.03f;

        private const string Root = "SonsAmbiants/";
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private int _poolIndex;
        private float _busyUntil;
        private readonly Dictionary<AudioClip, List<(AudioClip part, float start)>> _parts = new Dictionary<AudioClip, List<(AudioClip, float)>>();
        private float _next;
        private int _lastCategory = -1;
        private AudioClip _lastClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !scene.name.StartsWith("Manor_")) return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<RandomScareSounds>() != null) return;
            var go = new GameObject("Random Scare Sounds (runtime)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<RandomScareSounds>();
        }

        private void Awake()
        {
            foreach (var c in categories)
            {
                var all = Resources.LoadAll<AudioClip>(Root + c.folder);
                var chosen = all.Where(a => a.name.ToLowerInvariant().StartsWith("choix_")).ToArray();
                c.clips = chosen.Length > 0 ? chosen : all;
            }
            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject("Scare source " + (i + 1));
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;              // 3D: heard from where it is (left / right / behind)
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 5f;               // still loud at 5-11 m
                src.maxDistance = 30f;
                src.dopplerLevel = 0f;
                src.spread = 0f;
                _pool.Add(src);
            }
            _next = Time.time + firstDelay;
            Debug.Log("[SonsAmbiants] " + string.Join(", ", categories.Select(c => $"{c.folder}={c.clips.Length}")));
        }

        private void Update()
        {
            if (Time.time < _next) return;
            // IF a cutscene / screamer / quiz is running THEN wait a little, ELSE play a sound
            if (PlayerLock.IsLocked || PaintingQuiz.IsOpen || Time.time < _busyUntil) { _next = Time.time + 3f; return; }
            _next = Time.time + Random.Range(minDelay, maxDelay);
            PlayRandom();
        }

        private void PlayRandom()
        {
            var head = PlayerTracker.Head;
            if (head == null) return;
            var usable = Enumerable.Range(0, categories.Length).Where(i => categories[i].clips != null && categories[i].clips.Length > 0).ToList();
            if (usable.Count == 0) return;
            // not the same category twice in a row (when there is a choice)
            if (usable.Count > 1) usable.Remove(_lastCategory);
            float total = usable.Sum(i => categories[i].weight);
            float r = Random.value * total;
            int pick = usable[usable.Count - 1];
            foreach (int i in usable) { r -= categories[i].weight; if (r <= 0f) { pick = i; break; } }
            var cat = categories[pick];
            _lastCategory = pick;

            var clip = cat.clips[Random.Range(0, cat.clips.Length)];
            if (cat.clips.Length > 1 && clip == _lastClip) clip = cat.clips[(System.Array.IndexOf(cat.clips, clip) + 1) % cat.clips.Length];
            _lastClip = clip;

            // each part of the sound (each knock, each crash...) comes from another random place around the player
            var parts = PartsOf(clip);
            float pitch = Random.Range(0.94f, 1.05f);
            double t0 = AudioSettings.dspTime + 0.05;
            Vector3 lastDir = Vector3.zero;
            foreach (var (part, start) in parts)
            {
                var src = _pool[_poolIndex];
                _poolIndex = (_poolIndex + 1) % _pool.Count;
                src.Stop();
                src.transform.position = PointAround(head, cat, ref lastDir);
                src.clip = part;
                src.volume = cat.volume;
                src.pitch = pitch;
                src.PlayScheduled(t0 + start / pitch);
            }
            _busyUntil = Time.time + clip.length / pitch + 0.5f;
        }

        /// <summary>
        /// Cuts a clip into its parts (separated by silences of at least partGap s). IF the samples cannot be read
        /// THEN the whole clip is one part.
        /// </summary>
        private List<(AudioClip, float)> PartsOf(AudioClip clip)
        {
            if (_parts.TryGetValue(clip, out var cached)) return cached;
            var list = new List<(AudioClip, float)>();
            int ch = Mathf.Max(1, clip.channels), freq = clip.frequency, frames = clip.samples;
            var data = new float[frames * ch];
            bool ok = clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.GetData(data, 0);
            if (ok)
            {
                int gap = Mathf.RoundToInt(partGap * freq), pad = Mathf.RoundToInt(0.03f * freq);
                int start = -1, lastLoud = -1;
                for (int f = 0; f < frames; f++)
                {
                    float a = 0f;
                    for (int c = 0; c < ch; c++) a = Mathf.Max(a, Mathf.Abs(data[f * ch + c]));
                    if (a < silenceLevel) continue;
                    if (start < 0) start = f;
                    else if (f - lastLoud > gap) { AddPart(list, clip, data, ch, freq, start, lastLoud + gap / 2, pad); start = f; }
                    lastLoud = f;
                }
                if (start >= 0) AddPart(list, clip, data, ch, freq, start, frames, pad);
            }
            if (list.Count == 0) list.Add((clip, 0f));
            _parts[clip] = list;
            return list;
        }

        private static void AddPart(List<(AudioClip, float)> list, AudioClip clip, float[] data, int ch, int freq, int from, int to, int pad)
        {
            from = Mathf.Max(0, from - pad);
            to = Mathf.Min(clip.samples, to);
            int n = to - from;
            if (n <= 0) return;
            var part = AudioClip.Create($"{clip.name}_part{list.Count + 1}", n, ch, freq, false);
            var buf = new float[n * ch];
            System.Array.Copy(data, from * ch, buf, 0, n * ch);
            part.SetData(buf, 0);
            list.Add((part, (float)from / freq));
        }

        // a point far enough around the player, in any direction, never the same side as the previous part
        private static Vector3 PointAround(Transform head, Category cat, ref Vector3 lastDir)
        {
            Vector3 dir = Vector3.forward;
            for (int i = 0; i < 6; i++)
            {
                dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                if (lastDir == Vector3.zero || Vector3.Angle(dir, lastDir) > 70f) break;
            }
            lastDir = dir;
            float dist = Random.Range(cat.minDistance, cat.maxDistance);
            return head.position + dir * dist + Vector3.up * Random.Range(-0.5f, 0.5f);
        }
    }
}
