using System.Collections;
using TMPro;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Short message in front of the player ("It's locked.", "Something is missing...").
    /// Put on a world-space canvas child of the camera, ~1.5 m in front, with a CanvasGroup.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class MessageUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private float duration = 2.5f;
        [SerializeField] private float fade = 0.3f;

        private CanvasGroup _group;
        private Coroutine _routine;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
        }

        public void Show(string message)
        {
            if (label != null) label.text = message;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShowRoutine());
        }

        private IEnumerator ShowRoutine()
        {
            for (float t = 0; t < fade; t += Time.deltaTime) { _group.alpha = t / fade; yield return null; }
            _group.alpha = 1f;
            yield return new WaitForSeconds(duration);
            for (float t = 0; t < fade; t += Time.deltaTime) { _group.alpha = 1f - t / fade; yield return null; }
            _group.alpha = 0f;
        }
    }
}
