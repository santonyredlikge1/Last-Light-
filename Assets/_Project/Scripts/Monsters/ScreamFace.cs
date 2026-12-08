using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Opens the monster's mouth wide (jaw bone) and shakes its head while it attacks (screamer) or roars.
    /// Runs after the Animator, so it works on top of the model's own animation.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class ScreamFace : MonoBehaviour
    {
        [SerializeField] private Transform jaw;
        [SerializeField] private Transform head;
        [Tooltip("Ouverture de la mâchoire (degrés).")]
        [SerializeField] private float jawOpen = 30f;
        [Tooltip("Inverser si la bouche s'ouvre vers le haut.")]
        [SerializeField] private bool invert;

        private MonsterBase brain;
        private float w;

        private void Awake()
        {
            brain = GetComponent<MonsterBase>();
            if (jaw == null) jaw = RigUtil.First(transform, new[] { "jawbone", "jaw" }, "end", "nub", "ctrl", "ik");
            if (head == null) head = RigUtil.FindHead(transform);
            Debug.Log($"[ScreamFace] {name} : mâchoire={(jaw != null ? jaw.name : "?")} tête={(head != null ? head.name : "?")}");
            if (jaw == null && head == null) enabled = false;
        }

        private void LateUpdate()
        {
            bool on = brain != null && (brain.IsCatching || brain.IsRoaring);
            w = Mathf.MoveTowards(w, on ? 1f : 0f, Time.deltaTime * 6f);
            if (w <= 0.001f) return;
            float t = Time.time;
            Vector3 right = transform.right;
            if (head != null)
                head.rotation = Quaternion.Euler((Mathf.PerlinNoise(t * 8f, 0.2f) - 0.5f) * 10f * w,
                                                 (Mathf.PerlinNoise(0.6f, t * 8f) - 0.5f) * 12f * w, 0f) * head.rotation;
            if (jaw != null)
                jaw.rotation = Quaternion.AngleAxis((invert ? -1f : 1f) * (jawOpen + 5f * Mathf.Sin(t * 35f)) * w, right) * jaw.rotation;
        }
    }
}
