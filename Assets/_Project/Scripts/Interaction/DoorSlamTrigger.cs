using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    /// <summary>
    /// Zone (collider en trigger) juste derrière l'entrée du manoir : quand le joueur y entre,
    /// la porte se referme d'un coup avec un claquement fort, et tout devient noir
    /// (lumières coupées, lumière ambiante à zéro, brouillard noir).
    /// Détecte le CharacterController du XR Origin comme celui du joueur clavier/souris (pas besoin de tag).
    /// La porte est ouverte au démarrage (rotation actuelle = fermée + openAngle) et se ferme au déclenchement.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class DoorSlamTrigger : MonoBehaviour
    {
        [Header("Porte")]
        [Tooltip("Pivot de la porte (charnière). Placez la porte FERMÉE dans la scène : le script l'ouvre au démarrage.")]
        [SerializeField] private Transform doorHinge;
        [Tooltip("Angle d'ouverture au démarrage (signe = sens d'ouverture).")]
        [SerializeField] private float openAngle = -100f;
        [Tooltip("Durée de la fermeture (courte = claquement violent).")]
        [SerializeField] private float slamDuration = 0.18f;
        [Tooltip("Attente entre l'entrée dans la zone et le claquement.")]
        [SerializeField] private float delay = 0f;

        [Header("Son")]
        [Tooltip("AudioSource avec le son de claquement (3D, placé sur la porte).")]
        [SerializeField] private AudioSource slamSound;
        [Range(0f, 1f)] [SerializeField] private float slamVolume = 1f;

        [Header("Noir total")]
        [Tooltip("Lumières à éteindre au claquement (ex. la lune / Directional Light, lampadaires).")]
        [SerializeField] private Light[] lightsToTurnOff;
        [SerializeField] private bool blackAmbient = true;
        [Tooltip("Brouillard noir très dense : on ne voit plus rien au-delà de quelques mètres.")]
        [SerializeField] private bool blackFog = true;
        [SerializeField] private float fogDensity = 0.6f;

        [Header("Événements")]
        public UnityEvent onSlam;

        private Quaternion closedRotation;
        private bool triggered;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void Awake()
        {
            if (doorHinge != null)
            {
                closedRotation = doorHinge.localRotation;
                doorHinge.localRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggered || other.GetComponentInParent<CharacterController>() == null) return;
            triggered = true;
            StartCoroutine(Slam());
        }

        /// <summary>Déclenche le claquement à la main (UnityEvent, test).</summary>
        [ContextMenu("Test : claquer la porte (mode Play)")]
        public void SlamNow()
        {
            if (triggered) return;
            triggered = true;
            StartCoroutine(Slam());
        }

        private IEnumerator Slam()
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            if (doorHinge != null)
            {
                Quaternion start = doorHinge.localRotation;
                for (float t = 0f; t < slamDuration; t += Time.deltaTime)
                {
                    float k = t / slamDuration;
                    doorHinge.localRotation = Quaternion.Slerp(start, closedRotation, k * k); // accélère jusqu'au choc
                    yield return null;
                }
                doorHinge.localRotation = closedRotation;
            }

            // le choc : son + noir au même instant
            if (slamSound != null)
            {
                slamSound.volume = slamVolume;
                slamSound.Play();
            }
            GoDark();
            onSlam?.Invoke();
        }

        private void GoDark()
        {
            foreach (var l in lightsToTurnOff)
                if (l != null) l.enabled = false;

            if (blackAmbient)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = Color.black;
                RenderSettings.reflectionIntensity = 0f;
            }
            if (blackFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.black;
                RenderSettings.fogDensity = fogDensity;
            }
        }
    }
}
