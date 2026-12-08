using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Gollum-like creature: crouched, lurches on all fours, VERY fast.
    /// IF it sees the player AND his flashlight is on THEN it screams and chases him;
    /// ELSE (light off) it ignores him. It stops chasing as soon as it no longer sees him
    /// (behind a wall, or light switched off while he is more than darkSightDistance away).
    /// Catch: face screamer, -2 battery notches.
    /// </summary>
    public class GollumMonster : MonsterBase
    {
        [Header("Gollum")]
        [Tooltip("Secondes sans voir le joueur avant d'arrêter (très court).")]
        [SerializeField] private float loseAfter = 0.6f;
        [Tooltip("Petit temps de réaction (cri) avant de foncer.")]
        [SerializeField] private float reactionTime = 0.45f;
        [Tooltip("Lampe éteinte pendant la poursuite : il ne te voit plus qu'à cette distance (m). Éteindre la lampe permet donc de le semer.")]
        [SerializeField] private float darkSightDistance = 4f;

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
            darkSightDistance = 4f;
            faceDistance = 0.6f;
            screamerDuration = 2f; // long enough to see the face scream // a bit further: the whole screaming face is visible
        }

        protected override void Think()
        {
            bool sees = CanSeePlayer();
            bool lamp = PlayerTracker.IsLampOn;

            switch (mode)
            {
                case Mode.Wander:
                    state = lamp ? "rôde (lampe allumée !)" : "rôde (ne voit pas dans le noir)";
                    Wander();
                    if (sees && lamp)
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
                    bool stillSees = sees && (lamp || DistanceToPlayer <= darkSightDistance);
                    if (stillSees) lastSeenTime = Time.time;
                    MoveTo(PlayerFeet, chaseSpeed);
                    if (Time.time - lastSeenTime > loseAfter) mode = Mode.Wander;
                    break;
            }
        }

        protected override void OnCatchEnd() => mode = Mode.Wander;
    }
}
