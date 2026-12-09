using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace LastLight
{
    /// <summary>
    /// Common base of the monsters: moving on the NavMesh, seeing the player, catching him.
    /// Catch = screamer: the monster's face jumps right in front of the player's eyes (player blocked),
    /// scream, short blackout, "cellsDrained" notches of flashlight battery lost, then the monster goes back
    /// to its spawn point and waits a few seconds before hunting again.
    /// Each monster (Spider, Gollum...) only decides WHERE to go in Think().
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(MonsterSounds))]
    public abstract class MonsterBase : MonoBehaviour
    {
        [Header("Déplacement")]
        [SerializeField] protected float walkSpeed = 1.5f;
        [SerializeField] protected float chaseSpeed = 4f;
        [SerializeField] protected float wanderRadius = 12f;

        [Header("Vision")]
        [SerializeField] protected float viewDistance = 15f;
        [Tooltip("Angle du champ de vision (devant lui).")]
        [SerializeField] protected float viewAngle = 110f;
        [Tooltip("Hauteur de ses yeux.")]
        [SerializeField] protected float eyeHeight = 1.2f;

        [Header("Attraper le joueur")]
        [SerializeField] protected float catchDistance = 1.1f;
        [Tooltip("Crans de pile perdus (sur 4) quand il attrape le joueur (seulement si drainBattery).")]
        [SerializeField] protected int cellsDrained = 1;
        [Tooltip("Off (playtest choice): the catch costs NO battery, the player is sent back to where he started the floor.")]
        [SerializeField] protected bool drainBattery = false;
        [Tooltip("Durée du screamer (visage devant les yeux).")]
        [SerializeField] protected float screamerDuration = 1.4f;
        [Tooltip("Le cri du screamer part ce nombre de secondes AVANT l'attaque (quand le monstre va t'atteindre).")]
        [SerializeField] protected float screamerLead = 0f;
        [Tooltip("Saut sur le joueur avant le screamer (secondes, 0 = pas de saut).")]
        [SerializeField] protected float pounceTime = 0f;
        [Tooltip("Distance du visage devant les yeux pendant le screamer.")]
        [SerializeField] protected float faceDistance = 0.45f;
        [Tooltip("Pause après une attaque avant de chasser à nouveau.")]
        [SerializeField] protected float afterCatchRest = 6f;
        [Tooltip("Point du visage (optionnel) : sert à centrer le screamer et la caméra PC.")]
        [SerializeField] protected Transform face;
        [Tooltip("Lumière qui éclaire le visage du monstre pendant le screamer (pour bien le voir).")]
        [SerializeField] protected float screamerLightIntensity = 3.5f;
        [SerializeField] protected Color screamerLightColor = new Color(1f, 0.88f, 0.78f);

        [Header("Arrival on the floor")]
        [Tooltip("When the player arrives on the floor, the monster appears this far from him (walking distance), on the way to its own place. 0 = stays where it was placed.")]
        [SerializeField] protected float appearDistance = 7f;

        [Tooltip("Seconds the monster stays still when the scene starts (e.g. basement: 15 s while the arrival message is shown). " +
                 "Only on the first arrival: not again when the floor is reloaded after a catch. 0 = moves at once.")]
        [SerializeField] protected float startRest = 0f;

        [Header("Test")]
        [SerializeField] protected bool showDebug = true;

        /// <summary>What the player must do against this monster (shown on arrival and after an attack).</summary>
        public virtual string Hint => "";

        protected NavMeshAgent agent;
        protected MonsterSounds sounds;
        protected Vector3 spawnPos;
        protected Quaternion spawnRot;
        protected string state = "...";

        private bool catching;
        private float restUntil;
        private bool reloadedAfterCatch;
        private Vector3 wanderTarget;
        private float nextWanderPick;
        private bool hasWanderTarget;
        private Vector3 wanderCheckPos;
        private float wanderCheckTime;

        /// <summary>Point used for the screamer (a head bone of the model).</summary>
        public Transform Face { get => face; set => face = value; }

        protected bool IsBusy => catching || Time.time < restUntil;
        /// <summary>True during the attack (screamer): used by the animation scripts.</summary>
        public bool IsCatching => catching;
        /// <summary>True while the monster stands and roars (e.g. the Xenomorph when the radio stops): animation scripts.</summary>
        public virtual bool IsRoaring => false;
        /// <summary>True while the monster is frozen in place (e.g. the Shadow in the light): animations stop too.</summary>
        public virtual bool IsFrozen => false;
        private bool preScreamed;
        private float preScreamAt;
        protected Vector3 PlayerFeet => PlayerTracker.Feet;
        protected float DistanceToPlayer
        {
            get
            {
                Vector3 d = PlayerFeet - transform.position;
                d.y = 0f;
                return d.magnitude;
            }
        }

        protected virtual void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            sounds = GetComponent<MonsterSounds>();
            agent.enabled = false; // enabled in Start, once the NavMesh exists
            // FloorArrival.Awake (earlier execution order) has already said whether the floor was reloaded after a catch
            reloadedAfterCatch = FloorArrival.JustRestarted;
            spawnPos = transform.position;
            spawnRot = transform.rotation;
            if (face == null)
            {
                face = new GameObject("Visage").transform;
                face.SetParent(transform, false);
                face.localPosition = new Vector3(0f, eyeHeight, 0.15f);
            }
        }

        protected virtual void Start()
        {
            if (NavMesh.SamplePosition(transform.position, out var hit, 5f, NavMesh.AllAreas))
                transform.position = hit.position;
            agent.enabled = true;
            agent.angularSpeed = 540f;
            agent.acceleration = 20f;
            agent.autoBraking = true;
            agent.stoppingDistance = 0.3f;
            // IF a start rest is set AND this is the first arrival (not a reload after a catch)
            // THEN the monster waits that long before hunting, ELSE it moves at once
            if (startRest > 0f && !reloadedAfterCatch) restUntil = Time.time + startRest;
            // the monster now always starts at its own place (farthest room / far corner), also after a restart:
            // it is no longer moved next to the arriving player (appearDistance is not used any more)
            StartCoroutine(ShowHintLater());
        }

        private IEnumerator ShowHintLater()
        {
            if (string.IsNullOrEmpty(Hint)) yield break;
            yield return new WaitForSeconds(4.3f);
            Messages.Show(Hint);
        }

        /// <summary>
        /// IF the player has just arrived on the floor THEN the monster is put "appearDistance" metres away from him
        /// (along the path toward its own place), so it is met at once, every time the floor is entered.
        /// </summary>
        private IEnumerator AppearNearPlayer()
        {
            restUntil = Time.time + 4f; // stays still 4 s while the player arrives: time to look around (and switch the radio on)
            yield return new WaitForSeconds(0.3f);
            Vector3 feet = PlayerFeet;
            if (!NavMesh.SamplePosition(feet, out var from, 2f, NavMesh.AllAreas)) yield break;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from.position, spawnPos, NavMesh.AllAreas, path) || path.corners.Length < 2) yield break;
            // walk along the path for appearDistance metres
            Vector3 point = path.corners[path.corners.Length - 1];
            float left = appearDistance;
            for (int i = 1; i < path.corners.Length; i++)
            {
                float seg = Vector3.Distance(path.corners[i - 1], path.corners[i]);
                if (seg >= left) { point = Vector3.Lerp(path.corners[i - 1], path.corners[i], left / seg); break; }
                left -= seg;
            }
            agent.Warp(point);
            spawnPos = point;
            Vector3 look = feet - point; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) { transform.rotation = Quaternion.LookRotation(look); spawnRot = transform.rotation; }
            if (!string.IsNullOrEmpty(Hint)) { yield return new WaitForSeconds(4f); Messages.Show(Hint); }
        }

        protected virtual void Update()
        {
            if (catching || !agent.enabled || !agent.isOnNavMesh) return;
            // IF the player is answering a painting quiz THEN the monsters wait, ELSE they act normally
            if (PaintingQuiz.IsOpen)
            {
                Stop();
                state = "attend (quiz)";
                return;
            }
            if (Time.time < restUntil)
            {
                Stop();
                state = "repos";
                return;
            }

            Think();

            // scream a bit before the catch (it is about to reach the player)
            if (screamerLead > 0f && PlayerTracker.Head != null)
            {
                float reach = catchDistance + agent.velocity.magnitude * screamerLead;
                if (!preScreamed && CanCatch() && DistanceToPlayer <= reach)
                {
                    sounds.PlayScreamer();
                    preScreamed = true;
                    preScreamAt = Time.time;
                }
                else if (preScreamed && Time.time - preScreamAt > screamerLead + 0.6f)
                {
                    sounds.StopScreamer(); // the player escaped at the last moment
                    preScreamed = false;
                }
            }

            if (PlayerTracker.Head != null && DistanceToPlayer <= catchDistance
                && Mathf.Abs(PlayerFeet.y - transform.position.y) < 2f && CanCatch())
                StartCoroutine(Catch());
        }

        /// <summary>Default settings of this monster (called when the component is added, and by the test scene builder).</summary>
        public virtual void ApplyDefaults() { }

        private void Reset() => ApplyDefaults();

        /// <summary>Decide where to go this frame (chase, wander, hide...).</summary>
        protected abstract void Think();

        /// <summary>Some monsters only catch in certain states (e.g. not while guarding an object).</summary>
        protected virtual bool CanCatch() => true;

        // ---------- movement helpers ----------

        /// <summary>Walk / run to a point. The speed is multiplied by the test menu setting (MonsterSpeed).</summary>
        protected void MoveTo(Vector3 target, float speed) => MoveToUnscaled(target, speed * MonsterSpeed.For(this));

        /// <summary>Same as MoveTo but ignores the test menu speed setting (e.g. Xenomorph phase 2).</summary>
        protected void MoveToUnscaled(Vector3 target, float speed)
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.speed = speed;
            if ((agent.destination - target).sqrMagnitude > 0.04f) agent.SetDestination(target);
        }

        protected void Stop()
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
        }

        protected bool Reached(float tolerance = 0.6f) =>
            agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + tolerance;

        protected void Wander()
        {
            // stuck (blocked, unreachable target)? IF it has not moved for 2 s THEN pick another target
            if ((transform.position - wanderCheckPos).sqrMagnitude > 0.25f) { wanderCheckPos = transform.position; wanderCheckTime = Time.time; }
            bool stuck = Time.time - wanderCheckTime > 2f;
            if (Time.time >= nextWanderPick || Reached() || stuck || !hasWanderTarget)
            {
                nextWanderPick = Time.time + Random.Range(5f, 10f);
                wanderCheckTime = Time.time;
                // a point it can really walk to, on its own storey (not up the stairs, not behind a wall with no door)
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = spawnPos + Random.insideUnitSphere * wanderRadius;
                    if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - transform.position.y) > 0.6f) continue;
                    if ((hit.position - transform.position).sqrMagnitude < 4f) continue;
                    var path = new NavMeshPath();
                    if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    wanderTarget = hit.position;
                    hasWanderTarget = true;
                    break;
                }
            }
            MoveTo(wanderTarget, walkSpeed);
        }

        protected void FacePlayer(float degreesPerSecond = 360f)
        {
            Vector3 d = PlayerFeet - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d),
                degreesPerSecond * Time.deltaTime);
        }

        /// <summary>Instant move to a NavMesh point (teleport). Returns false if no NavMesh there.</summary>
        protected bool TeleportTo(Vector3 position, bool facePlayer = true)
        {
            if (!NavMesh.SamplePosition(position, out var hit, 2.5f, NavMesh.AllAreas)) return false;
            agent.Warp(hit.position);
            if (facePlayer)
            {
                Vector3 d = PlayerFeet - hit.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            }
            return true;
        }

        // ---------- vision ----------

        protected Vector3 Eyes => transform.position + Vector3.up * eyeHeight;

        /// <summary>Player in front of it (view angle), close enough, and not hidden behind a wall.</summary>
        protected bool CanSeePlayer() => CanSeePlayer(viewDistance, viewAngle);

        protected bool CanSeePlayer(float distance, float angle)
        {
            var head = PlayerTracker.Head;
            if (head == null) return false;
            Vector3 to = head.position - Eyes;
            if (to.magnitude > distance) return false;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > angle * 0.5f) return false;
            return HasLineOfSight(Eyes, head.position);
        }

        /// <summary>No wall between two points (the monster and the player themselves are ignored).</summary>
        protected bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            foreach (var hit in Physics.RaycastAll(from, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<CharacterController>() != null) continue; // the player
                // a door (open or closed) always blocks the view: monsters never see through doors
                if (hit.collider.GetComponentInParent<Door>() != null || hit.collider.GetComponentInParent<Openable>() != null) return false;
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) continue;             // small props
                return false;
            }
            return true;
        }

        // ---------- catch / screamer ----------

        /// <summary>Runs the attack; whatever happens (error, object destroyed), the player is freed at the end.</summary>
        /// <summary>True while any monster plays its screamer (the HUD hides meanwhile).</summary>
        public static bool AnyCatching => s_catchingCount > 0;
        private static int s_catchingCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_catchingCount = 0;
            // a floor reload can stop a screamer half way: never keep the HUD hidden in the new floor
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => s_catchingCount = 0;
        }

        private IEnumerator Catch()
        {
            s_catchingCount++;
            try
            {
                var routine = CatchSequence();
                while (true)
                {
                    object current;
                    try
                    {
                        if (!routine.MoveNext()) break;
                        current = routine.Current;
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogException(e);
                        break;
                    }
                    yield return current;
                }
            }
            finally
            {
                s_catchingCount = Mathf.Max(0, s_catchingCount - 1);
                RemoveScreamerLight();
                Unglue();
                ShowAgain();
                if (PlayerLock.IsLocked) PlayerLock.Set(false);
                if (ScreenFader.Instance != null) ScreenFader.Instance.StartFadeIn(0.3f);
                catching = false;
                if (!agent.enabled) { agent.enabled = true; agent.Warp(spawnPos); }
            }
        }

        protected virtual IEnumerator CatchSequence()
        {
            catching = true;
            state = "ATTAQUE";
            OnCatchStart();
            Stop();
            agent.enabled = false;

            var head = PlayerTracker.Head;

            // leap onto the player (very fast arc), then the screamer
            if (pounceTime > 0f && head != null)
            {
                Vector3 from = transform.position;
                Vector3 toward = PlayerFeet - from; toward.y = 0f;
                // up to the player's head (a bit in front of it)
                Vector3 to = PlayerFeet - toward.normalized * 0.35f + Vector3.up * Mathf.Max(0f, head.position.y - PlayerFeet.y - 0.6f);
                Vector3 look = PlayerFeet - from; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                if (!preScreamed) { sounds.PlayScreamer(); preScreamed = true; }
                for (float p = 0f; p < 1f; p += Time.deltaTime / pounceTime)
                {
                    transform.position = Vector3.Lerp(from, to, p) + Vector3.up * (Mathf.Sin(p * Mathf.PI) * 0.25f);
                    yield return null;
                }
            }
            // no look target: the screamer is glued to the head below (looking at it would make the PC camera drift)
            PlayerLock.Set(true, null);
            if (!preScreamed) sounds.PlayScreamer();
            preScreamed = false;

            Vector3 flat = head != null ? new Vector3(head.forward.x, 0f, head.forward.z) : transform.forward;
            if (flat.sqrMagnitude < 0.01f) flat = -transform.forward;
            flat.Normalize();

            // the face jumps in front of the eyes, shaking
            // (the face can be anywhere on the body: a head bone in front, low for a spider...)
            transform.rotation = Quaternion.LookRotation(-flat);
            // a light between the eyes and the face: the face is well lit during the screamer
            if (screamerLight == null && screamerLightIntensity > 0f)
            {
                screamerLight = new GameObject("Screamer Light").AddComponent<Light>();
                screamerLight.type = LightType.Point;
                screamerLight.range = 2.5f;
                screamerLight.color = screamerLightColor;
                screamerLight.shadows = LightShadows.None;
            }
            nearCam = Camera.main;
            if (nearCam != null)
            {
                nearBefore = nearCam.nearClipPlane;
                nearCam.nearClipPlane = Mathf.Min(nearBefore, 0.02f); // the face is never cut by the camera
            }
            // invisible for the first frames, while it is put in place and its attack pose settles:
            // it appears INSTANTLY in front of the eyes, at its real size (no visible "arrival")
            hidden = GetComponentsInChildren<Renderer>();
            foreach (var r in hidden) r.forceRenderingOff = true;
            // the monster is PARENTED to the head for the whole screamer: when the player turns the head
            // (even very fast, in VR), the face stays glued in front of the eyes, never the body
            if (head != null)
            {
                screamerParent = transform.parent;
                screamerScale = transform.localScale;
                screamerReparented = true;
                transform.SetParent(head, true);
                transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // facing the eyes
            }
            Vector3 faceOffset = Vector3.zero; // face position relative to the monster, in head space
            int frame = 0;
            for (float t = 0f; t < screamerDuration; t += Time.deltaTime, frame++)
            {
                if (head == null || transform.parent != head) break;
                bool settling = frame < 3;
                if (frame == 3) ShowAgain();
                float lunge = faceDistance;
                // smooth shaking (random every frame looked broken / "split" on screen)
                float n = Time.time * 14f;
                Vector3 shake = new Vector3(Mathf.PerlinNoise(n, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, n) - 0.5f, Mathf.PerlinNoise(n, n * 0.5f) - 0.5f) * 0.05f;
                Vector3 faceLocal = new Vector3(0f, 0f, lunge) + shake; // straight in front of the eyes
                // the face moves with the attack animation (mouth, head): follow it, smoothly
                Vector3 offsetNow = head.InverseTransformPoint(face.position) - transform.localPosition;
                faceOffset = settling ? offsetNow : Vector3.Lerp(faceOffset, offsetNow, 1f - Mathf.Exp(-6f * Time.deltaTime));
                transform.localPosition = faceLocal - faceOffset;
                transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                if (screamerLight != null)
                {
                    screamerLight.transform.position = head.TransformPoint(new Vector3(0f, 0.2f, lunge * 0.35f));
                    screamerLight.intensity = screamerLightIntensity * Random.Range(0.85f, 1.1f);
                }
                yield return null;
            }
            Unglue();
            RemoveScreamerLight();
            ShowAgain();

            // blackout, battery lost, the monster goes away
            yield return ScreenFader.Instance.FadeOut(0.08f);
            sounds.StopScreamer();
            var lamp = PlayerTracker.Lamp;
            if (drainBattery && lamp != null && !lamp.InfiniteBattery)
            {
                lamp.DrainCells(cellsDrained);
                GameHUD.Flash($"-{cellsDrained * 25}% battery", new Color(1f, 0.25f, 0.2f), 3.5f);
            }
            // IF the floor has its start manager THEN the floor starts again (scene reloaded: monsters back to
            // their places), ELSE (test scenes) the monster goes back to its spawn as before
            if (FindAnyObjectByType<FloorArrival>() != null)
            {
                FloorArrival.RestartFloor();
                yield break;
            }
            if (!string.IsNullOrEmpty(Hint) && (lamp == null || lamp.SecondsLeft > 0f)) Messages.Show(Hint);
            transform.SetPositionAndRotation(spawnPos, spawnRot);
            agent.enabled = true;
            agent.Warp(spawnPos);
            yield return new WaitForSeconds(0.5f);
            PlayerLock.Set(false);
            yield return ScreenFader.Instance.FadeIn(0.8f);

            restUntil = Time.time + afterCatchRest;
            catching = false;
            OnCatchEnd();
        }

        private Light screamerLight;
        private Transform screamerParent;
        private bool screamerReparented;
        private Vector3 screamerScale = Vector3.one;

        /// <summary>End of the screamer: the monster leaves the player's head (same place in the world).</summary>
        private void Unglue()
        {
            if (!screamerReparented) return;
            screamerReparented = false;
            if (this == null) return;
            transform.SetParent(screamerParent, true);
            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(fwd);
            transform.localScale = screamerScale;
        }

        private Renderer[] hidden;

        private void ShowAgain()
        {
            if (hidden != null) foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden = null;
        }

        private Camera nearCam;
        private float nearBefore;

        private void RemoveScreamerLight()
        {
            if (nearCam != null) nearCam.nearClipPlane = nearBefore;
            nearCam = null;
            if (screamerLight != null) Destroy(screamerLight.gameObject);
            screamerLight = null;
        }

        protected virtual void OnCatchStart() { }
        protected virtual void OnCatchEnd() { }

        // ---------- debug ----------

        private void OnGUI()
        {
            if (!showDebug || !Application.isEditor) return;
            int i = System.Array.IndexOf(FindObjectsByType<MonsterBase>(FindObjectsSortMode.InstanceID), this);
            GUI.Label(new Rect(10f, 10f + 20f * i, 600f, 20f),
                $"{name}: {state}   (distance {DistanceToPlayer:0.0} m, lamp {(PlayerTracker.IsLampOn ? "on" : "off")})");
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 eyes = transform.position + Vector3.up * eyeHeight;
            Quaternion l = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f), r = Quaternion.Euler(0f, viewAngle * 0.5f, 0f);
            Gizmos.DrawLine(eyes, eyes + l * transform.forward * viewDistance);
            Gizmos.DrawLine(eyes, eyes + r * transform.forward * viewDistance);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, catchDistance);
        }
    }
}
