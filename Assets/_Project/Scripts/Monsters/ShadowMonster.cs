using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Shadow: moves very slowly but ALWAYS hunts the player.
    /// From time to time (not often, and only when it is far) it teleports closer, in FRONT of the player or on his
    /// sides, never right next to him: he has to make detours.
    /// IF the player points at it (VR: controller aimed + trigger; PC: crosshair + right click)
    /// THEN it vanishes and reappears somewhere else, far away. Catch: face screamer.
    /// </summary>
    public class ShadowMonster : MonsterBase
    {
        [Header("Téléportation vers le joueur")]
        [SerializeField] private Vector2 teleportEvery = new Vector2(14f, 22f);
        [Tooltip("Ne se téléporte que s'il est plus loin que ça.")]
        [SerializeField] private float teleportIfFartherThan = 10f;
        [Tooltip("Distance d'arrivée devant / sur les côtés du joueur.")]
        [SerializeField] private Vector2 arriveDistance = new Vector2(6f, 9f);
        [Tooltip("Angle max par rapport au regard du joueur (90 = sur les côtés).")]
        [SerializeField] private float arriveAngle = 80f;

        [Header("Pointé du doigt")]
        [SerializeField] private float pointTolerance = 7f;
        [SerializeField] private Vector2 fleeDistance = new Vector2(18f, 26f);
        [SerializeField] private float pointCooldown = 2f;

        [Header("Disparition")]
        [SerializeField] private float vanishTime = 0.35f;

        private float nextTeleport;
        private float nextPointCheck;
        private bool vanishing;

        public override void ApplyDefaults()
        {
            walkSpeed = 0.6f;
            chaseSpeed = 0.7f;
            viewDistance = 100f;
            viewAngle = 360f;
            eyeHeight = 2.2f;
            cellsDrained = 1;
        }

        protected override void Start()
        {
            base.Start();
            nextTeleport = Time.time + Random.Range(teleportEvery.x, teleportEvery.y);
        }

        protected override void Think()
        {
            if (vanishing) return;
            state = "poursuit (lentement)";
            MoveTo(PlayerFeet, chaseSpeed);

            // pointed at: flee far away
            if (Time.time >= nextPointCheck && PlayerTracker.IsPointingAt(face.position, pointTolerance))
            {
                nextPointCheck = Time.time + pointCooldown;
                StartCoroutine(Relocate(FarPoint()));
                return;
            }

            // teleport closer, in front of / beside the player
            if (Time.time >= nextTeleport)
            {
                nextTeleport = Time.time + Random.Range(teleportEvery.x, teleportEvery.y);
                if (DistanceToPlayer > teleportIfFartherThan) StartCoroutine(Relocate(FrontPoint()));
            }
        }

        protected override bool CanCatch() => !vanishing;

        private Vector3? FrontPoint()
        {
            var head = PlayerTracker.Head;
            if (head == null) return null;
            Vector3 fwd = new Vector3(head.forward.x, 0f, head.forward.z).normalized;
            for (int i = 0; i < 20; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-arriveAngle, arriveAngle), 0f) * fwd;
                Vector3 p = PlayerFeet + dir * Random.Range(arriveDistance.x, arriveDistance.y);
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) return hit.position;
            }
            return null;
        }

        private Vector3? FarPoint()
        {
            var head = PlayerTracker.Head;
            Vector3 fwd = head != null ? new Vector3(head.forward.x, 0f, head.forward.z).normalized : Vector3.forward;
            for (int i = 0; i < 30; i++)
            {
                // anywhere except right in front of the player
                Vector3 dir = Quaternion.Euler(0f, Random.Range(60f, 300f), 0f) * fwd;
                Vector3 p = PlayerFeet + dir * Random.Range(fleeDistance.x, fleeDistance.y);
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) return hit.position;
            }
            return spawnPos;
        }

        private IEnumerator Relocate(Vector3? target)
        {
            if (target == null) yield break;
            vanishing = true;
            state = "se téléporte";
            Stop();
            sounds.PlaySpecialAt(transform.position);
            var gait = GetComponent<MonsterGait>();
            var visual = gait != null ? gait.Visual : null;
            Vector3 scale = visual != null ? visual.localScale : Vector3.one;

            // flicker out
            for (float t = 0f; t < vanishTime; t += Time.deltaTime)
            {
                if (visual != null) visual.gameObject.SetActive(Random.value > t / vanishTime);
                yield return null;
            }
            if (visual != null) visual.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.2f);

            TeleportTo(target.Value);
            sounds.PlaySpecialAt(transform.position);

            // flicker in
            for (float t = 0f; t < vanishTime; t += Time.deltaTime)
            {
                if (visual != null) visual.gameObject.SetActive(Random.value < t / vanishTime);
                yield return null;
            }
            if (visual != null) { visual.gameObject.SetActive(true); visual.localScale = scale; }
            vanishing = false;
        }
    }
}
