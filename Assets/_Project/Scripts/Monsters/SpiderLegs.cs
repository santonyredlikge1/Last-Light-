using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Procedural spider legs: each foot stays planted on the ground and steps when the body has moved too far
    /// (alternating groups, like a real spider), with a small arc. Each leg chain is bent toward its foot by CCD IK.
    /// Works on any rigged model: the leg chains are found automatically (low "tip" bones), or set "legTips" by hand.
    /// Runs after the Animator and MonsterGait, so the model's own animation still plays on the body.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class SpiderLegs : MonoBehaviour
    {
        [Tooltip("Racine du modèle (le squelette). Vide = premier Animator / SkinnedMeshRenderer trouvé.")]
        [SerializeField] private Transform modelRoot;
        [Tooltip("Optionnel : le bout de chaque patte (os). Vide = détection automatique.")]
        [SerializeField] private Transform[] legTips;
        [Tooltip("Nombre d'os qui plient par patte (sans compter le bout).")]
        [SerializeField, Range(2, 5)] private int jointsPerLeg = 3;

        [Header("Pas")]
        [Tooltip("Longueur d'un pas (fraction de la longueur de la patte).")]
        [SerializeField] private float stepLength = 0.45f;
        [Tooltip("Hauteur de la patte levée (fraction de la longueur de la patte).")]
        [SerializeField] private float stepHeight = 0.25f;
        [SerializeField] private float stepTime = 0.12f;
        [Tooltip("Les pattes visent un peu en avant quand l'araignée court.")]
        [SerializeField] private float lead = 0.12f;
        [SerializeField] private LayerMask ground = ~0;
        [SerializeField] private int ikIterations = 8;
        [SerializeField] private bool logDetection = true;

        private class Leg
        {
            public Transform[] chain;          // joints..., tip (last)
            public Quaternion[] rest;          // local rotations at start
            public Vector3 home;               // tip rest position, in monster space
            public float reach;
            public int group;
            public Vector3 planted, from, to;
            public float t = 1f;               // 1 = on the ground
            public bool Stepping => t < 1f;
        }

        private readonly List<Leg> legs = new List<Leg>();
        private HashSet<Transform> boneSet; // skinned bones (null = every transform counts as a bone)
        private Vector3 lastPos;
        private Vector3 velocity;

        private void Awake()
        {
            if (modelRoot == null)
            {
                var a = GetComponentInChildren<Animator>();
                var smr = GetComponentInChildren<SkinnedMeshRenderer>();
                modelRoot = a != null ? a.transform : smr != null ? smr.transform.parent : null;
            }
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            // model imported backwards? its head must be in front
            var head = modelRoot != null ? RigUtil.FindHead(modelRoot) : null;
            var rends = GetComponentsInChildren<Renderer>();
            if (head != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                if (RigUtil.FaceForward(transform, modelRoot, head.position, b.center))
                    Debug.Log($"[SpiderLegs] {name} : modèle retourné de 180° (il regardait en arrière).");
            }

            bool manual = legTips != null && legTips.Length > 0 && legTips.All(t => t != null);
            IEnumerable<Transform> tips = manual ? (IEnumerable<Transform>)legTips : FindTips(0.3f, 0.2f);
            foreach (var tip in tips) AddLeg(tip);
            if (!manual && legs.Count < 4)
            {
                // second try, more tolerant (legs higher / closer to the body)
                legs.Clear();
                foreach (var tip in FindTips(0.55f, 0.08f)) AddLeg(tip);
            }
            AssignGroups();
            lastPos = transform.position;

            if (logDetection)
                Debug.Log($"[SpiderLegs] {name} : {legs.Count} pattes trouvées : " +
                          string.Join(", ", legs.Select(l => string.Join(">", l.chain.Select(b => b.name)))));
            if (legs.Count == 0)
            {
                int skinned = GetComponentsInChildren<SkinnedMeshRenderer>().Length;
                int meshes = GetComponentsInChildren<MeshRenderer>().Length;
                Debug.LogWarning($"[SpiderLegs] {name} : aucune patte trouvée. Maillages avec squelette (Skinned) : {skinned}, " +
                                 $"maillages rigides : {meshes}, os : {(boneSet != null ? boneSet.Count : 0)}. " +
                                 (skinned == 0 ? "Le FBX n'a pas gardé son squelette : il faut le refaire (Blender)." :
                                  "Os : " + string.Join(", ", boneSet.Take(60).Select(b => b.name))));
                enabled = false;
            }
        }

        private void Start()
        {
            foreach (var l in legs) l.planted = l.from = l.to = Ground(transform.TransformPoint(l.home), l.reach);
        }

        // ---------- detection ----------

        /// <summary>Leaf bones close to the ground and away from the body centre = feet.</summary>
        private List<Transform> FindTips(float lowFraction, float spreadFraction)
        {
            var bones = boneSet = new HashSet<Transform>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var b in smr.bones) if (b != null) bones.Add(b);
            if (bones.Count == 0 && modelRoot != null)
                foreach (var t in modelRoot.GetComponentsInChildren<Transform>()) bones.Add(t);
            if (bones.Count == 0) return new List<Transform>();

            Bounds bb = new Bounds(bones.First().position, Vector3.zero);
            foreach (var b in bones) bb.Encapsulate(b.position);
            float low = bb.min.y + bb.size.y * lowFraction;
            float minSpread = Mathf.Max(bb.size.x, bb.size.z) * spreadFraction;

            var result = new List<Transform>();
            foreach (var b in bones)
            {
                if (b.Cast<Transform>().Any(c => bones.Contains(c))) continue;     // not a leaf
                if (b.position.y > low) continue;                                  // not near the ground
                Vector3 flat = b.position - bb.center; flat.y = 0f;
                if (flat.magnitude < minSpread) continue;                           // under the body (tail, jaw...)
                if (ChainOf(b, bones).Count < 3) continue;                          // not a real leg
                result.Add(b);
            }
            return result;
        }

        /// <summary>The tip and its parents, up to jointsPerLeg joints, stopping at a bone that splits (the body).</summary>
        private List<Transform> ChainOf(Transform tip, HashSet<Transform> bones)
        {
            var chain = new List<Transform> { tip };
            Transform p = tip.parent;
            while (p != null && chain.Count <= jointsPerLeg && (bones == null || bones.Contains(p)) && p != transform)
            {
                chain.Insert(0, p);
                int boneChildren = p.Cast<Transform>().Count(c => bones == null || bones.Contains(c));
                if (boneChildren > 1) { chain.RemoveAt(0); break; } // p is the body: keep it fixed
                p = p.parent;
            }
            return chain;
        }

        private void AddLeg(Transform tip)
        {
            var chain = ChainOf(tip, boneSet != null && boneSet.Count > 0 ? boneSet : null);
            if (chain.Count < 3) return;
            var leg = new Leg
            {
                chain = chain.ToArray(),
                rest = chain.Select(c => c.localRotation).ToArray(),
                home = transform.InverseTransformPoint(tip.position)
            };
            for (int i = 0; i < chain.Count - 1; i++) leg.reach += Vector3.Distance(chain[i].position, chain[i + 1].position);
            legs.Add(leg);
        }

        /// <summary>Alternating tripods: on each side, every other leg (front to back); the other side is shifted.</summary>
        private void AssignGroups()
        {
            foreach (var side in legs.GroupBy(l => l.home.x >= 0f))
            {
                int i = side.Key ? 0 : 1;
                foreach (var l in side.OrderByDescending(l => l.home.z)) l.group = i++ % 2;
            }
        }

        // ---------- every frame ----------

        private void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 moved = transform.position - lastPos;
            lastPos = transform.position;
            bool teleported = moved.magnitude > 2f;
            if (!teleported) velocity = Vector3.Lerp(velocity, moved / dt, 1f - Mathf.Exp(-8f * dt));
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            float duration = stepTime * Mathf.Lerp(1.6f, 0.7f, Mathf.Clamp01(speed / 4f));

            bool anyStepping0 = legs.Any(l => l.group == 0 && l.Stepping);
            bool anyStepping1 = legs.Any(l => l.group == 1 && l.Stepping);

            foreach (var l in legs)
            {
                Vector3 desired = Ground(transform.TransformPoint(l.home) + Flat(velocity) * lead, l.reach);

                if (teleported || Vector3.Distance(l.planted, desired) > l.reach * 2.5f)
                {
                    l.planted = l.from = l.to = desired;
                    l.t = 1f;
                }
                else if (!l.Stepping)
                {
                    bool otherGroupStepping = l.group == 0 ? anyStepping1 : anyStepping0;
                    if (!otherGroupStepping && Vector3.Distance(l.planted, desired) > l.reach * stepLength)
                    {
                        l.from = l.planted;
                        l.to = desired;
                        l.t = 0f;
                    }
                }

                if (l.Stepping)
                {
                    l.to = desired; // follow the body while in the air
                    l.t = Mathf.Min(1f, l.t + dt / duration);
                    float s = Mathf.SmoothStep(0f, 1f, l.t);
                    l.planted = Vector3.Lerp(l.from, l.to, s) + Vector3.up * Mathf.Sin(l.t * Mathf.PI) * l.reach * stepHeight;
                }

                Solve(l, l.planted);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Ground point under "p" (ignores the monster and the player).</summary>
        private Vector3 Ground(Vector3 p, float reach)
        {
            float up = Mathf.Max(1f, reach * 2f);
            var hits = Physics.RaycastAll(p + Vector3.up * up, Vector3.down, up * 2.5f, ground, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 point = new Vector3(p.x, transform.position.y, p.z);
            foreach (var h in hits)
            {
                if (h.transform.IsChildOf(transform) || h.collider is CharacterController) continue;
                if (h.distance < best) { best = h.distance; point = h.point; }
            }
            return point;
        }

        /// <summary>CCD IK: from the rest pose, bend the joints so that the tip reaches the target.</summary>
        private void Solve(Leg l, Vector3 target)
        {
            var c = l.chain;
            for (int i = 0; i < c.Length; i++) c[i].localRotation = l.rest[i];
            Transform tip = c[c.Length - 1];
            for (int it = 0; it < ikIterations; it++)
            {
                for (int j = c.Length - 2; j >= 0; j--)
                {
                    Vector3 toTip = tip.position - c[j].position;
                    Vector3 toTarget = target - c[j].position;
                    if (toTip.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) continue;
                    c[j].rotation = Quaternion.FromToRotation(toTip, toTarget) * c[j].rotation;
                }
                if ((tip.position - target).sqrMagnitude < 0.0001f) break;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            foreach (var l in legs) Gizmos.DrawWireSphere(l.planted, 0.04f);
        }
    }
}
