using UnityEngine;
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

        private XRGrabInteractable _grab;
        private float _battery;
        private float _baseIntensity = 1f;

        public float Battery01 => _battery / batterySeconds;
        /// <summary>True while the light is on (used by monsters that react to the light).</summary>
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

        private void OnEnable() => _grab.activated.AddListener(OnActivated);
        private void OnDisable() => _grab.activated.RemoveListener(OnActivated);

        private void Update()
        {
            if (spotLight == null || !spotLight.enabled || infiniteBattery) return;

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

        private void OnActivated(ActivateEventArgs args) => Toggle();

        /// <summary>Turns the light on or off without the click sound (e.g. lamp already on at the start of a test).</summary>
        public void SetOn(bool on)
        {
            if (spotLight != null && (_battery > 0f || infiniteBattery)) spotLight.enabled = on;
        }

        /// <summary>Same as the trigger on the held flashlight (used by the PC player, key F).</summary>
        public void Toggle()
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
