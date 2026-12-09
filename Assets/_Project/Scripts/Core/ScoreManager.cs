using System;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Holds the player's score. One instance per scene (place it on a "GameManager" object).
    /// Score persists between scenes through a static value.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager Instance { get; private set; }

        [Tooltip("Optional: if assigned, requiredScore is read from it.")]
        [SerializeField] private GameConfig config;

        [Tooltip("Number of relics needed to unlock the exit of this level (ignored if a GameConfig is assigned).")]
        [SerializeField] private int requiredScore = 5;

        [Tooltip("Reset the score when this scene loads (true for the first level / new game).")]
        [SerializeField] private bool resetOnLoad = false;

        private static int s_score;

        public int Score => s_score;
        public int RequiredScore => requiredScore;
        public GameConfig Config => config;
        public bool HasEnough => s_score >= requiredScore;

        /// <summary>Raised with (newScore, requiredScore).</summary>
        public event Action<int, int> ScoreChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (config != null) requiredScore = config.requiredScore;
            if (resetOnLoad) { s_score = 0; RunState.Reset(); } // new game
        }

        private void Start() => ScoreChanged?.Invoke(s_score, requiredScore);

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void AddPoints(int amount)
        {
            s_score = Mathf.Max(0, s_score + amount);
            ScoreChanged?.Invoke(s_score, requiredScore);
        }

        /// <summary>New game without going back to the village (Game Over restart in the manor): score, relics and lamp state cleared.</summary>
        public static void NewGame()
        {
            s_score = 0;
            RunState.Reset();
        }

        public void ResetScore()
        {
            s_score = 0;
            ScoreChanged?.Invoke(s_score, requiredScore);
        }
    }
}
