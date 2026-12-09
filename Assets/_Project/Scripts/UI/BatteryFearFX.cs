using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastLight
{
    /// <summary>
    /// Fear effects tied to the flashlight battery:
    /// - half battery: dark vignette around the view;
    /// - last square: stronger vignette pulsing with a heartbeat (looping sound).
    /// Creates its own global post-processing Volume and turns post-processing on for the main camera.
    /// Put it on the flashlight prefab.
    /// </summary>
    public class BatteryFearFX : MonoBehaviour
    {
        [SerializeField] private Flashlight flashlight;
        [SerializeField] private AudioSource heartbeat;

        [Tooltip("Dark vignette around the view when the battery is low. Off: the view keeps the same light whatever the battery (and no post-processing cost on Quest).")]
        [SerializeField] private bool darkenView = false;

        [Header("Vignette intensity")]
        [Range(0f, 1f)] [SerializeField] private float halfBattery = 0.32f;
        [Range(0f, 1f)] [SerializeField] private float lastSquare = 0.48f;
        [Range(0f, 1f)] [SerializeField] private float pulse = 0.12f;
        [SerializeField] private float beatsPerSecond = 2f;
        [Range(0f, 1f)] [SerializeField] private float heartbeatVolume = 0.8f;

        private Vignette _vignette;
        private Camera _lastCamera;
        private float _current;

        private void Awake()
        {
            if (flashlight == null) flashlight = GetComponentInParent<Flashlight>();
            if (heartbeat != null) { heartbeat.loop = true; heartbeat.playOnAwake = false; heartbeat.volume = 0f; }

            if (!darkenView) return;
            var go = new GameObject("Fear Vignette (runtime)");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _vignette = profile.Add<Vignette>(true);
            _vignette.color.Override(Color.black);
            _vignette.smoothness.Override(0.55f);
            _vignette.intensity.Override(0f);
            volume.profile = profile;
        }

        private void Update()
        {
            if (flashlight == null) return;
            float battery = flashlight.Battery01;
            bool last = battery > 0f && battery <= 0.25f;
            UpdateHeartbeat(last);
            if (_vignette == null) return;
            EnablePostProcessingOnCamera();

            float target = battery <= 0f ? lastSquare + pulse : last ? lastSquare : battery <= 0.5f ? halfBattery : 0f;

            if (last)
            {
                // Pulse in rhythm with the heart: sharp beat then release.
                float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * Mathf.PI * 2f * beatsPerSecond)), 6f);
                target += pulse * beat;
            }
            _current = Mathf.Lerp(_current, target, Time.deltaTime * 6f);
            _vignette.intensity.Override(_current);
        }

        // heartbeat on the last quarter of battery (sound only)
        private void UpdateHeartbeat(bool last)
        {
            if (heartbeat != null)
            {
                if (last && !heartbeat.isPlaying) heartbeat.Play();
                heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, last ? heartbeatVolume : 0f, Time.deltaTime);
                if (!last && heartbeat.isPlaying && heartbeat.volume <= 0f) heartbeat.Stop();
            }
        }

        private void EnablePostProcessingOnCamera()
        {
            var cam = Camera.main;
            if (cam == null || cam == _lastCamera) return;
            _lastCamera = cam;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }
    }
}
