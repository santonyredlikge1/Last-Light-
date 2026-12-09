using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// Joueur simple clavier/souris (sans casque) : déplacement ZQSD/WASD (touches physiques), souris pour regarder,
    /// Maj pour courir, Espace pour sauter, Échap pour libérer la souris (clic pour la reprendre).
    /// F : allumer / éteindre la lampe tenue.
    /// E ou clic gauche : utiliser un objet (IDesktopInteractable), ouvrir/fermer la porte visée (Door), prendre une clé (KeyItem), ou ramasser/lâcher l'objet visé (XRGrabInteractable).
    /// Pendant une cinématique (PlayerLock : démon, mort), le joueur ne bouge plus et la caméra regarde le démon.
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
        [Tooltip("Au démarrage (mode PC), le joueur se place à la position et l'orientation du XR Origin.")]
        [SerializeField] private bool spawnAtXROrigin = true;

        [SerializeField] private float walkSpeed = 3f;
        [SerializeField] private float runSpeed = 6f;
        [SerializeField] private float maxStamina = 100f;
        [Tooltip("Stamina regained per second when not running.")]
        [SerializeField] private float staminaIncrease = 15f;
        [Tooltip("Stamina change per second while running (negative).")]
        [SerializeField] private float staminaDecrease = -25f;
        [SerializeField] private float jumpHeight = 1f;
        [SerializeField] private float gravity = -15f;
        [SerializeField] private float mouseSensitivity = 0.1f;
        [SerializeField] private float interactDistance = 2.5f;
        [SerializeField] private float holdDistance = 0.7f;

        private CharacterController controller;
        private float pitch;
        private float verticalVelocity;
        private Rigidbody held;
        private Transform heldParent;
        private RigidbodyInterpolation heldInterpolation;
        private bool locked;
        private Transform lockFocus;
        private string aimHint;
        private float stamina;
        private bool isOutOfStamina;

        /// <summary>Stamina between 0 (empty) and 1 (full), for the UI.</summary>
        public float Stamina01 => maxStamina > 0f ? stamina / maxStamina : 0f;
        /// <summary>True while the player is exhausted (must wait for the stamina to refill before running again).</summary>
        public bool IsOutOfStamina => isOutOfStamina;

        private bool running;

        /// <summary>True while Shift is held AND the player is moving (used by the Gollum: running makes noise).</summary>
        public bool isRunning() => running && isActiveAndEnabled;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraTransform == null)
            {
                var cam = GetComponentInChildren<Camera>(true);
                if (cam != null) cameraTransform = cam.transform;
            }
            if (config != null) walkSpeed = config.moveSpeed;

            // initialize the stamina variables
            stamina = maxStamina;
            isOutOfStamina = false;
        }

        private void OnEnable()
        {
            PlayerLock.Changed += OnLockChanged;
            locked = PlayerLock.IsLocked;
        }
        private void OnDisable() => PlayerLock.Changed -= OnLockChanged;

        private void OnLockChanged(bool isLocked, Transform focus)
        {
            locked = isLocked;
            lockFocus = focus;
            // the held object (flashlight...) stays in the hand during cutscenes / monster attacks
        }

        private IEnumerator Start()
        {
            if (XRSettings.isDeviceActive)
            {
                // casque branché : on joue en VR
                gameObject.SetActive(false);
                yield break;
            }
            if (xrOrigin != null)
            {
                // apparaître là où est placé le XR Origin : un seul objet à déplacer dans la scène
                if (spawnAtXROrigin) MoveTo(xrOrigin.transform.position, xrOrigin.transform.eulerAngles.y);
                xrOrigin.SetActive(false);
            }
            LockCursor(true);

            // le simulateur XR est créé après le chargement de la scène : on le coupe pour qu'il ne capte pas le clavier
            yield return null;
            if (XRInteractionSimulator.instance != null) XRInteractionSimulator.instance.gameObject.SetActive(false);
        }

        private void MoveTo(Vector3 position, float yaw)
        {
            // le CharacterController écrase la position s'il reste actif pendant le déplacement
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            verticalVelocity = 0f;
        }

        // values are per second (x Time.deltaTime): same speed whatever the frame rate
        private float ProcessStamina(bool wantsToMove)
        {
            // verify if the player is tired: IF exhausted THEN walk until the stamina is full again
            if (isOutOfStamina)
            {
                stamina = Mathf.Min(stamina + staminaIncrease * Time.deltaTime, maxStamina);
                isOutOfStamina = stamina < maxStamina;
                return walkSpeed;
            }

            // verify if the player is running (Shift held while moving)
            bool isRunning = wantsToMove && Keyboard.current.leftShiftKey.isPressed;

            if (isRunning)
            {
                stamina = Mathf.Max(stamina + staminaDecrease * Time.deltaTime, 0f);
                isOutOfStamina = stamina <= 0f;
                return runSpeed;
            }

            // ELSE (walking or standing still): the stamina comes back
            stamina = Mathf.Min(stamina + staminaIncrease * Time.deltaTime, maxStamina);
            return walkSpeed;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            bool clickToLock = false;
            if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
            else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked
                     && new Rect(0, 0, Screen.width, Screen.height).Contains(mouse.position.ReadValue()))
            {
                LockCursor(true); // clic dans la vue de jeu seulement (pas sur la barre d'outils de l'éditeur)
                clickToLock = true;
            }

            // cinématique (démon, mort) : pas de déplacement, la caméra regarde le démon
            if (locked)
            {
                aimHint = null;
                LookAtFocus();
                verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + gravity * Time.deltaTime;
                controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
                return;
            }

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
            // Shift + moving = run, while there is stamina left (Sucena's stamina)
            float speed = ProcessStamina(input.sqrMagnitude > 0.01f);
            running = speed >= runSpeed; // the Gollum hears the player running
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

            aimHint = AimHint();
            bool click = mouse.leftButton.wasPressedThisFrame && !clickToLock && Cursor.lockState == CursorLockMode.Locked;
            if (kb.eKey.wasPressedThisFrame || click) Interact();

            // F : allumer / éteindre la lampe tenue (en VR : gâchette)
            if (kb.fKey.wasPressedThisFrame && held != null && held.TryGetComponent(out Flashlight lamp)) lamp.Toggle();
        }

        private void LookAtFocus()
        {
            if (lockFocus == null || !lockFocus.gameObject.activeInHierarchy || cameraTransform == null) return;
            Vector3 dir = lockFocus.position - cameraTransform.position;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 0.0001f) return;
            float k = Mathf.Clamp01(Time.deltaTime * 10f);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), k);
            float targetPitch = -Mathf.Atan2(dir.y, flat.magnitude) * Mathf.Rad2Deg;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(targetPitch, -80f, 80f), k);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        // texte sous le viseur : ce que E / clic va faire sur l'objet visé
        private string AimHint()
        {
            if (held != null) return held.GetComponent<Flashlight>() != null ? "F: light on/off   E: drop" : "E: drop";
            if (cameraTransform == null) return null;
            var hit = AimTarget();
            if (hit == null) return null;
            var usable = hit.GetComponentInParent<IDesktopInteractable>();
            if (usable != null) return usable.DesktopHint;
            var door = hit.GetComponentInParent<Door>();
            if (door != null) return door.IsLocked ? "E: locked" : door.IsOpen ? "E: close" : "E: open";
            var openable = hit.GetComponentInParent<Openable>();
            if (openable != null) return openable.IsOpen ? "E: close" : "E: open";
            if (hit.GetComponentInParent<KeyItem>() != null) return "E: take";
            var grab = hit.GetComponentInParent<XRGrabInteractable>();
            if (grab != null && grab.GetComponent<Rigidbody>() != null) return "E: take";
            return null;
        }

        [Tooltip("Aim assist: small objects to take (flashlight, relics, keys) are found up to this angle around the crosshair.")]
        [SerializeField] private float aimAssistAngle = 12f;

        // what E / click acts on: the exact object under the crosshair, else (aim assist) the nearest object to take
        // that is close to the crosshair and visible (the flashlight is small: hard to hit exactly with the ray)
        private Collider AimTarget()
        {
            Vector3 eye = cameraTransform.position, fwd = cameraTransform.forward;
            Collider direct = null;
            if (Physics.Raycast(eye, fwd, out var hit, interactDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                direct = hit.collider;
                if (IsUsable(direct)) return direct;
            }

            Collider best = null;
            float bestAngle = aimAssistAngle;
            foreach (var c in Physics.OverlapSphere(eye, interactDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!IsTakeable(c)) continue;
                Vector3 to = c.bounds.center - eye;
                float angle = Vector3.Angle(fwd, to);
                if (angle >= bestAngle) continue;
                // visible: nothing (other than the object itself) between the eyes and it
                if (Physics.Raycast(eye, to.normalized, out var block, to.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    && block.collider != c && !block.collider.transform.IsChildOf(c.attachedRigidbody != null ? c.attachedRigidbody.transform : c.transform))
                    continue;
                best = c;
                bestAngle = angle;
            }
            return best != null ? best : direct;
        }

        private static bool IsTakeable(Collider c)
        {
            if (c.GetComponentInParent<KeyItem>() != null) return true;
            var grab = c.GetComponentInParent<XRGrabInteractable>();
            return grab != null && grab.GetComponent<Rigidbody>() != null && grab.gameObject.activeInHierarchy;
        }

        private static bool IsUsable(Collider c) =>
            c.GetComponentInParent<IDesktopInteractable>() != null || c.GetComponentInParent<Door>() != null ||
            c.GetComponentInParent<Openable>() != null || c.GetComponentInParent<RadioInteractive>() != null || IsTakeable(c);

        // E : lâcher l'objet tenu, sinon porte visée, sinon ramasser l'objet visé
        private void Interact()
        {
            if (held != null) { Drop(); return; }
            if (cameraTransform == null) return;
            if (RadioInteractive.EssayerInteraction(cameraTransform)) return; // fenêtre d'aide affichée = E agit sur la radio
            var hit = AimTarget();
            if (hit == null) return;

            var usable = hit.GetComponentInParent<IDesktopInteractable>();
            if (usable != null) { usable.DesktopInteract(); return; }

            var door = hit.GetComponentInParent<Door>();
            if (door != null) { door.Toggle(transform.position); return; }
            var openable = hit.GetComponentInParent<Openable>();
            if (openable != null) { openable.Toggle(); return; }

            var key = hit.GetComponentInParent<KeyItem>();
            if (key != null) { key.PickUp(); return; }

            var radio = hit.GetComponentInParent<RadioInteractive>();
            if (radio != null) { radio.Appuyer(); return; }

            var grab = hit.GetComponentInParent<XRGrabInteractable>();
            if (grab != null && grab.TryGetComponent(out Rigidbody rb)) PickUp(rb);
        }

        /// <summary>Puts an object in the hand (e.g. the flashlight at the start of a test scene).</summary>
        public void Hold(Rigidbody rb)
        {
            if (rb == null || held == rb) return;
            if (held != null) Drop();
            PickUp(rb);
        }

        private void PickUp(Rigidbody rb)
        {
            // Lets objects react like a VR grab (flashlight starts draining, collectibles are collected...).
            rb.SendMessage("OnDesktopPickup", SendMessageOptions.DontRequireReceiver);
            if (rb == null || !rb.gameObject.activeInHierarchy) return;
            held = rb;
            heldParent = rb.transform.parent;
            rb.isKinematic = true;
            // the interpolation would put the object back at its last physics position every frame:
            // it would stay where it was picked up instead of following the camera
            heldInterpolation = rb.interpolation;
            rb.interpolation = RigidbodyInterpolation.None;
            SetCollidersEnabled(rb, false); // sinon l'objet tenu bloque le CharacterController
            rb.transform.SetParent(cameraTransform, true);
            rb.transform.localPosition = new Vector3(0.25f, -0.25f, holdDistance);
            // une lampe tenue éclaire droit devant (là où on regarde)
            var beam = rb.GetComponentInChildren<Light>(true);
            if (beam != null && rb.GetComponent<Flashlight>() != null)
            {
                Quaternion beamLocal = Quaternion.Inverse(rb.transform.rotation) * beam.transform.rotation;
                rb.transform.rotation = cameraTransform.rotation * Quaternion.Inverse(beamLocal);
            }
        }

        private void Drop()
        {
            held.transform.SetParent(heldParent, true);
            SetCollidersEnabled(held, true);
            held.isKinematic = false;
            held.interpolation = heldInterpolation;
            held.linearVelocity = cameraTransform.forward * 1.5f; // petit lancer vers l'avant
            held = null;
        }

        private static void SetCollidersEnabled(Rigidbody rb, bool on)
        {
            foreach (var c in rb.GetComponentsInChildren<Collider>()) c.enabled = on;
        }

        // petit point de visée au centre de l'écran
        private void OnGUI()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            GUI.Label(new Rect(Screen.width / 2f - 4f, Screen.height / 2f - 10f, 20f, 20f), held != null ? "o" : "+");
            if (!string.IsNullOrEmpty(aimHint))
                GUI.Label(new Rect(Screen.width / 2f - 60f, Screen.height / 2f + 12f, 420f, 24f), aimHint);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
