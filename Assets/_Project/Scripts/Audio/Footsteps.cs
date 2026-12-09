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

        [Header("Outside (village): grass steps, dry and quieter")]
        [Tooltip("Scenes played outside: the steps are on grass (clips in Resources/Footsteps/Grass), no echo.")]
        [SerializeField] private string[] outdoorScenes = { "VillageAbandonne" };
        [Range(0f, 1f)] [SerializeField] private float outdoorVolume = 0.3f;

        /// <summary>Walking slowly (quieter, shorter steps). Set by the player controller.</summary>
        public bool Sneaking { get; set; }

        private Vector3 _last;
        private float _distance;
        private int _lastClip = -1;
        private AudioSource[] _voices;
        private int _voice;

        private void Awake()
        {
            if (tracked == null) tracked = transform;
            if (source == null) source = GetComponent<AudioSource>();
            // IF this scene is outside THEN grass steps, without echo / reverb, quieter
            string scene = gameObject.scene.name;
            if (System.Array.IndexOf(outdoorScenes, scene) >= 0)
            {
                var grass = Resources.LoadAll<AudioClip>("Footsteps/Grass");
                if (grass.Length > 0) steps = grass;
                runtimeEcho = false;
                volume = outdoorVolume;
                sneakVolume = Mathf.Min(sneakVolume, outdoorVolume * 0.5f);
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

            // Random clip, never the same twice in a row, on the next voice.
            int i = Random.Range(0, steps.Length);
            if (steps.Length > 1 && i == _lastClip) i = (i + 1) % steps.Length;
            _lastClip = i;
            var voice = _voices[_voice];
            _voice = (_voice + 1) % _voices.Length;
            voice.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            voice.volume = Sneaking ? sneakVolume : volume;
            voice.clip = steps[i];
            voice.Play();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
