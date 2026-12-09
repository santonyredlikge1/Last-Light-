using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Victory party: makes a monster dance, on the beat of the victory music (procedural, from its own skeleton).
    /// Four African dances, one per monster:
    ///  - Logobi (Ivory Coast): 5 fast hand rolls, right arm to the shoulder and down, knees bent swaying left / right;
    ///  - Ndombolo (Congo): hips turning in circles, arms out waving, body low;
    ///  - Azonto (Ghana): knees lifted one after the other, arms "miming" forward and up, swinging tail;
    ///  - Gwara Gwara (South Africa): one leg swung out and back, body rocking and hopping.
    /// The bones are found by name and moved around the monster's own axes, so it works on any rig
    /// (biped, crawler, spider). Put it on the monster's root (its first child is the visual).
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class MonsterDance : MonoBehaviour
    {
        public enum Style { Logobi, Ndombolo, Azonto, GwaraGwara, Kuduro }

        [SerializeField] private Style style = Style.Logobi;
        [Tooltip("Tempo of the music (beats per minute).")]
        [SerializeField] private float bpm = 124f;
        [Tooltip("1 = normal moves, more = wilder.")]
        [SerializeField] private float energy = 1f;
        [Tooltip("Visual moved for the bounce (empty = first child).")]
        [SerializeField] private Transform body;
        [Tooltip("Turn the model so it faces forward (off for a model already facing +Z, like the demon).")]
        [SerializeField] private bool autoFaceForward = true;

        public Style DanceStyle { get => style; set => style = value; }
        public float Bpm { get => bpm; set => bpm = value; }
        public bool AutoFaceForward { get => autoFaceForward; set => autoFaceForward = value; }

        // materials of every renderer, saved when the dancer is built and put back on start
        // (protection against lost material overrides = pink monster)
        [SerializeField, HideInInspector] private Renderer[] savedRenderers;
        [SerializeField, HideInInspector] private Material[] savedMaterials;
        [SerializeField, HideInInspector] private int[] savedCounts;

        /// <summary>Editor: remembers the current materials of the model (called by the dancer builder).</summary>
        public void KeepMaterials()
        {
            var rends = GetComponentsInChildren<Renderer>(true);
            var mats = new List<Material>();
            var counts = new int[rends.Length];
            for (int i = 0; i < rends.Length; i++)
            {
                counts[i] = rends[i].sharedMaterials.Length;
                mats.AddRange(rends[i].sharedMaterials);
            }
            savedRenderers = rends;
            savedMaterials = mats.ToArray();
            savedCounts = counts;
        }

        private void RestoreMaterials()
        {
            if (savedRenderers == null || savedMaterials == null || savedCounts == null) return;
            int k = 0;
            for (int i = 0; i < savedRenderers.Length && i < savedCounts.Length; i++)
            {
                int n = savedCounts[i];
                if (savedRenderers[i] != null && k + n <= savedMaterials.Length)
                {
                    var m = new Material[n];
                    System.Array.Copy(savedMaterials, k, m, 0, n);
                    if (m.All(x => x != null)) savedRenderers[i].sharedMaterials = m;
                }
                k += n;
            }
        }

        private Transform _hips, _chest, _neck, _head;
        private readonly List<Transform> _spine = new List<Transform>();
        private readonly List<Transform> _tail = new List<Transform>();
        private Transform _armL, _armR, _foreL, _foreR, _thighL, _thighR, _shinL, _shinR;
        private readonly List<Transform> _legs = new List<Transform>(); // spider: all the thighs
        private readonly List<Transform> _wings = new List<Transform>(); // demon
        private Transform _handL, _handR;
        private readonly List<(Transform t, Vector3 pos, Quaternion rot)> _rest = new List<(Transform, Vector3, Quaternion)>();
        private Vector3 _bodyRest;
        private Quaternion _bodyRestRot;
        private float _t0, _phase;

        private static readonly string[] Helpers = { "twist", "_end", "ik", "ctrl", "controller", "target", "rotation", "aux", "_curve1", "locator", "roll", "spur", "base_" };

        private void Awake()
        {
            if (body == null && transform.childCount > 0) body = transform.GetChild(0);
            if (body == null) body = transform;
            RestoreMaterials();
            foreach (var a in GetComponentsInChildren<Animator>(true)) a.enabled = false; // only this script moves the bones
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            FindBones();
            if (autoFaceForward) FaceForward();
            _bodyRest = body.localPosition;
            _bodyRestRot = body.localRotation;
            _phase = Random.Range(0f, 0.15f);
        }

        private void OnEnable() => _t0 = Time.time;

        /// <summary>Starts the beat count now (call it when the music starts, so the moves fall on the beat).</summary>
        public void Restart() { _t0 = Time.time; _phase = 0f; }

        // ---------------- bones ----------------

        private List<Transform> All(params string[] keys)
        {
            var list = new List<Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!keys.Any(k => n.Contains(k))) continue;
                if (Helpers.Any(h => n.Contains(h))) continue;
                if (t.GetComponent<Renderer>() != null) continue;
                list.Add(t);
            }
            return list;
        }

        private Transform First(string[] keys, params string[] exclude) =>
            All(keys).Where(t => !exclude.Any(e => t.name.ToLowerInvariant().Contains(e)))
                     .OrderBy(t => Depth(t)).FirstOrDefault();

        private static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }

        // left / right by real position (the model may be turned): returns (left, right)
        private (Transform, Transform) Pair(string[] keys, params string[] exclude)
        {
            var found = All(keys).Where(t => !exclude.Any(e => t.name.ToLowerInvariant().Contains(e)))
                .OrderBy(Depth).ToList();
            if (found.Count < 2) return (null, null);
            int d = Depth(found[0]);
            var top = found.Where(t => Depth(t) <= d + 1).Take(4).ToList();
            if (top.Count < 2) top = found.Take(2).ToList();
            var sorted = top.OrderBy(t => Vector3.Dot(t.position - transform.position, transform.right)).ToList();
            return (sorted.First(), sorted.Last());
        }

        private void FindBones()
        {
            _hips = First(new[] { "hips", "root.x", "rootshjnt", "pelvis" }) ?? First(new[] { "spine base" });
            _spine.AddRange(All("spine").Where(t => !t.name.ToLowerInvariant().Contains("base") || style == Style.GwaraGwara)
                                         .Where(t => t != _hips).OrderBy(Depth));
            _chest = _spine.Count > 0 ? _spine[_spine.Count - 1] : null;
            _neck = First(new[] { "neck" });
            _head = RigUtil.FindHead(body);
            _tail.AddRange(All("tail").OrderBy(Depth));

            (_armL, _armR) = Pair(new[] { "arm_stretch", "uparm", "arm_shoulder", "upperarm", "upper_arm" }, "forearm", "lower");
            (_foreL, _foreR) = Pair(new[] { "forearm_stretch", "downarm", "arm_elbow", "forearm", "lowerarm" });
            (_thighL, _thighR) = Pair(new[] { "thigh", "leg_hip", "upleg", "upperleg" });
            (_shinL, _shinR) = Pair(new[] { "leg_stretch", "shin", "leg_knee1", "calf", "lowerleg", "leg." }, "upleg", "foot");
            _legs.AddRange(All("thigh").OrderBy(Depth));
            _handL = _foreL != null ? RigUtil.NextInLimb(_foreL) : null;
            _handR = _foreR != null ? RigUtil.NextInLimb(_foreR) : null;
            _wings.AddRange(body.GetComponentsInChildren<Transform>(true).Where(t => t.name.ToLowerInvariant().StartsWith("wing")));

            var moved = new List<Transform> { _hips, _chest, _neck, _head, _armL, _armR, _foreL, _foreR, _thighL, _thighR, _shinL, _shinR };
            moved.AddRange(_spine);
            moved.AddRange(_tail);
            moved.AddRange(_legs);
            moved.AddRange(_wings);
            foreach (var t in moved.Where(t => t != null).Distinct()) _rest.Add((t, t.localPosition, t.localRotation));

            Debug.Log($"[Danse] {name} ({style}) : bassin={N(_hips)} torse={N(_chest)} tête={N(_head)} bras={N(_armL)}/{N(_armR)} " +
                      $"avant-bras={N(_foreL)}/{N(_foreR)} cuisses={N(_thighL)}/{N(_thighR)} tibias={N(_shinL)}/{N(_shinR)} " +
                      $"queue={_tail.Count} pattes={_legs.Count}");
        }

        private static string N(Transform t) => t != null ? t.name : "-";

        // the model must face forward (towards the player): head in front of the tail, toes in front of the heel
        private void FaceForward()
        {
            if (body.childCount == 0) return;
            var model = body.GetChild(0);
            if (_head != null && _tail.Count > 0) { RigUtil.FaceForward(transform, model, _head.position, _tail[0].position); return; }
            if (_shinL != null)
            {
                var foot = RigUtil.NextInLimb(_shinL);
                var toe = foot != null ? RigUtil.NextInLimb(foot) : null;
                if (foot != null && toe != null) { RigUtil.FaceForward(transform, model, toe.position, foot.position); return; }
            }
            var rends = GetComponentsInChildren<Renderer>();
            if (_head != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                if (Mathf.Abs(Vector3.Dot(_head.position - b.center, transform.forward)) > 0.15f * b.size.magnitude)
                    RigUtil.FaceForward(transform, model, _head.position, b.center);
            }
        }

        // ---------------- dance ----------------

        private Vector3 R => transform.right;
        private Vector3 F => transform.forward;
        private Vector3 U => transform.up;

        // rotates a bone around a world axis (after its parents moved)
        private static void Rot(Transform bone, Vector3 axis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        // +1 if the bone is on the monster's right, -1 on its left
        private float Side(Transform bone) => bone == null ? 1f : Mathf.Sign(Vector3.Dot(bone.position - transform.position, R) + 1e-4f);

        // raise an arm / leg out to its side (positive = away from the body)
        private void Out(Transform bone, float degrees) => Rot(bone, F, -Side(bone) * degrees);

        private void LateUpdate()
        {
            foreach (var (t, pos, rot) in _rest)
            {
                if (t == null) continue;
                t.localPosition = pos;
                t.localRotation = rot;
            }
            body.localPosition = _bodyRest;
            body.localRotation = _bodyRestRot;

            float beat = (Time.time - _t0) * bpm / 60f + _phase;   // 1 per beat
            float e = energy;
            float s = Mathf.Sin(beat * Mathf.PI);                    // one swing every 2 beats
            float hit = Mathf.Exp(-7f * Mathf.Repeat(beat, 1f));    // sharp on each beat, then relaxes
            float bounce = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));   // up on every beat

            switch (style)
            {
                case Style.Logobi: Logobi(beat, s, hit, bounce, e); break;
                case Style.Ndombolo: Ndombolo(beat, s, hit, bounce, e); break;
                case Style.Azonto: Azonto(beat, s, hit, bounce, e); break;
                case Style.Kuduro: Kuduro(beat, s, hit, bounce, e); break;
                default: Gwara(beat, s, hit, bounce, e); break;
            }
        }

        // Logobi (the "moulinet"): 5 fast hand rolls in front of the chest, then the right arm goes up
        // to the shoulder and comes back down, and again. Knees slightly bent, swaying left / right.
        // One phrase = 2 beats: 0-1.25 five very fast rolls (4 per beat, hands rolling DOWN around each other
        // in front of the belly), 1.25-1.65 right hand to the shoulder (head tilted the other way), 1.65-2 back down.
        private void Logobi(float beat, float s, float hit, float bounce, float e)
        {
            float phrase = Mathf.Repeat(beat, 2f);
            float sway = Mathf.Sin(beat * Mathf.PI); // knees: left on one beat, right on the next

            // body: low, small bounce on each beat
            body.localPosition = _bodyRest + transform.InverseTransformVector(U) * (-0.07f - 0.03f * hit) * e;

            // knees bent, opening and closing (one goes left while the other goes right): apart, together, apart...
            float open = sway; // > 0 apart, < 0 together
            Rot(_thighL, R, -22f * e);
            Rot(_thighR, R, -22f * e);
            Rot(_thighL, U, Side(_thighL) * 16f * open * e);
            Rot(_thighR, U, Side(_thighR) * 16f * open * e);
            Out(_thighL, 6f * open * e);
            Out(_thighR, 6f * open * e);
            Rot(_shinL, R, 40f * e);
            Rot(_shinR, R, 40f * e);
            Rot(_chest, R, 8f * e);                // leaning a little over the hands
            Rot(_neck, R, 8f * e);                 // head a little down
            Rot(_head, R, (12f + 4f * hit) * e);

            // demon: wings beat softly
            foreach (var w in _wings) Rot(w, U, Side(w) * 10f * Mathf.Sin(beat * Mathf.PI * 2f) * e);

            // weight of the "right arm to the shoulder" move (0 = rolling, 1 = hand on the shoulder)
            float up = phrase < 1.25f ? 0f
                     : phrase < 1.65f ? Mathf.SmoothStep(0f, 1f, (phrase - 1.25f) / 0.2f)
                     : Mathf.SmoothStep(1f, 0f, (phrase - 1.65f) / 0.25f);
            // the rolls stop while the right arm is up
            float roll = (phrase < 1.25f ? phrase : 1.25f) * 4f * Mathf.PI * 2f; // 4 rolls per beat -> 5 rolls
            float rollAmount = 1f - up;

            if (_handL != null && _handR != null)
            {
                // hands placed where they must be (works whatever the rest pose of the arms: T, A or down)
                LogobiArmsIK(roll, rollAmount, up);
            }
            else
            {
                ArmRoll(_armL, _foreL, roll, rollAmount, e);
                ArmRoll(_armR, _foreR, roll + Mathf.PI, rollAmount * (1f - up), e);
            }

            // right arm: up to the side, forearm folded so the hand comes to the shoulder
            if (up > 0f && _armR != null && _handR == null)
            {
                Out(_armR, 80f * up * e);
                Rot(_armR, R, 30f * up * e); // cancel part of the "in front of the chest" pose
                Rot(_foreR, U, -Side(_foreR) * 120f * up * e);
            }
            // head tilted towards the side opposite to the shoulder the hand goes to (right hand -> head to the left)
            float away = -Side(_armR);
            Rot(_neck, F, -away * 10f * up * e);
            Rot(_head, F, -away * 22f * up * e);
        }

        // Logobi arms by target: the two forearms crossed in front of the chest, the hands rolling around each other
        // (circle going down at the front), then the right hand on the right shoulder.
        private void LogobiArmsIK(float roll, float rollAmount, float up)
        {
            Vector3 shL = _armL.position, shR = _armR.position;
            float len = Vector3.Distance(_armL.position, _foreL.position) + Vector3.Distance(_foreL.position, _handL.position);
            Vector3 mid = (shL + shR) * 0.5f;

            // centre of the roll: in front of the bottom of the chest
            Vector3 centre = mid + F * (0.5f * len) - U * (0.3f * len);
            float r = 0.09f * len * rollAmount, cross = 0.08f * len;
            Vector3 Circle(float a) => F * (r * Mathf.Cos(a)) - U * (r * Mathf.Sin(a)); // down at the front
            Vector3 sideL = Vector3.Project(shL - mid, R).normalized, sideR = -sideL;

            // crossed: the left hand goes a little to the right, the right hand a little to the left
            Vector3 targetL = centre - sideL * cross + Circle(roll);
            Vector3 targetR = centre - sideR * cross + Circle(roll + Mathf.PI);
            Vector3 hintL = shL + sideL * (0.5f * len) - U * (0.5f * len);
            Vector3 hintR = shR + sideR * (0.5f * len) - U * (0.5f * len);

            // right hand to the right shoulder: elbow out to the side and forward
            Vector3 shoulderSpot = shR + F * (0.12f * len) + U * (0.04f * len);
            Vector3 shoulderHint = shR + sideR * (0.45f * len) + F * (0.35f * len) - U * (0.2f * len);
            targetR = Vector3.Lerp(targetR, shoulderSpot, up);
            hintR = Vector3.Lerp(hintR, shoulderHint, up);

            TwoBoneIK(_armL, _foreL, _handL, targetL, hintL);
            TwoBoneIK(_armR, _foreR, _handR, targetR, hintR);
        }

        // two-bone IK: turns upper and lower so that "end" reaches "target", the elbow bending towards "hint"
        private static void TwoBoneIK(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 hint)
        {
            Vector3 a = upper.position;
            float l1 = Vector3.Distance(a, lower.position), l2 = Vector3.Distance(lower.position, end.position);
            if (l1 < 1e-4f || l2 < 1e-4f) return;
            Vector3 toT = target - a;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.001f);
            Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : Vector3.forward;
            Vector3 bend = Vector3.ProjectOnPlane(hint - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 elbow = a + dir * (cosA * l1) + bend * (sinA * l1);

            upper.rotation = Quaternion.FromToRotation(lower.position - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }

        // one arm of the "moulinet" (rolling): forearm horizontal across the chest, pointing to the other side,
        // the two forearms crossed and rolling around each other (one above, then below): the hand draws a circle
        // that goes DOWN at the front (forward -> down -> back -> up). The other arm is half a turn behind.
        private void ArmRoll(Transform arm, Transform fore, float angle, float amount, float e)
        {
            if (arm == null) return;
            float c = Mathf.Cos(angle) * amount, sn = Mathf.Sin(angle) * amount;
            Rot(arm, R, -(30f + 15f * c) * e);              // elbow forward / back with the circle
            Out(arm, 12f * e);
            Rot(arm, U, -Side(arm) * 15f * e);
            Rot(fore, R, -(60f - 28f * sn) * e);            // forearm horizontal; hand lower when sin > 0 (down at the front)
            Rot(fore, U, -Side(fore) * 70f * e);            // forearm turned across the body: the hands cross in front
        }

        // Kuduro (Angola): fast stomps one leg after the other, stiff arms pumping out to the sides, chest pops
        private void Kuduro(float beat, float s, float hit, float bounce, float e)
        {
            float half = Mathf.Repeat(beat * 2f, 2f);       // two moves per beat
            float stompL = half < 1f ? Mathf.Sin(half * Mathf.PI) : 0f;
            float stompR = half >= 1f ? Mathf.Sin((half - 1f) * Mathf.PI) : 0f;
            body.localPosition = _bodyRest + transform.InverseTransformVector(U) * (-0.05f + 0.04f * (stompL + stompR)) * e;
            body.localRotation = Quaternion.AngleAxis(10f * (stompL - stompR) * e, Vector3.up) * _bodyRestRot;

            Rot(_thighL, R, -(15f + 45f * stompL) * e);
            Rot(_shinL, R, (25f + 55f * stompL) * e);
            Rot(_thighR, R, -(15f + 45f * stompR) * e);
            Rot(_shinR, R, (25f + 55f * stompR) * e);

            float pump = Mathf.Repeat(beat, 2f) < 1f ? hit : 0f, pump2 = Mathf.Repeat(beat, 2f) >= 1f ? hit : 0f;
            Out(_armL, (35f + 45f * pump) * e);
            Out(_armR, (35f + 45f * pump2) * e);
            Rot(_foreL, R, -(20f + 40f * pump2) * e);
            Rot(_foreR, R, -(20f + 40f * pump) * e);
            Rot(_chest, R, 10f * hit * e);
            Rot(_chest, U, 8f * (stompL - stompR) * e);
            Rot(_head, R, 10f * hit * e);
            for (int i = 0; i < _tail.Count; i++) Rot(_tail[i], U, 6f * Mathf.Sin(beat * Mathf.PI * 2f - i * 0.3f) * e);
        }

        // Ndombolo: hips drawing circles, arms open and waving, low knees
        private void Ndombolo(float beat, float s, float hit, float bounce, float e)
        {
            float w = beat * Mathf.PI; // one hip circle every 2 beats
            body.localPosition = _bodyRest + transform.InverseTransformVector(U) * (-0.05f - 0.03f * bounce) * e;

            float tilt = 16f * Mathf.Sin(w) * e, pitch = 10f * Mathf.Cos(w) * e, twist = 14f * Mathf.Sin(w) * e;
            Rot(_hips, F, tilt);
            Rot(_hips, R, pitch);
            Rot(_hips, U, twist);
            // the upper body stays nearly straight: the hips do the work
            if (_spine.Count > 0)
            {
                Rot(_spine[0], F, -tilt * 0.8f);
                Rot(_spine[0], R, -pitch * 0.8f);
                Rot(_spine[0], U, -twist * 0.6f);
            }
            Rot(_head, F, 10f * Mathf.Sin(w + 1f) * e);

            Out(_armL, (55f + 15f * Mathf.Sin(w * 2f)) * e);
            Out(_armR, (55f + 15f * Mathf.Sin(w * 2f + Mathf.PI)) * e);
            Rot(_foreL, U, 35f * Mathf.Sin(w * 2f) * e);
            Rot(_foreR, U, 35f * Mathf.Sin(w * 2f + 1f) * e);

            Rot(_thighL, R, -20f * e);
            Rot(_thighR, R, -20f * e);
            Rot(_shinL, R, 35f * e);
            Rot(_shinR, R, 35f * e);
            for (int i = 0; i < _tail.Count; i++) Rot(_tail[i], U, 5f * Mathf.Sin(w - i * 0.25f) * e);
        }

        // Azonto: knee lifts one after the other, arms miming forward / up, tail swinging
        private void Azonto(float beat, float s, float hit, float bounce, float e)
        {
            body.localPosition = _bodyRest + transform.InverseTransformVector(U) * (0.05f * bounce - 0.04f) * e;
            float liftL = Mathf.Max(0f, Mathf.Sin(beat * Mathf.PI)), liftR = Mathf.Max(0f, -Mathf.Sin(beat * Mathf.PI));
            Rot(_thighL, R, -40f * liftL * e);
            Rot(_shinL, R, 60f * liftL * e);
            Rot(_thighR, R, -40f * liftR * e);
            Rot(_shinR, R, 60f * liftR * e);

            Rot(_hips, U, 12f * s * e);
            foreach (var sp in _spine) Rot(sp, U, 14f * s * e / Mathf.Max(1, _spine.Count));
            Rot(_chest, R, 8f * hit * e);
            Rot(_head, R, 14f * hit * e);
            Rot(_head, U, -10f * s * e);

            // 4-beat phrase: right arm "throws" forward then up, then the left arm
            float phrase = Mathf.Repeat(beat, 2f);
            float right = phrase < 2f ? Mathf.Sin(phrase / 2f * Mathf.PI) : 0f;
            float left = phrase >= 2f ? Mathf.Sin((phrase - 2f) / 2f * Mathf.PI) : 0f;
            Rot(_armR, R, -(20f + 100f * right) * e);
            Rot(_armL, R, -(20f + 100f * left) * e);
            Out(_armR, 15f * e);
            Out(_armL, 15f * e);
            Rot(_foreR, R, -(60f - 40f * right) * e);
            Rot(_foreL, R, -(60f - 40f * left) * e);

            for (int i = 0; i < _tail.Count; i++) Rot(_tail[i], U, 6f * Mathf.Sin(beat * Mathf.PI - i * 0.3f) * e);
        }

        // Gwara Gwara: one leg swung out and back (in turn), body rocking and hopping
        private void Gwara(float beat, float s, float hit, float bounce, float e)
        {
            body.localPosition = _bodyRest + transform.InverseTransformVector(U) * (0.1f * bounce * e);
            body.localRotation = Quaternion.AngleAxis(18f * s * e, Vector3.up) * Quaternion.AngleAxis(8f * Mathf.Sin(beat * Mathf.PI * 2f) * e, Vector3.forward) * _bodyRestRot;

            // spider: the legs kick out one after the other (one every 2 beats), the others bounce
            if (_legs.Count >= 2)
            {
                int kicker = Mathf.FloorToInt(beat / 2f) % _legs.Count;
                float k = Mathf.Sin(Mathf.Repeat(beat, 2f) / 2f * Mathf.PI);
                for (int i = 0; i < _legs.Count; i++)
                {
                    if (i == kicker) { Out(_legs[i], 55f * k * e); Rot(_legs[i], R, -25f * k * e); }
                    else Out(_legs[i], -8f * hit * e);
                }
            }
            else
            {
                bool leftKicks = Mathf.FloorToInt(beat / 2f) % 2 == 0;
                float k = Mathf.Sin(Mathf.Repeat(beat, 2f) / 2f * Mathf.PI);
                Out(leftKicks ? _thighL : _thighR, 40f * k * e);
                Rot(leftKicks ? _thighL : _thighR, R, -20f * k * e);
                Out(_armL, (30f + 30f * k) * e);
                Out(_armR, (30f + 30f * k) * e);
            }
            for (int i = 0; i < _spine.Count; i++) Rot(_spine[i], U, 10f * Mathf.Sin(beat * Mathf.PI - i * 0.4f) * e);
            Rot(_head, R, 10f * hit * e);
        }
    }
}
