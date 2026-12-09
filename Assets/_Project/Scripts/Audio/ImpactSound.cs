using UnityEngine;

namespace LastLight
{
    /// <summary>Knock sound when this object hits something hard enough (falls, is thrown, is bumped).</summary>
    public class ImpactSound : MonoBehaviour
    {
        private Rigidbody _rb;
        private float _next;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _next = Time.time + 2f; // objects settling at the start of the floor make no noise
        }

        private void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 0.8f || Time.time < _next) return;
            _next = Time.time + 0.15f;
            float mass = _rb != null ? _rb.mass : 1f;
            float pitch = Mathf.Clamp(1.3f - 0.15f * Mathf.Log(1f + mass), 0.6f, 1.4f) * Random.Range(0.92f, 1.08f);
            float vol = Mathf.Clamp01(v / 5f) * ManorAmbience.ImpactVolume;
            ManorAmbience.PlayAt(ManorAmbience.RandomImpact, c.GetContact(0).point, vol, pitch, 12f);
        }
    }
}
