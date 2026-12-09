using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Game Over screen. Hidden at start, shown automatically when GameState switches to GameOver.
    /// Put on a world-space canvas (with a CanvasGroup). With "followCamera", the canvas is placed
    /// in front of the player's eyes when it appears. Wire the buttons to Restart() / BackToMenu().
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class GameOverUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text messageLabel;
        [SerializeField] private string defaultMessage = "Your light died...\nThe demon found you.";
        [SerializeField] private AudioSource gameOverSound;
        [SerializeField] private float fadeDuration = 1f;

        [Header("Placement")]
        [SerializeField] private bool followCamera = true;
        [SerializeField] private float distance = 1.5f;

        [Header("Buttons")]
        [Tooltip("Optional: uses the fade of the SceneLoader.")]
        [SerializeField] private SceneLoader sceneLoader;
        [Tooltip("Scene loaded by Restart (empty = reload the current scene).")]
        [SerializeField] private string restartScene = "Manor_GroundFloor";
        [Tooltip("Scene loaded by BackToMenu().")]
        [SerializeField] private string menuScene = "01_Entrance";

        private CanvasGroup _group;
        private bool _shown;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            SetVisible(false, 0f);
        }

        private void Start()
        {
            if (GameState.Instance != null) GameState.Instance.StateChanged += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (GameState.Instance != null) GameState.Instance.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState.State previous, GameState.State next)
        {
            if (next == GameState.State.GameOver) Show();
        }

        /// <summary>Shows the screen (default message, or a custom one).</summary>
        public void Show(string message = null)
        {
            if (_shown) return;
            _shown = true;

            if (messageLabel != null) messageLabel.text = string.IsNullOrEmpty(message) ? defaultMessage : message;
            if (followCamera) PlaceInFrontOfCamera();
            if (gameOverSound != null) gameOverSound.Play();
            StartCoroutine(FadeIn());
        }

        [ContextMenu("Test: trigger Game Over (Play mode)")]
        private void TestGameOver()
        {
            if (GameState.Instance != null) GameState.Instance.Lose();
            else Show();
        }

        public void Restart()
        {
            // new game in the manor hall (not the village): score, relics and lamp of the previous run are cleared
            ScoreManager.NewGame();
            string scene = string.IsNullOrEmpty(restartScene) ? SceneManager.GetActiveScene().name : restartScene;
            if (sceneLoader != null) sceneLoader.LoadScene(scene);
            else SceneManager.LoadScene(scene);
        }

        public void BackToMenu()
        {
            if (sceneLoader != null) sceneLoader.LoadScene(menuScene);
            else SceneManager.LoadScene(menuScene);
        }

        private void PlaceInFrontOfCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            // Full view direction (not flattened): the screen lands in the middle of the view,
            // even if the player is looking up or down when they die.
            Vector3 forward = cam.transform.forward;
            transform.position = cam.transform.position + forward * distance;
            transform.rotation = Quaternion.LookRotation(forward, cam.transform.up);
        }

        private IEnumerator FadeIn()
        {
            // Unscaled time: still works if the game was paused.
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                _group.alpha = t / fadeDuration;
                yield return null;
            }
            SetVisible(true, 1f);
        }

        private void SetVisible(bool interactive, float alpha)
        {
            _group.alpha = alpha;
            _group.interactable = interactive;
            _group.blocksRaycasts = interactive;
        }
    }
}
