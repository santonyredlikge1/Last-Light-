using UnityEngine;
using UnityEngine.UIElements;

namespace LastLight
{
    /// <summary>
    /// Connects the gameplay UI (UI/GameplayUI.uxml, UI Toolkit) to the game:
    /// relics score (ScoreManager), time spent in the level, flashlight battery (Flashlight), stamina (DesktopPlayer).
    /// Put it on the same GameObject as the UIDocument that shows GameplayUI.uxml.
    /// Note: a UI Toolkit document is drawn on the screen: it is seen on PC, not inside the VR headset.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameplayUIController : MonoBehaviour
    {
        [Tooltip("Below this level (0-1) the bar turns red (class \"low\").")]
        [Range(0f, 1f)]
        [SerializeField] private float lowThreshold = 0.2f;

        private Label _current, _target, _timer;
        private ProgressBar _flashlightBar, _staminaBar;
        private VisualElement _staminaUI;

        private ScoreManager _score;
        private Flashlight _lamp;
        private DesktopPlayer _player;
        private float _startTime;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _current = root.Q<Label>("Current");
            _target = root.Q<Label>("Target");
            _timer = root.Q<Label>("Timer");
            _flashlightBar = root.Q<ProgressBar>("FlashlightBar");
            _staminaBar = root.Q<ProgressBar>("StaminaBar");
            _staminaUI = root.Q<VisualElement>("StaminaUI");
            foreach (var bar in new[] { _flashlightBar, _staminaBar })
            {
                if (bar == null) continue;
                bar.lowValue = 0f;
                bar.highValue = 100f;
            }
            _startTime = Time.time;
            // map of the floor, bottom left (relics + compass)
            if (GetComponent<MinimapUI>() == null) gameObject.AddComponent<MinimapUI>();
        }

        private void OnDisable()
        {
            if (_score != null) _score.ScoreChanged -= OnScoreChanged;
            _score = null;
        }

        private void Update()
        {
            // score: subscribe as soon as the ScoreManager of the scene exists
            if (_score == null && ScoreManager.Instance != null)
            {
                _score = ScoreManager.Instance;
                _score.ScoreChanged += OnScoreChanged;
                OnScoreChanged(_score.Score, _score.RequiredScore);
            }

            // timer: time spent in this level (stops while the game is paused, timeScale = 0)
            if (_timer != null)
            {
                int seconds = Mathf.FloorToInt(Time.time - _startTime);
                _timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }

            // flashlight battery
            if (_lamp == null) _lamp = FindAnyObjectByType<Flashlight>();
            if (_flashlightBar != null)
            {
                float battery = _lamp != null ? Mathf.Clamp01(_lamp.Battery01) : 0f;
                SetBar(_flashlightBar, battery);
            }

            // stamina (PC player only): IF there is no PC player THEN hide the stamina bar, ELSE show it
            if (_player == null) _player = FindAnyObjectByType<DesktopPlayer>();
            if (_staminaUI != null) _staminaUI.style.display = _player != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (_staminaBar != null && _player != null)
            {
                SetBar(_staminaBar, _player.Stamina01);
                _staminaBar.EnableInClassList("exhausted", _player.IsOutOfStamina);
            }
        }

        private void SetBar(ProgressBar bar, float value01)
        {
            bar.value = value01 * 100f;
            bar.EnableInClassList("low", value01 <= lowThreshold);
        }

        private void OnScoreChanged(int score, int required)
        {
            if (_current != null) _current.text = score.ToString();
            if (_target != null) _target.text = required.ToString();
        }
    }
}
