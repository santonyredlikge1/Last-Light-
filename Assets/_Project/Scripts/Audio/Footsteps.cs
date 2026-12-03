using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Footstep sounds based on the distance walked (works for the XR rig and the PC test player).
    /// Put it on the player with an AudioSource; add an AudioEchoFilter / AudioReverbFilter on the same
    /// object for the echo. Teleports (big jumps) don't make steps.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        [Tooltip("What moves when the player walks (XR: the camera / head; PC: the player root). Empty = this object.")]
        [SerializeField] private Transform tracked;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] steps;
        [SerializeField] private float stepDistance = 0.7f;
        [SerializeField] private float sneakStepDistance = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float sneakVolume = 0.2f;
        [Range(0f, 0.3f)] [SerializeField] private float pitchVariation = 0.08f;
        [Tooltip("Moves bigger than this in one frame (teleport) are ignored.")]
        [SerializeField] private float teleportThreshold = 0.8f;

        /// <summary>Walking slowly (quieter, shorter steps). Set by the player controller.</summary>
        public bool Sneaking { get; set; }

        private Vector3 _last;
        private float _distance;
        private int _lastClip = -1;

        private void Awake()
        {
            if (tracked == null) tracked = transform;
            if (source == null) source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            if (tracked != null) _last = Flat(tracked.position);
            _distance = 0f;
        }

        private void Update()
        {
            if (tracked == null || source == null || steps == null || steps.Length == 0) return;
            Vector3 p = Flat(tracked.position);
            float d = (p - _last).magnitude;
            _last = p;
            if (d > teleportThreshold) { _distance = 0f; return; }
            _distance += d;

            float needed = Sneaking ? sneakStepDistance : stepDistance;
            if (_distance < needed) return;
            _distance = 0f;

            // Random clip, never the same twice in a row.
            int i = Random.Range(0, steps.Length);
            if (steps.Length > 1 && i == _lastClip) i = (i + 1) % steps.Length;
            _lastClip = i;
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.PlayOneShot(steps[i], Sneaking ? sneakVolume : volume);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
