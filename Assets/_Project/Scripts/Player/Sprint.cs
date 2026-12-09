using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace LastLight
{
    /// <summary>
    /// Hold the LEFT trigger to sprint (VR). The move speed is multiplied while it is held.
    /// On PC the Shift key already makes the player run.
    /// </summary>
    public class Sprint : MonoBehaviour
    {
        [SerializeField] private ContinuousMoveProvider moveProvider;
        [SerializeField] private float speedMultiplier = 2f;
        [Range(0.1f, 0.9f)] [SerializeField] private float triggerThreshold = 0.5f;

        private float _baseSpeed;
        private bool _sprinting;

        public bool IsSprinting => _sprinting;

        private void Awake()
        {
            if (moveProvider == null) moveProvider = GetComponentInChildren<ContinuousMoveProvider>(true);
        }

        private void Update()
        {
            if (moveProvider == null) return;
            bool held = TriggerHeld();
            // IF the left trigger is held THEN faster, ELSE normal speed
            if (held && !_sprinting)
            {
                _baseSpeed = moveProvider.moveSpeed;
                moveProvider.moveSpeed = _baseSpeed * speedMultiplier;
                _sprinting = true;
            }
            else if (!held && _sprinting) StopSprint();
        }

        private void OnDisable()
        {
            if (_sprinting) StopSprint();
        }

        private void StopSprint()
        {
            moveProvider.moveSpeed = _baseSpeed;
            _sprinting = false;
        }

        private bool TriggerHeld()
        {
            var left = XRController.leftHand;
            if (left == null) return false;
            if (left.TryGetChildControl<AxisControl>("trigger") is AxisControl axis) return axis.ReadValue() >= triggerThreshold;
            return left.TryGetChildControl<ButtonControl>("triggerPressed") is ButtonControl b && b.isPressed;
        }
    }
}
