using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastLight
{
    /// Grabbable pistol: hold with grip, shoot with the trigger.
    /// IF the shared ammo is empty THEN click, ELSE shoot.
    /// IF the bullet hits the demon THEN it is immune, ELSE normal impact.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Gun : MonoBehaviour
    {
        [SerializeField] private Transform muzzle;
        [SerializeField] private float range = 40f;
        [SerializeField] private float fireCooldown = 0.25f;
        [SerializeField] private float impactForce = 6f;

        [Header("Feedback")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shotClip;
        [SerializeField] private AudioClip emptyClip;
        [SerializeField] private Light muzzleFlash;
        [SerializeField] private Material impactMaterial;
        [SerializeField] private string emptyMessage = "Out of bullets...";

        [Header("Aiming (laser sight, only while held in a hand)")]
        [SerializeField] private LineRenderer laser;
        [SerializeField] private Transform laserDot;
        [SerializeField] private float laserMaxLength = 15f;

        private XRGrabInteractable _grab;
        private float _nextFire;
        private Behaviour _attachController;
        private PropertyInfo _manipulationProp;
        private bool _heldByHand;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (muzzle == null) muzzle = transform;
            if (muzzleFlash != null) muzzleFlash.enabled = false;
            SetLaser(false);
        }

        private void OnEnable()
        {
            _grab.activated.AddListener(OnActivated);
            _grab.selectEntered.AddListener(OnSelected);
            _grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            _grab.activated.RemoveListener(OnActivated);
            _grab.selectEntered.RemoveListener(OnSelected);
            _grab.selectExited.RemoveListener(OnReleased);
        }

        // The pistol stays fixed in the hand: joystick rotation / distance changes are disabled while it is held.
        private void OnSelected(SelectEnterEventArgs args)
        {
            _heldByHand = !(args.interactorObject is XRSocketInteractor);
            SetLaser(_heldByHand);
            if (!_heldByHand) return;
            foreach (var b in args.interactorObject.transform.GetComponents<Behaviour>())
            {
                var p = b.GetType().GetProperty("useManipulationInput");
                if (p != null && p.PropertyType == typeof(bool) && p.CanWrite)
                {
                    _attachController = b; _manipulationProp = p;
                    p.SetValue(b, false);
                    break;
                }
            }
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (_attachController != null && _manipulationProp != null) _manipulationProp.SetValue(_attachController, true);
            _attachController = null; _manipulationProp = null;
            _heldByHand = false;
            SetLaser(false);
        }

        private void SetLaser(bool on)
        {
            if (laser != null) laser.enabled = on;
            if (laserDot != null) laserDot.gameObject.SetActive(on);
        }

        private void LateUpdate()
        {
            if (!_heldByHand || laser == null) return;
            Vector3 start = muzzle.position;
            Vector3 end = start + muzzle.forward * laserMaxLength;
            bool hit = FindHit(out RaycastHit h, laserMaxLength);
            if (hit) end = h.point;
            laser.positionCount = 2;
            laser.SetPosition(0, start);
            laser.SetPosition(1, end);
            if (laserDot != null)
            {
                laserDot.gameObject.SetActive(hit);
                if (hit) laserDot.position = h.point + h.normal * 0.005f;
            }
        }

        private void OnActivated(ActivateEventArgs args) => Fire(args.interactorObject);

        public void Fire(IXRInteractor shooter = null)
        {
            if (Time.time < _nextFire) return;
            _nextFire = Time.time + fireCooldown;

            if (!AmmoPool.TryUse())
            {
                Play(emptyClip != null ? emptyClip : ProceduralSfx.Empty, 0.8f);
                Messages.Show(emptyMessage);
                return;
            }

            Play(shotClip != null ? shotClip : ProceduralSfx.Shot, 1f);
            if (muzzleFlash != null) StartCoroutine(Flash());
            if (shooter is XRBaseInputInteractor input) input.SendHapticImpulse(0.8f, 0.12f);

            if (!FindHit(out RaycastHit hit, range)) return;

            var demon = hit.collider.GetComponentInParent<DemonTarget>();
            if (demon != null)
            {
                demon.OnShot(hit.point);
            }
            else
            {
                SpawnImpact(hit.point, hit.normal, new Color(0.9f, 0.8f, 0.6f));
                if (hit.rigidbody != null) hit.rigidbody.AddForceAtPosition(muzzle.forward * impactForce, hit.point, ForceMode.Impulse);
            }
        }

        private bool FindHit(out RaycastHit best, float maxDistance)
        {
            best = default;
            var hits = Physics.RaycastAll(muzzle.position, muzzle.forward, maxDistance, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
                if (h.distance < bestDist) { bestDist = h.distance; best = h; found = true; }
            }
            return found;
        }

        private void Play(AudioClip clip, float volume)
        {
            if (audioSource != null) audioSource.PlayOneShot(clip, volume);
            else AudioSource.PlayClipAtPoint(clip, transform.position, volume);
        }

        private IEnumerator Flash()
        {
            muzzleFlash.enabled = true;
            yield return new WaitForSeconds(0.05f);
            muzzleFlash.enabled = false;
        }

        public static void SpawnImpact(Vector3 point, Vector3 normal, Color color, Material mat = null)
        {
            var go = new GameObject("Impact");
            go.transform.position = point + normal * 0.01f;
            go.transform.rotation = Quaternion.LookRotation(normal);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f);
            main.startColor = color;
            main.gravityModifier = 0.6f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 35f; shape.radius = 0.01f;
            var em = ps.emission; em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (mat == null) mat = s_defaultImpactMat;
            if (mat != null) r.sharedMaterial = mat;
            ps.Emit(14);
            Object.Destroy(go, 1.5f);
        }

        private static Material s_defaultImpactMat;
        private void Start()
        {
            if (impactMaterial != null) s_defaultImpactMat = impactMaterial;
        }
    }
}
