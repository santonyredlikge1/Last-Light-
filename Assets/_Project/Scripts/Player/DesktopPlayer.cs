using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace LastLight
{
    /// <summary>
    /// Joueur simple clavier/souris (sans casque) : déplacement ZQSD/WASD (touches physiques), souris pour regarder,
    /// Maj pour courir, Espace pour sauter, Échap pour libérer la souris (clic pour la reprendre).
    /// Si un casque VR est actif, ce joueur se désactive et laisse la place au XR Origin ; sinon c'est l'inverse.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DesktopPlayer : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Rig VR à désactiver en mode clavier/souris (et à garder quand un casque est branché).")]
        [SerializeField] private GameObject xrOrigin;
        [Tooltip("Optionnel : si assigné, la vitesse de marche vient de GameConfig.moveSpeed.")]
        [SerializeField] private GameConfig config;

        [SerializeField] private float walkSpeed = 3f;
        [SerializeField] private float runSpeed = 6f;
        [SerializeField] private float jumpHeight = 1f;
        [SerializeField] private float gravity = -15f;
        [SerializeField] private float mouseSensitivity = 0.1f;

        private CharacterController controller;
        private float pitch;
        private float verticalVelocity;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraTransform == null)
            {
                var cam = GetComponentInChildren<Camera>(true);
                if (cam != null) cameraTransform = cam.transform;
            }
            if (config != null) walkSpeed = config.moveSpeed;
        }

        private IEnumerator Start()
        {
            if (XRSettings.isDeviceActive)
            {
                // casque branché : on joue en VR
                gameObject.SetActive(false);
                yield break;
            }
            if (xrOrigin != null) xrOrigin.SetActive(false);
            LockCursor(true);

            // le simulateur XR est créé après le chargement de la scène : on le coupe pour qu'il ne capte pas le clavier
            yield return null;
            if (XRInteractionSimulator.instance != null) XRInteractionSimulator.instance.gameObject.SetActive(false);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
            else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked
                     && new Rect(0, 0, Screen.width, Screen.height).Contains(mouse.position.ReadValue()))
                LockCursor(true); // clic dans la vue de jeu seulement (pas sur la barre d'outils de l'éditeur)

            // regard
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0f, delta.x, 0f);
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
                if (cameraTransform != null) cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            // déplacement (touches physiques : W = Z sur AZERTY, A = Q)
            Vector2 input = new Vector2(
                (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
            if (input.sqrMagnitude > 1f) input.Normalize();
            float speed = kb.leftShiftKey.isPressed ? runSpeed : walkSpeed;
            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

            // gravité + saut
            if (controller.isGrounded)
            {
                verticalVelocity = -2f;
                if (kb.spaceKey.wasPressedThisFrame) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }
            move.y = verticalVelocity;
            controller.Move(move * Time.deltaTime);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
