using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Plays a sound when the player jumps and when they land (VR rig or PC player).
    /// IF the player leaves the ground going up THEN jump sound, ELSE IF they touch the ground after a fall THEN landing sound.
    /// </summary>
    public class JumpSound : MonoBehaviour
    {
        [SerializeField] private CharacterController controller;
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip landClip;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;
        [Tooltip("Minimum time in the air before a landing sound (ignores small steps).")]
        [SerializeField] private float minAirTime = 0.25f;

        private AudioSource _source;
        private AudioClip _whoosh;
        private bool _wasGrounded = true;
        private float _airTime;
        private float _lastY;

        private void Awake()
        {
            if (controller == null) controller = GetComponentInParent<CharacterController>();
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _whoosh = MakeWhoosh();
        }

        private void OnEnable()
        {
            if (controller != null) { _wasGrounded = controller.isGrounded; _lastY = controller.transform.position.y; }
        }

        private void Update()
        {
            if (controller == null || !controller.enabled) return;
            bool grounded = controller.isGrounded;
            float y = controller.transform.position.y;
            float vy = (y - _lastY) / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastY = y;

            if (_wasGrounded && !grounded && vy > 1f)
            {
                // jump: push-off step + air whoosh
                Play(jumpClip, 1.15f, volume * 0.7f);
                Play(_whoosh, 1f, volume * 0.6f);
            }
            if (!grounded) _airTime += Time.deltaTime;
            else
            {
                if (!_wasGrounded && _airTime >= minAirTime) Play(landClip, 0.8f, volume);
                _airTime = 0f;
            }
            _wasGrounded = grounded;
        }

        private void Play(AudioClip clip, float pitch, float vol)
        {
            if (clip == null) return;
            _source.pitch = pitch;
            _source.PlayOneShot(clip, vol);
        }

        /// Short filtered noise = air movement when jumping.
        private static AudioClip MakeWhoosh()
        {
            int rate = 44100, n = rate * 35 / 100;
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.5f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * (0.05f + 0.15f * (1f - t));
                data[i] = lp * env * 0.9f;
            }
            var clip = AudioClip.Create("Jump Whoosh", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
