using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Ground floor: invisible barrier at the top of the stairs going down to the basement.
    /// IF the floor requiredFloor (attic, the last floor up) is cleared THEN the way down is open,
    /// ELSE the barrier blocks it and a message says what to do first. The basement is the last floor of the game.
    /// </summary>
    public class BasementLock : MonoBehaviour
    {
        [Tooltip("Solid box that blocks the top of the flight going down.")]
        [SerializeField] private BoxCollider barrier;
        [Tooltip("Trigger a bit bigger, in front of the barrier: shows the message.")]
        [SerializeField] private BoxCollider messageZone;
        [Tooltip("Scene trigger that loads the basement (disabled while locked).")]
        [SerializeField] private Collider transitionTrigger;
        [Tooltip("Floor (scene) whose relics must all be found before going down.")]
        [SerializeField] private string requiredFloor = "Manor_Attic";
        [SerializeField] private string lockedText = "The way down is blocked... Find every relic upstairs, up to the attic, first.";

        private float _nextMessage;

        public bool IsOpen => RunState.IsFloorCleared(requiredFloor);

        private void Start() => Apply();

        private void Apply()
        {
            bool open = IsOpen;
            if (barrier != null) barrier.enabled = !open;
            if (messageZone != null) messageZone.enabled = !open;
            if (transitionTrigger != null) transitionTrigger.enabled = open;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsOpen) { Apply(); return; }
            if (Time.time < _nextMessage) return;
            var body = other as CharacterController ?? other.GetComponentInParent<CharacterController>();
            if (body == null) return;
            _nextMessage = Time.time + 3f;
            Messages.Show(lockedText);
        }
    }
}
