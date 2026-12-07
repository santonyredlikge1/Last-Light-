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
        [Tooltip("Turns while flying in (0 = comes down facing the player).")]
        [SerializeField] private float flySpins = 0f;

        [Header("Jumpscare appearance (face to face)")]
        [Tooltip("Distance between the player's eyes and the demon's face (metres).")]
        [SerializeField] private float grabDistance = 0.45f;
        [Tooltip("How long it holds the player's face before backing away.")]
        [SerializeField] private float grabHold = 1.4f;
        [SerializeField] private float grabLean = 18f;
        [Tooltip("Time to back away to its hover spot (it talks meanwhile).")]
        [SerializeField] private float recedeDuration = 2.5f;

        [Header("Hover")]
        [SerializeField] private float hoverHeight = 0.35f;
        [SerializeField] private float hoverAmplitude = 0.12f;
        [SerializeField] private float hoverSpeed = 1.6f;
        [SerializeField] private float swayAngle = 4f;
        [Tooltip("Constant forward lean toward the player (degrees).")]
        [SerializeField] private float hoverLean = 10f;

        [Header("Talk")]
        [Tooltip("How much the glow reacts to the voice.")]
        [SerializeField] private float talkGlowBoost = 3f;
        [SerializeField] private float talkScalePulse = 0.03f;

        [Header("Demon pose")]
        [SerializeField] private float poseLean = 8f;
        [SerializeField] private float poseRise = 0.35f;
        [SerializeField] private float poseGrow = 0.15f;
        [SerializeField] private float poseDuration = 0.5f;

        [Header("Vanish")]
        [SerializeField] private float vanishDuration = 1.4f;
        [Tooltip("Time to straighten up facing the player before dissolving.")]
        [SerializeField] private float straightenDuration = 0.6f;

        [Header("Skeleton (optional: bones named Chest, Head, Jaw, UpperArm.R, ...)")]
        [SerializeField] private bool animateBones = true;
        [SerializeField] private float jawOpenAngle = 30f;
        [Tooltip("Elbow bend (degrees) while talking. Only the forearms move.")]
        [SerializeField] private float elbowGesture = 35f;

        [Header("Wings (optional)")]
        [SerializeField] private Transform wingR;
        [SerializeField] private Transform wingL;
        [Tooltip("How far back the wings are swept (degrees).")]
        [SerializeField] private float wingSweep = 25f;
        [SerializeField] private float wingRest = 15f;
        [SerializeField] private float wingFlapAngle = 18f;
        [SerializeField] private float wingFlapSpeed = 2.2f;
        [Tooltip("Extra opening of the wings during the threat pose.")]
        [SerializeField] private float wingThreatOpen = 25f;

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

        // Bones: offsets (degrees) applied on top of the bind pose. Bone axes = model axes
        // (+X = demon's left-to-right, +Y = up, +Z = front). Left side = right side mirrored (Y and Z negated).
        private static readonly string[] BoneNames =
        {
            "Spine", "Chest", "Neck", "Head", "Jaw",
            "UpperArm.R", "ForeArm.R", "Hand.R", "UpperArm.L", "ForeArm.L", "Hand.L",
            "UpLeg.R", "Leg.R", "Foot.R", "UpLeg.L", "Leg.L", "Foot.L", "Hips",
        };
        // Villain pose copied from the reference picture (floating demon, wings up):
        // - right leg straight, pointing down; left leg slightly bent (thigh forward, shin tucked back)
        // - hips tilted (contrapposto), chest counter-tilted, head tilted and lowered toward the player
        // - arms down along the body, slightly bent; right arm a bit away from the body (like holding a trident)
        // Euler (x, y, z): +x = lean/bend toward the front-bottom, -x on a thigh = thigh forward,
        // +x on a shin = knee bend, z on an arm = up(+)/down(-) for the right arm.
        private static readonly Vector3[] HoverPose =
        {
            new Vector3(0, 0, -3), new Vector3(-2, 0, -2), new Vector3(4, 0, 3), new Vector3(10, 0, 6), new Vector3(3, 0, 0),
            new Vector3(0, -4, -66), new Vector3(0, -12, 0), new Vector3(0, -6, -8),
            new Vector3(0, 6, 76), new Vector3(0, 24, 0), new Vector3(0, 12, 6),
            new Vector3(-2, 0, -1), new Vector3(2, 0, 0), new Vector3(0, 0, 0),
            new Vector3(-28, 0, 6), new Vector3(52, 0, 0), new Vector3(10, 0, 0),
            new Vector3(0, 0, 5),
        };
        // Threat pose: arms spread down-and-out, forearms raised, chest arched, head up, mouth wide open.
        private static readonly Vector3[] ThreatPose =
        {
            new Vector3(-3, 0, -3), new Vector3(-10, 0, 0), new Vector3(-6, 0, 0), new Vector3(-14, 0, 0), new Vector3(40, 0, 0),
            new Vector3(0, -15, -30), new Vector3(0, -55, 25), new Vector3(0, -20, 20),
            new Vector3(0, 15, 30), new Vector3(0, 55, -25), new Vector3(0, 20, -20),
            new Vector3(-2, 0, -3), new Vector3(2, 0, 0), new Vector3(0, 0, 0),
            new Vector3(-28, 0, 8), new Vector3(52, 0, 0), new Vector3(10, 0, 0),
            new Vector3(0, 0, 5),
        };
        // Grab pose (jumpscare): arms reaching forward, elbows bent so the claws close on the player's face,
        // head up to the player's face, mouth wide open, legs tucked.
        private static readonly Vector3[] GrabPose =
        {
            new Vector3(6, 0, 0), new Vector3(10, 0, 0), new Vector3(-10, 0, 0), new Vector3(-6, 0, 0), new Vector3(45, 0, 0),
            // arm angles found by a search so the wrists land against the player's cheeks
            new Vector3(0, -20, 80), new Vector3(0, -60, 80), new Vector3(0, -35, 20),
            new Vector3(0, 20, -80), new Vector3(0, 60, -80), new Vector3(0, 35, -20),
            new Vector3(-15, 0, 0), new Vector3(35, 0, 0), new Vector3(0, 0, 0),
            new Vector3(-25, 0, 0), new Vector3(50, 0, 0), new Vector3(10, 0, 0),
            new Vector3(0, 0, 0),
        };
        private float _grabW;
        private Vector3 _grabWorldPos, _hoverWorldPos;

        private Quaternion _wingRBind, _wingLBind;
        private Transform[] _bones;
        private Quaternion[] _bindRot;

        private void Awake()
        {
            if (body == null) body = transform;
            _baseLocalPos = body.localPosition;
            _baseLocalRot = body.localRotation;
            _baseScale = body.localScale;
            _baseGlow = glow != null ? glow.intensity : 0f;
            StopParticles(aura);
            StopParticles(embers);
            FindBones();
        }

        private void FindBones()
        {
            _bones = new Transform[BoneNames.Length];
            _bindRot = new Quaternion[BoneNames.Length];
            var all = body.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < BoneNames.Length; i++)
                foreach (var t in all)
                    if (t.name == BoneNames[i]) { _bones[i] = t; _bindRot[i] = t.localRotation; break; }
            if (wingR != null) _wingRBind = wingR.localRotation;
            if (wingL != null) _wingLBind = wingL.localRotation;
        }

        private void LateUpdate() => ApplyBones();

        private void ApplyBones()
        {
            if (!animateBones || _bones == null) return;
            float time = Time.time;
            float poseW = poseGrow > 0f ? Mathf.Clamp01(_grow / poseGrow) : 0f;
            float breath = Mathf.Sin(time * 1.5f) * 2f;
            // Elbow gestures: 0..1, each arm at its own rhythm, only while talking.
            float gR = _talkLevel * (0.5f + 0.5f * Mathf.Sin(time * 4.5f));
            float gL = _talkLevel * (0.5f + 0.5f * Mathf.Sin(time * 4.5f + 2.1f));

            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) continue;
                Vector3 o = Vector3.Lerp(Vector3.Lerp(HoverPose[i], ThreatPose[i], poseW), GrabPose[i], _grabW);
                switch (BoneNames[i])
                {
                    case "Chest": o.x += breath; break;
                    case "Head": o.x += _talkLevel * 5f * Mathf.Sin(time * 7f); break;
                    case "Jaw": o.x += _talkLevel * jawOpenAngle; break;
                    // Only the elbow bends (forearm comes forward), the shoulder stays still.
                    case "ForeArm.R": o.y -= elbowGesture * gR; break;
                    case "ForeArm.L": o.y += elbowGesture * gL; break;
                    case "Hand.R": o.y -= elbowGesture * 0.3f * gR; break;
                    case "Hand.L": o.y += elbowGesture * 0.3f * gL; break;
                }
                _bones[i].localRotation = _bindRot[i] * Quaternion.Euler(o);
            }

            // Wings: swept back, slow flap, wide open during the threat pose.
            float flap = wingRest + Mathf.Sin(time * wingFlapSpeed) * wingFlapAngle + wingThreatOpen * Mathf.Max(poseW, _grabW);
            if (wingR != null) wingR.localRotation = _wingRBind * Quaternion.Euler(0f, wingSweep, 0f) * Quaternion.Euler(0f, 0f, flap);
            if (wingL != null) wingL.localRotation = _wingLBind * Quaternion.Euler(0f, -wingSweep, 0f) * Quaternion.Euler(0f, 0f, -flap);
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

        /// <summary>
        /// Jumpscare: the demon appears right in front of the player's eyes, claws on their face.
        /// Call Recede() afterwards to make it back away to its hover spot.
        /// </summary>
        public IEnumerator AppearInFace(Transform eyes)
        {
            body.gameObject.SetActive(true);
            if (aura != null) { aura.Play(); aura.Emit(80); }
            if (embers != null) { embers.Play(); embers.Emit(60); }
            _hovering = false;
            _grabW = 1f;
            // Not brighter than normal: up close a stronger light saturates (colours go wrong with post-processing).
            if (glow != null) glow.intensity = _baseGlow;

            // Hover spot (where it will back away to).
            body.localScale = _baseScale;
            body.localPosition = _baseLocalPos + Vector3.up * hoverHeight;
            body.localRotation = _baseLocalRot * Quaternion.Euler(hoverLean, 0f, 0f);
            _hoverWorldPos = body.position;

            // Grab spot: its face just in front of the player's eyes.
            body.localRotation = _baseLocalRot * Quaternion.Euler(grabLean, 0f, 0f);
            ApplyBones();
            Transform head = FindBone("Head");
            Vector3 flat = eyes.forward; flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) flat = -transform.forward;
            Vector3 target = eyes.position + flat.normalized * grabDistance;
            Vector3 face = head != null ? head.position + body.TransformVector(new Vector3(0f, 0.14f, 0.08f)) : body.position;
            body.position += target - face;
            _grabWorldPos = body.position;

            // Holds the player, trembling.
            for (float t = 0f; t < grabHold; t += Time.deltaTime)
            {
                body.position = _grabWorldPos + UnityEngine.Random.insideUnitSphere * 0.012f;
                yield return null;
            }
            body.position = _grabWorldPos;
        }

        /// <summary>Backs away from the player's face to its hover spot (it can talk meanwhile).</summary>
        public IEnumerator Recede()
        {
            // Goes back to the *live* hover pose (bob + sway included) so there is no jump at the end.
            Vector3 fromPos = body.localPosition;
            Quaternion fromRot = body.localRotation;
            float fromGlow = glow != null ? glow.intensity : 0f;
            for (float t = 0f; t < recedeDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / recedeDuration);
                HoverLocal(out Vector3 pos, out Quaternion rot);
                body.localPosition = Vector3.Lerp(fromPos, pos, k);
                body.localRotation = Quaternion.Slerp(fromRot, rot, k);
                _grabW = 1f - k;
                if (glow != null) glow.intensity = Mathf.Lerp(fromGlow, _baseGlow, k);
                yield return null;
            }
            _grabW = 0f;
            _hovering = true;
        }

        /// <summary>Where the body should be while hovering right now (bob, sway, pose rise/lean).</summary>
        private void HoverLocal(out Vector3 pos, out Quaternion rot)
        {
            float time = Time.time;
            float bob = Mathf.Sin(time * hoverSpeed) * hoverAmplitude;
            float sway = Mathf.Sin(time * hoverSpeed * 0.7f) * swayAngle;
            pos = _baseLocalPos + Vector3.up * (hoverHeight + bob + _rise);
            rot = _baseLocalRot * Quaternion.Euler(hoverLean + _lean, 0f, sway);
        }

        private Transform FindBone(string boneName)
        {
            for (int i = 0; i < BoneNames.Length; i++)
                if (BoneNames[i] == boneName) return _bones[i];
            return null;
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
            Quaternion upright = _baseLocalRot;

            // 1) Straightens up facing the player, rises a little, its light flares.
            for (float t = 0f; t < straightenDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / straightenDuration);
                body.localPosition = startPos + Vector3.up * (0.3f * k);
                body.localRotation = Quaternion.Slerp(startRot, upright, k);
                if (glow != null) glow.intensity = Mathf.Lerp(startGlow, startGlow * 2f, k);
                yield return null;
            }

            // 2) Dissolves into the smoke, shrinking around its chest (stays centred, no spinning).
            if (aura != null) aura.Emit(150);
            if (embers != null) embers.Emit(100);
            Vector3 risenPos = body.localPosition;
            float chestHeight = 1.38f * startScale.y; // chest height of the model, scaled
            for (float t = 0f; t < vanishDuration; t += Time.deltaTime)
            {
                float k = t / vanishDuration;
                float s = 1f - k * k;
                body.localPosition = risenPos + Vector3.up * (chestHeight * (1f - s) / startScale.y * startScale.y);
                body.localScale = startScale * s;
                if (glow != null) glow.intensity = Mathf.Lerp(startGlow * 2f, 0f, k);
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

            HoverLocal(out Vector3 pos, out Quaternion rot);
            body.localPosition = pos;
            body.localRotation = rot;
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
