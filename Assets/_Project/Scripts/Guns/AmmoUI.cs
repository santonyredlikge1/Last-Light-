using TMPro;
using UnityEngine;

namespace LastLight
{
    /// Shows the shared bullet count (e.g. on the wrist panel).
    public class AmmoUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private string format = "Bullets: {0}";
        [SerializeField] private int startBullets = 6;
        [SerializeField] private bool resetOnStart = true;

        private void Start()
        {
            AmmoPool.Changed += Refresh;
            if (resetOnStart) AmmoPool.Reset(startBullets);
            Refresh(AmmoPool.Bullets);
        }

        private void OnDestroy() => AmmoPool.Changed -= Refresh;

        private void Refresh(int bullets)
        {
            if (label != null) label.text = string.Format(format, bullets);
        }
    }
}
