using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace LastLight
{
    /// <summary>
    /// Map of the current floor, bottom left of the gameplay UI (GameplayUI.uxml, PC and VR):
    /// floor plan (made at the start of the floor by casting rays down), the relics still to find (gold dots),
    /// the player's arrow (turns with the head: compass) and N at the top (north up). Only in the manor floors.
    /// Added automatically by GameplayUIController.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MinimapUI : MonoBehaviour
    {
        [Tooltip("Metres shown across the map.")]
        [SerializeField] private float viewMeters = 22f;
        [Tooltip("Size of the map, fraction of the UI height.")]
        [Range(0.15f, 0.5f)] [SerializeField] private float sizeOfHeight = 0.32f;
        [Tooltip("Size of a cell of the plan (m).")]
        [SerializeField] private float cell = 0.25f;

        private static readonly Color FloorColor = new Color(0.72f, 0.66f, 0.55f, 0.9f);
        private static readonly Color WallColor = new Color(0.12f, 0.1f, 0.08f, 0.95f);
        private static readonly Color RelicColor = new Color(1f, 0.8f, 0.25f, 1f);

        private VisualElement _frame, _map, _player, _relicLayer;
        private Label _title, _north;
        private readonly List<(Collectible relic, VisualElement dot)> _relics = new List<(Collectible, VisualElement)>();
        private Texture2D _plan;
        private Rect _planRect; // x/z min, width/height in metres
        private float _floorY;
        private bool _ready;
        private float _nextRelicScan;
        private Coroutine _building;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;
            root.Q("Minimap")?.RemoveFromHierarchy();

            _frame = new VisualElement { name = "Minimap", pickingMode = PickingMode.Ignore };
            var f = _frame.style;
            f.position = Position.Absolute;
            f.left = Length.Percent(3);
            f.bottom = Length.Percent(4);
            f.overflow = Overflow.Hidden;
            f.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            f.borderTopLeftRadius = f.borderTopRightRadius = f.borderBottomLeftRadius = f.borderBottomRightRadius = 8;
            f.borderTopWidth = f.borderBottomWidth = f.borderLeftWidth = f.borderRightWidth = 2;
            f.borderTopColor = f.borderBottomColor = f.borderLeftColor = f.borderRightColor = new Color(0.75f, 0.6f, 0.35f, 0.9f);
            f.display = DisplayStyle.None;

            _map = new VisualElement { name = "MinimapPlan", pickingMode = PickingMode.Ignore };
            _map.style.position = Position.Absolute;
            _frame.Add(_map);

            _relicLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            _relicLayer.style.position = Position.Absolute;
            _relicLayer.style.left = _relicLayer.style.top = 0;
            _relicLayer.style.right = _relicLayer.style.bottom = 0;
            _frame.Add(_relicLayer);

            _player = new VisualElement { name = "MinimapPlayer", pickingMode = PickingMode.Ignore };
            _player.style.position = Position.Absolute;
            _player.style.backgroundImage = new StyleBackground(ArrowTexture());
            _frame.Add(_player);

            _north = new Label("N") { pickingMode = PickingMode.Ignore };
            _north.style.position = Position.Absolute;
            _north.style.top = 0;
            _north.style.left = 0;
            _north.style.right = 0;
            _north.style.unityTextAlign = TextAnchor.UpperCenter;
            _north.style.color = new Color(1f, 0.35f, 0.3f);
            _north.style.fontSize = 16;
            _frame.Add(_north);

            _title = new Label("") { pickingMode = PickingMode.Ignore };
            _title.style.position = Position.Absolute;
            _title.style.bottom = 0;
            _title.style.left = 0;
            _title.style.right = 0;
            _title.style.unityTextAlign = TextAnchor.LowerCenter;
            _title.style.color = Color.white;
            _title.style.fontSize = 14;
            _frame.Add(_title);

            root.Add(_frame);

            SceneManager.sceneLoaded += OnSceneLoaded;
            Rebuild();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _frame?.RemoveFromHierarchy();
            _frame = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) Rebuild();
        }

        private void Rebuild()
        {
            _ready = false;
            if (_building != null) StopCoroutine(_building);
            _building = StartCoroutine(Build());
        }

        private static string FloorName(string scene)
        {
            switch (scene)
            {
                case "Manor_GroundFloor": return "Ground floor";
                case "Manor_FirstFloor": return "Floor 1";
                case "Manor_SecondFloor": return "Floor 2";
                case "Manor_Attic": return "Attic";
                case "Manor_Basement": return "Basement";
                default: return null;
            }
        }

        // ---------------- floor plan ----------------

        private IEnumerator Build()
        {
            if (_frame == null) yield break;
            _frame.style.display = DisplayStyle.None;
            string floor = FloorName(SceneManager.GetActiveScene().name);
            if (floor == null) yield break; // only in the manor floors
            _title.text = floor;

            // wait until the player stands at the start of the floor
            yield return new WaitForSeconds(0.5f);
            var cam = Camera.main;
            while (cam == null) { yield return null; cam = Camera.main; }
            _floorY = cam.transform.position.y - 1.6f;
            if (Physics.Raycast(cam.transform.position, Vector3.down, out var down, 4f, ~0, QueryTriggerInteraction.Ignore))
                _floorY = down.point.y;

            // area of the floor: the colliders at this height
            bool any = false;
            var b = new Bounds();
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || !c.enabled) continue;
                var cb = c.bounds;
                if (cb.max.y < _floorY - 0.5f || cb.min.y > _floorY + 2.5f) continue;
                if (cb.size.x > 150f || cb.size.z > 150f) continue;
                if (!any) { b = cb; any = true; } else b.Encapsulate(cb);
            }
            if (!any) yield break;
            float w = Mathf.Min(b.size.x, 90f), h = Mathf.Min(b.size.z, 90f);
            _planRect = new Rect(b.center.x - w / 2f, b.center.z - h / 2f, w, h);
            int nx = Mathf.Max(2, Mathf.CeilToInt(w / cell)), nz = Mathf.Max(2, Mathf.CeilToInt(h / cell));

            if (_plan != null) Destroy(_plan);
            _plan = new Texture2D(nx, nz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Minimap " + floor };
            var px = new Color32[nx * nz];
            var hits = new RaycastHit[8];
            int done = 0;
            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    var p = new Vector3(_planRect.xMin + (x + 0.5f) * cell, _floorY + 1.8f, _planRect.yMin + (z + 0.5f) * cell);
                    px[z * nx + x] = Sample(p, hits);
                }
                done += nx;
                if (done > 3000) { done = 0; yield return null; } // spread over a few frames (no hitch on the Quest)
            }
            _plan.SetPixels32(px);
            _plan.Apply();
            _map.style.backgroundImage = new StyleBackground(_plan);

            ScanRelics();
            _ready = true;
            _frame.style.display = DisplayStyle.Flex;
            _building = null;
        }

        /// <summary>One cell: floor (light), wall / furniture (dark) or nothing (transparent).</summary>
        private Color32 Sample(Vector3 top, RaycastHit[] hits)
        {
            int n = Physics.RaycastNonAlloc(top, Vector3.down, hits, 2.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var col = hits[i].collider;
                if (Ignored(col)) continue;
                if (hits[i].point.y > best) best = hits[i].point.y;
            }
            if (float.IsNegativeInfinity(best)) return new Color32(0, 0, 0, 0);
            if (best > _floorY + 0.35f) return WallColor;
            if (best < _floorY - 0.6f) return new Color32(0, 0, 0, 0); // a hole (stairwell)
            return FloorColor;
        }

        private static bool Ignored(Collider c)
        {
            // things that move / that the player takes / the player and the monsters are not part of the plan
            if (c.GetComponentInParent<CharacterController>() != null) return true;
            if (c.GetComponentInParent<Collectible>() != null) return true;
            if (c.GetComponentInParent<Door>() != null) return true;
            if (c.GetComponentInParent<NavMeshAgent>() != null) return true;
            var rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return true;
            return false;
        }

        // ---------------- relics ----------------

        private void ScanRelics()
        {
            foreach (var (_, dot) in _relics) dot.RemoveFromHierarchy();
            _relics.Clear();
            foreach (var r in FindObjectsByType<Collectible>(FindObjectsSortMode.None))
            {
                if (r.isActiveAndEnabled == false) continue;
                if (Mathf.Abs(r.transform.position.y - _floorY) > 3f) continue;
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.style.position = Position.Absolute;
                dot.style.backgroundColor = RelicColor;
                dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 50;
                dot.style.borderTopWidth = dot.style.borderBottomWidth = dot.style.borderLeftWidth = dot.style.borderRightWidth = 1;
                dot.style.borderTopColor = dot.style.borderBottomColor = dot.style.borderLeftColor = dot.style.borderRightColor = new Color(0.3f, 0.15f, 0f);
                _relicLayer.Add(dot);
                _relics.Add((r, dot));
            }
            _nextRelicScan = Time.time + 2f;
        }

        // ---------------- every frame ----------------

        private void LateUpdate()
        {
            if (!_ready || _frame == null) return;
            var cam = Camera.main;
            var root = _frame.parent;
            if (cam == null || root == null) return;

            float size = Mathf.Max(60f, root.resolvedStyle.height * sizeOfHeight);
            if (float.IsNaN(size)) return;
            _frame.style.width = size;
            _frame.style.height = size;
            float ppm = size / viewMeters;
            Vector3 me = cam.transform.position;
            float cx = size / 2f, cy = size / 2f;

            // plan: north (+Z) up, the player in the middle
            _map.style.left = cx + (_planRect.xMin - me.x) * ppm;
            _map.style.top = cy - (_planRect.yMax - me.z) * ppm;
            _map.style.width = _planRect.width * ppm;
            _map.style.height = _planRect.height * ppm;

            // player arrow = compass: turns with where the player looks
            float arrow = Mathf.Max(12f, size * 0.11f);
            _player.style.width = arrow;
            _player.style.height = arrow;
            _player.style.left = cx - arrow / 2f;
            _player.style.top = cy - arrow / 2f;
            Vector3 fwd = cam.transform.forward;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            _player.style.rotate = new Rotate(new Angle(yaw, AngleUnit.Degree));
            _north.style.fontSize = Mathf.Max(10f, size * 0.08f);
            _title.style.fontSize = Mathf.Max(9f, size * 0.065f);

            // relics still to find (taken ones disappear); outside the view: on the border, smaller
            if (Time.time > _nextRelicScan) ScanRelics();
            float dotSize = Mathf.Max(6f, size * 0.055f);
            float margin = dotSize * 0.6f;
            foreach (var (relic, dot) in _relics)
            {
                if (relic == null || !relic.isActiveAndEnabled) { dot.style.display = DisplayStyle.None; continue; }
                Vector3 d = relic.transform.position - me;
                float ux = cx + d.x * ppm, uy = cy - d.z * ppm;
                bool inside = ux > margin && ux < size - margin && uy > margin && uy < size - margin;
                float s = inside ? dotSize : dotSize * 0.7f;
                ux = Mathf.Clamp(ux, margin, size - margin);
                uy = Mathf.Clamp(uy, margin, size - margin);
                dot.style.display = DisplayStyle.Flex;
                dot.style.width = s;
                dot.style.height = s;
                dot.style.left = ux - s / 2f;
                dot.style.top = uy - s / 2f;
                dot.style.opacity = inside ? 1f : 0.6f;
            }
        }

        private static Texture2D _arrowTex;

        /// <summary>Red arrow pointing up, white outline.</summary>
        private static Texture2D ArrowTexture()
        {
            if (_arrowTex != null) return _arrowTex;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Minimap arrow" };
            Vector2 a = new Vector2(32f, 60f), b = new Vector2(8f, 6f), c = new Vector2(32f, 18f), d = new Vector2(56f, 6f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inArrow = InTri(p, a, b, c) || InTri(p, a, c, d);
                    float edge = Mathf.Min(Mathf.Min(DistSeg(p, a, b), DistSeg(p, b, c)), Mathf.Min(DistSeg(p, c, d), DistSeg(p, d, a)));
                    Color col = new Color(0, 0, 0, 0);
                    if (inArrow) col = edge < 3f ? Color.white : new Color(0.95f, 0.2f, 0.15f, 1f);
                    else if (edge < 1.5f) col = new Color(1f, 1f, 1f, 1f - edge / 1.5f);
                    tex.SetPixel(x, y, col);
                }
            tex.Apply();
            _arrowTex = tex;
            return tex;
        }

        private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
            return (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
