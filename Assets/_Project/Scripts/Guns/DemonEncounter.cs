using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    /// When the score reaches the required number of pistols, the demon appears in front of the player.
    /// It cannot be hurt. After a few shots (or a timeout) it says its final lines, then the ending plays.
    public class DemonEncounter : MonoBehaviour
    {
        [Header("Demon")]
        [SerializeField] private GameObject demon;
        [SerializeField] private DemonAnimator animator;
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip appearClip;
        [SerializeField] private AudioClip[] growls;
        [SerializeField] private float spawnDistance = 3.5f;
        [Tooltip("Never closer than this, even if a wall is in the way.")]
        [SerializeField] private float minSpawnDistance = 1.6f;
        [Tooltip("Start the encounter when the score is reached. Untick when a GunRack starts it instead.")]
        [SerializeField] private bool triggerOnScore = true;

        [Header("Subtitles")]
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private CanvasGroup subtitleGroup;
        [SerializeField] private float subtitleDistance = 1.2f;
        [SerializeField] private float subtitleDrop = 0.25f;

        [Header("Script")]
        [SerializeField] private string tauntLine = "You found my toys... Go on, try them on me.";
        [SerializeField] private int shotsBeforeFinal = 3;
        [SerializeField] private float maxWait = 25f;
        [SerializeField] [TextArea] private string[] finalLines =
        {
            "Bullets cannot kill what lives in the dark.",
            "You know what you have to do...",
            "Turn off the last light."
        };
        [SerializeField] private float secondsPerLine = 3.5f;
        [SerializeField] private bool lockPlayerDuringFinal = true;

        [Header("Ending")]
        [SerializeField] private EndingSequence ending;
        public UnityEvent onEnding;

        private bool _started;
        private int _shots;
        private Transform _cam;

        public bool Started => _started;

        private void Start()
        {
            if (demon != null) demon.SetActive(false);
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
            if (ScoreManager.Instance != null) ScoreManager.Instance.ScoreChanged += OnScoreChanged;
        }

        private void OnDestroy()
        {
            if (ScoreManager.Instance != null) ScoreManager.Instance.ScoreChanged -= OnScoreChanged;
        }

        private void OnScoreChanged(int score, int required)
        {
            // IF every pistol has been found THEN the demon comes, ELSE nothing happens yet.
            if (triggerOnScore && !_started && required > 0 && score >= required) Begin();
        }

        public void RegisterShot() => _shots++;

        public void Begin()
        {
            if (_started) return;
            _started = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _cam = Camera.main != null ? Camera.main.transform : null;
            yield return new WaitForSeconds(1.5f);
            PlaceDemon();
            if (demon != null) demon.SetActive(true);
            if (voice != null && appearClip != null) voice.PlayOneShot(appearClip);
            if (animator != null) yield return StartCoroutine(animator.Appear());

            yield return Say(tauntLine, secondsPerLine);

            float t = 0f;
            while (_shots < shotsBeforeFinal && t < maxWait) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(1f);

            if (lockPlayerDuringFinal) PlayerLock.Set(true, demon != null ? demon.transform : null);
            if (animator != null) yield return StartCoroutine(animator.Pose());
            foreach (var line in finalLines) yield return Say(line, secondsPerLine);
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;

            onEnding?.Invoke();
            if (ending != null) ending.Play();
        }

        private IEnumerator Say(string line, float duration)
        {
            if (string.IsNullOrEmpty(line)) yield break;
            if (subtitle != null) subtitle.text = line;
            if (subtitleGroup != null) subtitleGroup.alpha = 1f;
            if (voice != null && growls != null && growls.Length > 0) voice.PlayOneShot(growls[Random.Range(0, growls.Length)], 0.9f);
            if (animator != null) animator.Talking = true;
            yield return new WaitForSeconds(duration);
            if (animator != null) animator.Talking = false;
        }

        private void PlaceDemon()
        {
            if (demon == null || _cam == null) return;
            Vector3 eye = _cam.position;
            Vector3 look = _cam.forward; look.y = 0f;
            if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
            look.Normalize();

            // Try in front of the player first, then turn around step by step
            // until there is enough room (so the demon never ends up inside a wall).
            Vector3 bestDir = look; float bestDist = 0f;
            float[] angles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
            foreach (float a in angles)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * look;
                float free = FreeDistance(eye, dir);
                if (free >= spawnDistance) { bestDir = dir; bestDist = spawnDistance; break; }
                if (free > bestDist) { bestDir = dir; bestDist = free; }
            }
            float dist = Mathf.Clamp(bestDist, 0.8f, spawnDistance);
            if (dist < minSpawnDistance && bestDist >= minSpawnDistance) dist = minSpawnDistance;

            Vector3 pos = eye + bestDir * dist;
            if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;
            else
                pos.y = eye.y - 1.6f;
            demon.transform.position = pos;
            demon.transform.rotation = Quaternion.LookRotation(-bestDir, Vector3.up);
        }

        /// Free space in a direction, keeping ~0.6 m between the demon and a wall.
        private float FreeDistance(Vector3 eye, Vector3 dir)
        {
            float max = spawnDistance + 0.6f;
            if (Physics.SphereCast(eye, 0.4f, dir, out RaycastHit wall, max, ~0, QueryTriggerInteraction.Ignore)
                && wall.collider.GetComponentInParent<CharacterController>() == null)
                return Mathf.Max(0f, wall.distance - 0.6f);
            return spawnDistance;
        }

        private void LateUpdate()
        {
            if (subtitleGroup == null || _cam == null || subtitleGroup.alpha <= 0f) return;
            Vector3 fwd = _cam.forward;
            subtitleGroup.transform.position = _cam.position + fwd * subtitleDistance - Vector3.up * subtitleDrop;
            subtitleGroup.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }
    }
}
