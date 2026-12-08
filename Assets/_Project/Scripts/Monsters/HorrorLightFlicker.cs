using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Old bulb that flickers: small random trembling, and from time to time it cuts out for a moment.
    /// "amount" 0 = steady, 1 = very unstable. Also dims the bulb's own glow.
    /// </summary>
    public class HorrorLightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float amount = 0.3f;

        private Light lamp;
        private Renderer bulb;
        private float baseIntensity;
        private Color baseEmission;
        private float offUntil, nextCut;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            lamp = GetComponentInChildren<Light>();
            bulb = GetComponent<Renderer>();
            if (lamp != null) baseIntensity = lamp.intensity;
            if (bulb != null && bulb.sharedMaterial != null && bulb.sharedMaterial.HasProperty("_EmissionColor"))
                baseEmission = bulb.sharedMaterial.GetColor("_EmissionColor");
            block = new MaterialPropertyBlock();
            nextCut = Time.time + Random.Range(1f, 6f);
        }

        private void Update()
        {
            if (lamp == null) return;
            float t = Time.time;
            if (t >= nextCut)
            {
                offUntil = t + Random.Range(0.05f, 0.25f) * (0.5f + amount);
                nextCut = t + Random.Range(0.6f, 7f) / Mathf.Max(0.1f, amount);
            }
            float k = t < offUntil ? Random.Range(0f, 0.15f)
                                   : 1f - amount * 0.35f * Mathf.PerlinNoise(t * 9f, transform.position.x);
            lamp.intensity = baseIntensity * k;
            if (bulb != null)
            {
                block.SetColor("_EmissionColor", baseEmission * k);
                bulb.SetPropertyBlock(block);
            }
        }
    }
}
