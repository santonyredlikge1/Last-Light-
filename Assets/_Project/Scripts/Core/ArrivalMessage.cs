using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Shows a message in the middle of the view when the player arrives in the scene
    /// (e.g. basement: "Find the radio to calm the Xenomorph"), with a countdown under it and a deep rumble
    /// that gets louder until the end (the monster starts moving). Put it on the GameManager.
    /// The countdown starts when the scene loads: give the monster the same "Start Rest" (MonsterBase).
    /// </summary>
    public class ArrivalMessage : MonoBehaviour
    {
        [SerializeField, TextArea] private string text = "Find the radio\nto calm the Xenomorph";
        [SerializeField] private Color color = new Color(1f, 0.85f, 0.55f);
        [Tooltip("How long the message and the countdown last (seconds, from the scene start).")]
        [SerializeField] private float seconds = 15f;
        [Tooltip("After being caught, wait for the \"Caught!\" message to end before showing this one.")]
        [SerializeField] private float delayAfterCaught = 3.5f;

        [Header("Rumble")]
        [Tooltip("Deep sound that grows during the countdown (empty = built in code).")]
        [SerializeField] private AudioClip rumble;
        [SerializeField, Range(0f, 1f)] private float startVolume = 0.05f;
        [SerializeField, Range(0f, 1f)] private float endVolume = 1f;

        private bool _afterCaught;
        private AudioSource _source;

        // FloorArrival.Awake (earlier execution order) has already said whether the floor was reloaded after a catch
        private void Awake() => _afterCaught = FloorArrival.JustRestarted;

        private IEnumerator Start()
        {
            float end = Time.time + seconds;
            StartRumble();

            // wait until the HUD is built (2 frames after the start)
            yield return null; yield return null; yield return null;
            // IF the player was just caught THEN let "Caught!" be read first, ELSE show the message right away
            float showFrom = _afterCaught ? Time.time + delayAfterCaught : Time.time;

            int shown = -1;
            while (Time.time < end)
            {
                float left = end - Time.time;
                // the rumble grows (slowly at first, then faster) until the monster moves
                if (_source != null)
                {
                    float k = 1f - left / seconds;
                    _source.volume = Mathf.Lerp(startVolume, endVolume, k * k);
                }
                int s = Mathf.CeilToInt(left);
                if (Time.time >= showFrom && s != shown)
                {
                    shown = s;
                    // a new Flash each second: the number pops, the text fades during the last second
                    GameHUD.Flash($"{text}\n<size=130%>{s}</size>", color, left);
                }
                yield return null;
            }
            StopRumble();
        }

        private void StartRumble()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.clip = rumble != null ? rumble : RumbleClip();
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f; // in the head, not from a place
            _source.volume = startVolume;
            _source.Play();
        }

        private void StopRumble()
        {
            if (_source == null) return;
            _source.Stop();
            Destroy(_source);
            _source = null;
        }

        private void OnDisable() => StopRumble();

        // deep pulsing drone, 4 s loop (frequencies are whole cycles in 4 s: no click at the loop point)
        private static AudioClip s_rumble;
        private static AudioClip RumbleClip()
        {
            if (s_rumble != null) return s_rumble;
            const int rate = 44100;
            const float length = 4f;
            int n = (int)(rate * length);
            var data = new float[n];
            var rnd = new System.Random(7);
            float low = 0f, max = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float w = 2f * Mathf.PI * t;
                float pulse = 0.75f + 0.25f * Mathf.Sin(w * 0.5f);              // slow heartbeat-like swell (2 per loop)
                float tone = Mathf.Sin(w * 55f) + 0.6f * Mathf.Sin(w * 55.5f)    // 55 Hz with a slow beat
                           + 0.45f * Mathf.Sin(w * 110f) + 0.2f * Mathf.Sin(w * 165f); // harmonics: audible on small speakers
                low += ((float)(rnd.NextDouble() * 2 - 1) - low) * 0.02f;          // dark filtered noise
                data[i] = (tone + low * 3f) * pulse;
                max = Mathf.Max(max, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < n; i++) data[i] = data[i] / max * 0.9f;
            s_rumble = AudioClip.Create("Rumble", n, 1, rate, false);
            s_rumble.SetData(data, 0);
            return s_rumble;
        }
    }
}
