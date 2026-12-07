using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// Drawer or furniture door: grab / press it to open, again to close.
    /// IF it is open THEN it closes, ELSE it opens.
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class Openable : MonoBehaviour
    {
        public enum Kind { Drawer, Hinged }

        [SerializeField] private Kind kind = Kind.Drawer;
        [Tooltip("Object that moves (the drawer itself, or the hinge parent of a door).")]
        [SerializeField] private Transform moving;
        [Tooltip("Drawer: local offset when open.")]
        [SerializeField] private Vector3 openOffset = new Vector3(0f, 0f, 0.35f);
        [Tooltip("Door: angle (degrees, sign = opening side) around the local Y axis.")]
        [SerializeField] private float openAngle = 100f;
        [SerializeField] private float duration = 0.5f;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;

        public bool IsOpen { get; private set; }

        private XRSimpleInteractable _interactable;
        private Vector3 _closedPos;
        private Quaternion _closedRot;
        private Coroutine _anim;

        private void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            if (moving == null) moving = transform;
            _closedPos = moving.localPosition;
            _closedRot = moving.localRotation;
        }

        private void OnEnable() => _interactable.selectEntered.AddListener(OnSelected);
        private void OnDisable() => _interactable.selectEntered.RemoveListener(OnSelected);

        private void OnSelected(SelectEnterEventArgs args) => Toggle();

        public void Toggle()
        {
            if (IsOpen)
            {
                IsOpen = false;
                Play(closeClip);
                Animate(_closedPos, _closedRot);
            }
            else
            {
                IsOpen = true;
                Play(openClip);
                if (kind == Kind.Drawer) Animate(_closedPos + openOffset, _closedRot);
                else Animate(_closedPos, _closedRot * Quaternion.Euler(0f, openAngle, 0f));
            }
        }

        private void Play(AudioClip clip)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, 0.6f);
        }

        private void Animate(Vector3 pos, Quaternion rot)
        {
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(Move(pos, rot));
        }

        private IEnumerator Move(Vector3 pos, Quaternion rot)
        {
            Vector3 p0 = moving.localPosition; Quaternion r0 = moving.localRotation;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                moving.localPosition = Vector3.Lerp(p0, pos, k);
                moving.localRotation = Quaternion.Slerp(r0, rot, k);
                yield return null;
            }
            moving.localPosition = pos; moving.localRotation = rot;
            _anim = null;
        }
    }
}
