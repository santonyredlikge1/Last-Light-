using TMPro;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Shows "Relics: x / y" on a world-space canvas (e.g. attached to the left wrist or a wall).
    /// </summary>
    public class ScoreUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private string format = "Relics: {0} / {1}";

        private void Start()
        {
            if (ScoreManager.Instance != null)
            {
                ScoreManager.Instance.ScoreChanged += OnScoreChanged;
                OnScoreChanged(ScoreManager.Instance.Score, ScoreManager.Instance.RequiredScore);
            }
        }

        private void OnDestroy()
        {
            if (ScoreManager.Instance != null) ScoreManager.Instance.ScoreChanged -= OnScoreChanged;
        }

        private void OnScoreChanged(int score, int required)
        {
            if (label != null) label.text = string.Format(format, score, required);
        }
    }
}
