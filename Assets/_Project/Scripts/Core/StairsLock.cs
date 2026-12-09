using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Invisible barrier at the foot of the stairs going up (+ a slightly bigger zone that shows a message).
    /// IF the floor goal is done THEN the barrier disappears, ELSE the player cannot climb.
    /// </summary>
    public class StairsLock : MonoBehaviour
    {
        [SerializeField] private BoxCollider barrier;
        [SerializeField] private BoxCollider messageZone;

        [Tooltip("How far up the flight the barrier is moved (m): the floor in front of the stairs and the first step stay free.")]
        [SerializeField] private float upTheFlight = 0.75f;

        private float _nextMessage;

        private void Awake()
        {
            // the barrier stood on the floor at the foot of the stairs and blocked the corridor in front of them:
            // move it a few steps up the flight, standing on the steps (the player can still walk past the stairs)
            TrimStairGuards();
            if (barrier == null) return;
            Vector3 c = barrier.transform.TransformPoint(barrier.center);
            Vector3 best = Vector3.zero; float bestY = float.NegativeInfinity; float floorY = c.y;
            foreach (var axis in new[] { barrier.transform.forward, -barrier.transform.forward, barrier.transform.right, -barrier.transform.right })
            {
                Vector3 d = axis; d.y = 0f;
                if (d.sqrMagnitude < 0.01f) continue;
                d.Normalize();
                float y = GroundY(c + d * upTheFlight, barrier);
                if (y > bestY) { bestY = y; best = d; }
            }
            float here = GroundY(c, barrier);
            if (!float.IsNegativeInfinity(here)) floorY = here;
            if (best == Vector3.zero || float.IsNegativeInfinity(bestY) || bestY < floorY + 0.2f) return; // no flight found: leave it

            // world box: same width and top, moved up the flight, bottom on the steps there
            var bounds = barrier.bounds;
            float top = bounds.max.y;
            Vector3 newCenterW = c + best * upTheFlight;
            newCenterW.y = (bestY + 0.05f + top) * 0.5f;
            // (the barrier is upright: its local Y is the world up)
            Vector3 size = barrier.size;
            size.y = (top - (bestY + 0.05f)) / Mathf.Max(0.0001f, Mathf.Abs(barrier.transform.lossyScale.y));
            barrier.center = barrier.transform.InverseTransformPoint(newCenterW);
            barrier.size = size;
            // the message zone (trigger) stays at the foot of the stairs: the message still shows when coming close
        }

        /// <summary>
        /// The invisible guard along the side of the flight going up is a sloped box: its low end went about 1 m past
        /// the foot of the stairs, into the corridor (an invisible line on the floor). IF it is not trimmed yet THEN its
        /// low end is cut back to the first step (same values as the editor menu "Corriger la collision au pied de l'escalier").
        /// </summary>
        private void TrimStairGuards()
        {
            var stairs = transform.parent != null ? transform.parent : transform;
            float cut = 1.7f * Mathf.Tan(Mathf.Atan2(0.18f, 0.24f)); // head height x slope of the flight
            foreach (var guard in stairs.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!guard.name.StartsWith("Montee_Garde")) continue;
                if (guard.center.z > 0.01f) continue; // already trimmed
                float len = guard.size.z;
                float c = Mathf.Min(len * 0.5f, cut);
                guard.size = new Vector3(guard.size.x, guard.size.y, len - c);
                guard.center = new Vector3(guard.center.x, guard.center.y, guard.center.z + c * 0.5f);
            }
        }

        // height of the ground (steps) under a point, ignoring the barrier and triggers
        private static float GroundY(Vector3 p, Collider ignore)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 3f, p.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider == ignore || h.collider is CharacterController) continue;
                if (h.point.y > p.y + 1.2f) continue; // a ceiling / the flight above
                if (h.point.y > best) best = h.point.y;
            }
            return best;
        }

        public void SetOpen(bool open)
        {
            if (barrier != null) barrier.enabled = !open;
            if (messageZone != null) messageZone.enabled = !open;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < _nextMessage) return;
            var body = other as CharacterController ?? other.GetComponentInParent<CharacterController>();
            if (body == null) return;
            _nextMessage = Time.time + 3f;
            if (FloorGoal.Instance != null) FloorGoal.Instance.ShowBlocked();
        }
    }
}
