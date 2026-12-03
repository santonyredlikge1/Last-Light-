using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    /// <summary>
    /// Demon intro: when the player enters the trigger (manor entrance), the demon appears,
    /// speaks with 3D spatial audio + subtitles, then disappears and gives the player the flashlight.
    /// Put on an object with a Collider (Is Trigger = true). The player needs the "Player" tag.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class DemonIntro : MonoBehaviour
    {
        [Serializable]
        public class Line
        {
            [Tooltip("Voice clip for this line (optional: without a clip, the subtitle stays 'durationIfNoClip' seconds).")]
            public AudioClip clip;
            [TextArea(2, 4)] public string subtitle;
            [Min(0f)] public float durationIfNoClip = 3f;
            [Tooltip("Silence after the line.")]
            [Min(0f)] public float pauseAfter = 0.4f;
        }

        [Header("Demon")]
        [Tooltip("Demon model, hidden until the intro starts.")]
        [SerializeField] private GameObject demon;
        [Tooltip("AudioSource on the demon (forced to full 3D).")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("Optional scare sound played when the demon appears.")]
        [SerializeField] private AudioClip appearClip;
        [Tooltip("The demon turns to face the player while talking.")]
        [SerializeField] private bool facePlayer = true;
        [SerializeField] private bool hideDemonAtEnd = true;
        [Tooltip("Optional: procedural animation (fly in, talk, pose, vanish).")]
        [SerializeField] private DemonAnimator animator;
        [Tooltip("Index of the line where the demon does its threatening pose (-1 = never).")]
        [SerializeField] private int poseOnLine = 1;

        [Header("Sound effects (3D, played on the demon)")]
        [SerializeField] private AudioClip flyInWhoosh;
        [Tooltip("Played when a line has no voice clip (one picked at random per line).")]
        [SerializeField] private AudioClip[] growls;
        [SerializeField] private AudioClip threatRoar;
        [SerializeField] private AudioClip vanishWhoosh;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.9f;

        [Header("Dialogue")]
        [SerializeField] private Line[] lines =
        {
            new Line { subtitle = "So... another lost soul wanders into my house." },
            new Line { subtitle = "I will kill you. Slowly." },
            new Line { subtitle = "Unless you find the pieces of the old pistol hidden in this manor." },
            new Line { subtitle = "Take this light. When it dies... so do you." },
        };
        [Tooltip("World-space TMP text used for subtitles (e.g. on a canvas in front of the camera).")]
        [SerializeField] private TMP_Text subtitleLabel;
        [Tooltip("Optional CanvasGroup of the subtitle canvas (shown only during the intro).")]
        [SerializeField] private CanvasGroup subtitleGroup;

        [Header("After the intro")]
        [Tooltip("Objects activated when the intro ends (e.g. the flashlight).")]
        [SerializeField] private GameObject[] activateOnFinish;
        [SerializeField] private string playerTag = "Player";

        [Header("Events")]
        public UnityEvent onIntroStarted;
        public UnityEvent onIntroFinished;

        private bool _played;
        private Transform _player;

        public bool IsPlaying { get; private set; }

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void Awake()
        {
            if (demon != null) demon.SetActive(false);
            if (voiceSource != null)
            {
                voiceSource.spatialBlend = 1f;
                voiceSource.rolloffMode = AudioRolloffMode.Logarithmic;
                voiceSource.playOnAwake = false;
            }
            SetSubtitle(null);
            foreach (var go in activateOnFinish)
                if (go != null) go.SetActive(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_played || !other.CompareTag(playerTag)) return;
            _played = true;
            _player = Camera.main != null ? Camera.main.transform : other.transform;
            StartCoroutine(PlayIntro());
        }

        /// <summary>Starts the intro manually (e.g. from a UnityEvent), ignoring the trigger.</summary>
        [ContextMenu("Test: play intro (Play mode)")]
        public void Play()
        {
            if (_played) return;
            _played = true;
            _player = Camera.main != null ? Camera.main.transform : null;
            StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            IsPlaying = true;
            if (demon != null) demon.SetActive(true);
            onIntroStarted?.Invoke();

            PlaySfx(flyInWhoosh);
            if (animator != null) yield return animator.Appear();
            PlaySfx(appearClip); // roar when it lands
            if (animator == null && appearClip != null) yield return new WaitForSeconds(appearClip.length * 0.6f);

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                SetSubtitle(line.subtitle);
                float duration = line.durationIfNoClip;
                if (line.clip != null && voiceSource != null)
                {
                    voiceSource.clip = line.clip;
                    voiceSource.Play();
                    duration = line.clip.length;
                }
                else if (growls != null && growls.Length > 0)
                {
                    PlaySfx(growls[UnityEngine.Random.Range(0, growls.Length)]);
                }
                if (i == poseOnLine) PlaySfx(threatRoar);
                if (animator != null)
                {
                    animator.Talking = true;
                    if (i == poseOnLine) StartCoroutine(animator.Pose());
                }
                yield return new WaitForSeconds(duration);
                if (animator != null)
                {
                    animator.Talking = false;
                    if (i == poseOnLine) StartCoroutine(animator.EndPose());
                }
                SetSubtitle(null);
                yield return new WaitForSeconds(line.pauseAfter);
            }

            PlaySfx(vanishWhoosh);
            if (animator != null)
            {
                yield return animator.Vanish();
                yield return new WaitForSeconds(1.5f); // let the smoke fade out
            }
            if (hideDemonAtEnd && demon != null) demon.SetActive(false);
            foreach (var go in activateOnFinish)
                if (go != null) go.SetActive(true);

            IsPlaying = false;
            onIntroFinished?.Invoke();
        }

        private void LateUpdate()
        {
            if (!IsPlaying || !facePlayer || demon == null || _player == null) return;
            Vector3 dir = _player.position - demon.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                demon.transform.rotation = Quaternion.Slerp(demon.transform.rotation,
                    Quaternion.LookRotation(dir), Time.deltaTime * 4f);
        }

        private void PlaySfx(AudioClip clip)
        {
            if (clip != null && voiceSource != null) voiceSource.PlayOneShot(clip, sfxVolume);
        }

        private void SetSubtitle(string text)
        {
            bool visible = !string.IsNullOrEmpty(text);
            if (subtitleLabel != null) subtitleLabel.text = visible ? text : string.Empty;
            if (subtitleGroup != null) subtitleGroup.alpha = visible ? 1f : 0f;
        }
    }
}
