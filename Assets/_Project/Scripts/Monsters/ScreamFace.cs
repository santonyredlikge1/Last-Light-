using System.Linq;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Face of the monster, on top of its body animation:
    /// - eyes always follow the player (with small jerky saccades), eyelids blink from time to time;
    /// - while it attacks (screamer) or roars: mouth wide open (jaw), eyes wide open, head shaking.
    /// Every frame starts from the rest pose of these bones (a rig without clip would otherwise add the rotations up).
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class ScreamFace : MonoBehaviour
    {
        [SerializeField] private Transform jaw;
        [SerializeField] private Transform head;
        [Tooltip("Ouverture de la mâchoire pendant le cri (degrés).")]
        [SerializeField] private float jawOpen = 32f;
        [Tooltip("Inverser si la bouche s'ouvre vers le haut.")]
        [SerializeField] private bool invert;
        [Header("Yeux")]
        [Tooltip("Rotation max des yeux pour suivre le joueur (degrés).")]
        [SerializeField] private float eyeRange = 30f;
        [Tooltip("Paupières : ouverture en plus pendant le cri / fermeture du clignement (degrés).")]
        [SerializeField] private float lidAngle = 18f;
        [SerializeField] private bool logDetection = true;

        private MonsterBase brain;
        private Animator animator;
        private Transform[] eyes = new Transform[0], topLids = new Transform[0], botLids = new Transform[0];
        private Transform[] all;
        private Quaternion[] rest;
        private Vector3[] eyeRestDir; // eye "forward" in head space, at rest
        private float w;
        private Vector3 saccade;
        private float nextSaccade, blinkUntil, nextBlink;

        private void Awake()
        {
            brain = GetComponent<MonsterBase>();
            animator = GetComponentInChildren<Animator>();
            if (jaw == null) jaw = RigUtil.First(transform, new[] { "jawbone", "jaw" }, "end", "nub", "ctrl", "ik");
            if (head == null) head = RigUtil.FindHead(transform);

            // eyes: "c_eye.l" (not offset / target / track helpers), eyelids top / bottom (main ones)
            eyes = RigUtil.Find(transform, new[] { "eye" }, "offset", "target", "track", "lid", "brow", "end", "nub", "lash", "low")
                .Where(t => t.GetComponent<Renderer>() == null).ToArray(); // bones only, not the eye mesh
            topLids = RigUtil.Find(transform, new[] { "eyelidtop", "toplid", "uplid", "lidtop", "lidup" }, "01", "02", "03", "end", "ctrl").ToArray();
            botLids = RigUtil.Find(transform, new[] { "eyelidbot", "botlid", "lowlid", "lidbot", "liddown" }, "01", "02", "03", "end", "ctrl").ToArray();

            var list = new System.Collections.Generic.List<Transform>();
            if (jaw != null) list.Add(jaw);
            list.AddRange(eyes); list.AddRange(topLids); list.AddRange(botLids);
            all = list.ToArray();
            rest = System.Array.ConvertAll(all, t => t.localRotation);
            eyeRestDir = System.Array.ConvertAll(eyes, e => head != null ? head.InverseTransformDirection(transform.forward) : Vector3.forward);

            if (logDetection)
                Debug.Log($"[ScreamFace] {name} : mâchoire={(jaw != null ? jaw.name : "?")} tête={(head != null ? head.name : "?")} " +
                          $"yeux={eyes.Length} paupières haut={topLids.Length} bas={botLids.Length}");
            if (jaw == null && head == null && eyes.Length == 0) enabled = false;
            nextBlink = Time.time + Random.Range(2f, 5f);
        }

        private void LateUpdate()
        {
            // start from the rest pose when no clip drives these bones
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                for (int i = 0; i < all.Length; i++) all[i].localRotation = rest[i];

            bool frozen = brain != null && brain.IsFrozen;
            bool on = brain != null && (brain.IsCatching || brain.IsRoaring);
            if (!frozen) w = Mathf.MoveTowards(w, on ? 1f : 0f, Time.deltaTime * 8f);
            float t = Time.time;
            Vector3 right = head != null ? Vector3.ProjectOnPlane(transform.right, head.up).normalized : transform.right;
            if (right.sqrMagnitude < 0.5f) right = transform.right;

            // head shaking with rage
            if (head != null && w > 0.001f && !frozen)
                head.rotation = Quaternion.Euler((Mathf.PerlinNoise(t * 8f, 0.2f) - 0.5f) * 10f * w,
                                                 (Mathf.PerlinNoise(0.6f, t * 8f) - 0.5f) * 12f * w, 0f) * head.rotation;

            // mouth wide open (screaming), trembling
            if (jaw != null && w > 0.001f)
                jaw.rotation = Quaternion.AngleAxis((invert ? -1f : 1f) * (jawOpen + 4f * Mathf.Sin(t * 35f)) * w, right) * jaw.rotation;

            Eyes(t, frozen, right);
        }

        private void Eyes(float t, bool frozen, Vector3 right)
        {
            if (head == null) return;
            var target = PlayerTracker.Head;

            // small jerky eye movements
            if (!frozen && t >= nextSaccade)
            {
                saccade = Random.insideUnitSphere * 0.08f;
                nextSaccade = t + Random.Range(0.25f, 1.2f);
            }
            for (int i = 0; i < eyes.Length; i++)
            {
                if (target == null) break;
                Vector3 look = head.TransformDirection(eyeRestDir[i]);
                Vector3 want = (target.position - eyes[i].position).normalized + saccade;
                // clamp: the eyes do not turn inside the skull
                Vector3 dir = Vector3.RotateTowards(look, want, eyeRange * Mathf.Deg2Rad, 0f);
                eyes[i].rotation = Quaternion.FromToRotation(look, dir) * eyes[i].rotation;
            }

            // blink (not while screaming), eyes wide open while screaming
            if (!frozen && t >= nextBlink)
            {
                blinkUntil = t + 0.12f;
                nextBlink = t + Random.Range(2.5f, 6f);
            }
            float open = w * lidAngle;                                  // wide open
            float close = (t < blinkUntil && w < 0.2f) ? lidAngle * 1.4f : 0f; // blink
            foreach (var l in topLids) l.rotation = Quaternion.AngleAxis(-open + close, right) * l.rotation;
            foreach (var l in botLids) l.rotation = Quaternion.AngleAxis(open * 0.6f - close * 0.3f, right) * l.rotation;
        }
    }
}
