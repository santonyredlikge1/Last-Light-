using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// GRAB interaction. Relic to collect: grabbing it (or touching it with the hand) collects it.
    /// It disappears and adds points to the score, which is kept across scenes (floors).
    /// IF the relic is cursed THEN points are removed, ELSE points are added.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Collectible : MonoBehaviour
    {
        [SerializeField] private int points = 1;
        [Tooltip("A cursed relic removes points instead of giving them.")]
        [SerializeField] private bool isCursed = false;
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private AudioClip cursedClip;
        [SerializeField] private float destroyDelay = 0.05f;

        [Header("Touch")]
        [Tooltip("Also collected when a hand simply touches it (not from far away with the ray).")]
        [SerializeField] private bool collectOnTouch = true;
        [SerializeField] private float touchDistance = 0.3f;

        [Header("Feedback")]
        [SerializeField] private string foundMessage = "Relic found ({0} / {1})";
        [Tooltip("Slow spin and float so the relic catches the eye.")]
        [SerializeField] private bool idleAnimation = true;
        [SerializeField] private float spinSpeed = 30f;
        [SerializeField] private float bobHeight = 0.03f;

        private XRGrabInteractable _grab;
        private bool _collected;
        private Vector3 _startPos;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _startPos = transform.position;
            // IF this relic was already taken earlier (player came back to this floor) THEN it is gone, ELSE it stays
            if (RunState.IsRelicTaken(Id)) { gameObject.SetActive(false); Destroy(gameObject); }
        }

        private string Id => gameObject.scene.name + "/" + name;

        private void OnEnable()
        {
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.hoverEntered.AddListener(OnHovered);
        }

        private void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.hoverEntered.RemoveListener(OnHovered);
        }

        private void Update()
        {
            if (!idleAnimation || _collected) return;
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            transform.position = _startPos + Vector3.up * (bobHeight * Mathf.Sin(Time.time * 2f));
        }

        private void OnGrabbed(SelectEnterEventArgs args) => Collect();

        private void OnHovered(HoverEnterEventArgs args)
        {
            if (!collectOnTouch) return;
            // only a real touch: the hand must be close (pointing with the ray from far away does not count)
            if (Vector3.Distance(args.interactorObject.transform.position, transform.position) <= touchDistance) Collect();
        }

        /// <summary>Called by DesktopPlayer (PC test mode) when it picks the object up.</summary>
        private void OnDesktopPickup() => Collect();

        public void Collect()
        {
            if (_collected) return;
            _collected = true;
            RunState.MarkRelicTaken(Id);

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

            var sm = ScoreManager.Instance;
            // the floor goal shows its own "x / y on this floor" message
            if (FloorGoal.Instance == null && sm != null && !string.IsNullOrEmpty(foundMessage)) Messages.Show(string.Format(foundMessage, sm.Score, sm.RequiredScore));

            gameObject.SetActive(false);
            Destroy(gameObject, destroyDelay);
        }

        private void PlayAt(AudioClip clip)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }
}
