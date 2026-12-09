using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Goal of one floor of the manor: find all the relics of this floor.
    /// IF all the relics of the floor are found THEN the stairs going up open, ELSE they stay blocked.
    /// Also shows the help texts (what to do, how many relics are left). Put it on the GameManager of each floor.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class FloorGoal : MonoBehaviour
    {
        public static FloorGoal Instance { get; private set; }

        [SerializeField] private string floorName = "this floor";
        [Tooltip("Parent of the relics of this floor.")]
        [SerializeField] private Transform relicsRoot;
        [Tooltip("Blocks the stairs going up until the floor is cleared (empty = nothing to block).")]
        [SerializeField] private StairsLock stairsUp;
        [Tooltip("Show the goal of the floor when arriving here from another floor.")]
        [SerializeField] private bool announceOnArrival = true;

        [Header("Texts ({0} = found, {1} = total, {2} = floor name)")]
        [SerializeField] private string arrivalText = "{2}: find the {1} relics hidden here";
        [SerializeField] private string arrivalLockedText = "{2}: find the {1} relics hidden here to open the stairs up";
        [SerializeField] private string foundText = "Relic found! {0} / {1} on this floor";
        [SerializeField] private string clearedText = "All the relics of this floor are found!";
        [SerializeField] private string clearedStairsText = "All the relics of this floor are found! The stairs up are open.";
        [SerializeField] private string alreadyClearedText = "{2}: nothing left to find here.";
        [SerializeField] private string blockedText = "Something blocks the way... Find all the relics of this floor first ({0} / {1})";
        [SerializeField] private string everythingText = "You found every relic of the manor! Escape through the EXIT door on the ground floor.";

        private int _total;
        private int _left;
        private bool _arrivedFromFloor;
        private bool _cleared;

        public int Total => _total;
        public int Found => _total - _left;

        private void Awake()
        {
            Instance = this;
            _arrivedFromFloor = !string.IsNullOrEmpty(RunState.NextSpawn);
            // counted before the relics already taken remove themselves
            _total = relicsRoot != null ? relicsRoot.childCount : 0;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            _left = CountLeft();
            _cleared = _total > 0 && _left == 0;
            if (_total == 0 || _cleared) RunState.MarkFloorCleared(gameObject.scene.name);
            if (stairsUp != null) stairsUp.SetOpen(_total == 0 || _cleared);

            // wait for the help-text display (built 2 frames after the start)
            yield return null; yield return null; yield return null;
            if (!announceOnArrival || !_arrivedFromFloor || _total == 0) yield break;
            string text = _cleared ? alreadyClearedText : (stairsUp != null ? arrivalLockedText : arrivalText);
            GameHUD.SetObjective(Format(text), 8f);
        }

        private void Update()
        {
            if (_total == 0 || _cleared) return;
            int left = CountLeft();
            if (left == _left) return;
            _left = left;

            // IF this was the last relic of the floor THEN open the stairs, ELSE say how many are found
            if (_left == 0)
            {
                _cleared = true;
                RunState.MarkFloorCleared(gameObject.scene.name);
                if (stairsUp != null) stairsUp.SetOpen(true);
                string text = stairsUp != null ? clearedStairsText : clearedText;
                var score = ScoreManager.Instance;
                if (score != null && score.HasEnough) text = everythingText;
                Messages.Show(Format(text));
                GameHUD.SetObjective(Format(text), 10f);
            }
            else Messages.Show(Format(foundText));
        }

        /// <summary>Called by the stairs lock when the player walks into it.</summary>
        public void ShowBlocked()
        {
            Messages.Show(Format(blockedText));
        }

        private int CountLeft()
        {
            if (relicsRoot == null) return 0;
            int n = 0;
            foreach (Transform r in relicsRoot) if (r.gameObject.activeInHierarchy) n++;
            return n;
        }

        private string Format(string text) => string.Format(text, Found, _total, floorName);
    }
}
