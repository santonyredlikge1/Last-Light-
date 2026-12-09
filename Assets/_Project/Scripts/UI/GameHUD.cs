using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>
    /// Head-locked HUD, always drawn on top (VR and PC):
    /// top-left = relics found, top-right = battery timer, bottom = current objective.
    /// Put it on the GameManager of each scene. The HUD is built at runtime in front of the active camera.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        [Header("Objective")]
        [Tooltip("Text shown when the scene starts (empty = none).")]
        [SerializeField] private string startObjective = "";
        [Tooltip("How long the start text stays (seconds, 0 = until it is replaced).")]
        [SerializeField] private float startObjectiveSeconds = 0f;
        [Tooltip("Shown once the flashlight is picked up (empty = none).")]
        [SerializeField] private string afterLampObjective = "";
        [SerializeField] private float afterLampSeconds = 6f;

        [Header("Corners")]
        [SerializeField] private bool showRelics = true;
        [SerializeField] private string relicsFormat = "Relics  {0} / {1}";
        [SerializeField] private bool showBattery = true;
        [SerializeField] private string batteryFormat = "Battery  {0}:{1:00}";
        [Tooltip("Below this many seconds the timer turns red and blinks.")]
        [SerializeField] private float warningSeconds = 30f;

        [Header("Placement")]
        [SerializeField] private float distance = 1.2f;

        [Header("Mini-map (bottom-left)")]
        [Tooltip("In the manor floors, the map is made automatically (house = the \"Manoir\" object, relics = \"Reliques\") when mapArea is empty.")]
        [SerializeField] private bool autoMap = true;
        [SerializeField] private Vector2 mapPosition = new Vector2(-560f, -440f);
        [Tooltip("Floor of the level: its size gives the map rectangle.")]
        [SerializeField] private Renderer mapArea;
        [Tooltip("Parent of the collectibles shown as gold dots.")]
        [SerializeField] private Transform relicsRoot;
        [SerializeField] private float mapCellSize = 0.15f;
        [HideInInspector] [SerializeField] private float mapPixels = 250f; // old setting (scenes), replaced by mapSize
        [Tooltip("Size of the map (canvas units, the HUD is 1800 wide): small, it must not hide the view.")]
        [SerializeField] private float mapSize = 170f;

        /// <summary>Test menu: hides the map on every floor (kept between floors).</summary>
        public static bool MapHidden { get; set; }

        private static GameHUD s_instance;
        private TMP_Text _relics, _battery, _objective, _flash;
        private float _flashUntil = -1f, _flashSeconds = 1f;
        private float _objectiveUntil = -1f;
        private Flashlight _lamp;
        private bool _lampWasPicked;
        private ScoreManager _score;
        private RectTransform _map, _playerDot, _playerArrow;
        private readonly System.Collections.Generic.List<RectTransform> _relicDots = new System.Collections.Generic.List<RectTransform>();
        private Bounds _mapBounds;
        private Material _overlayUI;

        /// <summary>Shows a text at the bottom of the view (seconds = 0: stays until replaced).</summary>
        public static void SetObjective(string text, float seconds = 0f)
        {
            if (s_instance == null || s_instance._objective == null) return;
            s_instance._objective.text = text ?? "";
            s_instance._objectiveUntil = seconds > 0f ? Time.time + seconds : -1f;
        }

        /// <summary>Big short message in the middle of the view (e.g. "-2 batterie" after a screamer, "+1 batterie").</summary>
        public static void Flash(string text, Color color, float seconds = 2.5f)
        {
            if (s_instance == null || s_instance._flash == null) { Messages.Show(text); return; }
            s_instance._flash.text = text;
            s_instance._flash.color = color;
            s_instance._flashUntil = Time.time + seconds;
            s_instance._flashSeconds = seconds;
        }

        /// <summary>Hides the whole HUD (victory / death screens).</summary>
        public static void Hide()
        {
            if (s_instance != null && s_instance._root != null) s_instance._root.SetActive(false);
        }

        private GameObject _root;
        private DemonIntro _demon;

        private void Awake() => s_instance = this;

        private void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
            if (_score != null) _score.ScoreChanged -= OnScore;
        }

        private IEnumerator Start()
        {
            // wait until the active player (VR or PC) has been chosen
            yield return null;
            yield return null;
            var cam = Camera.main;
            if (cam == null) yield break;
            EnsureAudio(cam);
            Build(cam.transform);

            _lamp = FindFirstObjectByType<Flashlight>();
            _score = ScoreManager.Instance;
            if (_score != null && showRelics)
            {
                _score.ScoreChanged += OnScore;
                OnScore(_score.Score, _score.RequiredScore);
            }
            // IF the player arrives from another floor with the lamp THEN no "take the lamp" text, ELSE normal start text
            if (_lamp != null && _lamp.PickedUp) _lampWasPicked = true;
            else if (!string.IsNullOrEmpty(startObjective)) SetObjective(startObjective, startObjectiveSeconds);
            // the map: the given floor renderer, ELSE (manor floor) the whole house
            if (mapArea != null) BuildMap(_root.transform, mapArea.bounds);
            else if (autoMap && gameObject.scene.name.StartsWith("Manor_") && HouseBounds(out var house))
            {
                if (relicsRoot == null) { var r = GameObject.Find("Reliques"); if (r != null) relicsRoot = r.transform; }
                BuildMap(_root.transform, house);
            }
        }

        private void OnScore(int score, int required)
        {
            if (_relics != null) _relics.text = string.Format(relicsFormat, score, required);
        }

        private void Update()
        {
            if (_objective == null) return;
            UpdateMap();
            UpdateFlash();

            // IF the demon is talking THEN no objective text over its subtitles
            if (_demon == null) _demon = FindFirstObjectByType<DemonIntro>();
            if (_demon != null && _demon.IsPlaying && _objective.text.Length > 0) { _objective.text = ""; _objectiveUntil = -1f; }

            if (_objectiveUntil > 0f && Time.time > _objectiveUntil)
            {
                _objective.text = "";
                _objectiveUntil = -1f;
            }

            if (_lamp == null) { if (_battery != null) _battery.text = ""; return; }

            // IF the lamp was just taken THEN change the objective
            if (!_lampWasPicked && _lamp.PickedUp)
            {
                _lampWasPicked = true;
                if (!string.IsNullOrEmpty(afterLampObjective) && (_score == null || !_score.HasEnough)) SetObjective(afterLampObjective, afterLampSeconds);
            }

            if (_battery == null || !showBattery) return;
            if (!_lamp.PickedUp) { _battery.text = ""; return; }

            float s = Mathf.Max(0f, _lamp.SecondsLeft);
            // IF the battery is empty THEN the death sequence takes over: hide the HUD
            if (s <= 0f) { Hide(); return; }
            int sec = Mathf.CeilToInt(s);
            _battery.text = string.Format(batteryFormat, sec / 60, sec % 60) + (_lamp.IsOn ? "" : "  (off)");
            if (s <= warningSeconds)
            {
                bool blink = s <= 10f && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
                _battery.color = blink ? new Color(1f, 0.2f, 0.2f, 0.35f) : new Color(1f, 0.2f, 0.2f);
            }
            else _battery.color = new Color(1f, 0.92f, 0.75f);
        }

        private void UpdateFlash()
        {
            if (_flash == null || _flash.text.Length == 0) return;
            float left = _flashUntil - Time.time;
            // IF the time is over THEN clear the text, ELSE fade out during the last second
            if (left <= 0f) { _flash.text = ""; return; }
            var c = _flash.color;
            c.a = Mathf.Clamp01(left);
            _flash.color = c;
            _flash.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Clamp01((left - _flashSeconds + 0.25f) / 0.25f));
        }

        private void Build(Transform cam)
        {
            var go = new GameObject("HUD (runtime)");
            _root = go;
            go.layer = 5; // UI
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0f, distance);
            go.transform.localRotation = Quaternion.identity;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 90;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1800f, 1400f);
            go.transform.localScale = Vector3.one * 0.001f * (distance / 1.2f);

            if (showRelics) _relics = MakeText(go.transform, "Relics", new Vector2(-560f, 540f), TextAlignmentOptions.Left, 38f);
            if (showBattery) _battery = MakeText(go.transform, "Battery", new Vector2(560f, 540f), TextAlignmentOptions.Right, 38f);
            _objective = MakeText(go.transform, "Objective", new Vector2(0f, -330f), TextAlignmentOptions.Center, 38f);
            _objective.rectTransform.sizeDelta = new Vector2(700f, 140f);
            _flash = MakeText(go.transform, "Flash", new Vector2(0f, 160f), TextAlignmentOptions.Center, 72f);
            _flash.rectTransform.sizeDelta = new Vector2(900f, 120f);
            _flash.fontStyle = FontStyles.Bold;
            _flash.text = "";
        }

        /// IF the active camera has no working AudioListener THEN add one, ELSE keep it (no listener = no sound at all).
        private static void EnsureAudio(Camera cam)
        {
            AudioListener.pause = false;
            if (AudioListener.volume <= 0.01f) AudioListener.volume = 1f;
            var listener = cam.GetComponent<AudioListener>();
            if (listener == null) listener = cam.gameObject.AddComponent<AudioListener>();
            listener.enabled = true;
            foreach (var other in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (other != listener) other.enabled = false; // only one listener
        }

        // ---------- mini-map ----------

        private Material OverlayUI()
        {
            if (_overlayUI == null)
            {
                _overlayUI = new Material(Canvas.GetDefaultCanvasMaterial());
                _overlayUI.SetFloat("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            return _overlayUI;
        }

        // the walls of the manor floor ("Manoir"), without the stairs going up/down out of the floor
        private static bool HouseBounds(out Bounds b)
        {
            b = new Bounds();
            var root = GameObject.Find("Manoir");
            if (root == null) return false;
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.bounds.size.magnitude > 60f) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return false;
            // floor level of the storey: the lowest point of the house on this floor (not the stairs going down)
            var floor = new Bounds(new Vector3(b.center.x, 0f, b.center.z), new Vector3(b.size.x, 0.2f, b.size.z));
            b = floor;
            return true;
        }

        private void BuildMap(Transform parent, Bounds area)
        {
            _mapBounds = area;
            float w = _mapBounds.size.x, d = _mapBounds.size.z;
            float k = mapSize / Mathf.Max(w, d);
            Vector2 size = new Vector2(w * k, d * k);

            // floor plan: a cell is a wall / big furniture IF something blocks it at chest height, ELSE floor
            int nx = Mathf.Clamp(Mathf.CeilToInt(w / mapCellSize), 8, 256);
            int nz = Mathf.Clamp(Mathf.CeilToInt(d / mapCellSize), 8, 256);
            var tex = new Texture2D(nx, nz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var hits = new Collider[16];
            float y = _mapBounds.max.y + 1.3f;
            var half = new Vector3(w / nx * 0.5f, 0.25f, d / nz * 0.5f);
            var floorCol = new Color(0.78f, 0.72f, 0.6f, 0.55f);
            var wallCol = new Color(0.05f, 0.05f, 0.05f, 0.8f);
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    var c = new Vector3(_mapBounds.min.x + (ix + 0.5f) * w / nx, y, _mapBounds.min.z + (iz + 0.5f) * d / nz);
                    int n = Physics.OverlapBoxNonAlloc(c, half, hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int i = 0; i < n && !blocked; i++)
                        if (!(hits[i] is CharacterController) && hits[i].attachedRigidbody == null) blocked = true;
                    tex.SetPixel(ix, iz, blocked ? wallCol : floorCol);
                }
            tex.Apply();

            var mapGo = new GameObject("Map");
            mapGo.layer = 5;
            mapGo.transform.SetParent(parent, false);
            var raw = mapGo.AddComponent<RawImage>();
            raw.texture = tex;
            raw.material = OverlayUI();
            raw.raycastTarget = false;
            _map = raw.rectTransform;
            _map.sizeDelta = size;
            _map.anchoredPosition = mapPosition; // bottom-left: away from the texts in the middle and Sucena's HUD
            mapGo.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            if (relicsRoot != null)
                foreach (Transform r in relicsRoot)
                {
                    var dot = MakeDot(_map, "Relic", new Color(1f, 0.8f, 0.2f), 13f);
                    dot.gameObject.name = r.GetInstanceID().ToString();
                    _relicDots.Add(dot);
                }
            // the painting of the floor (quiz): a purple rectangle along its wall
            foreach (var quiz in FindObjectsByType<PaintingQuiz>(FindObjectsSortMode.None))
            {
                Bounds pb = new Bounds(quiz.transform.position, Vector3.zero);
                foreach (var r in quiz.GetComponentsInChildren<Renderer>()) pb.Encapsulate(r.bounds);
                // IF the painting is wider along X THEN the rectangle lies along X, ELSE along Z
                bool alongX = pb.size.x >= pb.size.z;
                var rect = MakeDot(_map, "Painting", new Color(0.75f, 0.3f, 1f), 1f);
                rect.sizeDelta = alongX ? new Vector2(18f, 7f) : new Vector2(7f, 18f);
                rect.anchoredPosition = ToMap(pb.center);
                rect.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            }
            _playerArrow = MakeDot(_map, "Facing", Color.white, 4f);
            _playerArrow.sizeDelta = new Vector2(4f, 20f);
            _playerArrow.pivot = new Vector2(0.5f, 0f);
            _playerDot = MakeDot(_map, "Player", new Color(0.3f, 0.85f, 1f), 14f);
        }

        private RectTransform MakeDot(Transform parent, string name, Color color, float size)
        {
            var go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.material = OverlayUI();
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        private Vector2 ToMap(Vector3 world)
        {
            float u = Mathf.InverseLerp(_mapBounds.min.x, _mapBounds.max.x, world.x) - 0.5f;
            float v = Mathf.InverseLerp(_mapBounds.min.z, _mapBounds.max.z, world.z) - 0.5f;
            return new Vector2(u * _map.sizeDelta.x, v * _map.sizeDelta.y);
        }

        private void UpdateMap()
        {
            if (_map == null) return;
            bool hidden = MapHidden || MonsterBase.AnyCatching; // no map over a screamer
            if (_map.gameObject.activeSelf == hidden) _map.gameObject.SetActive(!hidden);
            if (hidden) return;
            var cam = Camera.main;
            if (cam != null)
            {
                _playerDot.anchoredPosition = ToMap(cam.transform.position);
                _playerArrow.anchoredPosition = _playerDot.anchoredPosition;
                Vector3 f = cam.transform.forward;
                _playerArrow.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
            }
            // IF a relic still exists THEN show its dot, ELSE hide it
            int i = 0;
            if (relicsRoot != null)
                foreach (Transform r in relicsRoot)
                {
                    if (i >= _relicDots.Count) break;
                    bool visible = r.gameObject.activeInHierarchy;
                    _relicDots[i].gameObject.SetActive(visible);
                    if (visible) _relicDots[i].anchoredPosition = ToMap(r.position);
                    i++;
                }
            for (; i < _relicDots.Count; i++) _relicDots[i].gameObject.SetActive(false);
        }

        private static TMP_Text MakeText(Transform parent, string name, Vector2 pos, TextAlignmentOptions align, float size)
        {
            var go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.sizeDelta = new Vector2(420f, 60f);
            t.rectTransform.anchoredPosition = pos;
            t.alignment = align;
            t.fontSize = size;
            t.color = new Color(1f, 0.92f, 0.75f);
            t.text = "";
            t.raycastTarget = false;
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color32(0, 0, 0, 255);
            // always on top: walls closer than the HUD do not hide it
            var m = new Material(t.fontSharedMaterial);
            m.SetFloat("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            t.fontSharedMaterial = m;
            return t;
        }
    }
}
