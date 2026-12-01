using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace LastLight
{
    /// <summary>
    /// Game state machine (Menu, Playing, Paused, GameOver, Win).
    /// One instance per scene (on the "GameManager" object, next to ScoreManager).
    /// Pause sets Time.timeScale to 0. On start, applies volume and move speed from GameConfig.
    /// </summary>
    public class GameState : MonoBehaviour
    {
        public enum State { Menu, Playing, Paused, GameOver, Win }

        public static GameState Instance { get; private set; }

        [SerializeField] private GameConfig config;
        [Tooltip("Menu for 01_Entrance (start menu), Playing for 02_Basement.")]
        [SerializeField] private State initialState = State.Playing;
        [Tooltip("Optional: if empty, the first ContinuousMoveProvider of the scene is used.")]
        [SerializeField] private ContinuousMoveProvider moveProvider;

        [Header("Events")]
        public UnityEvent onPlaying;
        public UnityEvent onPaused;
        public UnityEvent onGameOver;
        public UnityEvent onWin;

        public State Current { get; private set; }
        public GameConfig Config => config;
        public bool IsPlaying => Current == State.Playing;

        /// <summary>Raised with (previousState, newState).</summary>
        public event Action<State, State> StateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            // A pause before a scene change would otherwise leave the game frozen.
            Time.timeScale = 1f;
            Current = initialState;
        }

        private void Start()
        {
            ApplyConfig();
            StateChanged?.Invoke(Current, Current);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Applies audio volume and locomotion speed from the config (if assigned).</summary>
        public void ApplyConfig()
        {
            if (config == null) return;

            AudioListener.volume = config.masterVolume;

            if (moveProvider == null) moveProvider = FindFirstObjectByType<ContinuousMoveProvider>();
            if (moveProvider != null) moveProvider.moveSpeed = config.moveSpeed;
        }

        public void StartGame()
        {
            if (Current == State.Playing) return;
            SetState(State.Playing);
        }

        public void Pause()
        {
            if (Current != State.Playing) return;
            SetState(State.Paused);
        }

        public void Resume()
        {
            if (Current != State.Paused) return;
            SetState(State.Playing);
        }

        public void TogglePause()
        {
            if (Current == State.Paused) Resume();
            else Pause();
        }

        public void Lose()
        {
            if (Current == State.GameOver || Current == State.Win) return;
            SetState(State.GameOver);
        }

        public void Win()
        {
            if (Current == State.GameOver || Current == State.Win) return;
            SetState(State.Win);
        }

        private void SetState(State next)
        {
            State previous = Current;
            Current = next;
            Time.timeScale = next == State.Paused ? 0f : 1f;

            switch (next)
            {
                case State.Playing: onPlaying?.Invoke(); break;
                case State.Paused: onPaused?.Invoke(); break;
                case State.GameOver: onGameOver?.Invoke(); break;
                case State.Win: onWin?.Invoke(); break;
            }
            StateChanged?.Invoke(previous, next);
        }
    }
}
