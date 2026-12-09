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

        [Header("Jumpscare appearance")]
        [Tooltip("The demon appears in the player's face (claws on the face), then backs away while talking.")]
        [SerializeField] private bool jumpscareAppearance = true;
        [Tooltip("Where the demon floats while talking: distance in front of the player's eyes (metres).")]
        [SerializeField] private float hoverDistance = 3.2f;
        [SerializeField] private AudioClip screamerClip;
        [Tooltip("Block the player's movement/turning during the intro (and centre the PC test camera on the demon).")]
        [SerializeField] private bool lockPlayer = true;

        [Header("Dark drone (very low sound during the whole intro)")]
        [SerializeField] private AudioSource droneSource;
        [Range(0f, 1f)] [SerializeField] private float droneVolume = 0.35f;
        [SerializeField] private float droneFade = 2f;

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
            new Line { subtitle = "Unless you find every relic hidden in my manor... and escape through the EXIT door." },
            new Line { subtitle = "Take this light. When it dies... so do you." },
        };
        [Tooltip("World-space TMP text used for subtitles (e.g. on a canvas in front of the camera).")]
        [SerializeField] private TMP_Text subtitleLabel;
        [Tooltip("Optional CanvasGroup of the subtitle canvas (shown only during the intro).")]
        [SerializeField] private CanvasGroup subtitleGroup;
        [Tooltip("Subtitles follow the player's gaze (slightly below the centre of the view).")]
        [SerializeField] private bool subtitlesFollowGaze = true;
        [SerializeField] private float subtitleDistance = 1.0f;
        [SerializeField] private float subtitleDrop = 0.22f;

        [Header("After the intro")]
        [Tooltip("Objects activated when the intro ends (e.g. the flashlight).")]
        [SerializeField] private GameObject[] activateOnFinish;
        [SerializeField] private string playerTag = "Player";
        [Tooltip("Scène chargée (avec fondu noir) à la fin de l'intro, ex. ManoirInterieur. Vide = rester ici.")]
        [SerializeField] private string sceneAfterIntro = "";
        [Tooltip("Optionnel : SceneLoader de la scène (vide = trouvé automatiquement).")]
        [SerializeField] private SceneLoader sceneLoader;

        [Header("Events")]
        public UnityEvent onIntroStarted;
        public UnityEvent onIntroFinished;

        private bool _played;
        private Transform _player;
        private Transform _demonHead;
        private Transform _demonChest;

        public AudioClip ScreamerClip => screamerClip;
        public AudioClip ThreatRoarClip => threatRoar;

        public bool IsPlaying { get; private set; }

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void Awake()
        {
            if (demon != null)
            {
                // Camera lock: on the head while it holds the player's face, then on the chest
                // so the whole demon is centred while it talks.
                foreach (var t in demon.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Chest") _demonChest = t;
                    if (t.name == "Head") _demonHead = t;
                }
                demon.SetActive(false);
            }
            if (droneSource != null)
            {
                droneSource.loop = true;
                droneSource.playOnAwake = false;
                droneSource.volume = 0f;
            }
            if (voiceSource != null)
            {
                voiceSource.spatialBlend = 1f;
                voiceSource.rolloffMode = AudioRolloffMode.Logarithmic;
                voiceSource.playOnAwake = false;
            }
            SetSubtitle(null);
            if (subtitlesFollowGaze) MakeSubtitlesAlwaysOnTop();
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
            Transform eyes = Camera.main != null ? Camera.main.transform : _player;
            if (lockPlayer) SetPlayerLocked(true);
            if (jumpscareAppearance && eyes != null) PlaceInFrontOf(eyes);
            if (subtitlesFollowGaze) FollowGaze(true);
            if (demon != null) demon.SetActive(true);
            onIntroStarted?.Invoke();

            if (animator != null && jumpscareAppearance && eyes != null)
            {
                // Screamer: right in the player's face, claws on the face.
                PlaySfx(screamerClip); // impact + scream, on its own (no extra roar on top)
                yield return animator.AppearInFace(eyes);
                if (lockPlayer) PlayerLock.Set(true, _demonChest != null ? _demonChest : _demonHead);
                StartDrone();
                StartCoroutine(animator.Recede()); // backs away while the first line is said
            }
            else
            {
                PlaySfx(flyInWhoosh);
                if (animator != null) yield return animator.Appear();
                PlaySfx(appearClip);
                StartDrone();
                if (animator == null && appearClip != null) yield return new WaitForSeconds(appearClip.length * 0.6f);
            }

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

            PlaySfx(vanishWhoosh); // demon roar when it vanishes
            if (droneSource != null) StartCoroutine(FadeAudio(droneSource, 0f, droneFade, true));
            if (animator != null)
            {
                yield return animator.Vanish();
                yield return new WaitForSeconds(1.5f); // let the smoke fade out
            }
            if (hideDemonAtEnd && demon != null) demon.SetActive(false);
            foreach (var go in activateOnFinish)
                if (go != null) go.SetActive(true);

            if (lockPlayer) SetPlayerLocked(false);
            IsPlaying = false;
            onIntroFinished?.Invoke();

            if (!string.IsNullOrEmpty(sceneAfterIntro))
            {
                if (sceneLoader == null) sceneLoader = FindAnyObjectByType<SceneLoader>();
                if (sceneLoader != null) sceneLoader.LoadScene(sceneAfterIntro);
                else ScreenFader.Instance.LoadScene(sceneAfterIntro, 0.6f, 3f);
            }
        }

        /// <summary>Puts the demon (and the subtitles) straight in front of where the player looks.</summary>
        private void PlaceInFrontOf(Transform eyes)
        {
            Vector3 flat = eyes.forward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) flat = transform.forward;
            flat.Normalize();

            if (demon != null)
            {
                // IF a wall / furniture is between the player and the demon THEN bring the demon closer, ELSE normal distance
                float dist = hoverDistance;
                foreach (var hit in Physics.RaycastAll(eyes.position, flat, hoverDistance + 0.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(demon.transform) || hit.collider is CharacterController) continue;
                    dist = Mathf.Min(dist, Mathf.Max(1.2f, hit.distance - 0.6f));
                }
                Vector3 spot = eyes.position + flat * dist;
                spot.y = transform.position.y;
                demon.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(-flat));
            }
            if (subtitleGroup != null)
            {
                Vector3 sub = eyes.position + flat * 1.6f + Vector3.down * 0.45f;
                subtitleGroup.transform.SetPositionAndRotation(sub, Quaternion.LookRotation(flat));
            }
        }

        /// <summary>Subtitles are drawn over the demon even when its body comes closer than the text.</summary>
        private void MakeSubtitlesAlwaysOnTop()
        {
            if (subtitleGroup == null) return;
            const int always = (int)UnityEngine.Rendering.CompareFunction.Always;
            foreach (var graphic in subtitleGroup.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                if (graphic is TMP_Text tmp)
                {
                    var m = new Material(tmp.fontSharedMaterial);
                    m.SetFloat("unity_GUIZTestMode", always);
                    tmp.fontSharedMaterial = m;
                }
                else
                {
                    var m = new Material(graphic.materialForRendering != null ? graphic.materialForRendering : Canvas.GetDefaultCanvasMaterial());
                    m.SetFloat("unity_GUIZTestMode", always);
                    graphic.material = m;
                }
            }
            var canvas = subtitleGroup.GetComponent<Canvas>();
            if (canvas != null) canvas.sortingOrder = 100;
        }

        /// <summary>Keeps the subtitles in front of the player's eyes, slightly below the centre.</summary>
        private void FollowGaze(bool instant)
        {
            if (subtitleGroup == null) return;
            Transform eyes = Camera.main != null ? Camera.main.transform : _player;
            if (eyes == null) return;
            Vector3 target = eyes.position + eyes.forward * subtitleDistance - eyes.up * subtitleDrop;
            Transform t = subtitleGroup.transform;
            float k = instant ? 1f : Mathf.Clamp01(Time.deltaTime * 6f);
            t.position = Vector3.Lerp(t.position, target, k);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(t.position - eyes.position, eyes.up), k);
        }

        private void StartDrone()
        {
            if (droneSource == null || droneSource.clip == null) return;
            droneSource.volume = 0f;
            droneSource.Play();
            StartCoroutine(FadeAudio(droneSource, droneVolume, droneFade, false));
        }

        private static IEnumerator FadeAudio(AudioSource source, float target, float duration, bool stopAtEnd)
        {
            float from = source.volume;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                source.volume = Mathf.Lerp(from, target, t / duration);
                yield return null;
            }
            source.volume = target;
            if (stopAtEnd) source.Stop();
        }

        /// <summary>
        /// Blocks the player: XR locomotion (move, turn, teleport) is disabled, and the PC test player
        /// stops moving and looks at the demon. In VR the head itself is never locked (motion sickness).
        /// </summary>
        private void SetPlayerLocked(bool locked) => PlayerLock.Set(locked, jumpscareAppearance ? _demonHead : _demonChest);

        /// <summary>
        /// Death jumpscare: the demon pops up in the player's face again, then vanishes instantly.
        /// The scream is played by the caller (on a 2D source that keeps playing after the demon is hidden).
        /// </summary>
        public IEnumerator Jumpscare()
        {
            Transform eyes = Camera.main != null ? Camera.main.transform : _player;
            if (eyes == null || animator == null || demon == null) yield break;
            PlaceInFrontOf(eyes);
            demon.SetActive(true);
            PlayerLock.Set(true, _demonHead);
            yield return animator.AppearInFace(eyes);
            demon.SetActive(false);
        }

        private void LateUpdate()
        {
            if (IsPlaying && subtitlesFollowGaze) FollowGaze(false);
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
