using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// Once picked up, the object stays in the hand even when the grip button is released.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class StickToHand : MonoBehaviour
    {
        private XRGrabInteractable _grab;
        private IXRSelectInteractor _hand;
        private bool _regrabbing;

        private void Awake() => _grab = GetComponent<XRGrabInteractable>();

        private void OnEnable()
        {
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            _hand = args.interactorObject;
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            // IF the hand let go THEN the object is put back in that same hand, ELSE nothing.
            if (_hand == null || args.interactorObject != _hand || _regrabbing || !isActiveAndEnabled) return;
            StartCoroutine(Regrab());
        }

        private IEnumerator Regrab()
        {
            _regrabbing = true;
            yield return null;
            var manager = _grab.interactionManager;
            if (_hand != null && manager != null && !_grab.isSelected && (_hand as Behaviour) != null && ((Behaviour)_hand).isActiveAndEnabled)
                manager.SelectEnter(_hand, (IXRSelectInteractable)_grab);
            _regrabbing = false;
        }
    }
}
