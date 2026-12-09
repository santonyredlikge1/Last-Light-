using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Candle: the flame (small quad) always turns toward the player's view (around the vertical axis)
    /// and its light flickers softly, like a real flame.
    /// </summary>
    public class CandleFlicker : MonoBehaviour
    {
        [SerializeField] private Light flameLight;
        [SerializeField] private Transform flame;
        [SerializeField] private float baseIntensity = 1.6f;
        [Range(0f, 0.5f)] [SerializeField] private float flicker = 0.18f;

        private float _seed;
        private Vector3 _flameScale;

        private void Awake()
        {
            _seed = Random.value * 100f;
            if (flame != null) _flameScale = flame.localScale;
        }

        private void LateUpdate()
        {
            float t = Time.time * 9f + _seed;
            float n = Mathf.PerlinNoise(t, _seed) - 0.5f;
            if (flameLight != null) flameLight.intensity = baseIntensity * (1f + n * 2f * flicker);
            if (flame == null) return;
            flame.localScale = new Vector3(_flameScale.x, _flameScale.y * (1f + n * 0.25f), _flameScale.z);
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 d = cam.transform.position - flame.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) flame.rotation = Quaternion.LookRotation(-d);
        }

        public void Setup(Light l, Transform f, float intensity)
        {
            flameLight = l;
            flame = f;
            baseIntensity = intensity;
        }
    }
}
