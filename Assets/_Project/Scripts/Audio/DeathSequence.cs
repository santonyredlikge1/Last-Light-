using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// What happens when the flashlight dies:
    /// everything goes dark -> wait -> the demon's screamer in the player's face -> dark again
    /// -> blood / eating sounds -> Game Over (the Game Over screen fades in).
    /// Put it on the flashlight prefab (next to FlashlightGameOver) with a 2D AudioSource.
    /// </summary>
    public class DeathSequence : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [Tooltip("Scream of the demon when it jumps at the player in the dark.")]
        [SerializeField] private AudioClip screamerClip;
        [Tooltip("Blood / eating sounds played in the dark before the Game Over.")]
        [SerializeField] private AudioClip feastClip;
        [SerializeField] private float darkWait = 5f;
        [SerializeField] private float blackAfterScreamer = 0.6f;
        [SerializeField] private float feastDuration = 5f;

        public bool IsRunning { get; private set; }

        public void Play()
        {
            if (IsRunning || !isActiveAndEnabled) return;
            IsRunning = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            PlayerLock.Set(true);
            Blackout();
            yield return new WaitForSeconds(darkWait);

            // The demon comes back, right in the player's face.
            var intro = FindFirstObjectByType<DemonIntro>(FindObjectsInactive.Include);
            if (intro != null)
            {
                AudioClip scream = screamerClip != null ? screamerClip : intro.ScreamerClip;
                if (source != null && scream != null) source.PlayOneShot(scream, 1f);
                yield return intro.Jumpscare();
            }

            Blackout(); // the demon (and its red glow) is gone: total darkness again
            // The scream is long: fade it out so it doesn't play over the bites.
            if (source != null)
            {
                float v0 = source.volume;
                for (float t = 0f; t < blackAfterScreamer; t += Time.deltaTime)
                {
                    source.volume = v0 * (1f - t / blackAfterScreamer);
                    yield return null;
                }
                source.Stop();
                source.volume = v0;
            }
            else yield return new WaitForSeconds(blackAfterScreamer);

            if (source != null && feastClip != null) source.PlayOneShot(feastClip, 1f);
            yield return new WaitForSeconds(feastDuration);

            if (source != null) source.Stop(); // silence on the Game Over screen
            PlayerLock.Set(false); // static state must not survive the scene reload (Restart)
            if (GameState.Instance != null) GameState.Instance.Lose();
            IsRunning = false;
        }

        /// <summary>Turns every light off and makes the ambient light, fog and sky black.</summary>
        private static void Blackout()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.skybox = null;
            RenderSettings.fogColor = Color.black;
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
        }
    }
}
