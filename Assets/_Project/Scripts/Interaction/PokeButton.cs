using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// POKE interaction. Put on a button that has an XRSimpleInteractable + XRPokeFilter
    /// (see the "Poke Button" sample in XRI Starter Assets).
    /// IF the condition is met (enough score / unlocked) THEN onSuccess + successSound,
    /// ELSE onFail + failSound + message. Use it for: door button, light switch, keypad.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PokeButton : MonoBehaviour
    {
        public enum Condition { None, RequiresScore, RequiresUnlocked }

        [SerializeField] private Condition condition = Condition.None;
        [Tooltip("Used when Condition = RequiresScore.")]
        [SerializeField] private int requiredScore = 1;
        [Tooltip("Used when Condition = RequiresUnlocked. Call Unlock() from elsewhere.")]
        [SerializeField] private bool unlocked = false;
        [Tooltip("Toggle mode: each poke alternates onSuccess / onToggleOff (e.g. light switch).")]
        [SerializeField] private bool toggle = false;

        [SerializeField] private AudioSource successSound;
        [SerializeField] private AudioSource failSound;
        [SerializeField] private MessageUI messageUI;
        [SerializeField] private string failMessage = "It's locked.";

        [Header("Events")]
        public UnityEvent onSuccess;
        public UnityEvent onToggleOff;
        public UnityEvent onFail;

        private XRSimpleInteractable _interactable;
        private bool _isOn;

        private void Awake() => _interactable = GetComponent<XRSimpleInteractable>();
        private void OnEnable() => _interactable.selectEntered.AddListener(OnPoked);
        private void OnDisable() => _interactable.selectEntered.RemoveListener(OnPoked);

        public void Unlock() => unlocked = true;

        private bool ConditionMet()
        {
            switch (condition)
            {
                case Condition.RequiresScore:
                    return ScoreManager.Instance != null && ScoreManager.Instance.Score >= requiredScore;
                case Condition.RequiresUnlocked:
                    return unlocked;
                default:
                    return true;
            }
        }

        private void OnPoked(SelectEnterEventArgs args)
        {
            if (ConditionMet())
            {
                if (toggle && _isOn)
                {
                    _isOn = false;
                    onToggleOff?.Invoke();
                }
                else
                {
                    _isOn = true;
                    onSuccess?.Invoke();
                }
                if (successSound != null) successSound.Play();
            }
            else
            {
                if (failSound != null) failSound.Play();
                if (messageUI != null) messageUI.Show(failMessage);
                onFail?.Invoke();
            }
        }
    }
}
