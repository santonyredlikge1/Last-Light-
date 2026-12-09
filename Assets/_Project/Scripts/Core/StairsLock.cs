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

        private float _nextMessage;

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
