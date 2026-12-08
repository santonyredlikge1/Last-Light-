using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Gollum-like creature: crouched, lurches on all fours, VERY fast.
    /// IF it sees the player AND his flashlight is on THEN it screams and chases him;
    /// ELSE (light off) it ignores him. It stops chasing as soon as it no longer sees him
    /// (behind a wall, or light switched off).
    /// Catch: face screamer, -2 battery notches.
    /// </summary>
    public class GollumMonster : MonsterBase
    {
        [Header("Gollum")]
        [Tooltip("Secondes sans voir le joueur avant d'arrêter (très court).")]
        [SerializeField] private float loseAfter = 0.6f;
        [Tooltip("Petit temps de réaction (cri) avant de foncer.")]
        [SerializeField] private float reactionTime = 0.45f;

        private enum Mode { Wander, React, Chase }
        private Mode mode = Mode.Wander;
        private float lastSeenTime;
        private float reactUntil;

        public override void ApplyDefaults()
        {
            walkSpeed = 1.8f;
            chaseSpeed = 8.5f;
            viewDistance = 22f;
            viewAngle = 140f;
            eyeHeight = 0.8f;
            cellsDrained = 2;
            wanderRadius = 15f;
            faceDistance = 0.6f;      // a bit further: the whole screaming face is visible
            screamerDuration = 2f;
            screamerLead = 0.5f;      // its scream starts half a second before it jumps on the player    // long enough to see the face scream
        }

        protected override void Think()
        {
            bool lamp = PlayerTracker.IsLampOn;
            bool seesPlayer = lamp && CanSeePlayer();

            switch (mode)
            {
                case Mode.Wander:
                    bool sensesPlayer = PlayerTracker.isRunning;// && DistanceToPlayer <= wanderRadius;
                    state = lamp ? "rôde (lampe allumée !)" : "rôde (ne voit pas dans le noir)";
                    Wander();
                    if (seesPlayer || sensesPlayer)
                    {
                        mode = Mode.React;
                        reactUntil = Time.time + reactionTime;
                        sounds.PlaySpotted();
                    }
                    break;

                case Mode.React:
                    state = "T'A VU";
                    Stop();
                    FacePlayer(900f);
                    if (Time.time >= reactUntil) { mode = Mode.Chase; lastSeenTime = Time.time; }
                    break;

                case Mode.Chase:
                    state = "POURSUITE";
                    MoveTo(PlayerFeet, chaseSpeed);
                    if (!seesPlayer || Time.time - lastSeenTime > loseAfter)
                        mode = Mode.Wander;
                    else
                        lastSeenTime = Time.time;
                    break;
            }
        }

        protected override void OnCatchEnd() => mode = Mode.Wander;
    }
}
