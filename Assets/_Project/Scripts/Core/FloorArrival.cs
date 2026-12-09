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
        [Tooltip("Checked: the player arrives with his back to the stairs, looking into the room (e.g. basement). " +
                 "Unchecked: he arrives facing the stairs he has just taken.")]
        [SerializeField] private bool backToStairs;

        /// <summary>True during the first frames of a floor reloaded after the player was caught.</summary>
        public static bool JustRestarted => s_justRestarted;

        private static Vector3 s_startPos;
        private static Vector3 s_startForward = Vector3.forward;
        private static bool s_hasStart;
        private static string s_floorSpawn = "";   // spawn used to enter this floor (to come back to it on a restart)
        private static bool s_restarting;
        private static bool s_justRestarted;   // shows "Caught!" once the reloaded floor has started
        private static float s_restartTime = -100f;

        // a new play session (domain reload off) or a new scene never keeps an old "restarting" flag
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_restarting = false; s_justRestarted = false; s_restartTime = -100f; }

        private void Awake()
        {
            // the floor is (re)loaded: a restart is over, the next catch can restart again
            if (s_restarting) { s_restarting = false; s_justRestarted = true; }
            // before the players' Start: the PC player appears where the XR Origin is
            s_floorSpawn = RunState.NextSpawn ?? "";
            // floor played directly (no stairs taken): a restart puts the player on the floor's own arrival point
            if (string.IsNullOrEmpty(s_floorSpawn))
                s_floorSpawn = FindSpawn("Spawn_FromBelow") != null ? "Spawn_FromBelow" : FindSpawn("Spawn_FromAbove") != null ? "Spawn_FromAbove" : "";
            var spawn = FindSpawn(RunState.NextSpawn);
            if (spawn == null) return;
            var origin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Include);
            if (origin != null) origin.transform.SetPositionAndRotation(spawn.position, Quaternion.LookRotation(FacingStairs(spawn)));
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
                origin.MatchOriginUpCameraForward(Vector3.up, FacingStairs(spawn));
                Vector3 cam = origin.Camera.transform.position;
                origin.MoveCameraToWorldLocation(new Vector3(spawn.position.x, cam.y, spawn.position.z));
            }

            // remember where the player started this floor (a monster that catches him sends him back here)
            if (spawn != null) { s_startPos = spawn.position; s_startForward = FacingStairs(spawn); }
            else
            {
                s_startPos = PlayerTracker.Feet;
                var head = PlayerTracker.Head;
                s_startForward = head != null ? head.forward : Vector3.forward;
            }
            s_startForward.y = 0f;
            if (s_startForward.sqrMagnitude < 0.01f) s_startForward = Vector3.forward;
            s_hasStart = true;

            if (RunState.HasLamp) GiveLampBack(origin);

            if (spawn == null && s_justRestarted) Debug.LogWarning($"[FloorArrival] spawn « {s_floorSpawn} » not found under Manoir/Spawns: the player stays where the scene puts him.");
            if (s_justRestarted)
            {
                // caught: put the player himself on the floor's arrival point, facing the stairs (twice: after the
                // other scripts of the reloaded scene have placed him)
                PlayerLock.Set(false);
                if (ScreenFader.Instance != null) ScreenFader.Instance.StartFadeIn(1.2f);
                bool ok = SendPlayerBack();
                yield return null;
                ok |= SendPlayerBack();
                Debug.Log($"[FloorArrival] restart: player back on {s_floorSpawn} at {s_startPos} ({(ok ? "OK" : "no player found")})");
                s_justRestarted = false;
                GameHUD.Flash("Caught! Back to the start", new Color(1f, 0.25f, 0.2f), 3.5f);
            }
        }

        /// <summary>
        /// The player died (caught by a monster): reloads this floor, so the monsters, doors and lights start again
        /// from the beginning. The player comes back on the spawn he entered the floor by, with his flashlight
        /// (same battery); relics already taken stay taken.
        /// </summary>
        public static void RestartFloor()
        {
            // IF a restart is already loading (less than 5 s ago) THEN do nothing, ELSE reload
            // (never stays blocked: an old flag is ignored after 5 s)
            if (s_restarting && Time.unscaledTime - s_restartTime < 5f) return;
            s_restarting = true;
            s_restartTime = Time.unscaledTime;
            try { FloorTransition.SaveLamp(); }
            catch (System.Exception e) { Debug.LogWarning("[FloorArrival] lamp not saved: " + e.Message); }
            RunState.NextSpawn = s_floorSpawn;
            PlayerLock.Set(false); // static: must not stay locked in the reloaded scene
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Debug.Log("[FloorArrival] caught: reloading " + scene + " (spawn " + s_floorSpawn + ")");
            // direct reload (the screen is already black: the monster faded it out); the new floor fades in itself
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        }

        private void OnDestroy() => s_hasStart = false;

        /// <summary>
        /// Puts the player back where he started this floor (VR: the head on the point; PC: the player root).
        /// Used when a monster catches him. Returns false if the start point is unknown.
        /// </summary>
        public static bool SendPlayerBack()
        {
            if (!s_hasStart) return false;
            var pc = FindFirstObjectByType<DesktopPlayer>();
            if (pc != null && pc.isActiveAndEnabled)
            {
                var cc = pc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                pc.transform.SetPositionAndRotation(s_startPos + Vector3.up * 0.05f, Quaternion.LookRotation(s_startForward));
                if (cc != null) cc.enabled = true;
                return true;
            }
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin == null || origin.Camera == null) return false;
            var occ = origin.GetComponent<CharacterController>();
            if (occ != null) occ.enabled = false;
            origin.MatchOriginUpCameraForward(Vector3.up, s_startForward);
            Vector3 cam = origin.Camera.transform.position;
            origin.MoveCameraToWorldLocation(new Vector3(s_startPos.x, cam.y - origin.transform.position.y + s_startPos.y, s_startPos.z));
            Vector3 p = origin.transform.position; p.y = s_startPos.y;
            origin.transform.position = p;
            if (occ != null) occ.enabled = true;
            return true;
        }

        /// <summary>
        /// The player arrives (or comes back after being caught) facing the stairs he has just taken, with the room
        /// around: the spawn points look away from the stairs, so the player looks the other way.
        /// IF backToStairs is checked THEN he looks the way the spawn point looks (back to the stairs), ELSE the other way.
        /// </summary>
        private Vector3 FacingStairs(Transform spawn)
        {
            Vector3 f = backToStairs ? spawn.forward : -spawn.forward; f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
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
