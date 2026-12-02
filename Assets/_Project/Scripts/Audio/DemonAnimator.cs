using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Procedural animation of the demon (the model has no skeleton):
    /// fly in from above, hover, "talk" (glow + body pulse driven by the voice), threatening pose,
    /// then vanish in a burst of dark smoke. Driven by DemonIntro.
    /// Put it on the "Demon" object; "body" is the visual model to move.
    /// </summary>
    public class DemonAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform body;
        [SerializeField] private ParticleSystem aura;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private Light glow;
        [SerializeField] private AudioSource voice;

        [Header("Fly in")]
        [SerializeField] private float flyHeight = 4f;
        [SerializeField] private float flyDuration = 2.5f;
        [SerializeField] private float flySpins = 1.5f;

        [Header("Hover")]
        [SerializeField] private float hoverHeight = 0.35f;
        [SerializeField] private float hoverAmplitude = 0.12f;
        [SerializeField] private float hoverSpeed = 1.6f;
        [SerializeField] private float swayAngle = 4f;

        [Header("Talk")]
        [Tooltip("How much the glow reacts to the voice.")]
        [SerializeField] private float talkGlowBoost = 3f;
        [SerializeField] private float talkScalePulse = 0.03f;

        [Header("Demon pose")]
        [SerializeField] private float poseLean = 25f;
        [SerializeField] private float poseRise = 0.35f;
        [SerializeField] private float poseGrow = 0.15f;
        [SerializeField] private float poseDuration = 0.5f;

        [Header("Vanish")]
        [SerializeField] private float vanishDuration = 1.3f;

        /// <summary>Set by DemonIntro while a line is being said.</summary>
        public bool Talking { get; set; }

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot;
        private Vector3 _baseScale;
        private float _baseGlow;

        private bool _hovering;
        private float _lean, _rise, _grow;
        private float _talkLevel;
        private readonly float[] _samples = new float[128];

        private void Awake()
        {
            if (body == null) body = transform;
            _baseLocalPos = body.localPosition;
            _baseLocalRot = body.localRotation;
            _baseScale = body.localScale;
            _baseGlow = glow != null ? glow.intensity : 0f;
            StopParticles(aura);
            StopParticles(embers);
        }

        /// <summary>The demon flies down from above, spinning, while its dark aura grows.</summary>
        public IEnumerator Appear()
        {
            body.gameObject.SetActive(true);
            if (aura != null) aura.Play();
            if (embers != null) embers.Play();

            for (float t = 0f; t < flyDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / flyDuration);
                body.localPosition = _baseLocalPos + Vector3.up * Mathf.Lerp(flyHeight, hoverHeight, k);
                body.localRotation = _baseLocalRot * Quaternion.Euler(0f, (1f - k) * flySpins * 360f, 0f);
                body.localScale = _baseScale * Mathf.Lerp(0.5f, 1f, k);
                if (glow != null) glow.intensity = _baseGlow * k;
                yield return null;
            }
            _hovering = true;
        }

        /// <summary>Threatening pose: leans toward the player, rises, grows, aura and light flare.</summary>
        public IEnumerator Pose()
        {
            if (aura != null) aura.Emit(60);
            if (embers != null) embers.Emit(40);
            for (float t = 0f; t < poseDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / poseDuration);
                _lean = poseLean * k;
                _rise = poseRise * k;
                _grow = poseGrow * k;
                yield return null;
            }
        }

        /// <summary>Back to the normal hover after the pose.</summary>
        public IEnumerator EndPose()
        {
            float lean = _lean, rise = _rise, grow = _grow;
            for (float t = 0f; t < poseDuration; t += Time.deltaTime)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / poseDuration);
                _lean = lean * k;
                _rise = rise * k;
                _grow = grow * k;
                yield return null;
            }
            _lean = _rise = _grow = 0f;
        }

        /// <summary>Spins, shrinks and rises into a burst of smoke, then hides.</summary>
        public IEnumerator Vanish()
        {
            _hovering = false;
            Talking = false;
            if (aura != null) aura.Emit(120);
            if (embers != null) embers.Emit(80);

            Vector3 startPos = body.localPosition;
            Quaternion startRot = body.localRotation;
            Vector3 startScale = body.localScale;
            float startGlow = glow != null ? glow.intensity : 0f;

            for (float t = 0f; t < vanishDuration; t += Time.deltaTime)
            {
                float k = t / vanishDuration;
                float e = k * k;
                body.localPosition = startPos + Vector3.up * (1.5f * e);
                body.localRotation = startRot * Quaternion.Euler(0f, 720f * e, 0f);
                body.localScale = startScale * (1f - e);
                if (glow != null) glow.intensity = Mathf.Lerp(startGlow * 3f, 0f, k);
                yield return null;
            }

            body.gameObject.SetActive(false);
            StopParticles(aura);
            StopParticles(embers);
            body.localPosition = _baseLocalPos;
            body.localRotation = _baseLocalRot;
            body.localScale = _baseScale;
            _lean = _rise = _grow = 0f;
        }

        private void Update()
        {
            UpdateTalkLevel();
            if (!_hovering) return;

            float time = Time.time;
            float bob = Mathf.Sin(time * hoverSpeed) * hoverAmplitude;
            float sway = Mathf.Sin(time * hoverSpeed * 0.7f) * swayAngle;

            body.localPosition = _baseLocalPos + Vector3.up * (hoverHeight + bob + _rise);
            body.localRotation = _baseLocalRot * Quaternion.Euler(_lean, 0f, sway);
            body.localScale = _baseScale * (1f + _grow + _talkLevel * talkScalePulse);

            if (glow != null)
            {
                float flare = 1f + _grow * 6f;
                glow.intensity = _baseGlow * flare * (1f + _talkLevel * talkGlowBoost);
            }
        }

        private void UpdateTalkLevel()
        {
            float target = 0f;
            if (voice != null && voice.isPlaying)
            {
                // Loudness of the voice right now.
                voice.GetOutputData(_samples, 0);
                float sum = 0f;
                for (int i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
                target = Mathf.Clamp01(Mathf.Sqrt(sum / _samples.Length) * 8f);
            }
            else if (Talking)
            {
                // No voice clip yet: fake a speech rhythm while the subtitle is shown.
                target = Mathf.PerlinNoise(Time.time * 9f, 0f) > 0.45f ? 0.8f : 0.15f;
            }
            _talkLevel = Mathf.Lerp(_talkLevel, target, Time.deltaTime * 15f);
        }

        private static void StopParticles(ParticleSystem ps)
        {
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
