using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    /// <summary>
    /// Entrée du manoir. Il suffit de glisser la porte dans « Door » et de placer cet objet 2-3 pas à l'intérieur.
    /// Au lancement, tout seul : la porte s'ouvre (charnière créée sur son bord) et un « rideau » noir
    /// bouche l'embrasure (de dehors, on ne voit rien dedans ; on le traverse sans collision).
    /// Quand le joueur entre dans la zone : la porte claque (son fort) et tout devient noir
    /// (toutes les lumières allumées s'éteignent, lumière ambiante à zéro, brouillard noir).
    /// Détecte le CharacterController du XR Origin comme celui du joueur clavier/souris (pas besoin de tag).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class DoorSlamTrigger : MonoBehaviour
    {
        [Header("Porte")]
        [Tooltip("La porte de l'entrée, FERMÉE dans la scène. Le script crée la charnière et l'ouvre au lancement.")]
        [SerializeField] private Transform door;
        [Tooltip("Côté des gonds (vu depuis l'extérieur). Si la porte tourne du mauvais côté, change cette case.")]
        [SerializeField] private bool hingeOnRight = false;
        [Tooltip("Angle d'ouverture au lancement. Si la porte s'ouvre vers l'extérieur, mets le nombre en positif/négatif.")]
        [SerializeField] private float openAngle = -100f;
        [Tooltip("Durée de la fermeture (courte = claquement violent).")]
        [SerializeField] private float slamDuration = 0.18f;
        [Tooltip("Attente entre l'entrée dans la zone et le claquement.")]
        [SerializeField] private float delay = 0f;

        [Header("Entrée noire")]
        [Tooltip("Bouche l'embrasure avec un bloc noir (sans collision) jusqu'au claquement.")]
        [SerializeField] private bool blackCurtain = true;

        [Header("Son")]
        [Tooltip("Son du claquement (joué en 3D sur la porte).")]
        [SerializeField] private AudioClip slamClip;
        [Range(0f, 1f)] [SerializeField] private float slamVolume = 1f;
        [Tooltip("Optionnel : une AudioSource déjà réglée. Vide = créée automatiquement avec « Slam Clip ».")]
        [SerializeField] private AudioSource slamSound;

        [Header("Noir total")]
        [Tooltip("Éteint toutes les lumières allumées de la scène au claquement (le démon, caché à ce moment, garde la sienne).")]
        [SerializeField] private bool turnOffAllLights = true;
        [Tooltip("Lumières à éteindre en plus (si « Turn Off All Lights » est décoché).")]
        [SerializeField] private Light[] lightsToTurnOff;
        [SerializeField] private bool blackAmbient = true;
        [Tooltip("Brouillard noir très dense : on ne voit plus rien au-delà de quelques mètres.")]
        [SerializeField] private bool blackFog = true;
        [SerializeField] private float fogDensity = 0.6f;

        [Header("Événements")]
        public UnityEvent onSlam;

        private Transform hinge;
        private Quaternion closedRotation;
        private GameObject curtain;
        private bool triggered;

        private void Reset()
        {
            // zone par défaut : 3 m de large, 2,5 m de haut, 1 m d'épaisseur, posée au sol
            var box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3f, 2.5f, 1f);
            box.center = new Vector3(0f, 1.25f, 0f);
        }

        private void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            if (door == null) return;

            if (!TryGetLocalBounds(door, out Bounds b))
            {
                Debug.LogWarning("DoorSlamTrigger : la porte n'a pas de modèle visible (MeshRenderer).", this);
                return;
            }

            if (blackCurtain) curtain = CreateCurtain(door, b);

            // charnière sur le bord vertical de la porte (axe le plus large = largeur)
            bool widthIsX = Mathf.Abs(b.size.x * door.lossyScale.x) >= Mathf.Abs(b.size.z * door.lossyScale.z);
            Vector3 edge = b.center;
            float side = hingeOnRight ? 1f : -1f;
            if (widthIsX) edge.x += side * b.extents.x; else edge.z += side * b.extents.z;

            hinge = new GameObject(door.name + "_Charniere").transform;
            hinge.SetParent(door.parent, false);
            hinge.SetPositionAndRotation(door.TransformPoint(edge), door.rotation);
            door.SetParent(hinge, true);

            closedRotation = hinge.localRotation;
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);

            if (slamSound == null && slamClip != null)
            {
                slamSound = door.gameObject.AddComponent<AudioSource>();
                slamSound.clip = slamClip;
                slamSound.playOnAwake = false;
                slamSound.spatialBlend = 1f;
                slamSound.minDistance = 3f;
                slamSound.maxDistance = 40f;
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

            if (hinge != null)
            {
                Quaternion start = hinge.localRotation;
                for (float t = 0f; t < slamDuration; t += Time.deltaTime)
                {
                    float k = t / slamDuration;
                    hinge.localRotation = Quaternion.Slerp(start, closedRotation, k * k); // accélère jusqu'au choc
                    yield return null;
                }
                hinge.localRotation = closedRotation;
            }
            if (curtain != null) curtain.SetActive(false); // la porte fermée prend le relais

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
            if (turnOffAllLights)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    l.enabled = false;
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

        /// <summary>Boîte englobante de la porte (et de ses enfants) dans le repère de la porte.</summary>
        private static bool TryGetLocalBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center, e = mb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var corner = c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return found;
        }

        /// <summary>Bloc noir, sans collision, à la place de la porte fermée.</summary>
        private static GameObject CreateCurtain(Transform doorTr, Bounds b)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Rideau_Noir";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(doorTr.TransformPoint(b.center), doorTr.rotation);
            var size = Vector3.Scale(b.size, doorTr.lossyScale); // pas de parent : localScale = taille réelle
            go.transform.localScale = new Vector3(
                Mathf.Max(Mathf.Abs(size.x), 0.1f), Mathf.Abs(size.y), Mathf.Max(Mathf.Abs(size.z), 0.1f));

            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = BlackMaterial();
            return go;
        }

        private static Material BlackMaterial()
        {
            // Unlit si dispo ; sinon Lit noir sans reflets (rend noir aussi)
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = "Noir_Entree" };
            m.SetColor("_BaseColor", Color.black);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }
    }
}
