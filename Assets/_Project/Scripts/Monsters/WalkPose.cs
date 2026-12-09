using System.Linq;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Procedural walk for a humanoid rig that has no walk clip: legs step with IK (feet on the ground, knees bent),
    /// hips bob, arms hang and swing. Slow, heavy, creepy gait.
    /// IF the monster is frozen (Shadow in the light) THEN the pose stays exactly as it is, stuck mid-step.
    /// Runs after the Animator and MonsterGait.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class WalkPose : MonoBehaviour
    {
        [SerializeField] private Transform modelRoot;
        [Header("Marche")]
        [Tooltip("Vitesse (m/s) à laquelle la foulée est au maximum.")]
        [SerializeField] private float fullSpeed = 1.5f;
        [Tooltip("Longueur du pas (fraction de la jambe).")]
        [SerializeField] private float stride = 0.75f;
        [Tooltip("Hauteur du pied levé (fraction de la jambe).")]
        [SerializeField] private float lift = 0.12f;
        [Tooltip("Genoux un peu pliés : le bassin descend de cette fraction de la jambe.")]
        [SerializeField] private float crouch = 0.05f;
        [Tooltip("Balancement des bras (degrés).")]
        [SerializeField] private float armSwing = 18f;
        [Tooltip("Penché en avant (degrés) : démarche inquiétante.")]
        [SerializeField] private float lean = 8f;
        [Header("Course")]
        [Tooltip("Vitesse (m/s) à laquelle il court à fond : entre la marche et ça, la démarche passe de la marche à la course.")]
        [SerializeField] private float runSpeed = 5.5f;
        [SerializeField] private float runStride = 1.35f;
        [SerializeField] private float runLift = 0.38f;
        [SerializeField] private float runLean = 24f;
        [SerializeField] private float runArmSwing = 55f;
        [SerializeField] private bool logDetection = true;

        private Transform hips, chest, head;
        private Transform lThigh, lCalf, lFoot, rThigh, rCalf, rFoot;
        private Transform lArm, lFore, lHand, rArm, rFore, rHand;
        private float legLen, footHeight;
        private Quaternion lFootRel, rFootRel;
        private Transform[] posed;
        private Quaternion[] restRot;
        private Vector3 hipsRestLocal;
        private Animator animator;
        private MonsterBase brain;
        private Vector3 lastPos;
        private float speed, phase, run;
        private bool ok;

        private void Awake()
        {
            if (modelRoot == null)
            {
                var a = GetComponentInChildren<Animator>(true);
                modelRoot = a != null ? a.transform : (transform.childCount > 0 ? transform.GetChild(0) : null);
            }
            if (modelRoot == null) { enabled = false; return; }
            brain = GetComponent<MonsterBase>();
            animator = modelRoot.GetComponentInChildren<Animator>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            string[] helpers = { "ctrl", "control", "ik", "target", "pole", "end", "nub", "twist", "roll", "rotation", "locator" };
            var legs = RigUtil.Find(modelRoot, new[] { "thigh", "upleg", "upperleg", "legupper" }, helpers);
            var arms = RigUtil.Find(modelRoot, new[] { "upperarm", "uparm", "arm" },
                helpers.Concat(new[] { "fore", "lower", "down", "armature" }).ToArray());
            lThigh = Side(legs, true); rThigh = Side(legs, false);
            lArm = Side(arms, true); rArm = Side(arms, false);
            Limb(lThigh, out lCalf, out lFoot); Limb(rThigh, out rCalf, out rFoot);
            Limb(lArm, out lFore, out lHand); Limb(rArm, out rFore, out rHand);
            hips = RigUtil.First(modelRoot, new[] { "hips", "pelvis" }, helpers) ?? (lThigh != null ? lThigh.parent : null);
            var spines = hips != null ? RigUtil.Find(hips, new[] { "spine", "chest" }, helpers) : null;
            chest = spines != null && spines.Count > 0 ? spines[spines.Count - 1] : null;
            head = RigUtil.FindHead(modelRoot);

            ok = hips != null && lThigh != null && rThigh != null && lFoot != null && rFoot != null;
            if (logDetection)
                Debug.Log($"[WalkPose] {name} : bassin={N(hips)} torse={N(chest)} jambe G={N(lThigh)}>{N(lCalf)}>{N(lFoot)} " +
                          $"jambe D={N(rThigh)}>{N(rCalf)}>{N(rFoot)} bras G={N(lArm)}>{N(lFore)} bras D={N(rArm)}>{N(rFore)}");
            if (!ok) { Debug.LogWarning($"[WalkPose] {name} : squelette incomplet, pas de marche."); enabled = false; return; }

            // model imported backwards? toes must point forward
            var toe = RigUtil.NextInLimb(lFoot);
            if (toe != null && RigUtil.FaceForward(transform, modelRoot, toe.position, lFoot.position))
            {
                Debug.Log($"[WalkPose] {name} : modèle retourné de 180°.");
                (lThigh, rThigh) = (rThigh, lThigh); (lCalf, rCalf) = (rCalf, lCalf); (lFoot, rFoot) = (rFoot, lFoot);
                (lArm, rArm) = (rArm, lArm); (lFore, rFore) = (rFore, lFore); (lHand, rHand) = (rHand, lHand);
            }

            legLen = Vector3.Distance(lThigh.position, lCalf.position) + Vector3.Distance(lCalf.position, lFoot.position);
            footHeight = Mathf.Max(0f, lFoot.position.y - transform.position.y);
            lFootRel = Quaternion.Inverse(transform.rotation) * lFoot.rotation;
            rFootRel = Quaternion.Inverse(transform.rotation) * rFoot.rotation;
            posed = new[] { hips, chest, head, lThigh, lCalf, lFoot, rThigh, rCalf, rFoot, lArm, lFore, lHand, rArm, rFore, rHand }
                .Where(t => t != null).Distinct().ToArray();
            restRot = posed.Select(t => t.localRotation).ToArray();
            hipsRestLocal = hips.localPosition;
            lastPos = transform.position;
        }

        private static string N(Transform t) => t != null ? t.name : "?";

        private Transform Side(System.Collections.Generic.List<Transform> list, bool left)
        {
            Transform best = null;
            foreach (var t in list)
            {
                float x = transform.InverseTransformPoint(t.position).x;
                if (left ? x >= 0f : x <= 0f) continue;
                if (best == null || RigUtil.Depth(t, modelRoot) < RigUtil.Depth(best, modelRoot)) best = t;
            }
            return best;
        }

        private static void Limb(Transform upper, out Transform lower, out Transform end)
        {
            lower = upper != null ? RigUtil.NextInLimb(upper) : null;
            end = lower != null ? RigUtil.NextInLimb(lower) : null;
        }

        private void LateUpdate()
        {
            if (!ok) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            bool frozen = brain != null && brain.IsFrozen;
            Vector3 d = transform.position - lastPos; d.y = 0f;
            lastPos = transform.position;
            if (!frozen)
            {
                bool catching = brain != null && brain.IsCatching;
                if (catching) speed = 0f;
                else if (d.magnitude < 2f) speed = Mathf.Lerp(speed, d.magnitude / dt, 1f - Mathf.Exp(-6f * dt));
            }
            float k = Mathf.Clamp01(speed / Mathf.Max(0.05f, fullSpeed));
            run = Mathf.Clamp01((speed - fullSpeed) / Mathf.Max(0.05f, runSpeed - fullSpeed)); // 0 = walk, 1 = full run
            float strideLen = legLen * Mathf.Lerp(stride, runStride, run) * k;
            if (!frozen) phase += dt * (speed / Mathf.Max(0.05f, Mathf.Max(strideLen, legLen * 0.2f) * 2f)) * Mathf.PI * 2f;

            // start from the rest pose when no clip drives the bones (otherwise the rotations add up)
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                for (int i = 0; i < posed.Length; i++) posed[i].localRotation = restRot[i];
                hips.localPosition = hipsRestLocal;
            }

            Vector3 up = transform.up, fwd = transform.forward, right = transform.right;
            float groundY = transform.position.y;

            // hips: down a bit (knees bent), bobbing twice per cycle, leaning forward
            float leanNow = Mathf.Lerp(lean, runLean, run);
            hips.position -= up * legLen * (crouch + 0.05f * run + Mathf.Lerp(0.03f, 0.07f, run) * k * Mathf.Abs(Mathf.Sin(phase)));
            if (chest != null) chest.rotation = Quaternion.AngleAxis(leanNow + 3f * k * Mathf.Sin(phase * 2f), right) * chest.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(-leanNow * 0.6f, right) * head.rotation; // keeps looking ahead

            // legs
            Leg(lThigh, lCalf, lFoot, lFootRel, phase, groundY, strideLen, -1f);
            Leg(rThigh, rCalf, rFoot, rFootRel, phase + Mathf.PI, groundY, strideLen, 1f);

            // arms hanging along the body, swinging opposite to the legs
            Arm(lArm, lFore, phase + Mathf.PI, -1f, k);
            Arm(rArm, rFore, phase, 1f, k);
        }

        private void Leg(Transform a, Transform b, Transform c, Quaternion footRel, float ph, float groundY, float strideLen, float side)
        {
            Vector3 fwd = transform.forward, up = transform.up, right = transform.right;
            Vector3 root = a.position;
            float swing = Mathf.Sin(ph) * strideLen * 0.5f;
            float raised = Mathf.Max(0f, Mathf.Cos(ph)) * legLen * Mathf.Lerp(lift, runLift, run) * Mathf.Clamp01(strideLen / (legLen * 0.15f));
            Vector3 target = new Vector3(root.x, groundY + footHeight, root.z) + fwd * swing + up * raised + right * side * legLen * 0.02f;
            Vector3 pole = root + fwd * legLen + up * -legLen * 0.3f;
            TwoBoneIK(a, b, c, target, pole);
            c.rotation = transform.rotation * footRel; // foot stays flat
        }

        private void Arm(Transform a, Transform b, float ph, float side, float k)
        {
            if (a == null || b == null) return;
            Vector3 up = transform.up, right = transform.right;
            Vector3 down = Quaternion.AngleAxis(Mathf.Sin(ph) * Mathf.Lerp(armSwing, runArmSwing, run) * Mathf.Lerp(0.2f, 1f, k), right) * (-up * 0.97f + right * side * 0.22f);
            a.rotation = Quaternion.FromToRotation(b.position - a.position, down) * a.rotation;
            var c = RigUtil.NextInLimb(b);
            if (c == null) return;
            // elbow slightly bent when walking, strongly bent (fists forward) when running
            Vector3 foreDir = Quaternion.AngleAxis(-12f - 8f * k * Mathf.Max(0f, Mathf.Sin(ph)) - 65f * run, right) * down;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, foreDir) * b.rotation;
        }

        private static void TwoBoneIK(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            float l1 = Vector3.Distance(a.position, b.position);
            float l2 = Vector3.Distance(b.position, c.position);
            Vector3 toT = target - a.position;
            float dist = Mathf.Clamp(toT.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            Vector3 n = toT.sqrMagnitude > 1e-6f ? toT.normalized : Vector3.down;
            Vector3 p = Vector3.ProjectOnPlane(pole - a.position, n);
            if (p.sqrMagnitude < 1e-6f) p = Vector3.ProjectOnPlane(Vector3.forward, n);
            p.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 joint = a.position + n * l1 * cosA + p * l1 * sinA;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, joint - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + n * dist - b.position) * b.rotation;
        }
    }
}
