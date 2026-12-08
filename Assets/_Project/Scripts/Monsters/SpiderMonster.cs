using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Spider: crawls around; IF it sees the player in front of it THEN it chases him fast.
    /// The player can outrun it: IF it loses sight of him for "loseAfter" seconds (or he is too far)
    /// THEN it gives up, checks the last place it saw him, and wanders again.
    /// It only hunts again when the player is back in its field of view (in front of it).
    /// Catch: face screamer, -1 battery notch.
    /// </summary>
    public class SpiderMonster : MonsterBase
    {
        [Header("Araignée")]
        [Tooltip("Secondes sans voir le joueur avant d'abandonner la poursuite.")]
        [SerializeField] private float loseAfter = 2.5f;
        [Tooltip("Au-delà de cette distance, elle abandonne même si elle le voit encore.")]
        [SerializeField] private float loseDistance = 22f;
        [Tooltip("Vitesse de poursuite en VR (le joueur VR va moins vite qu'au PC) : un peu plus lente que lui pour qu'il puisse la semer.")]
        [SerializeField] private float vrChaseSpeed = 2.3f;

        private enum Mode { Wander, Chase, Search }
        private Mode mode = Mode.Wander;
        private Vector3 lastSeen;
        private float lastSeenTime;

        public override void ApplyDefaults()
        {
            walkSpeed = 1.6f;
            chaseSpeed = 4.8f;   // PC : course = 6 m/s, on peut la semer
            vrChaseSpeed = 2.3f; // VR : déplacement ≈ 2.5 m/s
            viewDistance = 16f;
            viewAngle = 120f;
            eyeHeight = 0.6f;
            cellsDrained = 1;
        }

        protected override void Think()
        {
            bool sees = CanSeePlayer();
            if (sees)
            {
                if (mode != Mode.Chase) sounds.PlaySpotted();
                mode = Mode.Chase;
                lastSeen = PlayerFeet;
                lastSeenTime = Time.time;
            }

            switch (mode)
            {
                case Mode.Chase:
                    state = "POURSUITE";
                    MoveTo(PlayerFeet, PlayerTracker.IsPcMode ? chaseSpeed : vrChaseSpeed);
                    bool lost = !sees && Time.time - lastSeenTime > loseAfter;
                    if (lost || DistanceToPlayer > loseDistance) mode = Mode.Search;
                    break;

                case Mode.Search:
                    state = "cherche (semée)";
                    MoveTo(lastSeen, walkSpeed * 1.5f);
                    if (Reached()) mode = Mode.Wander;
                    break;

                default:
                    state = "rôde";
                    Wander();
                    break;
            }
        }

        protected override void OnCatchEnd() => mode = Mode.Wander;
    }
}
