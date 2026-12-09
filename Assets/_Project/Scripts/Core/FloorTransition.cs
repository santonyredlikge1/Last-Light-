using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// <summary>
    /// Invisible zone at the end of a staircase (in the black part): when the player walks into it,
    /// the next floor is loaded and the player appears at "targetSpawn" there.
    /// The flashlight (battery, hand) and the relics already taken are kept.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class FloorTransition : MonoBehaviour
    {
        [Tooltip("Scene to load (must be in the build list).")]
        [SerializeField] private string targetScene = "";
        [Tooltip("Spawn point in that scene (child of Manoir/Spawns), e.g. Spawn_FromBelow.")]
        [SerializeField] private string targetSpawn = "";
        [SerializeField] private SceneLoader sceneLoader;

        private bool _used;

        public void Setup(string scene, string spawn, SceneLoader loader)
        {
            targetScene = scene;
            targetSpawn = spawn;
            sceneLoader = loader;
        }

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            // IF the active player walks in THEN change floor, ELSE (objects, already loading) nothing
            if (_used || string.IsNullOrEmpty(targetScene)) return;
            var body = other as CharacterController ?? other.GetComponentInParent<CharacterController>();
            if (body == null || !body.gameObject.activeInHierarchy) return;
            _used = true;

            SaveLamp();
            RunState.NextSpawn = targetSpawn;
            if (sceneLoader == null) sceneLoader = FindFirstObjectByType<SceneLoader>();
            if (sceneLoader != null) sceneLoader.LoadScene(targetScene);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(targetScene);
        }

        /// Remembers the flashlight the player is carrying.
        public static void SaveLamp()
        {
            var lamp = FindFirstObjectByType<Flashlight>();
            RunState.HasLamp = lamp != null && lamp.PickedUp;
            if (!RunState.HasLamp) return;
            RunState.LampSeconds = lamp.SecondsLeft;
            RunState.LampOn = lamp.IsOn;
            var hand = lamp.GetComponentInParent<XRBaseInputInteractor>();
            RunState.LampHand = hand == null ? 0 : (hand.handedness == InteractorHandedness.Left ? 1 : 2);
        }
    }
}
