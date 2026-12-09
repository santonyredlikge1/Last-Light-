using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Central tuning values for the game. Create one asset via
    /// Create > Last Light > Game Config (e.g. Assets/_Project/Settings/GameConfig.asset)
    /// and assign it to GameState, ScoreManager, Flashlight and LevelExit.
    /// Scripts without a config keep their own inspector values.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Last Light/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Score")]
        [Tooltip("Number of relics needed to unlock the exit.")]
        [Min(0)] public int requiredScore = 5;

        [Header("Flashlight")]
        [Tooltip("Seconds of light available with a full battery.")]
        [Min(1f)] public float flashlightBatterySeconds = 120f;
        [Tooltip("Battery level (0-1) below which the light starts to flicker.")]
        [Range(0f, 1f)] public float lowBatteryThreshold = 0.15f;

        [Header("Audio")]
        [Tooltip("Global volume applied to the AudioListener.")]
        [Range(0f, 1f)] public float masterVolume = 1f;

        [Header("Locomotion")]
        [Tooltip("Continuous move speed in m/s (ContinuousMoveProvider).")]
        [Min(0f)] public float moveSpeed = 1.5f;

        [Header("Scenes")]
        [Tooltip("First scene (village, outside the manor).")]
        public string entranceScene = "VillageAbandonne";
        [Tooltip("Manor scene (field kept as \"basement\" for compatibility).")]
        public string basementScene = "Manor_GroundFloor";

        [Header("Tests")]
        [Tooltip("Test menu (left controller Menu button / F1 on PC) to jump to any floor. Untick it for the final version.")]
        public bool devMode = true;
    }
}
