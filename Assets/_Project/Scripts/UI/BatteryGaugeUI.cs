using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>
    /// Battery gauge shown as squares (4 by default) on the flashlight itself (small world-space canvas).
    /// Lit squares = remaining battery. Green, then yellow, then red; the last square blinks.
    /// </summary>
    public class BatteryGaugeUI : MonoBehaviour
    {
        [SerializeField] private Flashlight flashlight;
        [Tooltip("Squares in order: element 0 is the last one to go out.")]
        [SerializeField] private Image[] cells;
        [SerializeField] private Color highColor = new Color(0.2f, 0.9f, 0.3f);
        [SerializeField] private Color midColor = new Color(1f, 0.8f, 0.1f);
        [SerializeField] private Color lowColor = new Color(1f, 0.15f, 0.1f);
        [SerializeField] private Color offColor = new Color(0.1f, 0.1f, 0.1f, 0.8f);
        [SerializeField] private float blinkPerSecond = 3f;

        [Header("Sound when a square goes out")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip stepDownClip;
        [Range(0f, 1f)] [SerializeField] private float stepVolume = 0.5f;

        private int _lastLit = -1;

        private void Awake()
        {
            if (flashlight == null) flashlight = GetComponentInParent<Flashlight>();
        }

        private void Update()
        {
            if (flashlight == null || cells == null || cells.Length == 0) return;

            float battery = Mathf.Clamp01(flashlight.Battery01);
            int lit = Mathf.CeilToInt(battery * cells.Length - 0.0001f);

            // One square less (but not the last one: the empty battery has its own "power down" sound).
            if (_lastLit >= 0 && lit < _lastLit && lit > 0 && source != null && stepDownClip != null)
                source.PlayOneShot(stepDownClip, stepVolume);
            _lastLit = lit;

            Color color = lit >= 3 ? highColor : lit == 2 ? midColor : lowColor;
            bool blinkOff = lit == 1 && Mathf.Repeat(Time.time * blinkPerSecond, 1f) < 0.5f;

            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == null) continue;
                bool on = i < lit && !blinkOff;
                cells[i].color = on ? color : offColor;
            }
        }
    }
}
