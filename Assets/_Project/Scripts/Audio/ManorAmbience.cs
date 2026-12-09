using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Quiet 3D atmosphere in every manor floor (scenes "Manor_..."), created automatically on scene load:
    /// - rain on the outside walls that comes and goes (with distant thunder while it rains), muffled in the basement;
    /// - crickets from time to time, near the walls;
    /// - wood creaks from time to time somewhere in the house;
    /// - a knock sound when a loose object falls or is hit (ImpactSound added to every free Rigidbody).
    /// All sounds are fully 3D (spatialBlend = 1) and low, for the atmosphere only.
    /// Clips: Resources/Ambience.
    /// </summary>
    public class ManorAmbience : MonoBehaviour
    {
        [Header("Volumes (low: atmosphere only)")]
        [Range(0f, 1f)] public float rainVolume = 0f;   // 0 = no rain (and no thunder)
        [Range(0f, 1f)] public float thunderVolume = 0.3f;
        [Range(0f, 1f)] public float cricketVolume = 0.12f;
        [Range(0f, 1f)] public float creakVolume = 0.18f;
        [Range(0f, 1f)] public float impactVolume = 0.35f;

        private static ManorAmbience s_instance;
        private AudioClip _rain, _thunder;
        private AudioClip[] _crickets, _creaks, _impacts;
        private readonly List<AudioSource> _rainSources = new List<AudioSource>();
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private int _poolIndex;
        private Bounds _house;
        private bool _underground;
        private float _rainLevel, _rainTarget, _nextRainChange, _nextThunder, _nextCricket, _nextCreak;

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
            if (s_instance != null && s_instance.gameObject.scene == scene) return;
            var go = new GameObject("Manor Ambience (runtime)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<ManorAmbience>();
        }

        /// <summary>Plays a short 3D sound at a point (pooled sources). Used by ImpactSound.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch = 1f, float maxDistance = 12f)
        {
            if (s_instance == null || clip == null) return;
            var s = s_instance.NextPooled();
            s.transform.position = position;
            s.maxDistance = maxDistance;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
        }

        public static AudioClip RandomImpact => s_instance != null ? Pick(s_instance._impacts) : null;
        public static float ImpactVolume => s_instance != null ? s_instance.impactVolume : 0f;

        private void Awake()
        {
            s_instance = this;
            _rain = Resources.Load<AudioClip>("Ambience/Ambience_Rain_Loop");
            _thunder = Resources.Load<AudioClip>("Ambience/Ambience_Thunder");
            _crickets = Load("Ambience_Cricket_0");
            _creaks = Load("Ambience_Creak_0");
            _impacts = Load("Impact_Wood_0");
            _underground = gameObject.scene.name.Contains("Basement");

            _house = FindHouseBounds();
            for (int i = 0; i < 6; i++) _pool.Add(MakeSource("One shot " + (i + 1), 1f, 14f));
            // no rain inside the manor any more (its hiss came and went at random): only creaks, crickets, impacts
            if (_rain != null && rainVolume > 0f) BuildRain();

            float now = Time.time;
            _rainTarget = Random.value < 0.6f ? 1f : 0f; // often raining when arriving
            _rainLevel = _rainTarget;
            _nextRainChange = now + Random.Range(60f, 150f);
            _nextThunder = now + Random.Range(15f, 40f);
            _nextCricket = now + Random.Range(4f, 12f);
            _nextCreak = now + Random.Range(10f, 25f);
        }

        private void Start()
        {
            // knock sounds on the loose objects of this floor (not the player, the monsters or carried items)
            foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (rb.isKinematic || rb.GetComponentInParent<CharacterController>() != null) continue;
                if (rb.GetComponentInParent<MonsterBase>() != null || rb.GetComponent<ImpactSound>() != null) continue;
                rb.gameObject.AddComponent<ImpactSound>();
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
        }

        private void Update()
        {
            float now = Time.time;

            // rain comes and goes: IF it is time THEN switch between raining / dry, with a slow fade
            if (now >= _nextRainChange)
            {
                _rainTarget = _rainTarget > 0.5f ? 0f : 1f;
                _nextRainChange = now + (_rainTarget > 0.5f ? Random.Range(90f, 200f) : Random.Range(60f, 140f));
            }
            _rainLevel = Mathf.MoveTowards(_rainLevel, _rainTarget, Time.deltaTime / 10f);
            float rv = rainVolume * _rainLevel * (_underground ? 0.35f : 1f);
            foreach (var s in _rainSources) s.volume = rv;

            if (_thunder != null && rainVolume > 0f && _rainLevel > 0.7f && now >= _nextThunder)
            {
                _nextThunder = now + Random.Range(35f, 90f);
                Vector3 far = _house.center + Random.onUnitSphere.Flat().normalized * (_house.extents.magnitude + 15f) + Vector3.up * 10f;
                PlayAt(_thunder, far, thunderVolume * (_underground ? 0.4f : 1f), Random.Range(0.85f, 1.05f), 80f);
            }

            if (now >= _nextCricket)
            {
                _nextCricket = now + Random.Range(10f, 25f);
                PlayAt(Pick(_crickets), PointNearWall(0.2f), cricketVolume, Random.Range(0.9f, 1.1f), 10f);
            }

            if (now >= _nextCreak)
            {
                _nextCreak = now + Random.Range(18f, 40f);
                PlayAt(Pick(_creaks), PointInside(Random.value < 0.5f ? 0.1f : 2.4f), creakVolume, Random.Range(0.8f, 1.15f), 14f);
            }
        }

        // ---------- helpers ----------

        private void BuildRain()
        {
            // one looping source in the middle of each outside wall
            Vector3 c = _house.center, e = _house.extents;
            float y = _house.min.y + 1.6f;
            var points = new[]
            {
                new Vector3(c.x, y, _house.min.z), new Vector3(c.x, y, _house.max.z),
                new Vector3(_house.min.x, y, c.z), new Vector3(_house.max.x, y, c.z),
            };
            for (int i = 0; i < points.Length; i++)
            {
                var s = MakeSource("Rain " + (i + 1), 1f, Mathf.Max(e.x, e.z) + 4f);
                s.transform.position = points[i];
                s.clip = _rain;
                s.loop = true;
                s.volume = 0f;
                s.time = Random.Range(0f, _rain.length * 0.9f); // not all in phase
                if (_underground) s.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 700f;
                s.Play();
                _rainSources.Add(s);
            }
        }

        private AudioSource MakeSource(string n, float spatial, float maxDistance)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
            return s;
        }

        private AudioSource NextPooled()
        {
            var s = _pool[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _pool.Count;
            return s;
        }

        private Vector3 PointNearWall(float height)
        {
            // a point just inside one of the outside walls
            float t = Random.value;
            Vector3 p;
            switch (Random.Range(0, 4))
            {
                case 0: p = new Vector3(Mathf.Lerp(_house.min.x, _house.max.x, t), 0f, _house.min.z + 0.5f); break;
                case 1: p = new Vector3(Mathf.Lerp(_house.min.x, _house.max.x, t), 0f, _house.max.z - 0.5f); break;
                case 2: p = new Vector3(_house.min.x + 0.5f, 0f, Mathf.Lerp(_house.min.z, _house.max.z, t)); break;
                default: p = new Vector3(_house.max.x - 0.5f, 0f, Mathf.Lerp(_house.min.z, _house.max.z, t)); break;
            }
            p.y = _house.min.y + height;
            return p;
        }

        private Vector3 PointInside(float height) =>
            new Vector3(Random.Range(_house.min.x, _house.max.x), _house.min.y + height, Random.Range(_house.min.z, _house.max.z));

        private Bounds FindHouseBounds()
        {
            // the manor's walls: the "Manoir" object of the floor, else every renderer of the scene
            var root = GameObject.Find("Manoir");
            var renderers = root != null ? root.GetComponentsInChildren<Renderer>() : FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            bool any = false;
            var b = new Bounds();
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r.bounds.size.magnitude > 200f) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(Vector3.zero, new Vector3(20f, 3f, 20f));
            return b;
        }

        private static AudioClip[] Load(string prefix)
        {
            var list = new List<AudioClip>();
            for (int i = 1; i <= 9; i++)
            {
                var c = Resources.Load<AudioClip>("Ambience/" + prefix + i);
                if (c == null) break;
                list.Add(c);
            }
            return list.ToArray();
        }

        private static AudioClip Pick(AudioClip[] clips) =>
            clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];
    }

    internal static class VectorFlatExt
    {
        public static Vector3 Flat(this Vector3 v) { v.y = 0f; return v.sqrMagnitude < 0.0001f ? Vector3.forward : v; }
    }
}
