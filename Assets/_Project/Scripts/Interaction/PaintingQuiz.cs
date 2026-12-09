using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace LastLight
{
    /// <summary>
    /// Famous painting on a wall. The player interacts with it (VR: grip near the frame; PC: E while aiming at it):
    /// a quiz opens, "Which country does this painting come from?", 4 answers (the right country + 3 at random).
    /// IF the answer is right THEN +1 battery cell for the flashlight, ELSE nothing; then a fun fact
    /// (painter, origin, where the country is, the university of the project in that country).
    /// Each painting can be answered once per game. The monsters wait while the quiz is open.
    /// </summary>
    public class PaintingQuiz : MonoBehaviour, IDesktopInteractable
    {
        [SerializeField] private string paintingTitle = "Mona Lisa";
        [SerializeField] private string painter = "Leonardo da Vinci";
        [SerializeField] private string country = "France";
        [TextArea(3, 8)]
        [SerializeField] private string funFact = "";
        [Tooltip("Battery cells given for a right answer (the gauge has 4).")]
        [SerializeField] private int bonusCells = 1;
        [Tooltip("The quiz closes if the player walks further than this (m).")]
        [SerializeField] private float closeDistance = 4f;

        /// <summary>Countries of the project's universities: the wrong answers are taken from here.</summary>
        public static readonly string[] Countries = { "France", "Norway", "Germany", "Hungary", "Sweden", "Portugal", "Spain", "Serbia" };

        /// <summary>True while a quiz is on screen (the monsters wait).</summary>
        public static bool IsOpen => s_open != null;

        private static PaintingQuiz s_open;
        private static readonly HashSet<string> s_answered = new HashSet<string>();

        private XRBaseInteractable _interactable;
        private GameObject _panel;
        private TMP_Text _title, _body;
        private readonly List<Button> _buttons = new List<Button>();
        private readonly List<TMP_Text> _labels = new List<TMP_Text>();
        private string[] _choices;
        private bool _showingResult;
        private float _openedAt;
        private Vector3 _panelScale;

        public string DesktopHint => s_answered.Contains(paintingTitle) ? "E: see the painting again" : "E: painting quiz";

        public void DesktopInteract() => Toggle();

        private void Awake()
        {
            _interactable = GetComponent<XRBaseInteractable>();
        }

        private void OnEnable()
        {
            if (_interactable != null) _interactable.selectEntered.AddListener(OnSelected);
        }

        private void OnDisable()
        {
            if (_interactable != null) _interactable.selectEntered.RemoveListener(OnSelected);
            Close();
        }

        private void OnSelected(SelectEnterEventArgs args) => Toggle();

        private void Toggle()
        {
            if (s_open == this) { Close(); return; }
            if (s_open != null) s_open.Close();
            Open();
        }

        // ---------------- quiz ----------------

        private void Open()
        {
            var cam = Camera.main;
            if (cam == null) return;
            UIEventSystem.Ensure();
            if (_panel == null) Build();
            s_open = this;
            _openedAt = Time.time;

            // in front of the eyes, facing the player
            Vector3 flat = cam.transform.forward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            flat.Normalize();
            // IF a wall (the painting's wall) is closer than 1.1 m THEN the panel comes closer, just in front of it
            // (never inside the wall), and gets smaller so it keeps the same size in the view
            if (_panelScale == Vector3.zero) _panelScale = _panel.transform.localScale;
            float d = 1.1f;
            Vector3 eye = cam.transform.position - Vector3.up * 0.05f;
            foreach (var hit in Physics.RaycastAll(eye, flat, 1.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<CharacterController>() != null) continue; // the player
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) continue;             // small props
                d = Mathf.Min(d, Mathf.Max(0.3f, hit.distance - 0.12f));
            }
            _panel.transform.position = eye + flat * d;
            _panel.transform.rotation = Quaternion.LookRotation(flat);
            _panel.transform.localScale = _panelScale * (d / 1.1f);
            _panel.GetComponent<Canvas>().worldCamera = cam;
            _panel.SetActive(true);

            // IF already answered THEN show the fun fact again, ELSE ask the question
            if (s_answered.Contains(paintingTitle)) ShowResult(null);
            else AskQuestion();
        }

        private void AskQuestion()
        {
            _showingResult = false;
            var wrong = new List<string>();
            foreach (var c in Countries) if (c != country) wrong.Add(c);
            Shuffle(wrong);
            var all = new List<string> { country, wrong[0], wrong[1], wrong[2] };
            Shuffle(all);
            _choices = all.ToArray();

            _title.text = $"<b>{paintingTitle}</b>";
            _body.text = "Which country does this painting come from?";
            for (int i = 0; i < _buttons.Count; i++)
            {
                _buttons[i].gameObject.SetActive(true);
                _labels[i].text = $"{i + 1}.  {_choices[i]}";
            }
        }

        private void Answer(int index)
        {
            if (_showingResult || _choices == null || index < 0 || index >= _choices.Length) return;
            bool right = _choices[index] == country;
            s_answered.Add(paintingTitle);
            if (right)
            {
                var lamp = PlayerTracker.Lamp;
                if (lamp != null) lamp.AddCells(bonusCells);
                GameHUD.Flash($"+{bonusCells * 25}% battery", new Color(0.45f, 1f, 0.5f), 3f);
            }
            ShowResult(right);
        }

        /// right: true = good answer, false = wrong, null = already answered before.
        private void ShowResult(bool? right)
        {
            _showingResult = true;
            string head;
            if (right == true) head = $"<color=#6cff7a><b>Right answer!</b></color>  +{bonusCells * 25}% battery for the flashlight";
            else if (right == false) head = $"<color=#ff6a5a><b>Wrong answer...</b></color>  It was: <b>{country}</b>";
            else head = $"Country: <b>{country}</b>";
            _title.text = $"<b>{paintingTitle}</b>  —  {painter}";
            _body.text = head + "\n\n<size=80%>" + funFact + "</size>";
            for (int i = 0; i < _buttons.Count; i++)
            {
                bool closeButton = i == 0;
                _buttons[i].gameObject.SetActive(closeButton);
                if (closeButton) _labels[i].text = "1.  Close";
            }
        }

        private void Close()
        {
            if (_panel != null) _panel.SetActive(false);
            if (s_open == this) s_open = null;
        }

        private void Update()
        {
            if (s_open != this) return;
            var cam = Camera.main;
            // IF the player walks away THEN the quiz closes
            if (cam == null || Vector3.Distance(cam.transform.position, transform.position) > closeDistance) { Close(); return; }

            // PC: keys 1-4 (Escape closes)
            var kb = Keyboard.current;
            if (kb == null || Time.time - _openedAt < 0.15f) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            for (int i = 0; i < 4; i++)
            {
                if (!kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && !kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) continue;
                if (_showingResult) { if (i == 0) Close(); }
                else Answer(i);
                return;
            }
        }

        private void OnClick(int index)
        {
            if (_showingResult) { if (index == 0) Close(); }
            else Answer(index);
        }

        private static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // ---------------- panel ----------------

        private void Build()
        {
            _panel = new GameObject("Quiz Panel (" + paintingTitle + ")");
            _panel.layer = 5;
            var canvas = _panel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 150;
            _panel.AddComponent<GraphicRaycaster>();
            _panel.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)_panel.transform;
            rt.sizeDelta = new Vector2(900f, 760f);
            _panel.transform.localScale = Vector3.one * 0.001f;

            var border = _panel.AddComponent<Image>();
            border.color = new Color(0.75f, 0.55f, 0.3f, 0.95f);
            var bg = new GameObject("Fond", typeof(RectTransform)).AddComponent<Image>();
            bg.gameObject.layer = 5;
            bg.transform.SetParent(_panel.transform, false);
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.one * 5f;
            bg.rectTransform.offsetMax = Vector2.one * -5f;
            bg.color = new Color(0.04f, 0.03f, 0.03f, 0.96f);
            bg.raycastTarget = false;

            _title = MakeText(_panel.transform, 40f, new Color(1f, 0.85f, 0.55f), new Vector2(840f, 70f), new Vector2(0f, 330f));
            _body = MakeText(_panel.transform, 34f, new Color(0.95f, 0.92f, 0.85f), new Vector2(840f, 400f), new Vector2(0f, 90f));
            _body.alignment = TextAlignmentOptions.Top;

            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var b = new GameObject("Réponse " + (i + 1));
                b.layer = 5;
                b.transform.SetParent(_panel.transform, false);
                var img = b.AddComponent<Image>();
                img.color = new Color(0.25f, 0.2f, 0.18f, 1f);
                var button = b.AddComponent<Button>();
                button.targetGraphic = img;
                var colors = button.colors;
                colors.highlightedColor = new Color(0.55f, 0.42f, 0.25f);
                button.colors = colors;
                button.onClick.AddListener(() => OnClick(index));
                var brt = (RectTransform)b.transform;
                brt.sizeDelta = new Vector2(400f, 70f);
                brt.anchoredPosition = new Vector2(i % 2 == 0 ? -210f : 210f, i < 2 ? -170f : -260f);
                var label = MakeText(b.transform, 34f, Color.white, brt.sizeDelta, Vector2.zero);
                _buttons.Add(button);
                _labels.Add(label);
            }
            _panel.SetActive(false);
        }

        private static TMP_Text MakeText(Transform parent, float size, Color color, Vector2 box, Vector2 pos)
        {
            var go = new GameObject("Text");
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = box;
            t.rectTransform.anchoredPosition = pos;
            return t;
        }

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
            if (s_open == this) s_open = null;
        }
    }
}
