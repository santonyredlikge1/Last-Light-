using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace LastLight
{
    /// <summary>
    /// TEST MENU (only when "Dev Mode" is ticked in GameConfig).
    /// Left controller Menu button (or F1 on PC) opens a panel to jump to any floor with the lamp,
    /// take all the relics of the current floor, or refill the battery. Keys 1-9 also work on PC.
    /// </summary>
    public class DevMenu : MonoBehaviour
    {
        private static DevMenu s_instance;

        private GameObject _panel;
        private bool _open;

        private struct Entry { public string label; public System.Action action; }
        private Entry[] _entries;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (s_instance != null) return;
            var go = new GameObject("Dev Menu (tests)");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<DevMenu>();
        }

        private static bool Enabled
        {
            get
            {
                var cfg = Config;
                return cfg != null && cfg.devMode;
            }
        }

        /// The game settings of this scene (GameState first, else the ScoreManager: the village has no config on its GameState).
        private static GameConfig Config
        {
            get
            {
                var state = GameState.Instance;
                if (state != null && state.Config != null) return state.Config;
                var score = ScoreManager.Instance;
                return score != null ? score.Config : null;
            }
        }

        private void Awake()
        {
            _entries = new[]
            {
                new Entry { label = "Village", action = () => Go("VillageAbandonne", "", false) },
                new Entry { label = "Ground floor", action = () => Go("Manor_GroundFloor", "Spawn_FromAbove", true) },
                new Entry { label = "1st floor", action = () => Go("Manor_FirstFloor", "Spawn_FromBelow", true) },
                new Entry { label = "2nd floor", action = () => Go("Manor_SecondFloor", "Spawn_FromBelow", true) },
                new Entry { label = "Attic", action = () => Go("Manor_Attic", "Spawn_FromBelow", true) },
                new Entry { label = "Basement", action = () => Go("Manor_Basement", "Spawn_FromAbove", true) },
                new Entry { label = "Take all relics here", action = TakeAllRelics },
                new Entry { label = "Refill battery", action = RefillBattery },
                new Entry { label = "Close", action = Close },
            };
            SceneManager.sceneLoaded += (s, m) => Close();
        }

        private void Update()
        {
            if (!Enabled) { if (_open) Close(); return; }

            if (OpenPressed()) { if (_open) Close(); else Open(); }
            if (!_open) return;

            // PC: number keys
            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 0; i < _entries.Length && i < 9; i++)
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { _entries[i].action(); return; }
        }

        private static bool OpenPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) return true;
            var left = XRController.leftHand;
            if (left == null) return false;
            var menu = left.TryGetChildControl<ButtonControl>("menu") ?? left.TryGetChildControl<ButtonControl>("menuButton");
            return menu != null && menu.wasPressedThisFrame;
        }

        // ---------------- actions ----------------

        private void Go(string scene, string spawn, bool withLamp)
        {
            Close();
            if (withLamp)
            {
                var lamp = FindFirstObjectByType<Flashlight>();
                float full = Config != null ? Config.flashlightBatterySeconds : 360f;
                FloorTransition.SaveLamp();
                RunState.HasLamp = true;
                if (lamp == null || !lamp.PickedUp) { RunState.LampSeconds = full; RunState.LampOn = true; }
                if (RunState.LampHand == 0 && FindFirstObjectByType<DesktopPlayer>() == null) RunState.LampHand = 2; // VR: right hand
            }
            RunState.NextSpawn = spawn;
            var loader = FindFirstObjectByType<SceneLoader>();
            if (loader != null) loader.LoadScene(scene);
            else SceneManager.LoadScene(scene);
        }

        private void TakeAllRelics()
        {
            var goal = FloorGoal.Instance;
            var root = goal != null ? GameObject.Find("Reliques") : null;
            if (root == null) { Messages.Show("No relics on this floor"); return; }
            var relics = root.GetComponentsInChildren<Collectible>();
            foreach (var r in relics) r.Collect();
        }

        private void RefillBattery()
        {
            var lamp = FindFirstObjectByType<Flashlight>();
            if (lamp == null) return;
            float full = Config != null ? Config.flashlightBatterySeconds : 360f;
            lamp.SetBattery(full, true);
            Messages.Show("Battery refilled");
        }

        // ---------------- panel ----------------

        private void Open()
        {
            var cam = Camera.main;
            if (cam == null) return;
            UIEventSystem.Ensure();
            if (_panel == null) Build();
            Vector3 flat = cam.transform.forward; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            flat.Normalize();
            _panel.transform.position = cam.transform.position + flat * 1.2f + Vector3.up * 0.05f;
            _panel.transform.rotation = Quaternion.LookRotation(flat);
            var canvas = _panel.GetComponent<Canvas>();
            canvas.worldCamera = cam;
            _panel.SetActive(true);
            _open = true;
        }

        private void Close()
        {
            if (_panel != null) _panel.SetActive(false);
            _open = false;
        }

        private void Build()
        {
            _panel = new GameObject("Dev Menu Panel");
            _panel.transform.SetParent(transform, false);
            _panel.layer = 5;
            var canvas = _panel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            _panel.AddComponent<GraphicRaycaster>();
            _panel.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)_panel.transform;
            rt.sizeDelta = new Vector2(600f, 120f + _entries.Length * 70f);
            _panel.transform.localScale = Vector3.one * 0.0012f;

            var bg = _panel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.85f);

            var title = MakeText(_panel.transform, "TEST MENU (F1 / Menu)", 40f, new Color(1f, 0.8f, 0.3f));
            title.rectTransform.anchoredPosition = new Vector2(0f, rt.sizeDelta.y / 2f - 50f);

            for (int i = 0; i < _entries.Length; i++)
            {
                int index = i;
                var b = new GameObject("Button " + _entries[i].label);
                b.layer = 5;
                b.transform.SetParent(_panel.transform, false);
                var img = b.AddComponent<Image>();
                img.color = new Color(0.25f, 0.2f, 0.18f, 1f);
                var button = b.AddComponent<Button>();
                button.targetGraphic = img;
                button.onClick.AddListener(() => _entries[index].action());
                var brt = (RectTransform)b.transform;
                brt.sizeDelta = new Vector2(520f, 58f);
                brt.anchoredPosition = new Vector2(0f, rt.sizeDelta.y / 2f - 120f - i * 70f);
                var t = MakeText(b.transform, (i + 1) + ".  " + _entries[i].label, 32f, Color.white);
                t.rectTransform.sizeDelta = brt.sizeDelta;
            }
            _panel.SetActive(false);
        }

        private static TMP_Text MakeText(Transform parent, string text, float size, Color color)
        {
            var go = new GameObject("Text");
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(560f, 60f);
            return t;
        }
    }
}
