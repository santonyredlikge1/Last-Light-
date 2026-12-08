using System.Linq;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Turns any humanoid rig into a creature that runs on all fours (Gollum-like):
    /// back bent forward, hands and feet on the ground, diagonal gait, head up looking ahead, body rocking.
    /// Bones are found automatically (Unity Humanoid avatar, or names: Mixamo, Biped, Blender...), or set by hand.
    /// Works on top of the model's own animation (idle breathing, face...): runs after the Animator and MonsterGait.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CrawlPose : MonoBehaviour
    {
        [Tooltip("Racine du modèle. Vide = premier Animator trouvé.")]
        [SerializeField] private Transform modelRoot;

        [Header("Os (vide = détection automatique)")]
        [SerializeField] private Transform hips;
        [SerializeField] private Transform chest;
        [SerializeField] private Transform head;
        [SerializeField] private Transform leftArm, rightArm;     // upper arms
        [SerializeField] private Transform leftThigh, rightThigh;

        [Header("Posture")]
        [Tooltip("Hauteur des épaules (fraction de la longueur du bras) : plus petit = plus écrasé.")]
        [SerializeField] private float shoulderHeight = 0.8f;
        [Tooltip("Hauteur du bassin (fraction de la longueur de la jambe).")]
        [SerializeField] private float hipHeight = 0.6f;
        [Tooltip("Mains posées devant les épaules (fraction du bras).")]
        [SerializeField] private float handsForward = 0.25f;
        [Tooltip("Pieds écartés sur les côtés (fraction de la jambe) : genoux en grenouille.")]
        [SerializeField] private float feetOut = 0.3f;
        [Tooltip("Relève la tête pour regarder devant (0 = suit le dos, 1 = regarde droit devant).")]
        [SerializeField, Range(0f, 1.2f)] private float headUp = 0.85f;

        [Header("Course")]
        [Tooltip("Vitesse (m/s) à laquelle la foulée est au maximum.")]
        [SerializeField] private float fullSpeed = 7f;
        [Tooltip("Longueur de la foulée (fraction de la jambe).")]
        [SerializeField] private float stride = 0.55f;
        [Tooltip("Hauteur des mains/pieds levés (fraction de la jambe).")]
        [SerializeField] private float lift = 0.22f;
        [Tooltip("Balancement du corps (degrés).")]
        [SerializeField] private float rock = 8f;
        [SerializeField] private bool logDetection = true;

        private Transform leftFore, rightFore, leftHand, rightHand;
        private Transform leftCalf, rightCalf, leftFoot, rightFoot;
        private float armLen, legLen;
        private Vector3 rootBaseLocal;
        private Vector3 lastPos;
        private float speed, phase;
        private bool ok;
        private Animator animator;
        private MonsterBase brain;
        private Transform jaw;
        [Header("Screamer")]
        [Tooltip("Ouverture de la mâchoire pendant le cri (degrés).")]
        [SerializeField] private float jawOpen = 32f;
        private Transform[] posed;
        private Quaternion[] restRot;

        private void Awake()
        {
            if (modelRoot == null)
            {
                var a = GetComponentInChildren<Animator>();
                modelRoot = a != null ? a.transform : null;
            }
            if (modelRoot == null) { Debug.LogWarning($"[CrawlPose] {name} : pas de modèle."); enabled = false; return; }
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            FindBones();
            ok = hips != null && chest != null && leftArm != null && rightArm != null && leftThigh != null && rightThigh != null
                 && leftHand != null && rightHand != null && leftFoot != null && rightFoot != null;

            if (logDetection)
                Debug.Log($"[CrawlPose] {name} : bassin={N(hips)} torse={N(chest)} tête={N(head)} " +
                          $"bras G={N(leftArm)}>{N(leftFore)}>{N(leftHand)} bras D={N(rightArm)}>{N(rightFore)}>{N(rightHand)} " +
                          $"jambe G={N(leftThigh)}>{N(leftCalf)}>{N(leftFoot)} jambe D={N(rightThigh)}>{N(rightCalf)}>{N(rightFoot)}");
            if (!ok)
            {
                Debug.LogWarning($"[CrawlPose] {name} : squelette incomplet, la course à quatre pattes est désactivée " +
                                 "(remplis les os à la main dans l'inspecteur).");
                enabled = false;
                return;
            }

            // model imported backwards? the toes / knees must point forward
            Transform toe = RigUtil.NextInLimb(leftFoot);
            Vector3 front = toe != null ? toe.position : leftFoot.position;
            Vector3 back = toe != null ? leftFoot.position : hips.position;
            if (toe != null && RigUtil.FaceForward(transform, modelRoot, front, back))
            {
                Debug.Log($"[CrawlPose] {name} : modèle retourné de 180° (il regardait en arrière).");
                // after the turn, its left is on our right
                (leftArm, rightArm) = (rightArm, leftArm);
                (leftFore, rightFore) = (rightFore, leftFore);
                (leftHand, rightHand) = (rightHand, leftHand);
                (leftThigh, rightThigh) = (rightThigh, leftThigh);
                (leftCalf, rightCalf) = (rightCalf, leftCalf);
                (leftFoot, rightFoot) = (rightFoot, leftFoot);
            }

            armLen = Vector3.Distance(leftArm.position, leftFore.position) + Vector3.Distance(leftFore.position, leftHand.position);
            legLen = Vector3.Distance(leftThigh.position, leftCalf.position) + Vector3.Distance(leftCalf.position, leftFoot.position);
            rootBaseLocal = modelRoot.localPosition;
            lastPos = transform.position;

            // without a playing Animator nothing resets the bones each frame: keep the rest pose to start from
            animator = modelRoot.GetComponent<Animator>();
            brain = GetComponent<MonsterBase>();
            jaw = RigUtil.First(modelRoot, new[] { "jaw" }, "ctrl", "control", "ik", "target", "end", "nub", "global");
            posed = new[] { hips, chest, head, jaw, leftArm, leftFore, leftHand, rightArm, rightFore, rightHand,
                            leftThigh, leftCalf, leftFoot, rightThigh, rightCalf, rightFoot }.Where(t => t != null).Distinct().ToArray();
            restRot = posed.Select(t => t.localRotation).ToArray();
        }

        private static string N(Transform t) => t != null ? t.name : "?";

        // ---------- bones ----------

        private void FindBones()
        {
            var animator = modelRoot.GetComponent<Animator>();
            if (animator != null && animator.isHuman)
            {
                if (hips == null) hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (head == null) head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (leftArm == null) leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                if (rightArm == null) rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (leftThigh == null) leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                if (rightThigh == null) rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            }

            // helper bones (IK targets, controllers, poles) are never the real body
            string[] helpers = { "ctrl", "control", "ik", "target", "rotation", "locator", "pole", "end", "nub", "twist", "roll" };
            if (hips == null) hips = RigUtil.First(modelRoot, new[] { "hips", "pelvis" }, helpers);
            if (hips == null) hips = RigUtil.First(modelRoot, new[] { "hip" }, helpers.Concat(new[] { "thigh", "leg" }).ToArray());
            if (chest == null && hips != null)
            {
                var spines = RigUtil.Find(hips, new[] { "chest", "spine" }, helpers);
                chest = spines.Count > 0 ? spines[spines.Count - 1] : null; // the highest one
            }
            if (head == null) head = RigUtil.FindHead(modelRoot);

            var arms = RigUtil.Find(modelRoot, new[] { "upperarm", "uparm", "arm" },
                helpers.Concat(new[] { "fore", "lower", "down", "armature" }).ToArray());
            var legs = RigUtil.Find(modelRoot, new[] { "thigh", "upleg", "upperleg", "legupper" }, helpers);
            if (leftArm == null) leftArm = Side(arms, true);
            if (rightArm == null) rightArm = Side(arms, false);
            if (leftThigh == null) leftThigh = Side(legs, true);
            if (rightThigh == null) rightThigh = Side(legs, false);

            Limb(leftArm, out leftFore, out leftHand);
            Limb(rightArm, out rightFore, out rightHand);
            Limb(leftThigh, out leftCalf, out leftFoot);
            Limb(rightThigh, out rightCalf, out rightFoot);
            AttachFoot(leftCalf, true);
            AttachFoot(rightCalf, false);
        }

        /// <summary>
        /// Rigs made with IK in Blender often keep the foot under a controller, not under the shin:
        /// the shin would move without its foot. Put the foot back under the shin.
        /// </summary>
        private void AttachFoot(Transform calf, bool left)
        {
            if (calf == null) return;
            string[] helpers = { "ctrl", "control", "ik", "target", "rotation", "locator", "pole", "end", "nub", "roll", "heel" };
            var feet = RigUtil.Find(modelRoot, new[] { "foot" }, helpers);
            foreach (var f in feet)
            {
                if (f.IsChildOf(calf)) return; // already attached
                if (Side(new System.Collections.Generic.List<Transform> { f }, left) != f) continue;
                f.SetParent(calf, true);
                Debug.Log($"[CrawlPose] {name} : pied {f.name} rattaché à {calf.name}.");
                return;
            }
        }

        /// <summary>Left = on the monster's left (negative x), using the rest pose.</summary>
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

        // ---------- every frame ----------

        private void LateUpdate()
        {
            if (!ok) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 d = transform.position - lastPos;
            d.y = 0f;
            lastPos = transform.position;
            bool catching = brain != null && brain.IsCatching;
            if (catching) speed = 0f; // moved to the player's face: not running
            else if (d.magnitude < 2f) speed = Mathf.Lerp(speed, d.magnitude / dt, 1f - Mathf.Exp(-8f * dt));
            float k = Mathf.Clamp01(speed / Mathf.Max(0.01f, fullSpeed));
            float strideLen = legLen * stride * Mathf.Lerp(0.25f, 1f, k);
            // one full cycle = two strides travelled
            phase += dt * (speed / Mathf.Max(0.05f, strideLen * 2f)) * Mathf.PI * 2f + dt * 0.6f;

            Vector3 up = transform.up, fwd = transform.forward, right = transform.right;
            float groundY = transform.position.y;

            // 0) start from the rest pose when no clip is playing (otherwise the bends add up every frame)
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                for (int i = 0; i < posed.Length; i++) posed[i].localRotation = restRot[i];

            // 1) back bent forward: shoulders and hips at their crawling heights
            modelRoot.localPosition = rootBaseLocal;
            float torsoLen = Vector3.Distance(hips.position, chest.position);
            float rise = Mathf.Clamp((armLen * shoulderHeight - legLen * hipHeight) / Mathf.Max(0.01f, torsoLen), -0.6f, 0.95f);
            float pitch = Mathf.Asin(rise) * Mathf.Rad2Deg + 4f * k * Mathf.Sin(phase * 2f);
            Vector3 torsoDir = Quaternion.AngleAxis(-pitch, right) * fwd;
            torsoDir = Quaternion.AngleAxis(Mathf.Sin(phase) * rock * Mathf.Lerp(0.3f, 1f, k), fwd) * torsoDir;
            Vector3 before = chest.position - hips.position;
            Quaternion bend = Quaternion.FromToRotation(before, torsoDir);
            hips.rotation = bend * hips.rotation;
            float bentBy = Vector3.SignedAngle(before, torsoDir, right); // negative = leaned forward

            // 2) head up, looking ahead
            if (head != null)
                head.rotation = Quaternion.AngleAxis(-bentBy * headUp, right) * head.rotation;

            // 3) whole body down so the hips are at crawling height
            float drop = (hips.position.y - groundY) - legLen * hipHeight;
            modelRoot.position -= up * drop;
            // centre the bent body over the monster (otherwise the chest sticks out far in front)
            float ahead = Vector3.Dot((hips.position + chest.position) * 0.5f - transform.position, fwd);
            modelRoot.position -= fwd * ahead;

            // screamer: it jumps on the player, grabs his head with both hands and screams, mouth wide open
            if (brain != null && brain.IsCatching && PlayerTracker.Head != null)
            {
                Scream(PlayerTracker.Head);
                PlaceLimb(rightThigh, rightCalf, rightFoot, phase, 1f, false, groundY, strideLen);
                PlaceLimb(leftThigh, leftCalf, leftFoot, phase + Mathf.PI, -1f, false, groundY, strideLen);
                return;
            }

            // 4) hands and feet on the ground, diagonal gait (left hand with right foot)
            PlaceLimb(leftArm, leftFore, leftHand, phase, -1f, true, groundY, strideLen);
            PlaceLimb(rightArm, rightFore, rightHand, phase + Mathf.PI, 1f, true, groundY, strideLen);
            PlaceLimb(rightThigh, rightCalf, rightFoot, phase, 1f, false, groundY, strideLen);
            PlaceLimb(leftThigh, leftCalf, leftFoot, phase + Mathf.PI, -1f, false, groundY, strideLen);
        }

        private void Scream(Transform player)
        {
            Vector3 right = transform.right, up = transform.up;
            float t = Time.time;
            // head shaking with rage
            if (head != null)
                head.rotation = Quaternion.Euler((Mathf.PerlinNoise(t * 9f, 0.1f) - 0.5f) * 10f,
                                                 (Mathf.PerlinNoise(0.4f, t * 9f) - 0.5f) * 14f,
                                                 (Mathf.PerlinNoise(t * 9f, 0.8f) - 0.5f) * 10f) * head.rotation;
            // mouth wide open, trembling
            if (jaw != null)
                jaw.rotation = Quaternion.AngleAxis(jawOpen + 6f * Mathf.Sin(t * 45f), right) * jaw.rotation;
            // hands on each side of the player's head, elbows out
            float len = armLen;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Transform a = left ? leftArm : rightArm, b = left ? leftFore : rightFore, c = left ? leftHand : rightHand;
                float side = left ? -1f : 1f;
                Vector3 grip = player.position + right * side * 0.17f - up * 0.04f;
                Vector3 pole = a.position + right * side * len - up * len * 0.4f;
                TwoBoneIK(a, b, c, grip, pole);
            }
        }

        private void PlaceLimb(Transform a, Transform b, Transform c, float ph, float side, bool arm, float groundY, float strideLen)
        {
            Vector3 fwd = transform.forward, right = transform.right;
            float len = arm ? armLen : legLen;
            Vector3 root = a.position;

            // swing: forward while lifted, backward while on the ground
            float swing = Mathf.Sin(ph) * strideLen * 0.5f;
            float raised = Mathf.Max(0f, Mathf.Cos(ph)) * legLen * lift * Mathf.Clamp01(strideLen / (legLen * 0.2f));

            Vector3 target = new Vector3(root.x, groundY, root.z)
                             + fwd * ((arm ? handsForward : -0.1f) * len + swing)
                             + right * side * (arm ? 0.12f : feetOut) * len
                             + Vector3.up * raised;

            // elbows point back and out, knees out and forward (frog-like)
            Vector3 pole = arm ? root - fwd * len + right * side * len * 0.6f + Vector3.up * len * 0.5f
                               : root + fwd * len * 0.4f + right * side * len * 1.2f + Vector3.up * len * 0.6f;
            TwoBoneIK(a, b, c, target, pole);
        }

        /// <summary>Bends a 3-bone limb so that its end reaches the target, the middle joint toward the pole.</summary>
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
