using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastLight
{
    /// <summary>
    /// Where the player is, for the monsters. Works for the XR Origin and for the PC player (Joueur).
    /// Also: is the flashlight on, and is the player pointing at something
    /// (VR: controller aimed at it + trigger; PC: crosshair on it + right click).
    /// </summary>
    public static class PlayerTracker
    {
        private static CharacterController cachedController;
        private static Flashlight cachedLamp;
        private static Transform leftController, rightController;
        private static int controllersSearchFrame = -1000;

        /// <summary>The eyes (active camera).</summary>
        public static Transform Head => Camera.main != null ? Camera.main.transform : null;

        /// <summary>The active body (CharacterController of the XR Origin or of the PC player).</summary>
        public static CharacterController Body
        {
            get
            {
                if (IsActive(cachedController)) return cachedController;
                cachedController = null;
                foreach (var cc in Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
                    if (IsActive(cc)) { cachedController = cc; break; }
                return cachedController;
            }
        }

        // CharacterController is a Collider: it has no isActiveAndEnabled
        private static bool IsActive(CharacterController cc) => cc != null && cc.enabled && cc.gameObject.activeInHierarchy;

        /// <summary>Feet position (on the ground) of the player.</summary>
        public static Vector3 Feet
        {
            get
            {
                var head = Head;
                var body = Body;
                if (head == null) return body != null ? body.transform.position : Vector3.zero;
                float y = body != null ? body.transform.position.y : head.position.y - 1.6f;
                return new Vector3(head.position.x, y, head.position.z);
            }
        }

        public static Flashlight Lamp
        {
            get
            {
                if (cachedLamp == null) cachedLamp = Object.FindAnyObjectByType<Flashlight>();
                return cachedLamp;
            }
        }

        public static bool IsLampOn => Lamp != null && Lamp.IsOn;

        private static DesktopPlayer cachedPc;
        private static int pcSearchFrame = -1000;

        private static Sprint cachedSprint;
        private static int runSearchFrame = -1000;

        /// <summary>
        /// True while the player runs: PC = Shift + moving, VR = left trigger held (Sprint) + left stick pushed.
        /// </summary>
        public static bool isRunning {
            get {
                // IF nothing found yet THEN search again, at most once per second (FindAnyObjectByType is slow on Quest)
                if ((cachedPc == null || cachedSprint == null) && Time.frameCount - runSearchFrame > 60) {
                    runSearchFrame = Time.frameCount;
                    if (cachedPc == null) cachedPc = Object.FindAnyObjectByType<DesktopPlayer>();
                    if (cachedSprint == null) cachedSprint = Object.FindAnyObjectByType<Sprint>();
                }
                if (cachedPc != null && cachedPc.isRunning()) return true;
                return cachedSprint != null && cachedSprint.isActiveAndEnabled && cachedSprint.IsSprinting && LeftStickPushed();
            }
        }

        private static bool LeftStickPushed()
        {
            var left = UnityEngine.InputSystem.XR.XRController.leftHand;
            if (left == null) return false;
            var stick = left.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector2Control>("primary2DAxis")
                        ?? left.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector2Control>("thumbstick");
            return stick != null && stick.ReadValue().sqrMagnitude > 0.04f;
        }

        public static bool IsPcMode
        {
            get
            {
                if (cachedPc == null && Time.frameCount - pcSearchFrame > 60)
                {
                    pcSearchFrame = Time.frameCount;
                    cachedPc = Object.FindAnyObjectByType<DesktopPlayer>();
                }
                return cachedPc != null && cachedPc.isActiveAndEnabled;
            }
        }

        /// <summary>
        /// True this frame if the player points at "target" (within maxAngle degrees).
        /// PC: crosshair + right click. VR: a controller aimed at it with its trigger pressed.
        /// </summary>
        public static bool IsPointingAt(Vector3 target, float maxAngle)
        {
            if (IsPcMode)
            {
                var mouse = Mouse.current;
                var head = Head;
                return mouse != null && head != null && mouse.rightButton.wasPressedThisFrame
                       && Vector3.Angle(head.forward, target - head.position) <= maxAngle;
            }

            FindControllers();
            return Aimed(rightController, XRNode.RightHand, target, maxAngle)
                || Aimed(leftController, XRNode.LeftHand, target, maxAngle);
        }

        private static bool Aimed(Transform controller, XRNode node, Vector3 target, float maxAngle)
        {
            if (controller == null) return false;
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid || !device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool pressed) || !pressed)
                return false;
            return Vector3.Angle(controller.forward, target - controller.position) <= maxAngle;
        }

        private static void FindControllers()
        {
            if ((leftController != null && rightController != null) || Time.frameCount - controllersSearchFrame < 60) return;
            controllersSearchFrame = Time.frameCount;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name == "Left Controller") leftController = t;
                else if (t.name == "Right Controller") rightController = t;
            }
        }
    }
}
