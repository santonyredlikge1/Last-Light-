using System.Collections;
using TMPro;
using UnityEngine;

namespace LastLight
{
    /// End of the game: the lights die, everything fades to black, then the title appears
    /// far enough away to be comfortable to read in VR, then GameState.Win().
    /// Put on a world-space canvas (with a CanvasGroup and a black Image). The title lives on its own canvas.
    [RequireComponent(typeof(CanvasGroup))]
    public class EndingSequence : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [Tooltip("Separate world-space canvas holding the title (shown alone once the screen is black).")]
        [SerializeField] private Transform titleCanvas;
        [SerializeField] [TextArea] private string endText = "LAST LIGHT\n<size=40%>The light went out. The house is quiet again.</size>";
        [SerializeField] private float fadeDistance = 0.15f;
        [SerializeField] private float titleDistance = 2.5f;
        [SerializeField] private float fadeDuration = 3f;
        [SerializeField] private float titleDelay = 1.5f;
        [SerializeField] private float holdBeforeWin = 4f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip endClip;
        [SerializeField] private Light[] lightsToTurnOff;

        private CanvasGroup _group;
        private bool _played;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            if (title != null) title.alpha = 0f;
            if (titleCanvas != null) titleCanvas.gameObject.SetActive(false);
        }

        public void Play()
        {
            if (_played) return;
            _played = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                transform.SetParent(cam.transform, false);
                transform.localPosition = new Vector3(0f, 0f, fadeDistance);
                transform.localRotation = Quaternion.identity;
            }
            if (audioSource != null && endClip != null) audioSource.PlayOneShot(endClip);

            if (lightsToTurnOff != null)
                foreach (var l in lightsToTurnOff) { if (l != null) l.enabled = false; yield return new WaitForSeconds(0.25f); }

            for (float t = 0; t < fadeDuration; t += Time.deltaTime) { _group.alpha = t / fadeDuration; yield return null; }
            _group.alpha = 1f;

            // Fully black: the camera now only renders the title (no scene, no controllers),
            // so the close black curtain can be removed and the title sits at a comfortable distance.
            if (cam != null && titleCanvas != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 1 << titleCanvas.gameObject.layer;
                Vector3 fwd = cam.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                titleCanvas.position = cam.transform.position + fwd * titleDistance;
                titleCanvas.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                titleCanvas.gameObject.SetActive(true);
                _group.alpha = 0f;
            }

            yield return new WaitForSeconds(titleDelay);
            if (title != null)
            {
                title.text = endText;
                for (float t = 0; t < 1.5f; t += Time.deltaTime) { title.alpha = t / 1.5f; yield return null; }
                title.alpha = 1f;
            }

            yield return new WaitForSeconds(holdBeforeWin);
            if (GameState.Instance != null) GameState.Instance.Win();
        }
    }
}
