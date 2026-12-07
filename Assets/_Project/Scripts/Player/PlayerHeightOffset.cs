using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

namespace LastLight
{
    /// Raises the player's eyes a little in VR (added on top of the real head height).
    [RequireComponent(typeof(XROrigin))]
    public class PlayerHeightOffset : MonoBehaviour
    {
        [Tooltip("Extra height (meters) added to the camera in VR.")]
        [SerializeField] private float extraHeight = 0.15f;

        private XROrigin _origin;

        private void Awake() => _origin = GetComponent<XROrigin>();

        private void LateUpdate()
        {
            var offset = _origin.CameraFloorOffsetObject;
            if (offset == null) return;
            float baseY = _origin.CurrentTrackingOriginMode == TrackingOriginModeFlags.Floor ? 0f : _origin.CameraYOffset;
            float target = baseY + extraHeight;
            var p = offset.transform.localPosition;
            if (!Mathf.Approximately(p.y, target))
            {
                p.y = target;
                offset.transform.localPosition = p;
            }
        }
    }
}
