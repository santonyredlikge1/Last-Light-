using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Loads a scene with a fade to black (to avoid motion sickness in VR).
    /// Without "fadeGroup", the automatic ScreenFader is used: black filter, scene change,
    /// then the black fades away slowly in the new scene ("fadeInDuration").
    /// Call LoadScene("02_Basement") from a UnityEvent (poke button, UI button, LevelExit...).
    /// Scenes must be added in File > Build Profiles > Scene List.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        [Tooltip("Optional: a CanvasGroup on a black world-space quad/canvas in front of the camera. Empty = automatic ScreenFader.")]
        [SerializeField] private CanvasGroup fadeGroup;
        [Tooltip("Time to go to black before the scene change (seconds).")]
        [SerializeField] private float fadeDuration = 0.6f;
        [Tooltip("Time for the black to disappear in the new scene (seconds).")]
        [SerializeField] private float fadeInDuration = 3f;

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
                for (float t = 0; t < fadeDuration; t += Time.unscaledDeltaTime)
                {
                    fadeGroup.alpha = t / fadeDuration;
                    yield return null;
                }
                fadeGroup.alpha = 1f;
                yield return SceneManager.LoadSceneAsync(sceneName);
                yield break;
            }

            // le ScreenFader survit au chargement : c'est lui qui fait le noir, le chargement et le fondu
            ScreenFader.Instance.LoadScene(sceneName, fadeDuration, fadeInDuration);
        }
    }
}
