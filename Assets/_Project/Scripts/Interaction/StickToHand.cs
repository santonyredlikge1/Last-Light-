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
            if (args.interactorObject is XRBaseInputInteractor hand) StartCoroutine(Attach(hand));
        }

        private IEnumerator Attach(XRBaseInputInteractor hand)
        {
            // let the grab put the object in the hand first
            yield return null;
            yield return null;
            if (hand == null || !_grab.isSelected) yield break;

            _hand = hand;
            _attached = true;
            Vector3 localPos = hand.transform.InverseTransformPoint(transform.position);
            Quaternion localRot = Quaternion.Inverse(hand.transform.rotation) * transform.rotation;

            var grabSound = GetComponent("GrabSound") as Behaviour;
            if (grabSound != null) grabSound.enabled = false; // no "release" sound

            // free the hand, then keep the object glued to it
            if (_grab.interactionManager != null) _grab.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)_grab);
            _grab.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            transform.SetParent(hand.transform, false);
            transform.localPosition = localPos;
            transform.localRotation = localRot;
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
