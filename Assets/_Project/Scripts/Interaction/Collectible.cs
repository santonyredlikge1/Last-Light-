using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// GRAB interaction + score. Put on a relic that has an XRGrabInteractable.
    /// When grabbed for the first time: IF it is cursed THEN lose points + scary sound,
    /// ELSE gain points + pickup sound. Then the relic disappears.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Collectible : MonoBehaviour
    {
        [SerializeField] private int points = 1;
        [Tooltip("A cursed relic removes points instead of giving them.")]
        [SerializeField] private bool isCursed = false;
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private AudioClip cursedClip;
        [SerializeField] private float destroyDelay = 0.3f;

        private XRGrabInteractable _grab;
        private bool _collected;

        private void Awake() => _grab = GetComponent<XRGrabInteractable>();
        private void OnEnable() => _grab.selectEntered.AddListener(OnGrabbed);
        private void OnDisable() => _grab.selectEntered.RemoveListener(OnGrabbed);

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            if (_collected) return;
            _collected = true;

            if (isCursed)
            {
                ScoreManager.Instance?.AddPoints(-points);
                PlayAt(cursedClip);
            }
            else
            {
                ScoreManager.Instance?.AddPoints(points);
                PlayAt(pickupClip);
            }

            Destroy(gameObject, destroyDelay);
        }

        private void PlayAt(AudioClip clip)
        {
            // PlayClipAtPoint creates a 3D (spatial) one-shot source at this position.
            if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }
}
