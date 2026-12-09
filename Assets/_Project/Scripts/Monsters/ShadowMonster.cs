using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Shadow: "do not take the light off it".
    /// IF the flashlight beam is on it THEN it freezes at once, stuck in the middle of its step (animation frozen),
    /// with a reaction cry when the light hits it;
    /// ELSE (no light on it) it walks toward the player, in total silence (no steps, no growls).
    /// Catch: face screamer with a huge scream.
    /// </summary>
    public class ShadowMonster : MonsterBase
    {
        [Header("Ombre : la lumière la fige")]
        [Tooltip("Le faisceau doit la viser à cette fraction de son angle (1 = bord du faisceau).")]
        [SerializeField, Range(0.3f, 1f)] private float beamTolerance = 0.9f;
        [Tooltip("Délai minimum entre deux cris de réaction à la lumière (secondes).")]
        [SerializeField] private float reactionCooldown = 2.5f;
        [Tooltip("Points du corps testés (hauteurs en m) : il suffit qu'un seul soit éclairé.")]
        [SerializeField] private float[] litHeights = { 0.4f, 1.2f, 1.9f };

        private bool frozen;
        private float nextReaction;

        public override bool IsFrozen => frozen;

        public override string Hint => "The shadow only moves in the dark: keep your flashlight pointed at it.";

        public override void ApplyDefaults()
        {
            walkSpeed = 4f;
            chaseSpeed = 5.5f;   // runs at you as soon as the light is off it (player: walk 3, run 6 m/s)
            viewDistance = 100f;
            viewAngle = 360f;
            eyeHeight = 2f;
            cellsDrained = 2;
            faceDistance = 0.35f; // face very close to the screen
            screamerDuration = 2.4f;
        }

        protected override void Think()
        {
            bool lit = IsLit();
            if (lit)
            {
                if (!frozen && Time.time >= nextReaction)
                {
                    sounds.PlaySpotted(); // reaction to the light
                    nextReaction = Time.time + reactionCooldown;
                }
                frozen = true;
                state = "FIGÉE (éclairée)";
                Stop();
                agent.velocity = Vector3.zero; // stops dead, no sliding
                return;
            }

            frozen = false;
            state = "s'approche en silence";
            MoveTo(PlayerFeet, chaseSpeed);
        }

        protected override bool CanCatch() => !frozen;

        /// <summary>True if the flashlight is on and its beam reaches the shadow (not behind a wall).</summary>
        private bool IsLit()
        {
            var lamp = PlayerTracker.Lamp;
            if (lamp == null || !lamp.IsOn) return false;
            var beam = lamp.Beam;
            if (beam == null) return false;

            float half = (beam.type == LightType.Spot ? beam.spotAngle * 0.5f : 30f) * beamTolerance;
            float range = beam.range > 0f ? beam.range : 20f;
            Vector3 origin = beam.transform.position;
            foreach (float h in litHeights)
            {
                Vector3 p = transform.position + Vector3.up * h;
                Vector3 to = p - origin;
                if (to.magnitude > range) continue;
                if (Vector3.Angle(beam.transform.forward, to) > half) continue;
                if (HasLineOfSight(origin + to.normalized * 0.25f, p)) return true;
            }
            return false;
        }
    }
}
