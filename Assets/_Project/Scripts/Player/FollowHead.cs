using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Garde un canvas world-space devant la caméra active (Camera.main) : marche pour le XR Origin comme pour le joueur clavier.
    /// Suit en douceur pour ne pas donner la nausée en VR.
    /// </summary>
    public class FollowHead : MonoBehaviour
    {
        [SerializeField] private float distance = 1.2f;
        [SerializeField] private float heightOffset = -0.15f;
        [SerializeField] private float smoothing = 8f;

        private Transform head;

        private void LateUpdate()
        {
            if (head == null || !head.gameObject.activeInHierarchy)
            {
                var cam = Camera.main; // seulement quand la caméra change (pas à chaque frame)
                if (cam == null) return;
                head = cam.transform;
                Snap();
            }
            Vector3 target = TargetPosition();
            float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, target, k);
            transform.rotation = Quaternion.LookRotation(transform.position - head.position, Vector3.up);
        }

        private void Snap()
        {
            transform.position = TargetPosition();
            transform.rotation = Quaternion.LookRotation(transform.position - head.position, Vector3.up);
        }

        private Vector3 TargetPosition()
        {
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = head.up;
            return head.position + fwd.normalized * distance + Vector3.up * heightOffset;
        }
    }
}
