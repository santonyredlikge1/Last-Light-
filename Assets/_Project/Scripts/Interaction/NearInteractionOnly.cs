using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// <summary>
    /// The hands can only touch / take / open things that are close (no grabbing from far away with the ray).
    /// IF the object is closer than maxDistance to the hand THEN the hand can interact with it, ELSE it is ignored.
    /// Menus (Game Over buttons...) and teleport are not affected. Put it on the XR Origin.
    /// </summary>
    public class NearInteractionOnly : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
    {
        [Tooltip("Max distance (m) between the hand and the object to interact with it.")]
        [SerializeField] private float maxDistance = 0.8f;

        private XRInteractionManager _manager;

        public bool canProcess => isActiveAndEnabled;

        private void OnEnable() => StartCoroutine(Register());

        private IEnumerator Register()
        {
            yield return null; // the interaction manager may be created at start
            if (_manager != null) yield break;
            _manager = FindFirstObjectByType<XRInteractionManager>();
            if (_manager == null) yield break;
            _manager.hoverFilters.Add(this);
            _manager.selectFilters.Add(this);
        }

        private void OnDisable()
        {
            if (_manager == null) return;
            _manager.hoverFilters.Remove(this);
            _manager.selectFilters.Remove(this);
            _manager = null;
        }

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => IsClose(interactor, interactable);
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => IsClose(interactor, interactable);

        private bool IsClose(IXRInteractor interactor, IXRInteractable interactable)
        {
            // only the hands are limited (not sockets, teleport, gaze...)
            if (!(interactor is NearFarInteractor) && !(interactor is XRDirectInteractor)) return true;
            if (!(interactable is XRBaseInteractable target)) return true;

            Vector3 hand = interactor.transform.position;
            float best = float.MaxValue;
            foreach (var c in target.colliders)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                best = Mathf.Min(best, Vector3.Distance(hand, c.ClosestPoint(hand)));
            }
            if (best == float.MaxValue) best = Vector3.Distance(hand, target.transform.position);
            return best <= maxDistance;
        }
    }
}
