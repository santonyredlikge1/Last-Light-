using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Au début de la scène, pose cet objet au sol juste devant le joueur (XR Origin ou joueur clavier/souris).
    /// Ex. : la lampe torche dans Manor_GroundFloor. Peu importe où l'objet est placé dans la scène.
    /// </summary>
    public class PlaceInFrontOfPlayer : MonoBehaviour
    {
        [Tooltip("Distance devant le joueur (mètres).")]
        [SerializeField] private float distance = 0.8f;
        [Tooltip("Hauteur au-dessus du sol (évite que l'objet traverse le sol).")]
        [SerializeField] private float aboveFloor = 0.05f;
        [Tooltip("Rotation au sol (couché sur le côté).")]
        [SerializeField] private Vector3 floorRotation = new Vector3(0f, 0f, 90f);
        [Tooltip("If > 0, the object floats at this height above the floor (easy to grab by hand) until it is picked up.")]
        [SerializeField] private float floatHeight = 1.0f;

        private IEnumerator Start()
        {
            // attendre que le joueur actif soit choisi (le joueur PC désactive le XR Origin dans son Start)
            yield return null;
            yield return null;

            // IF the player already took it THEN leave it alone
            var g = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (g != null && (!g.enabled || g.isSelected)) yield break;
            // IF the flashlight is already in the player's hand (came from another floor) THEN leave it there
            var lamp = GetComponent<Flashlight>();
            if (lamp != null && lamp.PickedUp) yield break;

            var cam = Camera.main;
            if (cam == null) yield break;

            Vector3 flat = cam.transform.forward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
            flat.Normalize();

            Vector3 spot = cam.transform.position + flat * distance;
            // trouver le sol sous ce point (en ignorant cet objet et les zones invisibles)
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (Physics.Raycast(spot, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                spot = hit.point + Vector3.up * (floatHeight > 0f ? floatHeight : aboveFloor);
            else
                spot.y -= 1.5f;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = true;

            var rb = GetComponent<Rigidbody>();
            // IF floating THEN lie flat pointing forward, ELSE on its side on the floor
            Quaternion rot = floatHeight > 0f ? Quaternion.LookRotation(flat) : Quaternion.LookRotation(flat) * Quaternion.Euler(floorRotation);
            if (floatHeight > 0f && rb != null)
            {
                rb.isKinematic = true; // stays in the air until grabbed
                var grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                if (grab != null)
                    grab.selectExited.AddListener(_ => { if (!grab.isSelected) rb.isKinematic = false; });
            }
            if (rb != null && !rb.isKinematic)
            {
                rb.position = spot;
                rb.rotation = rot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(spot, rot);
        }
    }
}
