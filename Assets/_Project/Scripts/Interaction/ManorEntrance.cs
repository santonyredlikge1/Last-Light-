using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>
    /// Toute la séquence d'entrée dans le manoir, avec UN seul objet à placer :
    /// posé au sol dans l'embrasure de la porte, flèche bleue (avant) tournée vers l'intérieur.
    /// Les étapes sont espacées le long de la flèche bleue (visibles dans la vue Scene) :
    ///   0 m  : rideau noir dans l'embrasure (de dehors, on ne voit rien dedans ; on le traverse)
    ///   3 m  : claquement de porte (son fort derrière le joueur) + noir total
    ///   6 m  : le démon (DemonIntro est déplacé ici automatiquement)
    ///   10 m : petit point blanc pour guider ; l'atteindre charge la scène suivante (fondu noir)
    /// Les zones détectent le CharacterController du XR Origin comme celui du joueur clavier/souris.
    /// </summary>
    public class ManorEntrance : MonoBehaviour
    {
        [Header("Distances depuis l'entrée (mètres, le long de la flèche bleue)")]
        [SerializeField] private float slamDistance = 3f;
        [SerializeField] private float demonDistance = 6f;
        [SerializeField] private float exitDistance = 10f;
        [Tooltip("Largeur / hauteur des zones et du rideau noir.")]
        [SerializeField] private float width = 4f;
        [SerializeField] private float height = 3.5f;

        [Header("Entrée noire")]
        [SerializeField] private bool blackCurtain = true;

        [Header("Claquement")]
        [SerializeField] private AudioClip slamClip;
        [Range(0f, 1f)] [SerializeField] private float slamVolume = 1f;

        [Header("Noir total")]
        [SerializeField] private bool turnOffAllLights = true;
        [Tooltip("Brouillard noir : on ne voit plus rien (le point blanc reste visible).")]
        [SerializeField] private float fogDensity = 0.6f;

        [Header("Démon")]
        [Tooltip("L'objet DemonIntro de la scène : il est déplacé automatiquement à « Demon Distance ».")]
        [SerializeField] private DemonIntro demonIntro;

        [Header("Point blanc + scène suivante")]
        [SerializeField] private string nextScene = "ManoirInterieur";
        [SerializeField] private SceneLoader sceneLoader;
        [SerializeField] private float dotSize = 0.08f;
        [SerializeField] private float dotHeight = 1.5f;

        [Header("Événements")]
        public UnityEvent onSlam;

        private GameObject curtain;
        private GameObject dot;
        private AudioSource slamSource;
        private bool slammed;
        private bool leaving;

        private Vector3 Point(float distance, float up = 0f) =>
            transform.position + transform.forward * distance + Vector3.up * up;

        private void Awake()
        {
            if (blackCurtain) curtain = CreateCurtain();
            CreateZone("Zone_Claquement", slamDistance, OnSlamZone);
            CreateZone("Zone_Sortie", exitDistance, OnExitZone);
            dot = CreateDot();
            dot.SetActive(false);

            slamSource = new GameObject("Son_Claquement").AddComponent<AudioSource>();
            slamSource.transform.position = Point(0f, 1.5f); // à l'entrée : le bruit vient de derrière
            slamSource.clip = slamClip;
            slamSource.playOnAwake = false;
            slamSource.spatialBlend = 1f;
            slamSource.minDistance = 6f;
            slamSource.maxDistance = 50f;

            if (demonIntro != null)
                demonIntro.transform.SetPositionAndRotation(Point(demonDistance), transform.rotation);
        }

        private void Update()
        {
            // point blanc : visible dans le noir, caché pendant que le démon parle
            if (slammed && !leaving && dot != null)
                dot.SetActive(demonIntro == null || !demonIntro.IsPlaying);
        }

        private void LateUpdate()
        {
            if (dot == null || !dot.activeSelf || Camera.main == null) return;
            var cam = Camera.main.transform;
            dot.transform.rotation = Quaternion.LookRotation(dot.transform.position - cam.position);
            float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 2.5f);
            dot.transform.localScale = Vector3.one * (dotSize * pulse / 100f);
        }

        private void OnSlamZone()
        {
            if (slammed) return;
            slammed = true;
            if (curtain != null) curtain.SetActive(false);
            if (slamSource.clip != null)
            {
                slamSource.volume = slamVolume;
                slamSource.Play();
            }
            GoDark();
            onSlam?.Invoke();
        }

        private void OnExitZone()
        {
            if (leaving || !slammed) return;
            if (demonIntro != null && demonIntro.IsPlaying) return;
            leaving = true;
            if (sceneLoader == null) sceneLoader = FindAnyObjectByType<SceneLoader>();
            if (sceneLoader != null) sceneLoader.LoadScene(nextScene);
            else ScreenFader.Instance.LoadScene(nextScene, 0.6f, 3f);
        }

        private void GoDark()
        {
            if (turnOffAllLights)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    l.enabled = false;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogDensity = fogDensity;

            // le ciel (fenêtres) n'est pas touché par le brouillard : fond noir
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
        }

        // ---------- création des objets ----------

        private void CreateZone(string zoneName, float distance, System.Action onEnter)
        {
            var go = new GameObject(zoneName);
            go.transform.SetPositionAndRotation(Point(distance), transform.rotation);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(width, height, 1f);
            box.center = new Vector3(0f, height / 2f, 0f);
            go.AddComponent<ZoneRelay>().entered = onEnter;
        }

        private GameObject CreateCurtain()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Rideau_Noir";
            Destroy(go.GetComponent<Collider>());
            // face visible tournée vers l'extérieur ; un peu à l'intérieur pour ne pas toucher le mur
            go.transform.SetPositionAndRotation(Point(0.3f, height / 2f), transform.rotation);
            go.transform.localScale = new Vector3(width, height, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = BlackMaterial();
            return go;
        }

        private GameObject CreateDot()
        {
            // UI en world space : pas affectée par le brouillard ni par l'absence de lumière
            var go = new GameObject("Point_Guide");
            go.transform.position = Point(exitDistance, dotHeight);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(100f, 100f);
            go.transform.localScale = Vector3.one * (dotSize / 100f);

            var img = new GameObject("Blanc").AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            img.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd"); // rond (carré si absent)
            var irt = img.rectTransform;
            irt.SetParent(go.transform, false);
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            return go;
        }

        private static Material BlackMaterial()
        {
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

        /// <summary>Petit relais : prévient ManorEntrance quand le joueur entre dans une zone.</summary>
        private class ZoneRelay : MonoBehaviour
        {
            public System.Action entered;

            private void OnTriggerEnter(Collider other)
            {
                if (other.GetComponentInParent<CharacterController>() != null) entered?.Invoke();
            }
        }

        // ---------- aperçu dans la vue Scene ----------

        private void OnDrawGizmos()
        {
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            DrawStep(0f, Color.black);
            DrawStep(slamDistance, new Color(1f, 0.5f, 0f));
            DrawStep(demonDistance, Color.red);
            DrawStep(exitDistance, Color.white);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * exitDistance);
            Gizmos.color = Color.white;
            Gizmos.DrawSphere(new Vector3(0f, dotHeight, exitDistance), 0.15f);
        }

        private void DrawStep(float distance, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(new Vector3(0f, height / 2f, distance), new Vector3(width, height, 0.05f));
        }
    }
}
