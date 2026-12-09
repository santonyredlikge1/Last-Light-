using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace LastLight
{
    /// <summary>
    /// Makes sure every scene has an EventSystem with the XR UI input module,
    /// otherwise the VR ray cannot press UI buttons (Game Over "Restart", test menu...).
    /// Runs by itself, nothing to put in the scenes.
    /// </summary>
    public static class UIEventSystem
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

        public static void Ensure()
        {
            // IF the scene has no EventSystem THEN create one, ELSE keep the existing one
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem (XR UI)");
            go.AddComponent<EventSystem>();
            go.AddComponent<XRUIInputModule>();
        }
    }
}
