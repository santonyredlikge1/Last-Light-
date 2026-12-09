using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Footstep sounds based on the distance walked (works for the XR rig and the PC test player).
    /// Each step plays on its own voice (3 alternating AudioSources) so a step is never cut by the next one,
    /// with a light echo + reverb. Teleports (big jumps) don't make steps.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        [Tooltip("What moves when the player walks (XR: the camera / head; PC: the player root). Empty = this object.")]
        [SerializeField] private Transform tracked;
        [Tooltip("Template for the step voices (volume, 2D/3D...).")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] steps;
        [SerializeField] private float stepDistance = 1.0f;
        [SerializeField] private float sneakStepDistance = 0.75f;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float sneakVolume = 0.2f;
        [Range(0f, 0.3f)] [SerializeField] private float pitchVariation = 0.06f;
        [Tooltip("Moves bigger than this in one frame (teleport) are ignored.")]
        [SerializeField] private float teleportThreshold = 0.8f;

        [Header("Light echo (off: the step clips already contain their echo)")]
        [SerializeField] private bool runtimeEcho = false;
        [SerializeField] private float echoDelayMs = 90f;
        [Range(0f, 1f)] [SerializeField] private float echoDecay = 0.25f;
        [Range(0f, 1f)] [SerializeField] private float echoWet = 0.25f;
        [SerializeField] private AudioReverbPreset reverb = AudioReverbPreset.Room;

        [Header("Outside (village): grass or concrete steps, dry and soft")]
        [Tooltip("Scenes played outside: steps on grass (Resources/Footsteps/Grass) or on hard ground (Resources/Footsteps/Concrete), no echo.")]
        [SerializeField] private string[] outdoorScenes = { "VillageAbandonne" };
        [Range(0f, 1f)] [SerializeField] private float outdoorVolume = 0.3f;
        [Tooltip("Outside the volume is never louder than this (the old value 0.3 saturated with the old grass clips).")]
        [Range(0f, 1f)] [SerializeField] private float outdoorMaxVolume = 0.18f;

        /// <summary>Walking slowly (quieter, shorter steps). Set by the player controller.</summary>
        public bool Sneaking { get; set; }

        private Vector3 _last;
        private float _distance;
        private int _lastClip = -1;
        private AudioSource[] _voices;
        private int _voice;
        private bool _outdoor;
        private AudioClip[] _grass, _concrete;
        private readonly System.Collections.Generic.List<Renderer> _paved = new System.Collections.Generic.List<Renderer>();

        /// <summary>True when the player is outside (village).</summary>
        public bool Outdoor => _outdoor;

        private void Awake()
        {
            if (tracked == null) tracked = transform;
            if (source == null) source = GetComponent<AudioSource>();
            // IF this scene is outside THEN grass steps, without echo / reverb, quieter
            string scene = gameObject.scene.name;
            if (System.Array.IndexOf(outdoorScenes, scene) >= 0)
            {
                _outdoor = true;
                _grass = Resources.LoadAll<AudioClip>("Footsteps/Grass");
                _concrete = Resources.LoadAll<AudioClip>("Footsteps/Concrete");
                if (_grass.Length > 0) steps = _grass;
                runtimeEcho = false;
                volume = Mathf.Min(outdoorVolume, outdoorMaxVolume);
                sneakVolume = Mathf.Min(sneakVolume, volume * 0.5f);
                // paved places without a collider of their own (the cobbles of the square lie on the grass ground)
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if ((IsHardName(r.name) || (r.sharedMaterial != null && IsHardName(r.sharedMaterial.name))) && r.bounds.size.y < 0.5f) _paved.Add(r);
            }
            BuildVoices();
        }

        private void BuildVoices()
        {
            _voices = new AudioSource[3];
            for (int i = 0; i < _voices.Length; i++)
            {
                var go = new GameObject("Step Voice " + (i + 1));
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = source != null ? source.spatialBlend : 0f;
                a.outputAudioMixerGroup = source != null ? source.outputAudioMixerGroup : null;
                // Runtime echo filters get cut when the clip ends: only use them if the clips have no baked echo.
                if (runtimeEcho)
                {
                    var echo = go.AddComponent<AudioEchoFilter>();
                    echo.delay = echoDelayMs;
                    echo.decayRatio = echoDecay;
                    echo.wetMix = echoWet;
                    echo.dryMix = 1f;
                    go.AddComponent<AudioReverbFilter>().reverbPreset = reverb;
                }
                _voices[i] = a;
            }
        }

        private void OnEnable()
        {
            if (tracked != null) _last = Flat(tracked.position);
            _distance = 0f;
        }

        private void Update()
        {
            if (tracked == null || _voices == null || steps == null || steps.Length == 0) return;
            Vector3 p = Flat(tracked.position);
            float d = (p - _last).magnitude;
            _last = p;
            if (d > teleportThreshold) { _distance = 0f; return; }
            _distance += d;

            float needed = Sneaking ? sneakStepDistance : stepDistance;
            if (_distance < needed) return;
            _distance = 0f;

            PlayStep(Sneaking ? sneakVolume : volume, 1f);
        }

        /// <summary>One step sound on the ground under the player (also used for the landing of a jump outside).</summary>
        public void PlayStep(float vol, float pitch)
        {
            if (_voices == null) return;
            var clips = steps;
            // IF outside THEN grass clips on grass, ELSE concrete clips on hard ground (cobbles, houses, stairs, rocks)
            if (_outdoor && tracked != null)
            {
                bool hard = OnHardGround(tracked.position);
                var set = hard ? _concrete : _grass;
                if (set != null && set.Length > 0) clips = set;
            }
            if (clips == null || clips.Length == 0) return;
            // Random clip, never the same twice in a row, on the next voice.
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == _lastClip) i = (i + 1) % clips.Length;
            _lastClip = i;
            var voice = _voices[_voice];
            _voice = (_voice + 1) % _voices.Length;
            voice.pitch = pitch + Random.Range(-pitchVariation, pitchVariation);
            voice.volume = vol;
            voice.clip = clips[i];
            voice.Play();
        }

        /// <summary>Volume of a normal step (outside: the soft outdoor volume).</summary>
        public float StepVolume => volume;

        private bool OnHardGround(Vector3 p)
        {
            // the ground under the feet: the big moss ground = grass, any other solid thing (house floor, stairs, rock...) = hard
            var hits = Physics.RaycastAll(p + Vector3.up * 0.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default; float bestD = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider is CharacterController || h.collider.attachedRigidbody != null) continue;
                if (h.distance < bestD) { bestD = h.distance; best = h; }
            }
            if (best.collider == null) return false;
            string n = best.collider.name.ToLower();
            var rend = best.collider.GetComponent<Renderer>();
            string m = rend != null && rend.sharedMaterial != null ? rend.sharedMaterial.name.ToLower() : "";
            bool soft = n == "sol" || n.Contains("grass") || n.Contains("bush") || m.Contains("moss") || m.Contains("grass") || m.Contains("bush");
            if (!soft) return true;
            // IF the point is on a paved place lying on the ground THEN hard
            foreach (var r in _paved)
            {
                if (r == null) continue;
                // IF the point is on the flat paved place (its outline seen from above, same height) THEN hard
                // (world bounds: the meshes of the village are static-batched, their own mesh bounds are not usable)
                Bounds wb = r.bounds;
                if (Mathf.Abs(best.point.y - wb.center.y) > 1f) continue;
                if (best.point.x >= wb.min.x && best.point.x <= wb.max.x && best.point.z >= wb.min.z && best.point.z <= wb.max.z) return true;
            }
            return false;
        }

        private static bool IsHardName(string s)
        {
            s = s.ToLower();
            return s.Contains("pavage") || s.Contains("place_paves") || s.Contains("road") || s.Contains("asphalt") || s.Contains("concrete") || s.Contains("beton");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
