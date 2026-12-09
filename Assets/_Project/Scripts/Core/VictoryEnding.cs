using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// End of the game, when the EXIT door opens (ManorGoal calls Begin):
    ///  1. behind the door everything is black (a black room is built outside the door);
    ///  2. once the player has walked through, only the black room is drawn (even behind them),
    ///     sinister music for a few seconds;
    ///  3. BAM: lights, confetti, the four monsters dance (MonsterDance), victory screen and victory music;
    ///  4. after a while, the game starts again (scene "sceneAfterWin" of ManorGoal).
    /// Filled in by "Last Light > Fin du jeu > Préparer la fin" (prefabs, sounds, materials).
    /// </summary>
    public class VictoryEnding : MonoBehaviour
    {
        [Header("Monsters that dance (prefabs: model + MonsterDance)")]
        [SerializeField] private GameObject[] dancers;

        [Header("Sounds")]
        [SerializeField] private AudioClip sinisterMusic;
        [SerializeField] private AudioClip bamSound;
        [SerializeField] private AudioClip victoryMusic;
        [SerializeField] private float sinisterSeconds = 6f;
        [Tooltip("Tempo of the victory music: the monsters dance on it.")]
        [SerializeField] private float victoryBpm = 120f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.9f;

        [Header("Look")]
        [SerializeField] private Material blackMaterial;
        [SerializeField] private Material confettiMaterial;
        [Tooltip("Layer of everything in the final room (only this layer is drawn once the player is inside).")]
        [Range(8, 31)] [SerializeField] private int endingLayer = 30;
        [SerializeField] private Vector3 roomSize = new Vector3(12f, 4.5f, 14f);
        [Tooltip("Distance of the dancers from the player (m).")]
        [SerializeField] private float danceDistance = 4.5f;

        [Header("Victory screen")]
        [SerializeField] private string title = "YOU ESCAPED!";
        [SerializeField] private float partySeconds = 35f;

        public bool IsRunning { get; private set; }

        private Transform _room;
        private AudioSource _audio;
        private readonly List<Renderer> _hiddenOutside = new List<Renderer>();

        /// <summary>
        /// Starts the ending. door = the EXIT door (just opened), details = text under the title,
        /// sceneAfter = scene loaded at the end (empty = stay).
        /// </summary>
        public void Begin(Door door, string details, string sceneAfter)
        {
            if (IsRunning) return;
            IsRunning = true;
            StartCoroutine(Run(door, details, sceneAfter));
        }

        private IEnumerator Run(Door door, string details, string sceneAfter)
        {
            var cam = Camera.main;
            Transform doorT = door != null ? door.transform : transform;
            Vector3 doorPos = doorT.position;
            // "outside" = from the player through the door
            Vector3 outward = cam != null ? Flat(doorPos - cam.transform.position) : doorT.forward;
            float floorY = doorPos.y;

            BuildBlackRoom(doorPos, outward, floorY);
            GameHUD.SetObjective("");

            // 1. wait until the player has walked through the door
            while (cam == null || Vector3.Dot(cam.transform.position - doorPos, outward) < 0.9f)
            {
                cam = Camera.main;
                yield return null;
            }

            // 2. inside: only the black room is drawn, the lamp goes off, sinister music
            PlayerLock.Set(true);
            GameHUD.Hide();
            var lamp = FindFirstObjectByType<Flashlight>();
            if (lamp != null) lamp.SetOn(false);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.gameObject.layer != endingLayer) l.enabled = false;
            ShowOnlyEndingLayer(cam);
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            _audio.volume = musicVolume;
            if (sinisterMusic != null) _audio.PlayOneShot(sinisterMusic);
            yield return new WaitForSeconds(sinisterSeconds);

            // 3. BAM
            _audio.Stop();
            if (bamSound != null) _audio.PlayOneShot(bamSound, 1f);
            Vector3 eye = cam.transform.position;
            Vector3 look = Flat(cam.transform.forward);
            Vector3 stage = new Vector3(eye.x, floorY, eye.z) + look * danceDistance;

            RenderSettings.ambientLight = new Color(0.25f, 0.22f, 0.3f);
            SpawnDancers(stage, look);
            SpawnPartyLights(stage);
            SpawnConfetti(new Vector3(eye.x, floorY, eye.z), look);
            BuildVictoryScreen(eye, look, details);
            if (GameState.Instance != null) GameState.Instance.Win();

            // party: the player can walk among the dancers (an invisible wall closes the door side)
            CloseDoorSide();
            PlayerLock.Set(false);

            yield return new WaitForSeconds(0.6f);
            if (victoryMusic != null)
            {
                _audio.clip = victoryMusic;
                _audio.loop = true;
                _audio.Play();
                foreach (var dance in FindObjectsByType<MonsterDance>(FindObjectsSortMode.None)) dance.Restart();
            }

            // 4. then a new game (the player is free to move during the party)
            yield return new WaitForSecondsRealtime(partySeconds);
            PlayerLock.Set(false);
            if (!string.IsNullOrEmpty(sceneAfter)) UnityEngine.SceneManagement.SceneManager.LoadScene(sceneAfter);
        }

        // ---------------- black room ----------------

        private void BuildBlackRoom(Vector3 doorPos, Vector3 outward, float floorY)
        {
            _room = new GameObject("Salle noire (fin)").transform;
            Vector3 right = Vector3.Cross(Vector3.up, outward);
            Vector3 centre = new Vector3(doorPos.x, floorY, doorPos.z) + outward * (roomSize.z / 2f + 0.25f);
            _room.SetPositionAndRotation(centre, Quaternion.LookRotation(outward));

            const float th = 0.2f;
            Slab("Sol", new Vector3(0f, -th / 2f, 0f), new Vector3(roomSize.x, th, roomSize.z), true);
            Slab("Plafond", new Vector3(0f, roomSize.y + th / 2f, 0f), new Vector3(roomSize.x, th, roomSize.z), false);
            Slab("Mur gauche", new Vector3(-roomSize.x / 2f - th / 2f, roomSize.y / 2f, 0f), new Vector3(th, roomSize.y, roomSize.z), true);
            Slab("Mur droit", new Vector3(roomSize.x / 2f + th / 2f, roomSize.y / 2f, 0f), new Vector3(th, roomSize.y, roomSize.z), true);
            Slab("Fond", new Vector3(0f, roomSize.y / 2f, roomSize.z / 2f + th / 2f), new Vector3(roomSize.x, roomSize.y, th), true);

            // IF something of the outside (facade, porch, trees...) is inside the black room THEN hide it, ELSE keep it
            var box = new Bounds(centre + Vector3.up * roomSize.y / 2f, new Vector3(roomSize.x + 2f, roomSize.y, roomSize.z + 2f));
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(_room) || !r.enabled) continue;
                Vector3 c = r.bounds.center;
                // only things really outside the manor (beyond the door)
                if (Vector3.Dot(c - doorPos, outward) < 0.4f) continue;
                if (!box.Contains(c)) continue;
                if (r.GetComponentInParent<Flashlight>() != null || r.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                r.enabled = false;
                _hiddenOutside.Add(r);
            }
        }

        // invisible wall on the door side, so the player can't walk back into the (hidden) manor
        private void CloseDoorSide()
        {
            if (_room == null) return;
            var go = new GameObject("Mur invisible (porte)") { layer = endingLayer };
            go.transform.SetParent(_room, false);
            go.transform.localPosition = new Vector3(0f, roomSize.y / 2f, -roomSize.z / 2f - 0.1f);
            go.AddComponent<BoxCollider>().size = new Vector3(roomSize.x, roomSize.y, 0.2f);
        }

        private void Slab(string n, Vector3 localPos, Vector3 size, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.layer = endingLayer;
            go.transform.SetParent(_room, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            if (blackMaterial != null) r.sharedMaterial = blackMaterial;
            else r.material.color = Color.black;
            if (!collider) Destroy(go.GetComponent<Collider>());
        }

        // the camera only draws the final room (and the player's own hands / body)
        private void ShowOnlyEndingLayer(Camera cam)
        {
            int mask = 1 << endingLayer | 1 << 5; // + UI
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            // hands / controllers of the player, unless they are on Default (the manor is on Default too)
            if (origin != null)
                foreach (var r in origin.GetComponentsInChildren<Renderer>())
                    if (r.gameObject.layer != 0) mask |= 1 << r.gameObject.layer;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                c.cullingMask = mask;
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
            }
        }

        // ---------------- party ----------------

        private void SpawnDancers(Vector3 stage, Vector3 look)
        {
            if (dancers == null || dancers.Length == 0) return;
            Vector3 right = Vector3.Cross(Vector3.up, look);
            float spacing = 2.1f;
            for (int i = 0; i < dancers.Length; i++)
            {
                if (dancers[i] == null) continue;
                float x = (i - (dancers.Length - 1) / 2f) * spacing;
                float back = Mathf.Abs(x) * 0.25f; // a small arc facing the player
                Vector3 pos = stage + right * x - look * back;
                var d = Instantiate(dancers[i], pos, Quaternion.LookRotation(-look));
                SetLayer(d, endingLayer);
                foreach (var dance in d.GetComponentsInChildren<MonsterDance>()) dance.Bpm = victoryBpm;
                foreach (var smr in d.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
            }
        }

        private void SpawnPartyLights(Vector3 stage)
        {
            var colors = new[] { new Color(1f, 0.2f, 0.4f), new Color(0.2f, 0.6f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.3f, 1f, 0.4f) };
            for (int i = 0; i < colors.Length; i++)
            {
                var go = new GameObject("Lumière fête " + i) { layer = endingLayer };
                go.transform.position = stage + Vector3.up * (roomSize.y - 0.4f) + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 2.5f;
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = colors[i];
                l.intensity = 12f;
                l.range = 12f;
                l.spotAngle = 55f;
                l.shadows = LightShadows.None;
                var spin = go.AddComponent<PartyLightSpin>();
                spin.Setup(stage, 40f + i * 15f, i * 0.8f);
            }
            var fill = new GameObject("Lumière douce") { layer = endingLayer };
            fill.transform.position = stage + Vector3.up * 2.5f;
            var p = fill.AddComponent<Light>();
            p.type = LightType.Point;
            p.color = new Color(1f, 0.95f, 0.85f);
            p.intensity = 2.5f;
            p.range = 9f;
        }

        private void SpawnConfetti(Vector3 feet, Vector3 look)
        {
            // rain from the ceiling over the player and the dancers + two cannons at the sides
            var rain = MakeConfetti("Confettis (pluie)", feet + look * (danceDistance / 2f) + Vector3.up * (roomSize.y - 0.2f), Quaternion.LookRotation(Vector3.down, look));
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(roomSize.x * 0.8f, danceDistance + 3f, 0.1f);
            var em = rain.emission;
            em.rateOverTime = 120f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 500) });
            var main = rain.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.2f);
            rain.Play();

            Vector3 right = Vector3.Cross(Vector3.up, look);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 pos = feet + right * side * 3f + look * 1.5f;
                Vector3 dir = (Vector3.up * 2f - right * side + look * 0.5f).normalized;
                var cannon = MakeConfetti("Canon à confettis", pos, Quaternion.LookRotation(dir));
                var cs = cannon.shape;
                cs.shapeType = ParticleSystemShapeType.Cone;
                cs.angle = 20f;
                cs.radius = 0.1f;
                var ce = cannon.emission;
                ce.rateOverTime = 0f;
                ce.SetBursts(new[] { new ParticleSystem.Burst(0f, 350), new ParticleSystem.Burst(4f, 200), new ParticleSystem.Burst(9f, 200) });
                var cm = cannon.main;
                cm.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);
                cannon.Play();
            }
        }

        private ParticleSystem MakeConfetti(string n, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(n) { layer = endingLayer };
            go.transform.SetPositionAndRotation(pos, rot);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 20f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var g = new Gradient();
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.2f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.1f), 0.25f),
                new GradientColorKey(new Color(0.2f, 0.9f, 0.3f), 0.5f), new GradientColorKey(new Color(0.2f, 0.5f, 1f), 0.75f),
                new GradientColorKey(new Color(0.9f, 0.3f, 1f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };

            // paper fluttering: spins and drifts
            var rotOver = ps.rotationOverLifetime;
            rotOver.enabled = true;
            rotOver.separateAxes = true;
            rotOver.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rotOver.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rotOver.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.6f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.2f;
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.dampen = 0.9f;
            col.bounce = 0.05f;
            col.lifetimeLoss = 0f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.Local; // flat pieces of paper that turn
            if (confettiMaterial != null) r.sharedMaterial = confettiMaterial;
            return ps;
        }

        private void BuildVictoryScreen(Vector3 eye, Vector3 look, string details)
        {
            var go = new GameObject("Écran de victoire") { layer = endingLayer };
            go.transform.SetPositionAndRotation(eye + look * (danceDistance + 1.5f) + Vector3.up * 1.6f, Quaternion.LookRotation(look));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = new Vector2(2000f, 700f);
            go.transform.localScale = Vector3.one * 0.003f;
            Text(go.transform, title, new Vector2(0f, 150f), 190f, new Color(1f, 0.85f, 0.3f));
            Text(go.transform, details, new Vector2(0f, -120f), 70f, Color.white);
        }

        private void Text(Transform parent, string text, Vector2 pos, float size, Color color)
        {
            var go = new GameObject("Texte") { layer = endingLayer };
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.sizeDelta = new Vector2(1950f, 330f);
            t.rectTransform.anchoredPosition = pos;
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = FontStyles.Bold;
            t.text = text;
            go.AddComponent<PartyTextPulse>().Bpm = victoryBpm;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized;
        }
    }

    /// <summary>Party spot light sweeping around the dance floor.</summary>
    public class PartyLightSpin : MonoBehaviour
    {
        private Vector3 _target;
        private float _speed, _phase;

        public void Setup(Vector3 target, float degreesPerSecond, float phase)
        {
            _target = target;
            _speed = degreesPerSecond;
            _phase = phase;
        }

        private void Update()
        {
            float a = (Time.time + _phase) * _speed * Mathf.Deg2Rad;
            Vector3 spot = _target + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f;
            transform.rotation = Quaternion.LookRotation(spot - transform.position);
        }
    }

    /// <summary>Victory text beating with the music.</summary>
    public class PartyTextPulse : MonoBehaviour
    {
        [SerializeField] private float bpm = 120f;
        public float Bpm { get => bpm; set => bpm = value; }

        private void Update()
        {
            float hit = Mathf.Exp(-6f * Mathf.Repeat(Time.time * bpm / 60f, 1f));
            transform.localScale = Vector3.one * (1f + 0.06f * hit);
        }
    }
}
