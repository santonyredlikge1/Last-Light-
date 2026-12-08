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
    [RequireComponent(typeof(XRGrabInteractable))]
    public class StickToHand : MonoBehaviour
    {
        private XRGrabInteractable _grab;
        private XRBaseInputInteractor _hand;
        private bool _attached;

        private void Awake() => _grab = GetComponent<XRGrabInteractable>();
        private void OnEnable() => _grab.selectEntered.AddListener(OnGrabbed);
        private void OnDisable() => _grab.selectEntered.RemoveListener(OnGrabbed);

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            // IF a hand grabbed it THEN attach it to that hand, ELSE (socket, table...) do nothing
            if (_attached || args.interactorObject is XRSocketInteractor) return;
            if (args.interactorObject is XRGazeInteractor) return;
            if (args.interactorObject is XRBaseInputInteractor hand) StartCoroutine(Attach(hand));
        }

        private IEnumerator Attach(XRBaseInputInteractor hand)
        {
            yield return null;
            if (hand == null || !_grab.isSelected) yield break;

            _hand = hand;
            _attached = true;
            // grip point of the object (its "Attach" child), relative to the object
            Transform grip = _grab.attachTransform != null ? _grab.attachTransform : transform;
            Quaternion gripRelRot = Quaternion.Inverse(transform.rotation) * grip.rotation;

            var grabSound = GetComponent("GrabSound") as Behaviour;
            if (grabSound != null) grabSound.enabled = false; // no "release" sound

            // free the hand, then keep the object glued to it
            if (_grab.interactionManager != null) _grab.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)_grab);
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

        private void Update()
        {
            if (!_attached || _hand == null) return;
            // trigger of the hand holding it = light on/off
            if (_hand.activateInput.ReadWasPerformedThisFrame())
                SendMessage("ToggleLight", SendMessageOptions.DontRequireReceiver);
        }
    }
}
