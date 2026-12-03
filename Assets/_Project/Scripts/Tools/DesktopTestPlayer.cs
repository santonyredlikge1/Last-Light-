using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// PC test player for Sandbox scenes (NOT for the headset build).
    /// FPS controls instead of the XR simulator:
    ///   mouse = look, ZQSD/WASD or arrows = move,
    ///   left click = grab / drop / press a button, F or right click = use the held object (flashlight on/off),
    ///   Esc = free the mouse cursor, V = switch between PC mode and VR mode (XR rig + simulator).
    /// If a real headset is connected (Quest Link), it starts directly in VR mode.
    /// It fires the same XRI events (selectEntered, activated) as the headset, so our scripts react the same way.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DesktopTestPlayer : MonoBehaviour
    {
        [SerializeField] private Camera cam;
        [SerializeField] private Transform holdPoint;
        [SerializeField] private float moveSpeed = 2.5f;
        [Tooltip("Speed while holding Shift (walk slowly / sneak).")]
        [SerializeField] private float sneakSpeed = 1.0f;
        [SerializeField] private Footsteps footsteps;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private float reach = 3f;
        [Tooltip("VR objects (XR Origin, XR simulator...) hidden while the PC mode is on, shown again in VR mode.")]
        [SerializeField] private GameObject[] vrObjects;
        [Tooltip("Start in PC mode (otherwise start in VR mode). Ignored when a headset is connected.")]
        [SerializeField] private bool startInPcMode = true;
        [Tooltip("Only active in the Unity editor (never in the .apk).")]
        [SerializeField] private bool editorOnly = true;
        [Tooltip("Test key B: part of the full battery removed per press (0.25 = 4 presses to empty).")]
        [Range(0.05f, 1f)]
        [SerializeField] private float drainStep = 0.25f;

        private CharacterController _cc;
        private float _pitch;
        private float _verticalSpeed;
        private bool _uiMode;
        private bool _pcMode;

        private XRBaseInteractable _held;
        private Rigidbody _heldRb;
        private bool _heldWasKinematic;
        private RigidbodyInterpolation _heldInterpolation;
        private Collider[] _heldColliders;
        private Transform _heldParent;

        public bool IsPcMode => _pcMode;

        private void Awake()
        {
            if (editorOnly && !Application.isEditor)
            {
                gameObject.SetActive(false);
                return;
            }

            _cc = GetComponent<CharacterController>();
            if (cam == null) cam = GetComponentInChildren<Camera>(true);

            // A real headset is connected: play in VR, the PC mode stays available with V.
            bool headset = XRSettings.isDeviceActive;
            SetPcMode(startInPcMode && !headset);
        }

        private void Start()
        {
            if (GameState.Instance != null) GameState.Instance.StateChanged += OnStateChanged;
        }

        private void OnEnable() => PlayerLock.Changed += OnLockChanged;

        private void OnDisable() => PlayerLock.Changed -= OnLockChanged;

        private void OnDestroy()
        {
            if (GameState.Instance != null) GameState.Instance.StateChanged -= OnStateChanged;
        }

        // --- Intro lock: no move / look, camera centred on the demon ---
        private bool _locked;
        private Transform _lockFocus;

        private void OnLockChanged(bool locked, Transform focus)
        {
            _locked = locked;
            _lockFocus = focus;
            if (locked) Drop();
        }

        private void LateUpdate()
        {
            if (!_pcMode || !_locked || _lockFocus == null || !_lockFocus.gameObject.activeInHierarchy) return;
            Vector3 dir = _lockFocus.position - cam.transform.position;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 0.0001f) return;
            float k = Mathf.Clamp01(Time.deltaTime * 10f);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), k);
            float targetPitch = -Mathf.Atan2(dir.y, flat.magnitude) * Mathf.Rad2Deg;
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(targetPitch, -80f, 80f), k);
            cam.transform.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        /// <summary>Switches between PC mode (FPS controls) and VR mode (XR rig + simulator or headset).</summary>
        public void SetPcMode(bool pc)
        {
            if (!pc) Drop();
            _pcMode = pc;
            foreach (var go in vrObjects)
                if (go != null) go.SetActive(!pc);
            if (cam != null) cam.gameObject.SetActive(pc);
            _cc.enabled = pc;
            SetCursorLocked(pc && !_uiMode);
        }

        private void OnStateChanged(GameState.State previous, GameState.State next)
        {
            bool menu = next == GameState.State.GameOver || next == GameState.State.Win || next == GameState.State.Paused;
            if (!menu || !_pcMode) return;

            // Free the mouse so the player can click the Game Over / Win buttons.
            Drop();
            _uiMode = true;
            SetCursorLocked(false);
            // The XR event system ignores the mouse while XR simulation is around: use a plain mouse one instead.
            foreach (var other in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (other.GetComponent<InputSystemUIInputModule>() == null) other.gameObject.SetActive(false);
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem (PC test)");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.renderMode != RenderMode.WorldSpace) continue;
                canvas.worldCamera = cam;
                if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            if (keyboard.vKey.wasPressedThisFrame && !_uiMode) SetPcMode(!_pcMode);
            if (keyboard.bKey.wasPressedThisFrame) DrainBattery(drainStep);
            if (!_pcMode) return;

            if (keyboard.escapeKey.wasPressedThisFrame) SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
            if (_held == null && _heldRb != null) _heldRb = null; // held object was destroyed (e.g. collected relic)

            if (!_uiMode && !_locked)
            {
                if (Cursor.lockState == CursorLockMode.Locked) Look(mouse.delta.ReadValue());
                if (_cc.enabled) Move(keyboard);

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (Cursor.lockState != CursorLockMode.Locked) SetCursorLocked(true);
                    else if (_held != null) Drop();
                    else Interact();
                }
                if ((keyboard.fKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && _held != null)
                    _held.activated.Invoke(new ActivateEventArgs());
            }
        }

        private void Look(Vector2 delta)
        {
            transform.Rotate(0f, delta.x * lookSensitivity, 0f);
            _pitch = Mathf.Clamp(_pitch - delta.y * lookSensitivity, -80f, 80f);
            cam.transform.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        private void Move(Keyboard k)
        {
            // Key.W / Key.A... are physical positions: Z/Q on an AZERTY keyboard, W/A on QWERTY.
            float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            float z = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
            bool sneaking = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            if (footsteps != null) footsteps.Sneaking = sneaking;
            Vector3 move = (transform.right * x + transform.forward * z).normalized * (sneaking ? sneakSpeed : moveSpeed);

            _verticalSpeed = _cc.isGrounded ? -1f : _verticalSpeed - 9.81f * Time.deltaTime;
            move.y = _verticalSpeed;
            _cc.Move(move * Time.deltaTime);
        }

        private void Interact()
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            var hits = Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            XRBaseInteractable interactable = null;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue; // ignore our own body
                interactable = hit.collider.GetComponentInParent<XRBaseInteractable>();
                if (interactable != null || !hit.collider.isTrigger) break; // first solid thing blocks the ray
            }
            if (interactable == null) return;

            if (interactable is XRGrabInteractable)
                Grab(interactable);
            else
            {
                // Simple interactable (poke button, switch...): press = select + release.
                interactable.selectEntered.Invoke(new SelectEnterEventArgs());
                interactable.selectExited.Invoke(new SelectExitEventArgs());
            }
        }

        private void Grab(XRBaseInteractable interactable)
        {
            _held = interactable;
            _heldParent = interactable.transform.parent;

            // While held, the object is glued to the hand: no physics, no collisions with the player.
            _heldRb = interactable.GetComponent<Rigidbody>();
            if (_heldRb != null)
            {
                _heldWasKinematic = _heldRb.isKinematic;
                _heldInterpolation = _heldRb.interpolation;
                _heldRb.isKinematic = true;
                _heldRb.interpolation = RigidbodyInterpolation.None;
            }
            _heldColliders = interactable.GetComponentsInChildren<Collider>();
            foreach (var c in _heldColliders) c.enabled = false;

            interactable.transform.SetParent(holdPoint != null ? holdPoint : cam.transform, false);
            interactable.transform.localPosition = Vector3.zero;
            interactable.transform.localRotation = Quaternion.identity;
            interactable.selectEntered.Invoke(new SelectEnterEventArgs());
        }

        private void Drop()
        {
            if (_held == null) return;
            var held = _held;
            _held = null;

            // Put it down just in front of the player, then give it its physics back.
            held.transform.SetParent(_heldParent, true);
            if (cam != null) held.transform.position = cam.transform.position + cam.transform.forward * 0.6f;
            if (_heldColliders != null)
                foreach (var c in _heldColliders) if (c != null) c.enabled = true;
            _heldColliders = null;
            if (_heldRb != null)
            {
                _heldRb.isKinematic = _heldWasKinematic;
                _heldRb.interpolation = _heldInterpolation;
                _heldRb.linearVelocity = Vector3.zero;
                _heldRb.angularVelocity = Vector3.zero;
            }
            _heldRb = null;
            held.selectExited.Invoke(new SelectExitEventArgs());
        }

        /// <summary>Test only: removes part of the flashlight battery (empty battery -> Game Over).</summary>
        private void DrainBattery(float part)
        {
            var flashlight = FindFirstObjectByType<Flashlight>();
            if (flashlight == null) return;
            // Flashlight.cs (gameplay) has no public max value: read it for this editor-only test tool.
            var field = typeof(Flashlight).GetField("batterySeconds",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            float max = field != null ? (float)field.GetValue(flashlight) : 120f;
            float remaining = Mathf.Max(0f, flashlight.Battery01 * max - part * max);
            flashlight.Recharge(remaining - flashlight.Battery01 * max); // negative = drain
            if (remaining <= 0f) flashlight.Recharge(-max); // make sure it reaches 0
            Debug.Log($"[PC test] Battery: {Mathf.Max(0f, flashlight.Battery01) * 100f:0}%");
        }

        private void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnGUI()
        {
            if (_uiMode) return;
            if (!_pcMode)
            {
                GUI.Label(new Rect(10, 10, 400, 24), "VR mode | V = back to PC mode | B = drain battery");
                return;
            }
            var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GUI.Label(new Rect(c.x - 5, c.y - 12, 20, 24), "+");
            GUI.Label(new Rect(10, 10, 640, 24),
                "PC mode: mouse = look | ZQSD = move | Shift = walk slowly | click = grab/drop | F = use | B = drain battery | Esc = cursor | V = VR mode");
        }
    }
}
