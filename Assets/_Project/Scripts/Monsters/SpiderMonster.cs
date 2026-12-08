using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Spider: crawls around; IF it sees the player in front of it THEN it chases him.
    /// The player can lose it: IF he gets "loseGap" metres ahead, OR hides behind a wall for "loseAfter" seconds,
    /// OR the spider has run "maxChaseRun" metres without catching him (out of breath) THEN it gives up,
    /// checks the last place it saw him, and wanders again. For "ignoreAfterLost" seconds it does not hunt;
    /// after that it only hunts again when the player is back in its field of view (in front of it).
    /// Catch: face screamer, -1 battery notch.
    /// </summary>
    public class SpiderMonster : MonsterBase
    {
        [Header("Araignée : la semer")]
        [Tooltip("Secondes sans voir le joueur (caché derrière un mur) avant d'abandonner.")]
        [SerializeField] private float loseAfter = 1.5f;
        [Tooltip("Si le joueur a pris cette avance (m), elle abandonne.")]
        [SerializeField] private float loseGap = 9f;
        [Tooltip("Distance max qu'elle court en poursuite avant d'abandonner, essoufflée (m).")]
        [SerializeField] private float maxChaseRun = 18f;
        [Tooltip("Après avoir perdu le joueur, elle l'ignore pendant ces secondes.")]
        [SerializeField] private float ignoreAfterLost = 5f;
        [Tooltip("Pour reprendre la chasse, le joueur doit être devant elle à moins de cette distance (m).")]
        [SerializeField] private float reacquireDistance = 9f;
        [Tooltip("Vitesse de poursuite en VR (le joueur VR va moins vite qu'au PC).")]
        [SerializeField] private float vrChaseSpeed = 2.3f;

        private enum Mode { Wander, Chase, Search }
        private Mode mode = Mode.Wander;
        private Vector3 lastSeen;
        private float lastSeenTime;
        private float chaseRun;
        private Vector3 lastPos;
        private float ignoreUntil;

        public override void ApplyDefaults()
        {
            walkSpeed = 1.6f;
            chaseSpeed = 4.2f;   // PC : marche 3 m/s (elle te rattrape), course 6 m/s (tu la sèmes)
            vrChaseSpeed = 2.3f; // VR : déplacement ≈ 2.5 m/s
            viewDistance = 14f;
            viewAngle = 120f;
            eyeHeight = 0.6f;
            cellsDrained = 1;
            faceDistance = 0.95f;
            catchDistance = 1.9f; // about 1 m in front of its head: it does not need to touch the player
            pounceTime = 0.07f;   // and it leaps on his head, almost instantly // big body: further away, so the whole face is in view
        }

        protected override void Think()
        {
            Vector3 step = transform.position - lastPos;
            step.y = 0f;
            lastPos = transform.position;

            bool sees = CanSeePlayer();
            if (mode != Mode.Chase && sees && Time.time >= ignoreUntil && DistanceToPlayer <= reacquireDistance)
            {
                sounds.PlaySpotted();
                mode = Mode.Chase;
                chaseRun = 0f;
            }
            if (sees)
            {
                lastSeen = PlayerFeet;
                if (mode == Mode.Chase) lastSeenTime = Time.time;
            }

            switch (mode)
            {
                case Mode.Chase:
                    if (step.magnitude < 2f) chaseRun += step.magnitude;
                    state = $"POURSUITE ({chaseRun:0}/{maxChaseRun:0} m)";
                    MoveTo(PlayerFeet, PlayerTracker.IsPcMode ? chaseSpeed : vrChaseSpeed);
                    bool hidden = !sees && Time.time - lastSeenTime > loseAfter;
                    if (hidden || DistanceToPlayer > loseGap || chaseRun > maxChaseRun) Lose();
                    break;

                case Mode.Search:
                    state = "t'a perdu, cherche";
                    MoveTo(lastSeen, walkSpeed * 1.3f);
                    if (Reached()) mode = Mode.Wander;
                    break;

                default:
                    state = Time.time < ignoreUntil ? "rôde (t'ignore encore)" : "rôde";
                    Wander();
                    break;
            }
        }

        private void Lose()
        {
            mode = Mode.Search;
            ignoreUntil = Time.time + ignoreAfterLost;
        }

        protected override void OnCatchEnd()
        {
            mode = Mode.Wander;
            ignoreUntil = Time.time + ignoreAfterLost;
        }
    }
}
