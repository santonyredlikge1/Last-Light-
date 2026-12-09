using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

namespace LastLight
{
    /// <summary>
    /// Keeps the player's eyes at their REAL height in VR (optionally + a small extra).
    /// The camera offset must be 0 when the headset tracks from the floor (Quest: the head is already ~1.7 m above it).
    /// IF the head is already high above the offset (floor tracking, even when the mode is reported late or as unknown)
    /// THEN no offset, ELSE (tracking from the head) the default eye height is added.
    /// Before, the 1.36 m offset of the rig could be added on top of the real height: the player was a giant
    /// and had to bend under the doors (2.20 m).
    /// </summary>
    [RequireComponent(typeof(XROrigin))]
    public class PlayerHeightOffset : MonoBehaviour
    {
        [Tooltip("Extra height (meters) added to the camera in VR. 0 = real height (standing players).")]
        [SerializeField] private float extraHeight = 0f;
        [Tooltip("Above this local head height (m) the headset is tracking from the floor.")]
        [SerializeField] private float floorTrackingMinHead = 0.6f;

        private XROrigin _origin;

        private void Awake() => _origin = GetComponent<XROrigin>();

        private void LateUpdate()
        {
            var offset = _origin.CameraFloorOffsetObject;
            if (offset == null || _origin.Camera == null) return;
            float head = _origin.Camera.transform.localPosition.y; // head height given by the headset
            bool fromFloor = _origin.CurrentTrackingOriginMode == TrackingOriginModeFlags.Floor || head > floorTrackingMinHead;
            float target = (fromFloor ? 0f : _origin.CameraYOffset) + extraHeight;
            var p = offset.transform.localPosition;
            if (!Mathf.Approximately(p.y, target))
            {
                p.y = target;
                offset.transform.localPosition = p;
            }
        }
    }
}
