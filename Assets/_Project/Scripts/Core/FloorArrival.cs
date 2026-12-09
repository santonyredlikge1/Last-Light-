using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// <summary>
    /// When a floor is loaded from another floor: puts the player on the right spawn point
    /// (Manoir/Spawns/...) and gives back the flashlight in the same hand with the same battery.
    /// Put it on the GameManager of every manor floor.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FloorArrival : MonoBehaviour
    {
        [Tooltip("Parent of the spawn points (Spawn_FromBelow, Spawn_FromAbove...).")]
        [SerializeField] private Transform spawns;

        private void Awake()
        {
            // before the players' Start: the PC player appears where the XR Origin is
            var spawn = FindSpawn(RunState.NextSpawn);
            if (spawn == null) return;
            var origin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Include);
            if (origin != null) origin.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0f, spawn.eulerAngles.y, 0f));
        }

        private IEnumerator Start()
        {
            var spawn = FindSpawn(RunState.NextSpawn);
            RunState.NextSpawn = "";
            yield return null; // the active player (VR or PC) is now chosen

            // VR: the head may not be in the middle of the play area: put the head itself on the spawn point
            var origin = FindFirstObjectByType<XROrigin>();
            if (spawn != null && origin != null && origin.Camera != null)
            {
                origin.MatchOriginUpCameraForward(Vector3.up, spawn.forward);
                Vector3 cam = origin.Camera.transform.position;
                origin.MoveCameraToWorldLocation(new Vector3(spawn.position.x, cam.y, spawn.position.z));
            }

            if (RunState.HasLamp) GiveLampBack(origin);
        }

        private Transform FindSpawn(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (spawns == null)
            {
                var manor = GameObject.Find("Manoir");
                if (manor != null) spawns = manor.transform.Find("Spawns");
            }
            return spawns != null ? spawns.Find(name) : null;
        }

        private static void GiveLampBack(XROrigin origin)
        {
            var lamp = FindFirstObjectByType<Flashlight>();
            if (lamp == null) return;
            lamp.SetBattery(RunState.LampSeconds, RunState.LampOn);

            // IF we play in VR THEN the lamp goes in the same hand, ELSE the PC player holds it
            if (origin != null)
            {
                NearFarInteractor hand = null;
                foreach (var h in origin.GetComponentsInChildren<NearFarInteractor>(true))
                {
                    bool left = h.handedness == InteractorHandedness.Left;
                    if (hand == null || (RunState.LampHand == 1 && left) || (RunState.LampHand == 2 && !left)) hand = h;
                }
                var stick = lamp.GetComponent<StickToHand>();
                if (hand != null && stick != null) { stick.AttachTo(hand); return; }
            }
            var pc = FindFirstObjectByType<DesktopPlayer>();
            var rb = lamp.GetComponent<Rigidbody>();
            if (pc != null && rb != null) pc.Hold(rb);
        }
    }
}
