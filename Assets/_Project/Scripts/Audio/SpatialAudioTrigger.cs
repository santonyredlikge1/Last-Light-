using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Jumpscare / ambience trigger with 3D spatial audio.
    /// Place the AudioSource where the sound should come from (e.g. behind the player),
    /// and the trigger collider where the player walks.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SpatialAudioTrigger : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private bool playOnce = true;
        [Tooltip("Random delay so the scare is less predictable.")]
        [SerializeField] private Vector2 randomDelay = new Vector2(0f, 0.5f);
        [SerializeField] private string playerTag = "Player";
        [Tooltip("Optional object to show briefly (e.g. a shadow figure).")]
        [SerializeField] private GameObject revealObject;
        [SerializeField] private float revealDuration = 0.4f;

        private bool _played;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void Awake()
        {
            if (source != null)
            {
                // Make sure the source is fully 3D / spatialised.
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.playOnAwake = false;
            }
            if (revealObject != null) revealObject.SetActive(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            if (playOnce && _played) return;
            _played = true;

            float delay = Random.Range(randomDelay.x, randomDelay.y);
            if (source != null) source.PlayDelayed(delay);
            if (revealObject != null) Invoke(nameof(Reveal), delay);
        }

        private void Reveal()
        {
            revealObject.SetActive(true);
            Invoke(nameof(Hide), revealDuration);
        }

        private void Hide() => revealObject.SetActive(false);
    }
}
