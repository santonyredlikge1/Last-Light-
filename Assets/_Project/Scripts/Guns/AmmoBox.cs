using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// Box of bullets: grab it to refill the shared ammo, then it disappears.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class AmmoBox : MonoBehaviour
    {
        [SerializeField] private int bullets = 6;
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private string message = "+{0} bullets";

        private XRGrabInteractable _grab;
        private bool _used;

        private void Awake() => _grab = GetComponent<XRGrabInteractable>();
        private void OnEnable() => _grab.selectEntered.AddListener(OnGrabbed);
        private void OnDisable() => _grab.selectEntered.RemoveListener(OnGrabbed);

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            if (_used) return;
            _used = true;
            AmmoPool.Add(bullets);
            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position, 0.8f);
            Messages.Show(string.Format(message, bullets));
            Destroy(gameObject, 0.15f);
        }
    }
}
