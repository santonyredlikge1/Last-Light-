using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Game Over when the flashlight battery is empty.
    /// Put it next to the Flashlight component (on the flashlight prefab).
    /// Kept outside Flashlight.cs on purpose (Flashlight.cs belongs to gameplay / Ben).
    /// </summary>
    [RequireComponent(typeof(Flashlight))]
    public class FlashlightGameOver : MonoBehaviour
    {
        [Tooltip("Seconds to wait in the dark before the Game Over (more scary).")]
        [SerializeField] private float delay = 2f;

        private Flashlight _flashlight;
        private bool _triggered;

        private void Awake() => _flashlight = GetComponent<Flashlight>();

        private void Update()
        {
            if (_triggered || _flashlight.Battery01 > 0f) return;
            _triggered = true;
            Invoke(nameof(TriggerGameOver), delay);
        }

        private void TriggerGameOver()
        {
            if (GameState.Instance != null) GameState.Instance.Lose();
            else Debug.LogWarning("[FlashlightGameOver] No GameState in the scene: cannot show the Game Over.");
        }
    }
}
