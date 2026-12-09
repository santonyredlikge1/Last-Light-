using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// "Radio" monster (Xenomorph model): always hunts the player, running and clawing (XenoAnimator).
    /// IF the player activates the object on the floor (LureObject) THEN it goes to the object and stays next to it
    /// while it is active; ELSE it chases the player.
    /// When the object's life is over: shrill shriek, then it hunts the player again (a bit faster for a moment).
    /// Catch: face screamer.
    /// </summary>
    public class ScaryCreatureMonster : MonsterBase
    {
        [Header("Scary Creature")]
        [Tooltip("Distance à laquelle il reste près de l'objet.")]
        [SerializeField] private float guardDistance = 1.6f;
        [Tooltip("Pause (cri) quand l'objet s'éteint, avant de repartir.")]
        [SerializeField] private float shriekPause = 2.6f;
        [Tooltip("Vitesse bonus juste après le cri (secondes).")]
        [SerializeField] private float rageDuration = 6f;
        [SerializeField] private float rageSpeed = 6.5f;

        private enum Mode { Hunt, GoToLure, Guard, Shriek }
        private Mode mode = Mode.Hunt;
        private LureObject lure;
        private float shriekUntil;
        private float rageUntil;
        private float nextChaseCry;
        [Tooltip("Délai minimum entre deux cris de poursuite (secondes).")]
        [SerializeField] private float chaseCryEvery = 9f;

        public override void ApplyDefaults()
        {
            walkSpeed = 1.6f;
            chaseSpeed = 5.2f; // runs and claws (XenoAnimator): much faster than the player walking, a bit slower than running
            viewDistance = 30f;
            viewAngle = 360f;
            eyeHeight = 1.9f;
            cellsDrained = 1;
            screamerDuration = 2.5f; // the whole screech
            faceDistance = 0.8f;     // a bit further back: its long head fits in the view
        }

        private void OnEnable()
        {
            LureObject.Started += OnLureStarted;
            LureObject.Ended += OnLureEnded;
        }

        private void OnDisable()
        {
            LureObject.Started -= OnLureStarted;
            LureObject.Ended -= OnLureEnded;
        }

        private void OnLureStarted(LureObject l)
        {
            lure = l;
            mode = Mode.GoToLure;
        }

        private void OnLureEnded(LureObject l)
        {
            if (l != lure) return;
            lure = null;
            mode = Mode.Shriek;
            shriekUntil = Time.time + shriekPause;
            sounds.PlaySpecial(); // cri strident
        }

        protected override void Think()
        {
            switch (mode)
            {
                case Mode.GoToLure:
                case Mode.Guard:
                    if (lure == null || !lure.IsActive) { mode = Mode.Hunt; break; }
                    Vector3 spot = lure.transform.position;
                    Vector3 dir = transform.position - spot;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    Vector3 target = spot + dir.normalized * guardDistance;
                    if (mode == Mode.GoToLure)
                    {
                        state = "va vers l'objet";
                        MoveTo(target, chaseSpeed);
                        if (Reached(0.3f)) mode = Mode.Guard;
                    }
                    else
                    {
                        state = $"reste près de l'objet ({lure.Remaining01 * 100f:0} %)";
                        Stop();
                        Vector3 look = spot - transform.position;
                        look.y = 0f;
                        if (look.sqrMagnitude > 0.01f)
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 180f * Time.deltaTime);
                    }
                    break;

                case Mode.Shriek:
                    state = "CRI STRIDENT";
                    Stop();
                    FacePlayer(240f);
                    if (Time.time >= shriekUntil) { mode = Mode.Hunt; rageUntil = Time.time + rageDuration; }
                    break;

                default:
                    bool rage = Time.time < rageUntil;
                    state = rage ? "POURSUITE (furieux)" : "poursuit";
                    MoveTo(PlayerFeet, rage ? rageSpeed : chaseSpeed);
                    // chase cry when it sees its prey (not more often than every few seconds)
                    if (Time.time >= nextChaseCry && CanSeePlayer())
                    {
                        sounds.PlaySpotted();
                        nextChaseCry = Time.time + chaseCryEvery;
                    }
                    break;
            }
        }

        protected override bool CanCatch() => mode == Mode.Hunt;

        /// <summary>Arched back, mouth wide open (XenoAnimator) while it shrieks.</summary>
        public override bool IsRoaring => mode == Mode.Shriek;

        protected override void OnCatchEnd()
        {
            if (mode != Mode.GoToLure && mode != Mode.Guard) mode = Mode.Hunt;
        }
    }
}
