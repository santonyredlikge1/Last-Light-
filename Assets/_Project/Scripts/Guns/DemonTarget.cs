using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// Put on the demon (with a collider). Bullets do nothing to it: it just reacts and taunts.
    public class DemonTarget : MonoBehaviour
    {
        [SerializeField] private DemonEncounter encounter;
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip[] reactClips;
        [SerializeField] private Transform body;
        [SerializeField] private string[] taunts = { "Ha... ha... ha...", "Pathetic.", "Is that all?" };

        private int _shots;
        private Vector3 _baseScale;

        private void Awake()
        {
            if (body == null) body = transform;
            _baseScale = body.localScale;
        }

        public void OnShot(Vector3 point)
        {
            var cam = Camera.main;
            Vector3 normal = cam != null ? (cam.transform.position - point).normalized : Vector3.up;
            Gun.SpawnImpact(point, normal, new Color(0.35f, 0f, 0f));

            if (voice != null && reactClips != null && reactClips.Length > 0)
                voice.PlayOneShot(reactClips[Random.Range(0, reactClips.Length)], 0.9f);

            if (taunts != null && taunts.Length > 0) Messages.Show(taunts[_shots % taunts.Length]);
            _shots++;
            if (encounter != null) encounter.RegisterShot();
            StopAllCoroutines();
            StartCoroutine(Pulse());
        }

        private IEnumerator Pulse()
        {
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                body.localScale = _baseScale * (1f + 0.06f * Mathf.Sin(t / 0.25f * Mathf.PI));
                yield return null;
            }
            body.localScale = _baseScale;
        }
    }
}
