using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    /// <summary>
    /// Exit zone of a level. When the player enters the trigger:
    /// IF enough relics were collected THEN
    ///     IF it is the final exit THEN GameState.Win() (end screen reacts to the event)
    ///     ELSE load the next scene,
    /// ELSE show a message and play a "denied" sound.
    /// Put it on an object with a Collider (Is Trigger = true).
    /// The player's XR Origin needs a Collider/CharacterController and the "Player" tag.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class LevelExit : MonoBehaviour
    {
        public enum Destination { Custom, Entrance, Basement }

        [Tooltip("Optional: if assigned, the scene name is read from it (unless Destination = Custom).")]
        [SerializeField] private GameConfig config;
        [SerializeField] private Destination destination = Destination.Custom;
        [Tooltip("Used when no GameConfig is assigned or Destination = Custom.")]
        [SerializeField] private string nextScene = "01_Entrance";
        [Tooltip("Final exit: calls GameState.Win() instead of loading a scene.")]
        [SerializeField] private bool isFinalExit = false;
        [SerializeField] private SceneLoader sceneLoader;
        [SerializeField] private MessageUI messageUI;
        [SerializeField] private AudioSource deniedSound;
        [SerializeField] private string playerTag = "Player";

        [Header("Events")]
        public UnityEvent onExitAllowed;
        public UnityEvent onExitDenied;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private string TargetScene()
        {
            if (config == null) return nextScene;
            switch (destination)
            {
                case Destination.Entrance: return config.entranceScene;
                case Destination.Basement: return config.basementScene;
                default: return nextScene;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;

            var score = ScoreManager.Instance;
            if (score == null || score.HasEnough)
            {
                onExitAllowed?.Invoke();
                if (isFinalExit && GameState.Instance != null)
                {
                    GameState.Instance.Win();
                }
                else if (sceneLoader != null)
                {
                    sceneLoader.LoadScene(TargetScene());
                }
            }
            else
            {
                int missing = score.RequiredScore - score.Score;
                if (messageUI != null) messageUI.Show($"Something is missing... ({missing} relic(s) left)");
                if (deniedSound != null) deniedSound.Play();
                onExitDenied?.Invoke();
            }
        }
    }
}
