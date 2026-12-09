using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// Once picked up, the object is attached to the hand for good (no need to keep the grip pressed).
    /// The hand is then free again: it can still open doors, drawers and cabinets.
    /// The trigger of that hand turns the flashlight on/off.
    /// Easy pickup: pressing the grip with a hand close to the object (even if it lies on the floor
    /// a bit out of reach) also picks it up.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class StickToHand : MonoBehaviour
    {
        [Tooltip("Grip pressed with a hand closer than this (meters) = pick up, even without touching it.")]
        [SerializeField] private float easyPickupRadius = 0.45f;

        private XRGrabInteractable _grab;
        private XRBaseInputInteractor _hand;
        private bool _attached;
        private NearFarInteractor[] _hands;

        private void Awake() => _grab = GetComponent<XRGrabInteractable>();
        private void OnEnable() => _grab.selectEntered.AddListener(OnGrabbed);
        private void OnDisable() => _grab.selectEntered.RemoveListener(OnGrabbed);

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            // IF a hand grabbed it THEN attach it to that hand, ELSE (socket, gaze...) do nothing
            if (_attached || args.interactorObject is XRSocketInteractor || args.interactorObject is XRGazeInteractor) return;
            if (args.interactorObject is XRBaseInputInteractor hand) StartCoroutine(AttachNextFrame(hand));
        }

        private IEnumerator AttachNextFrame(XRBaseInputInteractor hand)
        {
            yield return null;
            if (hand != null && !_attached) SnapTo(hand);
        }

        /// <summary>Puts the object straight in this hand (e.g. when arriving on a new floor).</summary>
        public void AttachTo(XRBaseInputInteractor hand)
        {
            if (!_attached && hand != null) SnapTo(hand);
        }

        private void SnapTo(XRBaseInputInteractor hand)
        {
            _hand = hand;
            _attached = true;
            SendMessage("OnDesktopPickup", SendMessageOptions.DontRequireReceiver); // marks the flashlight as picked up

            // grip point of the object (its "Attach" child), relative to the object
            Transform grip = _grab.attachTransform != null ? _grab.attachTransform : transform;
            Quaternion gripRelRot = Quaternion.Inverse(transform.rotation) * grip.rotation;

            var grabSound = GetComponent("GrabSound") as Behaviour;
            if (grabSound != null) grabSound.enabled = false; // no "release" sound

            // free the hand, then keep the object glued to it
            if (_grab.isSelected && _grab.interactionManager != null)
                _grab.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)_grab);
            _grab.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None; // otherwise the physics keeps it where it was
                rb.detectCollisions = false;
            }
            // snap the object INTO the hand (even if it was grabbed from far away with the ray)
            Transform handT = hand.transform;
            transform.SetParent(handT, true);
            transform.rotation = handT.rotation * Quaternion.Inverse(gripRelRot);
            transform.position += handT.position - grip.position;
        }

        private bool TogglePressed()
        {
            if (_hand.handedness == InteractorHandedness.Left)
            {
                var left = UnityEngine.InputSystem.XR.XRController.leftHand;
                return left != null && left.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primaryButton") is UnityEngine.InputSystem.Controls.ButtonControl x && x.wasPressedThisFrame;
            }
            return _hand.activateInput.ReadWasPerformedThisFrame();
        }

        private void Update()
        {
            if (_attached)
            {
                // trigger of the hand holding it = light on/off
                // IF the lamp is in the left hand THEN X turns it on/off (the left trigger is used to sprint), ELSE the trigger
                if (_hand != null && TogglePressed())
                    SendMessage("ToggleLight", SendMessageOptions.DontRequireReceiver);
                return;
            }

            // easy pickup: IF grip pressed near the object THEN take it, ELSE wait
            if (_hands == null || _hands.Length == 0)
                _hands = FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None);
            foreach (var h in _hands)
            {
                if (h == null || !h.isActiveAndEnabled || h.hasSelection) continue;
                if (!h.selectInput.ReadWasPerformedThisFrame()) continue;
                Vector3 p = h.transform.position;
                float d = float.MaxValue;
                foreach (var c in GetComponentsInChildren<Collider>())
                    if (c.enabled) d = Mathf.Min(d, Vector3.Distance(p, c.ClosestPoint(p)));
                if (d <= easyPickupRadius) { SnapTo(h); return; }
            }
        }
    }
}
