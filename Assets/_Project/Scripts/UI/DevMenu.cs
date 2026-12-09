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
                new Entry { label = "Monster speed", action = OpenSpeed },
                new Entry { label = "Show / hide map", action = () => { GameHUD.MapHidden = !GameHUD.MapHidden; Messages.Show(GameHUD.MapHidden ? "Map hidden" : "Map shown"); } },
                new Entry { label = "Close", action = Close },
            };
            SceneManager.sceneLoaded += (s, m) => Close();
        }

        private void Update()
        {
            if (!Enabled) { if (_open || _speedOpen) Close(); return; }

            if (OpenPressed()) { if (_open || _speedOpen) Close(); else Open(); }
            if (_speedOpen) { UpdateSpeedKeys(); return; }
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
            if (_speedPanel != null) _speedPanel.SetActive(false);
            _open = false;
            _speedOpen = false;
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

        // ---------------- monster speed panel ----------------
        // One bar for all the monsters + one bar per monster. Real speed = normal x all x its own.
        // PC: Up/Down = choose a line, Left/Right = -/+ 0.1, Backspace = back to the menu.

        private GameObject _speedPanel;
        private bool _speedOpen;
        private int _speedRow;
        private readonly System.Collections.Generic.List<Slider> _sliders = new System.Collections.Generic.List<Slider>();
        private readonly System.Collections.Generic.List<TMP_Text> _sliderValues = new System.Collections.Generic.List<TMP_Text>();
        private readonly System.Collections.Generic.List<Image> _rowBacks = new System.Collections.Generic.List<Image>();
        private bool _refreshing;

        private const float SpeedStep = 0.1f;

        private static string RowName(int row) => row == 0 ? "All monsters" : MonsterSpeed.Names[row - 1];

        private static float GetRow(int row) => row == 0 ? MonsterSpeed.All : MonsterSpeed.Get(MonsterSpeed.Names[row - 1]);

        private static void SetRow(int row, float value)
        {
            value = Mathf.Round(value * 10f) / 10f;
            if (row == 0) MonsterSpeed.All = value;
            else MonsterSpeed.Set(MonsterSpeed.Names[row - 1], value);
        }

        private static int RowCount => 1 + MonsterSpeed.Names.Length;

        private void OpenSpeed()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 pos = _panel != null ? _panel.transform.position : cam.transform.position + cam.transform.forward * 1.2f;
            Quaternion rot = _panel != null ? _panel.transform.rotation : Quaternion.LookRotation(cam.transform.forward);
            Close();
            UIEventSystem.Ensure();
            if (_speedPanel == null) BuildSpeed();
            _speedPanel.transform.SetPositionAndRotation(pos, rot);
            _speedPanel.GetComponent<Canvas>().worldCamera = cam;
            _speedPanel.SetActive(true);
            _speedOpen = true;
            RefreshSpeed();
        }

        private void BackToMenu()
        {
            Close();
            Open();
        }

        private void UpdateSpeedKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.backspaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { BackToMenu(); return; }
            if (kb.upArrowKey.wasPressedThisFrame) _speedRow = (_speedRow + RowCount - 1) % RowCount;
            if (kb.downArrowKey.wasPressedThisFrame) _speedRow = (_speedRow + 1) % RowCount;
            if (kb.leftArrowKey.wasPressedThisFrame) SetRow(_speedRow, GetRow(_speedRow) - SpeedStep);
            if (kb.rightArrowKey.wasPressedThisFrame) SetRow(_speedRow, GetRow(_speedRow) + SpeedStep);
            if (kb.digit0Key.wasPressedThisFrame) { for (int r = 0; r < RowCount; r++) SetRow(r, 1f); }
            RefreshSpeed();
        }

        private void RefreshSpeed()
        {
            _refreshing = true;
            for (int r = 0; r < _sliders.Count; r++)
            {
                float v = GetRow(r);
                _sliders[r].SetValueWithoutNotify(v);
                string real = r == 0 ? "" : $"   <size=75%>(real x{MonsterSpeed.All * v:0.0})</size>";
                _sliderValues[r].text = $"x{v:0.0}{real}";
                _rowBacks[r].color = r == _speedRow ? new Color(0.45f, 0.33f, 0.18f, 1f) : new Color(0.16f, 0.13f, 0.12f, 1f);
            }
            _refreshing = false;
        }

        private void BuildSpeed()
        {
            _speedPanel = new GameObject("Dev Menu Speed Panel");
            _speedPanel.transform.SetParent(transform, false);
            _speedPanel.layer = 5;
            var canvas = _speedPanel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            _speedPanel.AddComponent<GraphicRaycaster>();
            _speedPanel.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)_speedPanel.transform;
            float h = 260f + RowCount * 95f;
            rt.sizeDelta = new Vector2(900f, h);
            _speedPanel.transform.localScale = Vector3.one * 0.0012f;
            _speedPanel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.88f);

            var title = MakeText(_speedPanel.transform, "MONSTER SPEED", 40f, new Color(1f, 0.8f, 0.3f));
            title.rectTransform.anchoredPosition = new Vector2(0f, h / 2f - 45f);
            var help = MakeText(_speedPanel.transform, "PC: up/down arrows = row, left/right = -/+, 0 = all at x1, Backspace = menu\n" +
                "<size=80%>Xenomorph phase 2 (radio out of battery): not affected</size>", 24f, new Color(0.8f, 0.8f, 0.8f));
            help.rectTransform.sizeDelta = new Vector2(860f, 70f);
            help.rectTransform.anchoredPosition = new Vector2(0f, h / 2f - 105f);

            for (int r = 0; r < RowCount; r++)
            {
                int row = r;
                float y = h / 2f - 190f - r * 95f;

                var line = new GameObject("Ligne " + RowName(r));
                line.layer = 5;
                line.transform.SetParent(_speedPanel.transform, false);
                var back = line.AddComponent<Image>();
                back.raycastTarget = false;
                var lrt = (RectTransform)line.transform;
                lrt.sizeDelta = new Vector2(860f, 84f);
                lrt.anchoredPosition = new Vector2(0f, y);
                _rowBacks.Add(back);

                var label = MakeText(line.transform, RowName(r), 30f, r == 0 ? new Color(1f, 0.85f, 0.5f) : Color.white);
                label.alignment = TextAlignmentOptions.Left;
                label.rectTransform.sizeDelta = new Vector2(250f, 60f);
                label.rectTransform.anchoredPosition = new Vector2(-290f, 0f);

                MakeSmallButton(line.transform, "-", new Vector2(-120f, 0f), () => { SetRow(row, GetRow(row) - SpeedStep); _speedRow = row; RefreshSpeed(); });
                var slider = MakeSlider(line.transform, new Vector2(60f, 0f), new Vector2(280f, 30f));
                slider.onValueChanged.AddListener(v => { if (_refreshing) return; SetRow(row, v); _speedRow = row; RefreshSpeed(); });
                _sliders.Add(slider);
                MakeSmallButton(line.transform, "+", new Vector2(240f, 0f), () => { SetRow(row, GetRow(row) + SpeedStep); _speedRow = row; RefreshSpeed(); });

                var value = MakeText(line.transform, "x1.0", 28f, Color.white);
                value.alignment = TextAlignmentOptions.Left;
                value.rectTransform.sizeDelta = new Vector2(150f, 60f);
                value.rectTransform.anchoredPosition = new Vector2(370f, 0f);
                _sliderValues.Add(value);
            }

            var all1 = MakeSmallButton(_speedPanel.transform, "All at x1", new Vector2(-150f, -h / 2f + 55f),
                () => { for (int r = 0; r < RowCount; r++) SetRow(r, 1f); RefreshSpeed(); });
            ((RectTransform)all1.transform).sizeDelta = new Vector2(240f, 60f);
            var back2 = MakeSmallButton(_speedPanel.transform, "Back", new Vector2(150f, -h / 2f + 55f), BackToMenu);
            ((RectTransform)back2.transform).sizeDelta = new Vector2(240f, 60f);
            _speedPanel.SetActive(false);
        }

        private static Button MakeSmallButton(Transform parent, string text, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var b = new GameObject("Bouton " + text);
            b.layer = 5;
            b.transform.SetParent(parent, false);
            var img = b.AddComponent<Image>();
            img.color = new Color(0.3f, 0.24f, 0.2f, 1f);
            var button = b.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(onClick);
            var brt = (RectTransform)b.transform;
            brt.sizeDelta = new Vector2(60f, 60f);
            brt.anchoredPosition = pos;
            var t = MakeText(b.transform, text, 34f, Color.white);
            t.rectTransform.sizeDelta = brt.sizeDelta;
            return button;
        }

        // a plain uGUI slider built in code (background, fill, handle)
        private static Slider MakeSlider(Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Barre de vitesse", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            var bg = Child(go.transform, "Fond", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.08f, 0.08f, 1f);

            var fillArea = Child(go.transform, "Zone", Vector2.zero, Vector2.one);
            var fill = Child(fillArea, "Remplissage", Vector2.zero, new Vector2(0f, 1f)).gameObject.AddComponent<Image>();
            fill.color = new Color(0.95f, 0.65f, 0.25f, 1f);

            var handleArea = Child(go.transform, "Zone poignée", Vector2.zero, Vector2.one);
            var handleRt = Child(handleArea, "Poignée", Vector2.zero, new Vector2(0f, 1f));
            handleRt.sizeDelta = new Vector2(30f, 20f);
            var handle = handleRt.gameObject.AddComponent<Image>();
            handle.color = Color.white;

            var slider = go.AddComponent<Slider>();
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = handleRt;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = MonsterSpeed.Min;
            slider.maxValue = MonsterSpeed.Max;
            slider.value = 1f;
            return slider;
        }

        private static RectTransform Child(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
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
