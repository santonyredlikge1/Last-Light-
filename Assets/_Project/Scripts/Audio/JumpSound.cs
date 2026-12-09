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
        private bool _airborne, _falling;
        private float _airTime;
        private float _lastY;
        private Footsteps _steps;

        // outside (village): the jump and the landing are soft steps on the ground under the feet (grass / concrete)
        private bool Outdoor => _steps != null && _steps.isActiveAndEnabled && _steps.Outdoor;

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
            if (controller != null) _lastY = controller.transform.position.y;
            _airborne = false;
            _steps = controller != null ? controller.GetComponentInChildren<Footsteps>() : null;
            if (_steps == null) _steps = FindFirstObjectByType<Footsteps>();
        }

        private void Update()
        {
            if (controller == null || !controller.enabled) return;
            float y = controller.transform.position.y;
            float vy = (y - _lastY) / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastY = y;
            // big vertical jumps in one frame = teleport / floor change, not a jump
            if (Mathf.Abs(vy) > 30f) { _airborne = false; _airTime = 0f; return; }

            // IF the player goes up fast while not already in the air THEN jump sound
            // (based on the vertical speed: isGrounded of the VR rig is not reliable when standing still)
            if (!_airborne && vy > 1.2f)
            {
                _airborne = true;
                _falling = false;
                _airTime = 0f;
                // IF outside THEN a soft push on the ground + a light whoosh, ELSE the indoor jump sound
                if (Outdoor) { _steps.PlayStep(_steps.StepVolume * 0.8f, 1.05f); Play(_whoosh, 1f, 0.12f); }
                else { Play(jumpClip, 1.15f, volume * 0.7f); Play(_whoosh, 1f, volume * 0.6f); }
            }
            else if (!_airborne && !controller.isGrounded && vy < -2f)
            {
                _airborne = true; // falling from a step / a ledge
                _falling = true;
                _airTime = 0f;
            }

            if (_airborne)
            {
                _airTime += Time.deltaTime;
                if (vy < -1f) _falling = true;
                // ELSE IF it was going down and stops (back on the ground) THEN landing sound (not at the top of the jump)
                bool landed = _falling && vy > -0.3f;
                if (landed || _airTime > 3f)
                {
                    if (landed && _airTime >= minAirTime)
                    {
                        if (Outdoor) _steps.PlayStep(_steps.StepVolume * 1.2f, 0.85f); // soft landing on grass / concrete
                        else Play(landClip, 0.8f, volume);
                    }
                    _airborne = false;
                    _falling = false;
                    _airTime = 0f;
                }
            }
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
