using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// Clé : la ramasser (grip en VR, E au clavier) déverrouille la porte associée.
    /// La clé disparaît (« mise en poche ») avec un son et un message.
    /// </summary>
    public class KeyItem : MonoBehaviour
    {
        [SerializeField] private Door door;
        [SerializeField] private string pickupMessage = "You found a key.";
        [SerializeField] private MessageUI messageUI;
        [Tooltip("Son joué à la prise (détaché de la clé pour ne pas être coupé quand elle disparaît).")]
        [SerializeField] private AudioClip pickupSound;

        public UnityEvent onPickedUp;

        private XRBaseInteractable interactable;
        private bool taken;

        private void Awake()
        {
            interactable = GetComponent<XRBaseInteractable>();
            if (interactable != null) interactable.selectEntered.AddListener(OnSelected);
        }

        private void OnDestroy()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelected);
        }

        private void OnSelected(SelectEnterEventArgs args) => PickUp();

        /// <summary>Appelée par la sélection VR ou par DesktopPlayer (touche E).</summary>
        public void PickUp()
        {
            if (taken) return;
            taken = true;

            if (door != null)
            {
                door.Unlock();
                if (messageUI != null) messageUI.Show(pickupMessage);
            }
            else
            {
                Debug.LogWarning($"[KeyItem] {name} : aucune porte assignée.", this);
            }

            if (pickupSound != null) AudioSource.PlayClipAtPoint(pickupSound, transform.position);
            onPickedUp?.Invoke();
            gameObject.SetActive(false); // la sélection XR est relâchée automatiquement
        }
    }
}
