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
            public Transform[] chain;          // joints that bend (all rotate)
            public Quaternion[] rest;          // their local rotations at start
            public Transform tipBone;          // the foot = tipBone.TransformPoint(tipLocal)
            public Vector3 tipLocal;
            public Vector3 home;               // foot rest position, in monster space
            public float reach;
            public int group;
            public Vector3 planted, from, to;
            public float t = 1f;               // 1 = on the ground
            public bool Stepping => t < 1f;
            public Vector3 Tip => tipBone.TransformPoint(tipLocal);
        }

        private readonly List<Leg> legs = new List<Leg>();
        private HashSet<Transform> boneSet; // skinned bones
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
            if (manual) foreach (var tip in legTips) AddLeg(tip, Vector3.zero, false);
            else
            {
                FindLegs(0.35f, 0.15f);
                if (legs.Count < 4) { legs.Clear(); FindLegs(0.6f, 0.05f); } // more tolerant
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
                                 (skinned == 0 || boneSet == null ? "Le FBX n'a pas gardé son squelette." :
                                  "Os : " + string.Join(", ", boneSet.Take(60).Select(b => b.name))));
                enabled = false;
            }
        }

        private void Start()
        {
            foreach (var l in legs) l.planted = l.from = l.to = Ground(transform.TransformPoint(l.home), l.reach);
        }

        // ---------- detection ----------

        /// <summary>
        /// Legs = end bones of the skeleton (no child bone). The foot is the far end of the mesh part that this
        /// bone moves (found from the skin weights), so legs made of only 2 bones (thigh > shin) work too.
        /// Kept: feet close to the ground and away from the body centre, with at least 2 bones.
        /// </summary>
        private void FindLegs(float lowFraction, float spreadFraction)
        {
            boneSet = new HashSet<Transform>();
            var farthest = new Dictionary<Transform, Vector3>(); // bone -> farthest vertex it moves (world)
            Bounds meshBounds = default;
            bool hasBounds = false;

            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var bones = smr.bones;
                foreach (var b in bones) if (b != null) boneSet.Add(b);
                if (smr.sharedMesh == null) continue;

                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var verts = baked.vertices;
                var weights = smr.sharedMesh.boneWeights;
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 w = m.MultiplyPoint3x4(verts[i]);
                    if (!hasBounds) { meshBounds = new Bounds(w, Vector3.zero); hasBounds = true; }
                    else meshBounds.Encapsulate(w);
                    if (i >= weights.Length) continue;
                    var bw = weights[i];
                    int bi = bw.boneIndex0;
                    if (bi < 0 || bi >= bones.Length || bones[bi] == null || bw.weight0 < 0.5f) continue;
                    var bone = bones[bi];
                    if (!farthest.TryGetValue(bone, out var best)
                        || (w - bone.position).sqrMagnitude > (best - bone.position).sqrMagnitude)
                        farthest[bone] = w;
                }
                Destroy(baked);
            }
            if (boneSet.Count == 0 || !hasBounds) return;

            float low = meshBounds.min.y + meshBounds.size.y * lowFraction;
            float minSpread = Mathf.Max(meshBounds.size.x, meshBounds.size.z) * spreadFraction;

            foreach (var b in boneSet)
            {
                if (b.Cast<Transform>().Any(c => boneSet.Contains(c))) continue;   // not an end bone
                if (RigUtil.Has(b, "spine", "tail", "head", "neck", "jaw", "root", "ik", "pole", "eye", "fang", "abdomen", "body"))
                    continue;                                                       // not a leg (IK helpers, spine...)
                bool skinnedTip = farthest.TryGetValue(b, out var foot);
                if (!skinnedTip) foot = b.position;                                // "_end" bone: the bone itself
                if (foot.y > low) continue;                                         // not near the ground
                Vector3 flat = foot - meshBounds.center; flat.y = 0f;
                if (flat.magnitude < minSpread) continue;                           // under the body (tail, jaw...)
                AddLeg(b, b.InverseTransformPoint(foot), skinnedTip);
            }
        }

        /// <summary>The bone and its parents, up to jointsPerLeg, stopping at a bone that splits (the body).</summary>
        private List<Transform> ChainOf(Transform end)
        {
            var chain = new List<Transform> { end };
            Transform p = end.parent;
            while (p != null && chain.Count < jointsPerLeg + 1 && p != transform && (boneSet == null || boneSet.Contains(p)))
            {
                int boneChildren = p.Cast<Transform>().Count(c => boneSet == null || boneSet.Contains(c));
                if (boneChildren > 1) break; // p is the body: stays fixed
                chain.Insert(0, p);
                p = p.parent;
            }
            return chain;
        }

        /// <param name="endBone">End bone of the leg.</param>
        /// <param name="tipLocal">Foot position in endBone space.</param>
        /// <param name="endBends">True if endBone itself is a joint (the foot is beyond it).</param>
        private void AddLeg(Transform endBone, Vector3 tipLocal, bool endBends)
        {
            var chain = ChainOf(endBone);
            if (!endBends) chain.RemoveAt(chain.Count - 1);
            if (chain.Count < 2) return; // 1 bone = not a leg (IK helper, tail...)
            var leg = new Leg
            {
                chain = chain.ToArray(),
                rest = chain.Select(c => c.localRotation).ToArray(),
                tipBone = endBone,
                tipLocal = tipLocal,
            };
            Vector3 foot = leg.Tip;
            leg.home = transform.InverseTransformPoint(foot);
            for (int i = 0; i < chain.Count - 1; i++) leg.reach += Vector3.Distance(chain[i].position, chain[i + 1].position);
            leg.reach += Vector3.Distance(chain[chain.Count - 1].position, foot);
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

        /// <summary>CCD IK: from the rest pose, bend the joints so that the foot reaches the target.</summary>
        private void Solve(Leg l, Vector3 target)
        {
            var c = l.chain;
            for (int i = 0; i < c.Length; i++) c[i].localRotation = l.rest[i];
            for (int it = 0; it < ikIterations; it++)
            {
                for (int j = c.Length - 1; j >= 0; j--)
                {
                    Vector3 toTip = l.Tip - c[j].position;
                    Vector3 toTarget = target - c[j].position;
                    if (toTip.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) continue;
                    c[j].rotation = Quaternion.FromToRotation(toTip, toTarget) * c[j].rotation;
                }
                if ((l.Tip - target).sqrMagnitude < 0.0001f) break;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            foreach (var l in legs) Gizmos.DrawWireSphere(l.planted, 0.04f);
        }
    }
}
