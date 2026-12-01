using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    /// <summary>
    /// Exit zone of a level. When the player enters the trigger:
    /// IF enough relics were collected THEN load the next scene,
    /// ELSE show a message and play a "denied" sound.
    /// Put it on an object with a Collider (Is Trigger = true).
    /// The player's XR Origin needs a Collider/CharacterController and the "Player" tag.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class LevelExit : MonoBehaviour
    {
        [SerializeField] private string nextScene = "01_Entrance";
        [SerializeField] private SceneLoader sceneLoader;
        [SerializeField] private MessageUI messageUI;
        [SerializeField] private AudioSource deniedSound;
        [SerializeField] private string playerTag = "Player";

        [Header("Events")]
        public UnityEvent onExitAllowed;
        public UnityEvent onExitDenied;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;

            var score = ScoreManager.Instance;
            if (score == null || score.HasEnough)
            {
                onExitAllowed?.Invoke();
                if (sceneLoader != null) sceneLoader.LoadScene(nextScene);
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
