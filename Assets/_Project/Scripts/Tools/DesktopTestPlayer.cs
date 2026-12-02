using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// PC test player for Sandbox scenes (NOT for the headset build).
    /// FPS controls instead of the XR simulator:
    ///   mouse = look, ZQSD/WASD or arrows = move,
    ///   left click = grab / drop / press a button, F or right click = use the held object (flashlight on/off),
    ///   Esc = free the mouse cursor.
    /// It fires the same XRI events (selectEntered, activated) as the headset, so our scripts react the same way.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DesktopTestPlayer : MonoBehaviour
    {
        [SerializeField] private Camera cam;
        [SerializeField] private Transform holdPoint;
        [SerializeField] private float moveSpeed = 2.5f;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private float reach = 3f;
        [Tooltip("Objects disabled while the PC test mode runs (XR Origin, XR simulator...).")]
        [SerializeField] private GameObject[] disableWhileActive;
        [Tooltip("Only active in the Unity editor (never in the .apk).")]
        [SerializeField] private bool editorOnly = true;

        private CharacterController _cc;
        private float _pitch;
        private float _verticalSpeed;
        private bool _uiMode;

        private XRBaseInteractable _held;
        private Rigidbody _heldRb;
        private bool _heldWasKinematic;
        private Transform _heldParent;

        private void Awake()
        {
            if (editorOnly && !Application.isEditor)
            {
                gameObject.SetActive(false);
                return;
            }

            _cc = GetComponent<CharacterController>();
            if (cam == null) cam = GetComponentInChildren<Camera>();
            foreach (var go in disableWhileActive)
                if (go != null) go.SetActive(false);
            SetCursorLocked(true);
        }

        private void Start()
        {
            if (GameState.Instance != null) GameState.Instance.StateChanged += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (GameState.Instance != null) GameState.Instance.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState.State previous, GameState.State next)
        {
            bool menu = next == GameState.State.GameOver || next == GameState.State.Win || next == GameState.State.Paused;
            if (!menu) return;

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

            if (keyboard.escapeKey.wasPressedThisFrame) SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
            if (_held == null && _heldRb != null) _heldRb = null; // held object was destroyed (e.g. collected relic)

            if (!_uiMode)
            {
                if (Cursor.lockState == CursorLockMode.Locked) Look(mouse.delta.ReadValue());
                Move(keyboard);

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
            Vector3 move = (transform.right * x + transform.forward * z).normalized * moveSpeed;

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
            {
                _held = interactable;
                _heldParent = interactable.transform.parent;
                _heldRb = interactable.GetComponent<Rigidbody>();
                if (_heldRb != null)
                {
                    _heldWasKinematic = _heldRb.isKinematic;
                    _heldRb.isKinematic = true;
                }
                interactable.transform.SetParent(holdPoint != null ? holdPoint : cam.transform, false);
                interactable.transform.localPosition = Vector3.zero;
                interactable.transform.localRotation = Quaternion.identity;
                interactable.selectEntered.Invoke(new SelectEnterEventArgs());
            }
            else
            {
                // Simple interactable (poke button, switch...): press = select + release.
                interactable.selectEntered.Invoke(new SelectEnterEventArgs());
                interactable.selectExited.Invoke(new SelectExitEventArgs());
            }
        }

        private void Drop()
        {
            if (_held == null) return;
            var held = _held;
            _held = null;
            held.transform.SetParent(_heldParent, true);
            if (_heldRb != null) _heldRb.isKinematic = _heldWasKinematic;
            _heldRb = null;
            held.selectExited.Invoke(new SelectExitEventArgs());
        }

        private void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnGUI()
        {
            if (_uiMode) return;
            var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GUI.Label(new Rect(c.x - 5, c.y - 12, 20, 24), "+");
            GUI.Label(new Rect(10, 10, 520, 24),
                "PC test: mouse = look | ZQSD = move | click = grab/drop | F = use | Esc = cursor");
        }
    }
}
