using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// GRAB interaction. Flashlight the player picks up; trigger button toggles it.
    /// IF battery is empty THEN the light only flickers and a "dead" click plays,
    /// ELSE the light toggles on/off. Battery drains while the light is on.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Flashlight : MonoBehaviour
    {
        [SerializeField] private Light spotLight;
        [SerializeField] private AudioSource clickSound;
        [SerializeField] private AudioSource deadSound;
        [Tooltip("Optional: if assigned, battery values are read from it.")]
        [SerializeField] private GameConfig config;
        [Tooltip("Seconds of light available (ignored if a GameConfig is assigned).")]
        [SerializeField] private float batterySeconds = 120f;
        [Tooltip("Battery level (0-1) below which the light flickers (ignored if a GameConfig is assigned).")]
        [Range(0f, 1f)]
        [SerializeField] private float lowBatteryThreshold = 0.15f;
        [SerializeField] private bool startOn = false;
        [Tooltip("Phase de test : la batterie ne baisse jamais (ni avec le temps, ni quand un monstre attrape le joueur).")]
        [SerializeField] private bool infiniteBattery = false;

        public bool InfiniteBattery { get => infiniteBattery; set => infiniteBattery = value; }

        [Header("Before the player picks it up")]
        [Tooltip("The battery only starts draining once the player has picked the flashlight up.")]
        [SerializeField] private bool drainOnlyAfterPickup = true;
        [Tooltip("Pulsing glow around the flashlight until it is picked up, so it is easy to spot.")]
        [SerializeField] private bool highlightUntilPickedUp = true;
        [SerializeField] private Color highlightColor = new Color(1f, 0.8f, 0.45f);

        [Header("Debug / demo: drain the battery by hand")]
        [Tooltip("Y on the LEFT controller (VR) or B on the keyboard drains part of the battery (only once picked up).")]
        [SerializeField] private bool debugDrainButton = true;
        [Range(0.05f, 1f)] [SerializeField] private float drainStep = 0.25f;

        private XRGrabInteractable _grab;
        private float _battery;
        private float _baseIntensity = 1f;
        private bool _pickedUp;
        private Light _highlight;
        private bool _keyboardHandledElsewhere;

        public float Battery01 => _battery / batterySeconds;
        /// <summary>Seconds of light left (for the HUD timer).</summary>
        public float SecondsLeft => _battery;
        /// <summary>True once the player has taken the flashlight.</summary>
        public bool PickedUp => _pickedUp;
        /// <summary>True while the light is on.</summary>
        public bool IsOn => spotLight != null && spotLight.enabled;
        /// <summary>The light of the beam (direction, angle, range): used by monsters that react to being lit.</summary>
        public Light Beam => spotLight;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            if (config != null)
            {
                batterySeconds = config.flashlightBatterySeconds;
                lowBatteryThreshold = config.lowBatteryThreshold;
            }
            batterySeconds = Mathf.Max(1f, batterySeconds);
            _battery = batterySeconds;
            if (spotLight != null)
            {
                _baseIntensity = spotLight.intensity;
                spotLight.enabled = startOn;
            }
        }

        private void Start()
        {
            // The PC test player of the demon sandbox already drains with B: avoid draining twice.
            _keyboardHandledElsewhere = FindAnyObjectByType<DesktopTestPlayer>() != null;
            if (highlightUntilPickedUp && !_pickedUp)
            {
                var go = new GameObject("Highlight Glow");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                _highlight = go.AddComponent<Light>();
                _highlight.type = LightType.Point;
                _highlight.color = highlightColor;
                _highlight.range = 1.6f;
                _highlight.shadows = LightShadows.None;
            }
        }

        private void OnEnable()
        {
            _grab.activated.AddListener(OnActivated);
            _grab.selectEntered.AddListener(OnPickedUp);
        }

        private void OnDisable()
        {
            _grab.activated.RemoveListener(OnActivated);
            _grab.selectEntered.RemoveListener(OnPickedUp);
        }

        private void OnPickedUp(SelectEnterEventArgs args) => MarkPickedUp();

        /// <summary>Called by DesktopPlayer (PC test mode) when it picks the flashlight up.</summary>
        private void OnDesktopPickup() => MarkPickedUp();

        private void MarkPickedUp()
        {
            if (_pickedUp) return;
            _pickedUp = true;
            if (_highlight != null) Destroy(_highlight.gameObject);
        }

        private void Update()
        {
            if (_highlight != null) _highlight.intensity = 0.6f + 0.5f * Mathf.Sin(Time.time * 3f);
            if (debugDrainButton && _pickedUp && DrainPressed()) DrainBattery(drainStep);

            if (spotLight == null || !spotLight.enabled || infiniteBattery) return;

            // IF the player has not picked the flashlight up yet THEN it stays lit for free, ELSE it drains.
            if (drainOnlyAfterPickup && !_pickedUp) return;

            _battery -= Time.deltaTime;
            if (_battery <= 0f)
            {
                _battery = 0f;
                spotLight.enabled = false;
                if (deadSound != null) deadSound.Play();
            }
            else if (Battery01 < lowBatteryThreshold)
            {
                // Low battery: random flicker for tension.
                spotLight.intensity = Random.value < 0.05f ? _baseIntensity * 0.2f : _baseIntensity;
            }
        }

        private void OnActivated(ActivateEventArgs args) => ToggleLight();

        /// <summary>Turns the light on/off (trigger). Also called by StickToHand once the lamp is attached to the hand.</summary>
        /// <summary>Turns the light on or off without the click sound (e.g. lamp already on at the start of a test).</summary>
        public void SetOn(bool on)
        {
            if (spotLight != null && (_battery > 0f || infiniteBattery)) spotLight.enabled = on;
        }

        /// <summary>Same as ToggleLight (used by the PC player of the monster tests, key F).</summary>
        public void Toggle() => ToggleLight();

        public void ToggleLight()
        {
            if (spotLight == null) return;

            if (_battery <= 0f)
            {
                if (deadSound != null) deadSound.Play();
                StartCoroutine(Flicker());
            }
            else
            {
                spotLight.enabled = !spotLight.enabled;
                if (clickSound != null) clickSound.Play();
            }
        }

        private bool DrainPressed()
        {
            // Left Y button (A/B = jump, X = lamp on/off when it is in the left hand, left trigger = sprint)
            var left = UnityEngine.InputSystem.XR.XRController.leftHand;
            if (left != null && left.TryGetChildControl<ButtonControl>("secondaryButton") is ButtonControl b && b.wasPressedThisFrame)
                return true;
            return !_keyboardHandledElsewhere && Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame;
        }

        /// <summary>Gives the flashlight a battery level and on/off state (when the player changes floor).</summary>
        public void SetBattery(float seconds, bool on)
        {
            MarkPickedUp();
            _battery = Mathf.Max(0f, seconds); // may be above full: bonus cells (painting quiz)
            if (spotLight != null) spotLight.enabled = on && _battery > 0f;
        }

        /// <summary>Removes part of the battery (0-1). Reaching 0 triggers the dead flashlight / game over.</summary>
        public void DrainBattery(float fraction)
        {
            if (infiniteBattery) return;
            _battery = Mathf.Max(0f, _battery - fraction * batterySeconds);
            if (_battery <= 0f && spotLight != null && !spotLight.enabled && deadSound != null) deadSound.Play();
        }

        /// <summary>
        /// Removes "cells" notches of battery out of "totalCells" (the gauge has 4). Used when a monster catches the player.
        /// IF the battery reaches 0 THEN the light dies (and FlashlightGameOver starts the death sequence).
        /// </summary>
        public void DrainCells(int cells, int totalCells = 4)
        {
            if (infiniteBattery) return;
            _battery = Mathf.Max(0f, _battery - batterySeconds * cells / Mathf.Max(1, totalCells));
            if (_battery <= 0f && spotLight != null && spotLight.enabled)
            {
                spotLight.enabled = false;
                if (deadSound != null) deadSound.Play();
            }
        }

        /// <summary>
        /// Adds "cells" notches of battery out of "totalCells" (painting quiz bonus). Can go above a full battery.
        /// </summary>
        public void AddCells(int cells, int totalCells = 4)
        {
            _battery += batterySeconds * cells / Mathf.Max(1, totalCells);
        }

        /// <summary>Call from a battery pickup (UnityEvent) to recharge.</summary>
        public void Recharge(float seconds) => _battery = Mathf.Min(batterySeconds, _battery + seconds);

        private System.Collections.IEnumerator Flicker()
        {
            for (int i = 0; i < 3; i++)
            {
                spotLight.enabled = true;
                yield return new WaitForSeconds(0.05f);
                spotLight.enabled = false;
                yield return new WaitForSeconds(0.1f);
            }
        }
    }
}
