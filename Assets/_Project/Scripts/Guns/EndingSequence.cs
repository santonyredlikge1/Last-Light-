using System.Collections;
using TMPro;
using UnityEngine;

namespace LastLight
{
    /// End of the game: everything fades to black in front of the player, the title appears, then GameState.Win().
    /// Put on a world-space canvas (with a CanvasGroup). It attaches itself to the camera when it plays.
    [RequireComponent(typeof(CanvasGroup))]
    public class EndingSequence : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] [TextArea] private string endText = "LAST LIGHT\n<size=40%>The light went out. The house is quiet again.</size>";
        [SerializeField] private float distance = 0.5f;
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
                transform.localPosition = new Vector3(0f, 0f, distance);
                transform.localRotation = Quaternion.identity;
            }
            if (audioSource != null && endClip != null) audioSource.PlayOneShot(endClip);

            // The lights die one after the other.
            if (lightsToTurnOff != null)
                foreach (var l in lightsToTurnOff) { if (l != null) l.enabled = false; yield return new WaitForSeconds(0.25f); }

            for (float t = 0; t < fadeDuration; t += Time.deltaTime) { _group.alpha = t / fadeDuration; yield return null; }
            _group.alpha = 1f;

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
