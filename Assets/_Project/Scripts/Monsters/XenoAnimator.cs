using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace LastLight
{
    /// <summary>
    /// Plays the model's own Xenomorph clips (idle, walk, run1, attack1/2, kill1/2) from the monster's movement:
    /// standing still = idle, slow = walk, fast = run. While it runs at the player and gets close it claws
    /// (attack1 / attack2 in turn, then back to the run). When it catches the player: kill animation.
    /// The clips are played "in place": the root bones are kept over the monster (the NavMeshAgent moves it).
    /// The states of the Animator Controller must be named after the clips (idle, walk, run1, attack1...).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class XenoAnimator : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [Header("Vitesses (m/s)")]
        [Tooltip("Au-dessus : marche.")]
        [SerializeField] private float walkFrom = 0.15f;
        [Tooltip("Au-dessus : course.")]
        [SerializeField] private float runFrom = 2.2f;
        [Tooltip("Vitesse réelle de l'animation de marche (pour caler les pas).")]
        [SerializeField] private float walkClipSpeed = 1.4f;
        [Tooltip("Vitesse réelle de l'animation de course.")]
        [SerializeField] private float runClipSpeed = 4f;

        [Header("Griffes pendant la course")]
        [Tooltip("Distance au joueur sous laquelle il griffe en courant.")]
        [SerializeField] private float clawRange = 6f;
        [Tooltip("Pause de course entre deux coups de griffes (secondes).")]
        [SerializeField] private Vector2 clawEvery = new Vector2(0.4f, 1.1f);
        [Tooltip("Durée max d'un coup de griffes avant de reprendre la course.")]
        [SerializeField] private float clawMaxTime = 1.1f;
        [SerializeField] private float fade = 0.15f;

        [Header("Screamer")]
        [Tooltip("Ouverture de la mâchoire pendant le cri (degrés).")]
        [SerializeField] private float jawOpen = 35f;
        [Tooltip("Sortie de la mâchoire intérieure (mètres).")]
        [SerializeField] private float innerJawOut = 0.22f;
        [Tooltip("Pieds jamais sous le sol : marge (mètres).")]
        [SerializeField] private float footPad = 0.02f;

        private NavMeshAgent agent;
        private MonsterBase brain;
        private Transform modelRoot;
        private Transform[] rootBones;
        private Vector3[] rootRest;
        private string current;
        private float clawUntil, nextClaw;
        private int clawIndex;
        private bool wasCatching;
        private Vector3 lastPos;
        private float speed;
        private Transform jaw, innerJaw;
        private Transform[] feet;
        private Vector3 modelBaseLocal;
        private float lift;
        private Transform[] spine;
        private Transform neck, headTop;
        private float roar; // 0..1 weight of the roar pose
        [Header("Cri (fin de la radio)")]
        [Tooltip("Cambrure totale du dos vers l'arrière (degrés).")]
        [SerializeField] private float archBack = 55f;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            brain = GetComponent<MonsterBase>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                Debug.LogWarning($"[Xeno] {name} : pas d'Animator avec ses animations.");
                enabled = false;
                return;
            }
            modelRoot = animator.transform;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            // the model must look where it walks: head in front of the tail
            var head = RigUtil.FindHead(modelRoot);
            var tail = RigUtil.First(modelRoot, new[] { "tailroot", "tail01", "tail" });
            if (head != null && tail != null && RigUtil.FaceForward(transform, modelRoot, head.position, tail.position))
                Debug.Log($"[Xeno] {name} : modèle retourné de 180° (il regardait en arrière).");

            // root bones (trajectory / root / hips) are kept in place: the agent moves the monster, not the clip
            rootBones = new[] { RigUtil.First(modelRoot, new[] { "trajectory" }), RigUtil.First(modelRoot, new[] { "rootshjnt", "root" }) };
            rootBones = System.Array.FindAll(rootBones, t => t != null);
            rootRest = new Vector3[rootBones.Length];
            for (int i = 0; i < rootBones.Length; i++) rootRest[i] = modelRoot.InverseTransformPoint(rootBones[i].position);

            jaw = RigUtil.First(modelRoot, new[] { "jaw" }, "end", "nub");
            innerJaw = RigUtil.First(modelRoot, new[] { "proboscis" }, "top", "bot", "end", "nub");
            feet = RigUtil.Find(modelRoot, new[] { "toe", "ankle" }).ToArray();
            modelBaseLocal = modelRoot.localPosition;
            spine = RigUtil.Find(modelRoot, new[] { "spine" }, "end", "nub", "top").ToArray();
            neck = RigUtil.First(modelRoot, new[] { "neck" }, "end", "nub", "top");
            headTop = RigUtil.First(modelRoot, new[] { "headtop" }, "end", "nub");

            lastPos = transform.position;
            Play("idle", 0f);
            Debug.Log($"[Xeno] {name} : animations prêtes, os racine bloqués : " +
                      string.Join(", ", System.Array.ConvertAll(rootBones, t => t.name)));
        }

        private bool Has(string state) => animator.HasState(0, Animator.StringToHash(state));

        private void Play(string state, float fadeTime)
        {
            if (current == state || !Has(state)) return;
            current = state;
            if (fadeTime <= 0f) animator.Play(state, 0, Random.value);
            else animator.CrossFadeInFixedTime(state, fadeTime);
        }

        private void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 d = transform.position - lastPos;
            d.y = 0f;
            lastPos = transform.position;
            // teleports (after a catch) are not a speed
            bool catching = brain != null && brain.IsCatching;
            bool roaring = brain != null && brain.IsRoaring;
            roar = Mathf.MoveTowards(roar, roaring ? 1f : 0f, dt * (roaring ? 2.5f : 3f));
            if (roaring && !catching)
            {
                Play("idle", 0.2f); // stands still, the roar pose is added on top in LateUpdate
                animator.speed = 1f;
                return;
            }
            if (catching) speed = 0f;
            else if (d.magnitude < 2f) speed = Mathf.Lerp(speed, d.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
            if (catching)
            {
                if (!wasCatching) { current = null; Play(Has("kill1") ? (Random.value < 0.5f || !Has("kill2") ? "kill1" : "kill2") : "attack1", 0.05f); }
                wasCatching = true;
                animator.speed = 1.3f;
                return;
            }
            wasCatching = false;

            if (speed > runFrom)
            {
                float toPlayer = Vector3.Distance(transform.position, PlayerTracker.Feet);
                if (Time.time < clawUntil) { animator.speed = 1.25f; return; } // claw in progress
                if (toPlayer < clawRange && Time.time >= nextClaw)
                {
                    // runs while clawing: attack1 / attack2 in turn, then back to the run
                    clawIndex = 1 - clawIndex;
                    string claw = clawIndex == 0 ? "attack1" : "attack2";
                    if (Has(claw))
                    {
                        current = null;
                        Play(claw, 0.08f);
                        clawUntil = Time.time + clawMaxTime / 1.25f;
                        nextClaw = clawUntil + Random.Range(clawEvery.x, clawEvery.y);
                        animator.speed = 1.25f;
                        return;
                    }
                }
                Play("run1", fade);
                animator.speed = Mathf.Clamp(speed / runClipSpeed, 0.8f, 1.6f);
            }
            else if (speed > walkFrom)
            {
                Play("walk", fade);
                animator.speed = Mathf.Clamp(speed / walkClipSpeed, 0.6f, 1.8f);
            }
            else
            {
                Play("idle", fade * 2f);
                animator.speed = 1f;
            }
        }

        private void LateUpdate()
        {
            modelRoot.localPosition = modelBaseLocal;
            // in place: keep the root bones above the monster, only their height comes from the clip
            for (int i = 0; i < rootBones.Length; i++)
            {
                Vector3 p = modelRoot.InverseTransformPoint(rootBones[i].position);
                p.x = rootRest[i].x;
                p.z = rootRest[i].z;
                rootBones[i].position = modelRoot.TransformPoint(p);
            }

            if (brain != null && brain.IsCatching) Scream();
            if (roar > 0.001f) RoarPose(Mathf.SmoothStep(0f, 1f, roar));

            // never through the floor: the lowest toe stays on the ground
            if (feet.Length > 0 && !(brain != null && brain.IsCatching))
            {
                float minY = float.MaxValue;
                foreach (var f in feet) minY = Mathf.Min(minY, f.position.y);
                float need = Mathf.Max(0f, transform.position.y + footPad - minY);
                lift = need > lift ? need : Mathf.Lerp(lift, need, 1f - Mathf.Exp(-6f * Time.deltaTime));
                modelRoot.position += Vector3.up * lift;
            }
        }

        /// <summary>Monster roar: back arched backwards, head thrown up, mouth wide open, inner jaw out, body trembling.</summary>
        private void RoarPose(float w)
        {
            float t = Time.time;
            Vector3 right = transform.right;
            float tremble = Mathf.Sin(t * 38f) * 1.5f * w;
            int n = Mathf.Max(1, spine.Length);
            // negative angle around the right axis = the front goes up / backwards
            foreach (var s in spine)
                s.rotation = Quaternion.AngleAxis(-(archBack * 0.6f / n) * w + tremble, right) * s.rotation;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-archBack * 0.25f * w, right) * neck.rotation;
            if (headTop != null) headTop.rotation = Quaternion.AngleAxis(-archBack * 0.15f * w, right) * headTop.rotation;
            if (jaw != null)
                jaw.rotation = Quaternion.AngleAxis((jawOpen + 10f) * w + 5f * Mathf.Sin(t * 30f) * w, right) * jaw.rotation;
            if (innerJaw != null)
                innerJaw.position += Quaternion.AngleAxis(-archBack * w, right) * transform.forward * (innerJawOut * 0.5f * w);
        }

        private void Scream()
        {
            float t = Time.time;
            if (jaw != null)
                jaw.rotation = Quaternion.AngleAxis(jawOpen + 6f * Mathf.Sin(t * 40f), transform.right) * jaw.rotation;
            // the inner jaw shoots out toward the player's face, again and again
            if (innerJaw != null)
            {
                float punch = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 7f)), 3f);
                innerJaw.position += transform.forward * innerJawOut * punch;
            }
        }
    }
}
