using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Scary sounds played at random around the player on every manor floor (scenes "Manor_..."),
    /// created automatically on scene load: whispers, breaking glass, knocks on a door, a shrill violin note.
    /// Clips: Resources/SonsAmbiants/&lt;Category&gt;/. In a category, IF some files start with "choix_"
    /// THEN only those are played, ELSE all the files of the folder are.
    /// All sounds are 3D (spatialBlend = 1): they come from a point a few metres away from the player.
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
            public bool onWall;          // knocks: the sound comes from the nearest wall
            [HideInInspector] public AudioClip[] clips;
        }

        [Header("Time between two sounds (s)")]
        public float minDelay = 18f;
        public float maxDelay = 40f;
        public float firstDelay = 10f;

        public Category[] categories =
        {
            new Category { folder = "Chuchotements", volume = 0.55f, minDistance = 1.5f, maxDistance = 4f, weight = 1.2f },
            new Category { folder = "Verre", volume = 0.7f, minDistance = 5f, maxDistance = 10f, weight = 1f },
            new Category { folder = "Coups_Porte", volume = 0.75f, minDistance = 4f, maxDistance = 9f, weight = 1f, onWall = true },
            new Category { folder = "Violon", volume = 0.5f, minDistance = 3f, maxDistance = 7f, weight = 0.8f },
        };

        private const string Root = "SonsAmbiants/";
        private AudioSource _source;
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
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Logarithmic;
            _source.minDistance = 1.5f;
            _source.maxDistance = 20f;
            _source.dopplerLevel = 0f;
            _next = Time.time + firstDelay;
            Debug.Log("[SonsAmbiants] " + string.Join(", ", categories.Select(c => $"{c.folder}={c.clips.Length}")));
        }

        private void Update()
        {
            if (Time.time < _next) return;
            // IF a cutscene / screamer / quiz is running THEN wait a little, ELSE play a sound
            if (PlayerLock.IsLocked || PaintingQuiz.IsOpen || _source.isPlaying) { _next = Time.time + 3f; return; }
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

            _source.transform.position = PointAround(head, cat);
            _source.volume = cat.volume;
            _source.pitch = Random.Range(0.92f, 1.06f);
            _source.clip = clip;
            _source.Play();
        }

        // a point around the player (mostly behind or beside him: scarier), inside the house when possible
        private static Vector3 PointAround(Transform head, Category cat)
        {
            Vector3 flat = head.forward; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            float angle = Random.Range(70f, 290f) * (Random.value < 0.5f ? 1f : -1f);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * flat.normalized;
            float dist = Random.Range(cat.minDistance, cat.maxDistance);
            Vector3 from = head.position;
            // IF a wall is closer than the chosen distance THEN the sound comes from the wall (behind it for knocks)
            if (Physics.Raycast(from, dir, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))
                return hit.point + (cat.onWall ? -hit.normal * 0.1f : hit.normal * 0.3f);
            if (cat.onWall && Physics.Raycast(from, dir, out hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point - hit.normal * 0.1f;
            return from + dir * dist + Vector3.up * Random.Range(-0.4f, 0.3f);
        }
    }
}
