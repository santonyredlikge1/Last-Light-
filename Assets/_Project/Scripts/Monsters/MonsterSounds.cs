using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// The sounds of one monster: footsteps (by distance walked), random growls, reaction when it sees the player,
    /// a special sound (e.g. shriek), and the screamer (played in 2D, full volume, right in the player's ears).
    /// All 3D sounds are fully spatialised (spatialBlend = 1).
    /// </summary>
    public class MonsterSounds : MonoBehaviour
    {
        [Header("Pas")]
        [SerializeField] private AudioClip[] footsteps;
        [Tooltip("Distance parcourue entre deux sons de pas (petit = pas rapides, ex. araignée).")]
        [SerializeField] private float stepDistance = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float stepVolume = 0.6f;

        [Header("Grognements (au hasard)")]
        [SerializeField] private AudioClip[] growls;
        [SerializeField] private Vector2 growlInterval = new Vector2(4f, 9f);
        [Range(0f, 1f)] [SerializeField] private float growlVolume = 0.8f;

        [Header("Réactions")]
        [Tooltip("Quand il voit le joueur.")]
        [SerializeField] private AudioClip[] spotted;
        [Tooltip("Son spécial (cri strident, téléportation...).")]
        [SerializeField] private AudioClip[] special;
        [Tooltip("Screamer quand il attrape le joueur (2D, plein volume).")]
        [SerializeField] private AudioClip[] screamer;
        [Range(0f, 1f)] [SerializeField] private float reactionVolume = 1f;

        [Header("Réglages")]
        [SerializeField] private float pitchMin = 0.92f;
        [SerializeField] private float pitchMax = 1.08f;
        [SerializeField] private float minDistance = 1.5f;
        [SerializeField] private float maxDistance = 30f;

        /// <summary>Growls can be turned off by the monster (e.g. while it hides).</summary>
        public bool GrowlsEnabled { get; set; } = true;

        private AudioSource voice, steps, ears;
        private Vector3 lastPos;
        private float walked;
        private float nextGrowl;

        private void Awake()
        {
            voice = CreateSource("Voice", 1f);
            steps = CreateSource("Steps", 1f);
            ears = CreateSource("Screamer (2D)", 0f);
            // quieter than the raw clips: closer to the level of the rest of the house
            voice.volume = 0.5f;
            steps.volume = 0.45f;
            ears.volume = 0.7f;
            lastPos = transform.position;
            nextGrowl = Time.time + Random.Range(growlInterval.x, growlInterval.y);
        }

        private AudioSource CreateSource(string sourceName, float spatial)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1f;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
            return s;
        }

        private void Update()
        {
            Vector3 p = transform.position;
            Vector3 d = p - lastPos;
            d.y = 0f;
            lastPos = p;
            // teleport: no footstep burst
            if (d.magnitude < 2f) walked += d.magnitude;
            if (walked >= stepDistance)
            {
                walked = 0f;
                Play(steps, footsteps, stepVolume);
            }

            if (GrowlsEnabled && Time.time >= nextGrowl)
            {
                nextGrowl = Time.time + Random.Range(growlInterval.x, growlInterval.y);
                if (!voice.isPlaying) Play(voice, growls, growlVolume);
            }
        }

        public void PlaySpotted() => PlayVoice(spotted);
        public void PlaySpecial() => PlayVoice(special);

        /// <summary>Plays a clip at a given place (e.g. where the monster disappeared).</summary>
        public void PlaySpecialAt(Vector3 position)
        {
            var clip = Pick(special);
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, reactionVolume);
        }

        public void PlayScreamer()
        {
            voice.Stop();
            Play(ears, screamer, 1f, false);
        }

        public void StopScreamer() => ears.Stop();

        private void PlayVoice(AudioClip[] clips)
        {
            voice.Stop();
            Play(voice, clips, reactionVolume);
            nextGrowl = Time.time + Random.Range(growlInterval.x, growlInterval.y); // no growl on top
        }

        private void Play(AudioSource source, AudioClip[] clips, float volume, bool randomPitch = true)
        {
            var clip = Pick(clips);
            if (clip == null) return;
            source.pitch = randomPitch ? Random.Range(pitchMin, pitchMax) : 1f;
            source.PlayOneShot(clip, volume);
        }

        private static AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            return clips[Random.Range(0, clips.Length)];
        }
    }
}
