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

        [Header("Stamina (same values as the PC player)")]
        [SerializeField] private float maxStamina = 100f;
        [Tooltip("Stamina regained per second when not sprinting.")]
        [SerializeField] private float staminaIncrease = 15f;
        [Tooltip("Stamina lost per second while sprinting.")]
        [SerializeField] private float staminaDecrease = 25f;

        private float _baseSpeed;
        private bool _sprinting;
        private float _stamina;
        private bool _outOfStamina;

        public bool IsSprinting => _sprinting;
        /// <summary>Stamina between 0 (empty) and 1 (full), for the UI.</summary>
        public float Stamina01 => maxStamina > 0f ? _stamina / maxStamina : 0f;
        /// <summary>True while exhausted: no sprint until the stamina is full again.</summary>
        public bool IsOutOfStamina => _outOfStamina;

        private void Awake()
        {
            if (moveProvider == null) moveProvider = GetComponentInChildren<ContinuousMoveProvider>(true);
            _stamina = maxStamina;
        }

        private void Update()
        {
            if (moveProvider == null) return;
            // IF exhausted THEN no sprint until the stamina is full, ELSE sprint while the trigger is held
            bool held = TriggerHeld() && !_outOfStamina;
            if (held && _sprinting)
            {
                _stamina = Mathf.Max(0f, _stamina - staminaDecrease * Time.deltaTime);
                if (_stamina <= 0f) { _outOfStamina = true; held = false; }
            }
            else
            {
                _stamina = Mathf.Min(maxStamina, _stamina + staminaIncrease * Time.deltaTime);
                if (_outOfStamina && _stamina >= maxStamina) _outOfStamina = false;
            }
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
