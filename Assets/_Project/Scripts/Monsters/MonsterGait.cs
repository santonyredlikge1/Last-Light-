using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Procedural movement of the monster's body (the "Visual" child), driven by its speed.
    /// Works on any model, even without animations. Bone-level animation (legs) is added per monster on top.
    /// If the model has an Animator with a float parameter "Speed", it is set too.
    /// </summary>
    public class MonsterGait : MonoBehaviour
    {
        public enum Style
        {
            InsectCrawl, // fast jittery skitter, low body, sudden twitches
            Gollum,      // crouched lurching on all fours, rocking, head jerks
            HeavyWalk,   // slow heavy steps, body sway
            Glide        // floats, almost no steps, slow sway (ghost / shadow)
        }

        [SerializeField] private Transform visual;
        [SerializeField] private Style style = Style.HeavyWalk;
        [Tooltip("Vitesse (m/s) à laquelle le mouvement est au maximum.")]
        [SerializeField] private float fullSpeed = 3f;
        [Tooltip("Force globale des mouvements (1 = normal).")]
        [SerializeField] private float amount = 1f;

        private Vector3 basePos;
        private Quaternion baseRot;
        private Vector3 lastPos;
        private float phase;
        private float speed;
        private float twitchUntil;
        private Vector3 twitch;
        private Animator animator;
        private bool hasSpeedParam;

        public Transform Visual => visual;
        /// <summary>Current horizontal speed (m/s), smoothed.</summary>
        public float Speed => speed;

        private MonsterBase brain;

        private void Awake()
        {
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            if (visual == null) { enabled = false; return; }
            brain = GetComponent<MonsterBase>();
            basePos = visual.localPosition;
            baseRot = visual.localRotation;
            lastPos = transform.position;
            animator = visual.GetComponentInChildren<Animator>();
            if (animator != null)
                foreach (var p in animator.parameters)
                    if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
        }

        private void LateUpdate()
        {
            // screamer: the monster is moved to the player's face every frame, that is not walking
            if (brain != null && brain.IsFrozen) { lastPos = transform.position; return; } // stuck as it is
            if (brain != null && brain.IsCatching)
            {
                visual.localPosition = basePos;
                visual.localRotation = baseRot;
                lastPos = transform.position;
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 d = transform.position - lastPos;
            d.y = 0f;
            lastPos = transform.position;
            float raw = d.magnitude < 2f ? d.magnitude / dt : speed; // ignore teleports
            speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-10f * dt));
            float k = Mathf.Clamp01(speed / Mathf.Max(0.01f, fullSpeed));
            if (hasSpeedParam) animator.SetFloat("Speed", speed);

            Vector3 pos = Vector3.zero;
            Vector3 rot = Vector3.zero; // pitch, yaw, roll (degrees)
            float t = Time.time;

            switch (style)
            {
                case Style.InsectCrawl:
                    phase += dt * Mathf.Lerp(3f, 16f, k);
                    pos.y = Mathf.Abs(Mathf.Sin(phase)) * 0.035f * k;
                    rot.z = Mathf.Sin(phase * 2f) * 5f * k;
                    rot.x = Mathf.Sin(phase * 0.5f) * 2f;
                    Twitch(dt, 0.6f, 12f); // sudden little jerks, even when still
                    break;

                case Style.Gollum:
                    phase += dt * Mathf.Lerp(1.5f, 9f, k);
                    pos.y = -0.08f * k + Mathf.Abs(Mathf.Sin(phase)) * 0.09f * k + Mathf.Sin(t * 1.3f) * 0.015f;
                    rot.x = 12f * k + Mathf.Sin(phase * 2f) * 5f * k;   // leans forward when running
                    rot.z = Mathf.Sin(phase) * 9f * k + Mathf.Sin(t * 0.9f) * 3f * (1f - k); // rocking
                    rot.y = Mathf.Sin(phase * 0.5f) * 6f * k;
                    Twitch(dt, 1.2f, 15f);
                    break;

                case Style.HeavyWalk:
                    phase += dt * Mathf.Lerp(0.5f, 5f, k);
                    pos.y = Mathf.Abs(Mathf.Sin(phase)) * 0.06f * k;
                    rot.z = Mathf.Sin(phase) * 3.5f * k;
                    rot.x = 3f * k + Mathf.Sin(t * 0.7f) * 1f;
                    break;

                case Style.Glide:
                    pos.y = 0.08f + Mathf.Sin(t * 0.8f) * 0.06f;
                    rot.z = Mathf.Sin(t * 0.5f) * 2.5f;
                    rot.x = 4f * k + Mathf.Sin(t * 0.37f) * 1.5f;
                    Twitch(dt, 3f, 6f);
                    break;
            }

            if (Time.time < twitchUntil) rot += twitch;
            visual.localPosition = basePos + pos * amount;
            visual.localRotation = baseRot * Quaternion.Euler(rot * amount);
        }

        /// <summary>Random short jerk ("glitchy" creature): about every "every" seconds, up to "strength" degrees.</summary>
        private void Twitch(float dt, float every, float strength)
        {
            if (Time.time < twitchUntil || Random.value > dt / every) return;
            twitch = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * strength;
            twitchUntil = Time.time + Random.Range(0.05f, 0.15f);
        }
    }
}
