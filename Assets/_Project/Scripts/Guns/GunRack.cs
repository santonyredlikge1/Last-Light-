using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// Weapon table: the player must place every pistol in its slot.
    /// IF all slots hold a pistol THEN the demon comes, ELSE the counter just updates.
    public class GunRack : MonoBehaviour
    {
        [SerializeField] private XRSocketInteractor[] slots;
        [SerializeField] private int required = 3;
        [SerializeField] private TMP_Text counter;
        [SerializeField] private string format = "Weapons ready: {0} / {1}";
        [SerializeField] private string readyMessage = "All weapons are ready...";
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip placeClip;
        [SerializeField] private DemonEncounter encounter;
        public UnityEvent onAllPlaced;

        private bool _done;

        private void OnEnable()
        {
            foreach (var s in slots)
            {
                if (s == null) continue;
                s.selectEntered.AddListener(OnPlaced);
                s.selectExited.AddListener(OnRemoved);
            }
        }

        private void OnDisable()
        {
            foreach (var s in slots)
            {
                if (s == null) continue;
                s.selectEntered.RemoveListener(OnPlaced);
                s.selectExited.RemoveListener(OnRemoved);
            }
        }

        private void Start() => Refresh();

        private void OnPlaced(SelectEnterEventArgs args)
        {
            if (audioSource != null && placeClip != null) audioSource.PlayOneShot(placeClip, 0.8f);
            Refresh();
        }

        private void OnRemoved(SelectExitEventArgs args) => Refresh();

        public int CountPlaced()
        {
            int n = 0;
            foreach (var s in slots)
            {
                if (s == null || !s.hasSelection) continue;
                if (s.interactablesSelected[0].transform.GetComponent<Gun>() != null) n++;
            }
            return n;
        }

        private void Refresh()
        {
            int n = CountPlaced();
            if (counter != null) counter.text = string.Format(format, n, required);

            if (!_done && n >= required)
            {
                _done = true;
                Messages.Show(readyMessage);
                onAllPlaced?.Invoke();
                if (encounter != null) encounter.Begin();
            }
        }
    }
}
