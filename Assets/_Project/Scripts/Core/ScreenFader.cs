using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>
    /// Filtre noir plein écran qui survit aux changements de scène (créé automatiquement, rien à placer).
    /// Canvas « Screen Space - Camera » collé à Camera.main : visible dans le casque comme sur PC.
    /// SceneLoader : FadeOut() avant le chargement, puis la nouvelle scène réapparaît avec un fondu (FadeIn).
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        private static ScreenFader instance;

        private Canvas canvas;
        private CanvasGroup group;
        private Camera attachedCamera;
        private Coroutine fade;

        public static ScreenFader Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("ScreenFader");
                    instance = go.AddComponent<ScreenFader>();
                }
                return instance;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);

            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.sortingOrder = 32000; // par-dessus toute autre UI
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0f;

            var img = new GameObject("Black").AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private void LateUpdate()
        {
            // la caméra change au chargement d'une scène, et en mode PC quand le XR Origin est désactivé
            var cam = Camera.main;
            if (cam != attachedCamera && cam != null)
            {
                attachedCamera = cam;
                canvas.worldCamera = cam;
                canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.01f, 0.05f);
            }
        }

        /// <summary>Passe au noir en « duration » secondes (temps réel, marche même en pause).</summary>
        public IEnumerator FadeOut(float duration) => FadeTo(1f, duration);

        /// <summary>Le noir disparaît petit à petit en « duration » secondes.</summary>
        public IEnumerator FadeIn(float duration) => FadeTo(0f, duration);

        /// <summary>Lance le fondu sans attendre (ex. au début d'une nouvelle scène).</summary>
        public void StartFadeIn(float duration)
        {
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeTo(0f, duration));
        }

        private IEnumerator FadeTo(float target, float duration)
        {
            LateUpdate();
            float from = group.alpha;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, target, t / duration);
                yield return null;
            }
            group.alpha = target;
            fade = null;
        }

        /// <summary>
        /// Noir en « fadeOut » s, chargement de la scène, puis le noir disparaît en « fadeIn » s.
        /// Tourne sur le ScreenFader (qui survit au chargement), pas sur l'appelant (détruit avec l'ancienne scène).
        /// </summary>
        public void LoadScene(string sceneName, float fadeOut, float fadeIn)
        {
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(LoadRoutine(sceneName, fadeOut, fadeIn));
        }

        private IEnumerator LoadRoutine(string sceneName, float fadeOut, float fadeIn)
        {
            // le joueur ne bouge pas pendant toute la transition (noir + chargement + fondu)
            PlayerLock.Set(true);
            yield return FadeTo(1f, fadeOut);
            yield return SceneManager.LoadSceneAsync(sceneName);
            yield return null; // laisse la nouvelle scène choisir sa caméra (XR Origin ou joueur PC)
            // nouvelle scène : bloquer aussi ses déplacements (XR) et son joueur PC
            PlayerLock.Set(false);
            PlayerLock.Set(true);
            yield return FadeTo(0f, fadeIn);
            PlayerLock.Set(false);
            fade = null;
        }

        /// <summary>Noir immédiat (sans fondu).</summary>
        public void SetBlack() { if (fade != null) StopCoroutine(fade); fade = null; group.alpha = 1f; }
    }
}
