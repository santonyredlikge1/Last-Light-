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
    ///   0 m  : bloc noir dans l'embrasure (de dehors, on ne voit rien dedans ; on le traverse).
    ///          Dès qu'on franchit l'entrée, tout devient noir (devant comme derrière).
    ///   3 m  : claquement de porte (son fort derrière le joueur) + point blanc au fond
    ///   6 m  : le démon (DemonIntro est déplacé ici automatiquement)
    ///          Dès que le démon disparaît, la scène suivante se charge (fondu noir).
    ///   10 m : petit point blanc pour guider (l'atteindre charge aussi la scène suivante, en secours)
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
        [Tooltip("Taille du bloc noir (cadre noir dans la vue Scene) : il doit couvrir toute l'ouverture.")]
        [SerializeField] private float curtainWidth = 3f;
        [SerializeField] private float curtainHeight = 6f;
        [Tooltip("Noir total dès qu'on franchit l'entrée (sinon seulement au claquement).")]
        [SerializeField] private bool darkOnEnter = true;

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
        [Tooltip("Charge la scène suivante dès que le démon a disparu (sans avoir à avancer).")]
        [SerializeField] private bool loadWhenDemonGone = true;

        [Header("Objets roses (matériau cassé, ignorent le noir)")]
        [Tooltip("Cache les objets au matériau cassé (roses) quand tout devient noir.")]
        [SerializeField] private bool hideBrokenMaterials = true;

        [Header("Point blanc + scène suivante")]
        [SerializeField] private string nextScene = "Manor_GroundFloor";
        [SerializeField] private SceneLoader sceneLoader;
        [SerializeField] private float dotSize = 0.08f;
        [SerializeField] private float dotHeight = 1.5f;

        [Header("Flèches blanches sur les murs (vers le point blanc)")]
        [SerializeField] private bool wallArrows = true;
        [Tooltip("Une flèche de chaque côté tous les ... mètres, entre le claquement et le point blanc.")]
        [SerializeField] private float arrowSpacing = 1.5f;
        [SerializeField] private float arrowSize = 0.4f;
        [SerializeField] private float arrowHeight = 1.3f;

        [Header("Événements")]
        public UnityEvent onSlam;

        private GameObject curtain;
        private GameObject dot;
        private GameObject arrows;
        private readonly System.Collections.Generic.List<(Image img, float d)> arrowImages = new System.Collections.Generic.List<(Image, float)>();
        private AudioSource slamSource;
        private bool slammed;
        private bool dark;
        private bool leaving;

        private Vector3 Point(float distance, float up = 0f) =>
            transform.position + transform.forward * distance + Vector3.up * up;

        private void Awake()
        {
            if (blackCurtain) curtain = CreateCurtain();
            CreateZone("Zone_Claquement", slamDistance, 1f, OnSlamZone);
            // zone de sortie profonde (3 m avant le point blanc) : des meubles peuvent bloquer le bout du couloir
            CreateZone("Zone_Sortie", exitDistance - 1f, 3f, OnExitZone);
            dot = CreateDot();
            dot.SetActive(false);
            if (wallArrows)
            {
                arrows = CreateArrows();
                arrows.SetActive(false);
            }

            slamSource = new GameObject("Son_Claquement").AddComponent<AudioSource>();
            slamSource.transform.position = Point(0f, 1.5f); // à l'entrée : le bruit vient de derrière
            slamSource.clip = slamClip;
            slamSource.playOnAwake = false;
            slamSource.spatialBlend = 1f;
            slamSource.minDistance = 6f;
            slamSource.maxDistance = 50f;

            if (demonIntro != null)
            {
                demonIntro.transform.SetPositionAndRotation(Point(demonDistance), transform.rotation);
                if (loadWhenDemonGone) demonIntro.onIntroFinished.AddListener(LoadNextScene);
            }
        }

        private void Update()
        {
            // noir dès que la caméra atteint l'entrée (vérifié à chaque image : aucun instant où l'on voit l'intérieur)
            if (darkOnEnter && !dark && Camera.main != null)
            {
                Vector3 p = transform.InverseTransformPoint(Camera.main.transform.position);
                if (p.z > -0.1f && p.z < exitDistance + 2f && Mathf.Abs(p.x) < curtainWidth / 2f + 0.5f
                    && p.y > -1f && p.y < curtainHeight)
                    GoDark();
            }

            // point blanc : visible dans le noir, caché pendant que le démon parle
            if (slammed && !leaving && dot != null)
                dot.SetActive(demonIntro == null || !demonIntro.IsPlaying);
            // the arrows show (and hide) with the dot; they light up one after the other towards it
            if (arrows != null)
            {
                bool on = dot != null && dot.activeSelf;
                if (arrows.activeSelf != on) arrows.SetActive(on);
                if (on)
                    foreach (var (img, d) in arrowImages)
                    {
                        float a = 0.35f + 0.65f * Mathf.Max(0f, Mathf.Sin(Time.time * 4f - d * 1.3f));
                        img.color = new Color(1f, 1f, 1f, a);
                    }
            }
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
            LoadNextScene();
        }

        private void LoadNextScene()
        {
            if (leaving) return;
            leaving = true;
            if (dot != null) dot.SetActive(false);
            if (arrows != null) arrows.SetActive(false);
            if (sceneLoader == null) sceneLoader = FindAnyObjectByType<SceneLoader>();
            if (sceneLoader != null) sceneLoader.LoadScene(nextScene);
            else ScreenFader.Instance.LoadScene(nextScene, 0.6f, 3f);
        }

        private void GoDark()
        {
            if (dark) return;
            dark = true;
            if (curtain != null) curtain.SetActive(false);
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

            if (hideBrokenMaterials)
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (HasBrokenMaterial(r)) r.enabled = false;
        }

        /// <summary>Matériau rose : shader introuvable ou incompatible URP (non affecté par la lumière ni le brouillard).</summary>
        private static bool HasBrokenMaterial(Renderer r)
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                var sh = m.shader;
                if (sh == null || !sh.isSupported || sh.name == "Hidden/InternalErrorShader") return true;
            }
            return false;
        }

        // ---------- création des objets ----------

        private void CreateZone(string zoneName, float distance, float depth, System.Action onEnter)
        {
            var go = new GameObject(zoneName);
            go.transform.SetPositionAndRotation(Point(distance), transform.rotation);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(width, height, depth);
            box.center = new Vector3(0f, height / 2f, 0f);
            go.AddComponent<ZoneRelay>().entered = onEnter;
        }

        private GameObject CreateCurtain()
        {
            // bloc noir épais qui commence au ras de l'entrée : quel que soit l'angle, on ne voit pas derrière
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Rideau_Noir";
            Destroy(go.GetComponent<Collider>());
            const float depth = 1.5f;
            go.transform.SetPositionAndRotation(Point(0.02f + depth / 2f, curtainHeight / 2f), transform.rotation);
            go.transform.localScale = new Vector3(curtainWidth, curtainHeight, depth);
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
            img.sprite = CircleSprite(); // rond (Knob.psd n'existe plus dans Unity 6 : erreur rouge)
            var irt = img.rectTransform;
            irt.SetParent(go.transform, false);
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            return go;
        }

        private GameObject CreateArrows()
        {
            var group = new GameObject("Fleches_Guide");
            var sprite = ArrowSprite();
            for (float d = slamDistance + 0.5f; d <= exitDistance - 0.75f; d += arrowSpacing)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 from = Point(d, arrowHeight);
                    Vector3 dir = transform.right * side;
                    Vector3 pos, wallNormal;
                    // on the side wall when there is one, otherwise floating at the side of the corridor
                    if (Physics.Raycast(from, dir, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<CharacterController>() == null)
                    {
                        pos = hit.point + hit.normal * 0.02f;
                        wallNormal = hit.normal;
                    }
                    else
                    {
                        pos = from + dir * 1.8f;
                        wallNormal = -dir;
                    }
                    var go = new GameObject("Fleche");
                    go.transform.SetParent(group.transform, false);
                    var rot = Quaternion.LookRotation(-wallNormal); // the front of the canvas faces the corridor
                    go.transform.SetPositionAndRotation(pos, rot);
                    var canvas = go.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.WorldSpace;
                    canvas.sortingOrder = 49;
                    ((RectTransform)go.transform).sizeDelta = new Vector2(100f, 100f);
                    go.transform.localScale = Vector3.one * (arrowSize / 100f);

                    var img = new GameObject("Blanc").AddComponent<Image>();
                    img.sprite = sprite;
                    img.color = Color.white;
                    img.raycastTarget = false;
                    var irt = img.rectTransform;
                    irt.SetParent(go.transform, false);
                    irt.anchorMin = Vector2.zero;
                    irt.anchorMax = Vector2.one;
                    irt.offsetMin = irt.offsetMax = Vector2.zero;
                    // the arrow (drawn pointing right) turned towards the white dot, in the plane of the wall
                    Vector3 local = Quaternion.Inverse(rot) * transform.forward;
                    irt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg);
                    arrowImages.Add((img, d));
                }
            return group;
        }

        /// <summary>White arrow pointing right (+X), soft edges.</summary>
        private static Sprite ArrowSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f - size / 2f;
                    // shaft: x 6..38, |y| < 7 ; head: triangle x 34..60, |y| < (60 - x) * 0.85
                    float shaft = Mathf.Min(Mathf.Min(px - 6f, 38f - px), 7f - Mathf.Abs(py));
                    float head = Mathf.Min(px - 34f, (60f - px) * 0.85f - Mathf.Abs(py));
                    float a = Mathf.Clamp01(Mathf.Max(shaft, head) + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CircleSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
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
            Gizmos.color = Color.black;
            Gizmos.DrawWireCube(new Vector3(0f, curtainHeight / 2f, 0.77f), new Vector3(curtainWidth, curtainHeight, 1.5f));
            DrawStep(slamDistance, new Color(1f, 0.5f, 0f));
            DrawStep(demonDistance, Color.red);
            DrawStep(exitDistance, Color.white);
            Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
            Gizmos.DrawWireCube(new Vector3(0f, height / 2f, exitDistance - 1f), new Vector3(width, height, 3f));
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
