using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Goal of the manor: find all the relics before the flashlight dies, then leave through the EXIT door.
    /// IF the player has all the relics THEN the EXIT door opens and the player wins,
    /// ELSE the EXIT door stays locked and tells how many relics are missing.
    /// </summary>
    public class ManorGoal : MonoBehaviour
    {
        [SerializeField] private Door exitDoor;
        [SerializeField] private string missingMessage = "You can't leave yet... relics found: {0} / {1}";
        [SerializeField] private string allFoundMessage = "All relics found! Escape through the EXIT door!";

        [Header("Victory")]
        [SerializeField] private string winTitle = "YOU ESCAPED";
        [SerializeField] private string winDetails = "Relics: {0} / {1}\nBattery left: {2}:{3:00}";
        [SerializeField] private float winScreenSeconds = 10f;
        [Tooltip("Scene loaded after the victory screen (new game).")]
        [SerializeField] private string sceneAfterWin = "VillageAbandonne";

        private ScoreManager _score;
        private bool _announced;
        private bool _won;

        private IEnumerator Start()
        {
            yield return null; // ScoreManager / Door are ready
            _score = ScoreManager.Instance;
            if (exitDoor != null)
            {
                exitDoor.Lock();
                exitDoor.onLockedAttempt.AddListener(OnLockedAttempt);
                exitDoor.onOpened.AddListener(Win);
            }
            if (_score != null)
            {
                _score.ScoreChanged += OnScore;
                OnScore(_score.Score, _score.RequiredScore);
            }
        }

        private void OnDestroy()
        {
            if (_score != null) _score.ScoreChanged -= OnScore;
        }

        private void OnScore(int score, int required)
        {
            if (_announced || score < required) return;
            _announced = true;
            if (exitDoor != null) exitDoor.Unlock();
            GameHUD.SetObjective(allFoundMessage);
        }

        private void OnLockedAttempt()
        {
            int s = _score != null ? _score.Score : 0;
            int r = _score != null ? _score.RequiredScore : 0;
            string text = string.Format(missingMessage, s, r);
            GameHUD.SetObjective(text, 4f);
        }

        private void Win()
        {
            if (_won) return;
            _won = true;

            // the battery must not kill the player during the victory screen
            var lamp = FindFirstObjectByType<Flashlight>();
            float left = lamp != null ? lamp.SecondsLeft : 0f;
            if (lamp != null)
            {
                var gameOver = lamp.GetComponent<FlashlightGameOver>();
                if (gameOver != null) gameOver.enabled = false;
                lamp.enabled = false;
            }
            // final room (black room, dancing monsters...) if the scene has one, else the simple victory screen
            var ending = GetComponent<VictoryEnding>();
            if (ending == null) ending = FindFirstObjectByType<VictoryEnding>();
            if (ending != null)
            {
                int s = _score != null ? _score.Score : 0;
                int r = _score != null ? _score.RequiredScore : 0;
                int sec = Mathf.CeilToInt(Mathf.Max(0f, left));
                ending.Begin(exitDoor, string.Format(winDetails, s, r, sec / 60, sec % 60), sceneAfterWin);
            }
            else StartCoroutine(WinRoutine(left));
        }

        private IEnumerator WinRoutine(float batteryLeft)
        {
            PlayerLock.Set(true);
            yield return new WaitForSeconds(0.8f);
            GameHUD.Hide();

            var cam = Camera.main;
            if (cam != null)
            {
                // only the victory text is visible, on a black background
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 1 << 5;
                int s = _score != null ? _score.Score : 0;
                int r = _score != null ? _score.RequiredScore : 0;
                int sec = Mathf.CeilToInt(Mathf.Max(0f, batteryLeft));
                BuildScreen(cam.transform, winTitle, string.Format(winDetails, s, r, sec / 60, sec % 60));
            }
            if (GameState.Instance != null) GameState.Instance.Win();

            yield return new WaitForSecondsRealtime(winScreenSeconds);
            PlayerLock.Set(false);
            if (!string.IsNullOrEmpty(sceneAfterWin)) SceneManager.LoadScene(sceneAfterWin);
        }

        private static void BuildScreen(Transform cam, string title, string details)
        {
            var go = new GameObject("Victory Screen");
            go.layer = 5;
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0f, 2.5f);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = new Vector2(1600f, 900f);
            go.transform.localScale = Vector3.one * 0.0015f;
            Make(go.transform, title, new Vector2(0f, 90f), 120f, new Color(1f, 0.85f, 0.4f));
            Make(go.transform, details, new Vector2(0f, -110f), 52f, Color.white);
        }

        private static void Make(Transform parent, string text, Vector2 pos, float size, Color color)
        {
            var go = new GameObject("Text");
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.sizeDelta = new Vector2(1500f, 260f);
            t.rectTransform.anchoredPosition = pos;
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.color = color;
            t.text = text;
        }
    }
}
