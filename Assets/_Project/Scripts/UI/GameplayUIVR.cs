using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.XR;

namespace LastLight
{
    /// <summary>
    /// Makes Sucena's gameplay UI (UI Toolkit, GameplayUI.uxml) work everywhere:
    /// - it is added to every manor floor and to the village (prefab Resources/GameplayUI) if the scene has none;
    /// - IN VR a UI Toolkit document drawn on the screen is not seen in the headset, so the panel is drawn into a
    ///   texture shown on a small quad in front of the eyes (follows the head, always on top); ELSE (PC) it stays on the screen.
    /// The design itself (uxml / uss) is not changed.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameplayUIVR : MonoBehaviour
    {
        [Tooltip("Distance of the HUD in front of the eyes (m).")]
        [SerializeField] private float distance = 0.8f;
        [Tooltip("Width of the HUD at that distance (m). Smaller = the corners are closer to the middle of the view.")]
        [SerializeField] private float width = 0.7f;
        [SerializeField] private Vector2Int resolution = new Vector2Int(600, 400); // low resolution = big, readable icons and texts in the headset
        [Tooltip("Test in the editor without a headset: shows the VR version of the HUD.")]
        [SerializeField] private bool previewVR;

        private const string ScenePrefix = "Manor_";
        private const string Village = "VillageAbandonne";

        private UIDocument _doc;
        private RenderTexture _rt;
        private Transform _quad;
        private Camera _cam;
        private bool _vr;
        private PanelSettings _screenSettings;
        private Sprint _sprint;
        private VictoryEnding _ending;
        private bool _endingSearched;
        private float _nextSearch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            if (!scene.name.StartsWith(ScenePrefix) && scene.name != Village) return;

            // IF the scene already has the UI THEN just make it VR-ready, ELSE add it
            var existing = FindAnyObjectByType<GameplayUIController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (existing.GetComponent<GameplayUIVR>() == null) existing.gameObject.AddComponent<GameplayUIVR>();
                return;
            }
            var prefab = Resources.Load<GameObject>("GameplayUI");
            if (prefab == null) return;
            var go = Instantiate(prefab);
            go.name = "Gameplay UI (runtime)";
            SceneManager.MoveGameObjectToScene(go, scene);
        }

        private void Awake()
        {
            _doc = GetComponent<UIDocument>();
            // a document without panel settings shows nothing: use the project's one
            if (_doc.panelSettings == null)
            {
                var prefab = Resources.Load<GameObject>("GameplayUI");
                if (prefab != null) _doc.panelSettings = prefab.GetComponent<UIDocument>().panelSettings;
            }
        }

        private void LateUpdate()
        {
            // the HUD is hidden during the end of the game (it would cover the "YOU ESCAPED!" screen)
            if (!_endingSearched) { _ending = FindAnyObjectByType<VictoryEnding>(); _endingSearched = true; }
            var root = _doc.rootVisualElement;
            // ...and during a monster's screamer (nothing between the face and the eyes)
            bool hide = (_ending != null && _ending.IsRunning) || MonsterBase.AnyCatching;
            if (root != null) root.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex;
            ShowVRStamina();
            bool vr = XRSettings.isDeviceActive || previewVR;
            if (vr != _vr) { _vr = vr; if (vr) ToVR(); else ToScreen(); }
            if (!_vr) return;

            // follow the active camera (it changes when a floor is loaded)
            var cam = Camera.main;
            if (cam != null && cam != _cam)
            {
                _cam = cam;
                _quad.SetParent(cam.transform, false);
                _quad.localPosition = new Vector3(0f, 0f, distance);
                _quad.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Sucena's controller shows the stamina of the PC player only. IN VR (no PC player) this fills the same
        /// stamina bar with the sprint of the left trigger. Runs after her Update (LateUpdate): her script is not changed.
        /// </summary>
        private void ShowVRStamina()
        {
            if (Time.unscaledTime >= _nextSearch && _sprint == null)
            {
                _nextSearch = Time.unscaledTime + 1f;
                if (FindAnyObjectByType<DesktopPlayer>() == null) _sprint = FindAnyObjectByType<Sprint>();
            }
            if (_sprint == null || !_sprint.isActiveAndEnabled) return;
            var root = _doc.rootVisualElement;
            if (root == null) return;
            var ui = root.Q<VisualElement>("StaminaUI");
            var bar = root.Q<ProgressBar>("StaminaBar");
            if (ui != null) ui.style.display = DisplayStyle.Flex;
            if (bar == null) return;
            bar.value = _sprint.Stamina01 * 100f;
            bar.EnableInClassList("low", _sprint.Stamina01 <= 0.2f);
            bar.EnableInClassList("exhausted", _sprint.IsOutOfStamina);
        }

        private void ToVR()
        {
            if (_doc.panelSettings == null) return;
            if (_rt == null)
            {
                _rt = new RenderTexture(resolution.x, resolution.y, 0, RenderTextureFormat.ARGB32) { name = "Gameplay UI (VR)" };
                _rt.Create();
            }
            // own copy of the panel settings: the asset itself is not changed
            if (_screenSettings == null) _screenSettings = _doc.panelSettings;
            var ps = Instantiate(_screenSettings);
            ps.targetTexture = _rt;
            ps.clearColor = true;
            ps.colorClearValue = Color.clear;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            ps.scale = 1f;
            _doc.panelSettings = ps;

            if (_quad == null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Gameplay UI (VR quad)";
                Destroy(q.GetComponent<Collider>());
                q.transform.localScale = new Vector3(width, width * resolution.y / resolution.x, 1f);
                var mat = new Material(Shader.Find("UI/Default")) { mainTexture = _rt };
                mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always); // always on top of the walls
                mat.renderQueue = 4000;
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                _quad = q.transform;
                _quad.SetParent(transform, false);
            }
            _quad.gameObject.SetActive(true);
            _cam = null;
        }

        private void ToScreen()
        {
            if (_quad != null) _quad.gameObject.SetActive(false);
            if (_screenSettings != null) _doc.panelSettings = _screenSettings; // back on the screen
        }

        private void OnDestroy()
        {
            if (_quad != null) Destroy(_quad.gameObject);
            if (_rt != null) _rt.Release();
        }
    }
}
