using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Gollum-like creature: crouched, lurches on all fours, VERY fast.
    /// It only reacts inside a zone around it ("senseRadius", 5.3 m, in every direction, even behind it):
    /// IF the player is in the zone AND his flashlight is on (or he runs) THEN it screams and chases him;
    /// ELSE (farther than the zone, whatever the light) it ignores him and keeps prowling.
    /// It stops chasing as soon as the player leaves the zone or switches the light off.
    /// Catch: face screamer, -2 battery notches.
    /// </summary>
    public class GollumMonster : MonsterBase
    {
        [Header("Gollum")]
        [Tooltip("Secondes sans voir le joueur avant d'arrêter (très court).")]
        [SerializeField] private float loseAfter = 0.6f;
        [Tooltip("Petit temps de réaction (cri) avant de foncer.")]
        [SerializeField] private float reactionTime = 0.45f;
        [Tooltip("Zone autour de lui (m, dans toutes les directions) : il ne réagit au joueur qu'à l'intérieur.")]
        [SerializeField] private float senseRadius = 5.3f;

        private enum Mode { Wander, React, Chase }
        private Mode mode = Mode.Wander;
        private float lastSeenTime;
        private float reactUntil;

        public override string Hint => "This creature senses light and running: switch your lamp off and walk slowly near it.";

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
            screamerLead = 0.15f;     // its scream starts just before it jumps on the player (small zone)
            catchDistance = 0.8f;
        }

        protected override void Think()
        {
            bool lamp = PlayerTracker.IsLampOn;
            // real distance (height included: not through a floor), any direction, even behind it
            bool inZone = Vector3.Distance(transform.position, PlayerFeet) <= senseRadius;
            // it must be able to reach the player in a straight line: never through a wall or a door
            // only the light wakes it up (running near it does not: playtest choice)
            bool triggered = inZone && lamp
                             && PlayerTracker.Head != null && HasLineOfSight(Eyes, PlayerTracker.Head.position);

            switch (mode)
            {
                case Mode.Wander:
                    state = inZone ? (lamp ? "TE SENT (lampe allumée)" : "tout près... (lampe éteinte)") : "rôde";
                    Wander();
                    if (triggered)
                    {
                        mode = Mode.React;
                        reactUntil = Time.time + reactionTime;
                        sounds.PlaySpotted();
                    }
                    break;

                case Mode.React:
                    state = "T'A SENTI";
                    Stop();
                    FacePlayer(900f);
                    if (Time.time >= reactUntil) { mode = triggered ? Mode.Chase : Mode.Wander; lastSeenTime = Time.time; }
                    break;

                case Mode.Chase:
                    state = "POURSUITE";
                    if (triggered)
                    {
                        MoveTo(PlayerFeet, chaseSpeed);
                        lastSeenTime = Time.time;
                    }
                    else
                    {
                        // IF the player left the zone / switched the light off THEN it stops dead (no sliding)
                        state = "stopped, listening";
                        Stop();
                        agent.velocity = Vector3.zero;
                        if (Time.time - lastSeenTime > loseAfter) mode = Mode.Wander;
                    }
                    break;
            }
        }

        // the zone, drawn in the Scene view (always visible on the Gollum: orange circle on the floor)
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.9f);
            const int seg = 48;
            Vector3 c = transform.position + Vector3.up * 0.05f, prev = c + Vector3.forward * senseRadius;
            for (int i = 1; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 p = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * senseRadius;
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }

        protected override void OnCatchEnd() => mode = Mode.Wander;

        /// <summary>It only attacks while chasing (lamp on): with the light off it can pass close by without attacking.</summary>
        protected override bool CanCatch() => mode == Mode.Chase;
    }
}
