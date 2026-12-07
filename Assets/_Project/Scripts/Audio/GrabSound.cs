using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// Plays a sound when the object is grabbed (and optionally when it is released).
    /// Put it on any XR grab object (flashlight, pistol pieces...).
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public class GrabSound : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip grabClip;
        [SerializeField] private AudioClip releaseClip;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.6f;

        private XRBaseInteractable _interactable;

        private void Awake()
        {
            _interactable = GetComponent<XRBaseInteractable>();
            if (source == null) source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            _interactable.selectEntered.AddListener(OnGrab);
            _interactable.selectExited.AddListener(OnRelease);
        }

        private void OnDisable()
        {
            _interactable.selectEntered.RemoveListener(OnGrab);
            _interactable.selectExited.RemoveListener(OnRelease);
        }

        private void OnGrab(SelectEnterEventArgs args) => Play(grabClip);
        private void OnRelease(SelectExitEventArgs args) => Play(releaseClip);

        private void Play(AudioClip clip)
        {
            if (clip != null && source != null) source.PlayOneShot(clip, volume);
        }
    }
}
