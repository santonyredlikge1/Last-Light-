using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// First time a hidden pistol is grabbed: +points and a few bullets.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class GunPickup : MonoBehaviour
    {
        [SerializeField] private int points = 1;
        [SerializeField] private int bonusBullets = 3;
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private string message = "Pistol found! (+{0} bullets)";

        private XRGrabInteractable _grab;
        private bool _found;

        private void Awake() => _grab = GetComponent<XRGrabInteractable>();
        private void OnEnable() => _grab.selectEntered.AddListener(OnGrabbed);
        private void OnDisable() => _grab.selectEntered.RemoveListener(OnGrabbed);

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            if (_found) return;
            _found = true;
            AmmoPool.Add(bonusBullets);
            ScoreManager.Instance?.AddPoints(points);
            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position, 0.8f);
            Messages.Show(string.Format(message, bonusBullets));
        }
    }
}
