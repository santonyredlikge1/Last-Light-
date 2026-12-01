using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Loads a scene with an optional fade to black (to avoid motion sickness in VR).
    /// Call LoadScene("02_Basement") from a UnityEvent (poke button, UI button, LevelExit...).
    /// Scenes must be added in File > Build Profiles > Scene List.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        [Tooltip("Optional: a CanvasGroup on a black world-space quad/canvas in front of the camera.")]
        [SerializeField] private CanvasGroup fadeGroup;
        [SerializeField] private float fadeDuration = 0.6f;

        private bool _loading;

        public void LoadScene(string sceneName)
        {
            if (_loading) return;
            StartCoroutine(LoadRoutine(sceneName));
        }

        public void ReloadCurrent() => LoadScene(SceneManager.GetActiveScene().name);

        private IEnumerator LoadRoutine(string sceneName)
        {
            _loading = true;
            if (fadeGroup != null)
            {
                for (float t = 0; t < fadeDuration; t += Time.deltaTime)
                {
                    fadeGroup.alpha = t / fadeDuration;
                    yield return null;
                }
                fadeGroup.alpha = 1f;
            }
            yield return SceneManager.LoadSceneAsync(sceneName);
        }
    }
}
