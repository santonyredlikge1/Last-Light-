using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Menu "Last Light > Monstres > Créer les scènes de test" : builds one test scene per monster in
    /// Assets/_Project/Scenes/Monstres Test/ (floor, small walls, an object to activate, VR + PC player,
    /// the flashlight, the monster with its sounds). The monster model is taken from Assets/Monsters/&lt;Name&gt;/
    /// (first .fbx / model found); if there is none yet, a dark placeholder is used.
    /// Run it again after importing / changing a model: the scenes are rebuilt.
    /// </summary>
    public static class MonsterTestSceneBuilder
    {
        private const string ScenesRoot = "Assets/_Project/Scenes";

        /// <summary>
        /// Scenes go in Assets/_Project/Scenes/Monstres Test/ (or in an existing folder of Scenes/ whose name
        /// starts with "Monstre", if someone already created it with another spelling).
        /// </summary>
        private static string OutFolder
        {
            get
            {
                foreach (var sub in AssetDatabase.GetSubFolders(ScenesRoot))
                    if (Path.GetFileName(sub).StartsWith("monstre", StringComparison.OrdinalIgnoreCase)) return sub;
                return ScenesRoot + "/Monstres Test";
            }
        }
        private const string ModelsRoot = "Assets/Monsters";
        // the XR Origin prefab moved on main (out of Samples): try both places
        private static readonly string[] XrOriginPaths =
        {
            "Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab",
            "Assets/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab",
        };
        private const string FlashlightPath = "Assets/_Project/Prefabs/Interactables/Flashlight.prefab";
        private const string Gen = "Assets/_Project/Audio/Generated/Monsters/";
        private const string Scream = "Assets/_Project/Audio/Scream/";
        private const string Sfx = "Assets/_Project/Audio/SFX/";

        private enum Fit { Height, Length }
        private enum BoneAnim { None, SpiderLegs, Crawl, Xeno, Walk }

        private class Spec
        {
            public string Name, Folder, Scene;
            public Type Brain;
            public MonsterGait.Style Gait;
            public float GaitFullSpeed;
            public float GaitAmountWithModel = 1f;
            public BoneAnim Bones;
            public Fit FitMode;
            public float Size;
            public float AgentRadius, AgentHeight;
            public string[] Steps, Growls, Spotted, Special, Screamer;
            public float StepDistance, StepVolume = 0.6f, PitchMin = 0.92f, PitchMax = 1.08f;
            public Vector2 GrowlInterval = new Vector2(4f, 9f);
            public Color PlaceholderColor;
            /// <summary>Skin colour used when the model comes without a colour texture.</summary>
            public Color SkinColor = new Color(0.6f, 0.4f, 0.38f);
            /// <summary>0 = matte, 1 = wet / glossy skin.</summary>
            public float Smoothness = 0.35f;
            /// <summary>The special sound (shriek when the radio stops) is the same scream as the screamer.</summary>
            public bool SpecialIsScreamer;
            /// <summary>Adds ScreamFace: mouth wide open during the screamer.</summary>
            public bool OpenMouth;
        }

        private static readonly Spec[] Specs =
        {
            new Spec
            {
                Name = "Araignee", Folder = "Spider", Scene = "Test_Araignee", Brain = typeof(SpiderMonster),
                Gait = MonsterGait.Style.InsectCrawl, GaitFullSpeed = 4.5f, FitMode = Fit.Length, Size = 1.8f,
                Bones = BoneAnim.SpiderLegs, GaitAmountWithModel = 0.6f,
                AgentRadius = 0.6f, AgentHeight = 0.8f,
                Steps = new[] { Gen + "Spider_Skitter_01.wav", Gen + "Spider_Skitter_02.wav", Gen + "Spider_Skitter_03.wav", Gen + "Spider_Skitter_04.wav" },
                StepDistance = 0.3f, StepVolume = 0.5f,
                Growls = new[] { Gen + "Spider_Hiss.wav" },
                Spotted = new[] { Scream + "04_Evil_Screech.ogg" },
                Screamer = new[] { Scream + "02_HighPitch_Scream_Reverb.mp3" },
                PlaceholderColor = new Color(0.08f, 0.06f, 0.05f),
                SkinColor = new Color(0.78f, 0.52f, 0.52f),
                Smoothness = 0.4f // moist organ skin
            },
            new Spec
            {
                Name = "Gollum", Folder = "Gollum", Scene = "Test_Gollum", Brain = typeof(GollumMonster),
                // Size = standing height of the model; it then runs crouched on all fours (about 0.9 m high)
                Gait = MonsterGait.Style.Gollum, GaitFullSpeed = 7f, FitMode = Fit.Height, Size = 1.7f,
                Bones = BoneAnim.Crawl, GaitAmountWithModel = 0.5f,
                AgentRadius = 0.4f, AgentHeight = 1.0f,
                Steps = new[] { Gen + "Gollum_Step_01.wav", Gen + "Gollum_Step_02.wav", Gen + "Gollum_Step_03.wav" },
                StepDistance = 0.45f, StepVolume = 0.55f,
                Growls = new[] { Gen + "Gollum_Gurgle.wav", Scream + "10_Monster_Cry_B.ogg" },
                Spotted = new[] { Scream + "06_Spirit_Shout.wav" },
                Screamer = new[] { Scream + "03_Horror_Scream_Long.mp3" }, // a real scream in the face
                PlaceholderColor = new Color(0.35f, 0.33f, 0.28f),
                SkinColor = new Color(0.55f, 0.3f, 0.27f), // raw flesh (only used without a colour texture)
                Smoothness = 0.45f // wet flesh
            },
            new Spec
            {
                // the "radio" monster (goes to the LureObject): Xenomorph model with its own clips
                Name = "Xenomorphe", Folder = "Xenomorph", Scene = "Test_Xenomorphe", Brain = typeof(ScaryCreatureMonster),
                Gait = MonsterGait.Style.HeavyWalk, GaitFullSpeed = 4f, FitMode = Fit.Height, Size = 2.3f,
                Bones = BoneAnim.Xeno, GaitAmountWithModel = 0f,
                AgentRadius = 0.45f, AgentHeight = 2.1f,
                Steps = new[] { Sfx + "Step_Wood_01.wav", Sfx + "Step_Wood_02.wav", Sfx + "Step_Wood_03.wav" },
                StepDistance = 0.8f, StepVolume = 0.6f, PitchMin = 1.05f, PitchMax = 1.25f,
                Growls = new[] { Gen + "Spider_Hiss.wav", Scream + "09_Monster_Cry_A.ogg" },
                Spotted = new[] { Scream + "07_Creature_Roar_A.ogg" },
                Special = new[] { Gen + "Creature_Shriek.wav" },
                Screamer = new[] { Scream + "04_Evil_Screech.ogg" }, // shrill alien screech in the face
                PlaceholderColor = new Color(0.03f, 0.03f, 0.04f),
                SkinColor = new Color(0.08f, 0.08f, 0.1f),
                Smoothness = 0.6f, // glossy black carapace
                SpecialIsScreamer = true
            },
            new Spec
            {
                // frozen by the flashlight beam, silent otherwise; huge scream on the screamer
                Name = "Ombre", Folder = "Shadow", Scene = "Test_Ombre", Brain = typeof(ShadowMonster),
                Gait = MonsterGait.Style.Glide, GaitFullSpeed = 1.5f, FitMode = Fit.Height, Size = 2.3f,
                Bones = BoneAnim.Walk, GaitAmountWithModel = 0f, OpenMouth = true, Smoothness = 0.3f,
                AgentRadius = 0.4f, AgentHeight = 2.2f,
                Steps = null, Growls = null, Special = null, // total silence while it approaches
                Spotted = new[] { Scream + "10_Monster_Cry_B.ogg" },        // reaction when lit (default)
                Screamer = new[] { Scream + "16_Deep_Monster_Roar.wav" },   // default; Cris/choix_screamer_ombre is used
                PlaceholderColor = new Color(0.01f, 0.01f, 0.01f)
            },
        };

        [MenuItem("Last Light/Monstres/Créer les scènes de test (toutes)")]
        public static void BuildAll() => BuildSome(Specs);

        [MenuItem("Last Light/Monstres/Créer la scène Araignée")]
        public static void BuildSpider() => BuildSome(Specs.Where(s => s.Folder == "Spider").ToArray());

        [MenuItem("Last Light/Monstres/Créer la scène Gollum")]
        public static void BuildGollum() => BuildSome(Specs.Where(s => s.Folder == "Gollum").ToArray());

        [MenuItem("Last Light/Monstres/Créer la scène Xénomorphe (monstre de la radio)")]
        public static void BuildXeno() => BuildSome(Specs.Where(s => s.Folder == "Xenomorph").ToArray());

        [MenuItem("Last Light/Monstres/Créer la scène Ombre")]
        public static void BuildShadow() => BuildSome(Specs.Where(s => s.Folder == "Shadow").ToArray());

        private static void BuildSome(Spec[] specs)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(OutFolder);
            EnsureFolder(OutFolder + "/Generated");
            foreach (var spec in specs) Build(spec);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene($"{OutFolder}/{specs[0].Scene}.unity");
            EditorUtility.DisplayDialog("Scènes de test",
                string.Join(", ", specs.Select(s => s.Scene)) + " : créée(s) dans " + OutFolder +
                ".\nAppuie sur Play pour tester.", "OK");
        }

        private static void Build(Spec spec)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // lighting: dark night, the flashlight matters
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.1f, 0.095f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.03f);
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.skybox = null; // black night sky
            var moon = new GameObject("Lune").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.12f;
            moon.color = new Color(0.6f, 0.7f, 1f);
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            BuildArena(spec);
            BuildHorrorLights();
            var xrOrigin = BuildPlayer();
            var lamp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FlashlightPath));
            if (lamp != null)
            {
                lamp.transform.position = new Vector3(0f, 0.1f, 1f);
                if (lamp.GetComponent<PlaceInFrontOfPlayer>() == null) lamp.AddComponent<PlaceInFrontOfPlayer>();
                // test: infinite battery, and on PC the lamp starts in the hand, lit
                if (lamp.GetComponent<TestLampStart>() == null) lamp.AddComponent<TestLampStart>();
            }
            else Debug.LogWarning("Lampe introuvable : " + FlashlightPath);

            BuildLure(new Vector3(3f, 0f, 6f));
            BuildMonster(spec, new Vector3(0f, 0f, 24f));

            if (xrOrigin != null) xrOrigin.transform.position = Vector3.zero;
            EditorSceneManager.SaveScene(scene, $"{OutFolder}/{spec.Scene}.unity");
        }

        // ---------------- arena ----------------

        private static void BuildArena(Spec spec)
        {
            var env = new GameObject("Environnement");
            var surface = env.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            env.AddComponent<RuntimeNavMesh>();

            var floorMat = MaterialAsset("Sol", new Color(0.16f, 0.15f, 0.14f));
            var wallMat = MaterialAsset("Muret", new Color(0.22f, 0.2f, 0.19f));

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol";
            floor.transform.SetParent(env.transform);
            floor.transform.localScale = new Vector3(6f, 1f, 6f); // 60 x 60 m
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            // border
            for (int i = 0; i < 4; i++)
            {
                var b = Wall(env.transform, wallMat, "Bord", new Vector3(60f, 3f, 0.5f));
                float a = i * 90f;
                b.transform.rotation = Quaternion.Euler(0f, a, 0f);
                b.transform.position = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 1.5f, 30f);
            }

            // small walls everywhere (same layout every time)
            var rnd = new System.Random(spec.Name.Sum(ch => (int)ch)); // stable seed
            int placed = 0;
            for (int tries = 0; tries < 400 && placed < 30; tries++)
            {
                var p = new Vector3((float)(rnd.NextDouble() * 52 - 26), 0f, (float)(rnd.NextDouble() * 52 - 26));
                if (p.magnitude < 5f || (p - new Vector3(0f, 0f, 24f)).magnitude < 3.5f || (p - new Vector3(3f, 0f, 6f)).magnitude < 3f)
                    continue;
                float len = 2f + (float)rnd.NextDouble() * 3.5f;
                var w = Wall(env.transform, wallMat, "Muret", new Vector3(len, 2.2f, 0.35f));
                float yaw = rnd.Next(3) switch { 0 => 0f, 1 => 90f, _ => (float)rnd.NextDouble() * 180f };
                w.transform.SetPositionAndRotation(p + Vector3.up * 1.1f, Quaternion.Euler(0f, yaw, 0f));
                placed++;
            }
        }

        /// <summary>
        /// Horror lighting of the test room: a few hanging bulbs (warm, sick green, red), some flickering, and a cold light
        /// above the monster's start, to see the textures. Only scenery: the monsters react to the flashlight, not to these.
        /// </summary>
        private static void BuildHorrorLights()
        {
            var parent = new GameObject("Lumières (ambiance)").transform;
            var warm = new Color(1f, 0.62f, 0.32f);
            var sick = new Color(0.62f, 0.9f, 0.7f);
            var red = new Color(0.85f, 0.12f, 0.08f);
            var cold = new Color(0.55f, 0.65f, 1f);
            Bulb(parent, new Vector3(0f, 2.6f, 3f), warm, 2f, 8f, 0.15f, true);      // near the player
            Bulb(parent, new Vector3(0f, 3.2f, 22f), sick, 4.5f, 11f, 0.08f, true);  // above the monster's start
            Bulb(parent, new Vector3(-10f, 2.4f, 12f), red, 3f, 9f, 0.6f, false);
            Bulb(parent, new Vector3(10f, 2.6f, 14f), warm, 2.5f, 9f, 0.35f, false);
            Bulb(parent, new Vector3(-14f, 2.6f, -6f), warm, 1.8f, 8f, 0.2f, false);
            Bulb(parent, new Vector3(14f, 2.6f, -4f), sick, 1.8f, 8f, 0f, false);
            Bulb(parent, new Vector3(0f, 2.6f, -14f), cold, 2f, 9f, 0.45f, false);
            Bulb(parent, new Vector3(-7f, 2.6f, 27f), red, 2.2f, 8f, 0.3f, false);
            Bulb(parent, new Vector3(8f, 2.6f, 27f), warm, 2.2f, 8f, 0f, false);
        }

        private static void Bulb(Transform parent, Vector3 pos, Color color, float intensity, float range, float flicker, bool shadows)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Ampoule";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.12f;
            string key = "Ampoule_" + ColorUtility.ToHtmlStringRGB(color);
            string path = $"{OutFolder}/Generated/{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mat.SetColor("_BaseColor", color);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 2f);
                AssetDatabase.CreateAsset(mat, path);
            }
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var light = new GameObject("Lumière").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (flicker > 0f)
            {
                var f = go.AddComponent<HorrorLightFlicker>();
                SetFloat(f, "amount", flicker);
            }
        }

        private static GameObject Wall(Transform parent, Material mat, string wallName, Vector3 size)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = wallName;
            w.transform.SetParent(parent);
            w.transform.localScale = size;
            w.GetComponent<Renderer>().sharedMaterial = mat;
            return w;
        }

        // ---------------- player ----------------

        private static GameObject BuildPlayer()
        {
            GameObject xr = null;
            var xrPrefab = XrOriginPaths.Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null);
            if (xrPrefab != null)
            {
                xr = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab);
                xr.tag = "Player";
            }
            else Debug.LogWarning("XR Origin introuvable : " + string.Join(" ou ", XrOriginPaths));

            var pc = new GameObject("Joueur") { tag = "Player" };
            var cc = pc.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(pc.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();
            var desktop = pc.AddComponent<DesktopPlayer>();
            Set(desktop, "cameraTransform", camGo.transform);
            Set(desktop, "xrOrigin", xr);
            return xr;
        }

        // ---------------- lure ----------------

        private static void BuildLure(Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Objet_Boite_a_musique";
            go.transform.position = position + Vector3.up * 0.18f;
            go.transform.localScale = Vector3.one * 0.35f;
            go.GetComponent<Renderer>().sharedMaterial = MaterialAsset("Boite", new Color(0.45f, 0.3f, 0.15f), new Color(0.3f, 0.15f, 0.02f));

            var lightGo = new GameObject("Lueur");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = Vector3.up * 1.5f;
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.75f, 0.4f);
            glow.intensity = 2.5f;
            glow.range = 5f;

            var src = go.AddComponent<AudioSource>();
            src.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Gen + "Lure_MusicBox.wav");
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 1.5f;
            src.maxDistance = 25f;

            go.AddComponent<XRSimpleInteractable>();
            var lure = go.AddComponent<LureObject>();
            Set(lure, "loopSound", src);
            Set(lure, "glow", glow);
        }

        // ---------------- monster ----------------

        /// <summary>
        /// Builds a monster (model, sounds, brain, animation) in the open scene: used by the floor integration
        /// (FloorIntegrationBuilder). folder = Spider, Gollum, Xenomorph or Shadow.
        /// </summary>
        public static GameObject BuildMonsterFor(string folder, Vector3 position, Quaternion rotation)
        {
            EnsureFolder(OutFolder);
            EnsureFolder(OutFolder + "/Generated");
            var spec = Specs.FirstOrDefault(s => s.Folder == folder);
            if (spec == null) { Debug.LogError("[Intégration] Monstre inconnu : " + folder); return null; }
            var go = BuildMonster(spec, position);
            go.transform.rotation = rotation;
            return go;
        }

        /// <summary>
        /// Builds a monster that only dances (model + MonsterDance, no brain / sounds / NavMesh) in the open scene:
        /// used by the end of the game (VictoryEndingBuilder).
        /// </summary>
        public static GameObject BuildDancerFor(string folder, MonsterDance.Style style)
        {
            EnsureFolder(OutFolder);
            EnsureFolder(OutFolder + "/Generated");
            var spec = Specs.FirstOrDefault(s => s.Folder == folder);
            if (spec == null) { Debug.LogError("[Fin] Monstre inconnu : " + folder); return null; }
            var root = new GameObject("Danseur_" + spec.Name);
            BuildVisual(spec, root.transform, out var model);
            // the dancer prefab must hold its own copy of the model: as a nested FBX prefab, the material
            // overrides were lost and the FBX's own materials (built-in shader) showed pink in URP
            if (model != null && PrefabUtility.IsPartOfPrefabInstance(model.gameObject))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(model.gameObject),
                    PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            var dance = root.AddComponent<MonsterDance>();
            dance.DanceStyle = style;
            dance.KeepMaterials();
            return root;
        }

        private static GameObject BuildMonster(Spec spec, Vector3 position)
        {
            var root = new GameObject("Monstre_" + spec.Name);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));

            var visual = BuildVisual(spec, root.transform, out var model);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = spec.AgentRadius;
            agent.height = spec.AgentHeight;
            agent.enabled = false;

            var sounds = root.AddComponent<MonsterSounds>();
            SetClips(sounds, "footsteps", spec.Steps);
            SetClips(sounds, "growls", spec.Growls);
            SetClips(sounds, "spotted", Chosen(spec, true));
            SetClips(sounds, "special", spec.SpecialIsScreamer ? Chosen(spec, false) : spec.Special);
            SetClips(sounds, "screamer", Chosen(spec, false));
            SetFloat(sounds, "stepDistance", spec.StepDistance);
            SetFloat(sounds, "stepVolume", spec.StepVolume);
            SetFloat(sounds, "pitchMin", spec.PitchMin);
            SetFloat(sounds, "pitchMax", spec.PitchMax);
            var so = new SerializedObject(sounds);
            so.FindProperty("growlInterval").vector2Value = spec.GrowlInterval;
            so.ApplyModifiedPropertiesWithoutUndo();

            var brain = (MonsterBase)root.AddComponent(spec.Brain);
            brain.ApplyDefaults();
            EditorUtility.SetDirty(brain);

            var gait = root.AddComponent<MonsterGait>();
            Set(gait, "visual", visual);
            var gso = new SerializedObject(gait);
            gso.FindProperty("style").enumValueIndex = (int)spec.Gait;
            gso.FindProperty("fullSpeed").floatValue = spec.GaitFullSpeed;
            if (model != null) gso.FindProperty("amount").floatValue = spec.GaitAmountWithModel;
            gso.ApplyModifiedPropertiesWithoutUndo();

            if (model == null) return root; // placeholder: no bones

            // bone animation on top of the model's own clip
            if (spec.Bones == BoneAnim.SpiderLegs) Set(root.AddComponent<SpiderLegs>(), "modelRoot", model);
            else if (spec.Bones == BoneAnim.Xeno) root.AddComponent<XenoAnimator>();
            else if (spec.Bones == BoneAnim.Walk)
            {
                var walk = root.AddComponent<WalkPose>();
                Set(walk, "modelRoot", model);
                SetFloat(walk, "fullSpeed", spec.GaitFullSpeed);
            }
            else if (spec.Bones == BoneAnim.Crawl)
            {
                var crawl = root.AddComponent<CrawlPose>();
                Set(crawl, "modelRoot", model);
                SetFloat(crawl, "fullSpeed", spec.GaitFullSpeed);
            }

            if (spec.OpenMouth) root.AddComponent<ScreamFace>();

            // screamer: the real head of the model jumps in front of the eyes
            var head = RigUtil.FindHead(model);
            if (head != null) Set(brain, "face", head);
            else Debug.Log($"[Monstres] {spec.Name} : pas d'os de tête trouvé, le screamer utilise un point par défaut.");
            return root;
        }

        /// <summary>
        /// Sounds chosen by the team in Assets/Monsters/&lt;monster&gt;/Cris: a file renamed "CHOIX_..." is used.
        /// Name with "chas" / "poursuite" / "spotted" = sound when it starts chasing; otherwise = scream of the screamer.
        /// Several = one at random each time. None: the default sound of the spec.
        /// </summary>
        private static string[] Chosen(Spec spec, bool chase)
        {
            string folder = $"{ModelsRoot}/{spec.Folder}/Cris";
            string[] fallback = chase ? spec.Spotted : spec.Screamer;
            string label = chase ? "son de poursuite / réaction" : "cri du screamer";
            if (!AssetDatabase.IsValidFolder(folder)) return fallback;
            bool IsChase(string n) => n.Contains("chas") || n.Contains("poursuite") || n.Contains("spotted") || n.Contains("reaction") || n.Contains("lumiere");
            var chosen = AssetDatabase.FindAssets("t:AudioClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => Path.GetFileName(p).StartsWith("CHOIX", StringComparison.OrdinalIgnoreCase))
                .Where(p => IsChase(Path.GetFileName(p).ToLowerInvariant()) == chase).ToArray();
            Debug.Log($"[Monstres] {spec.Name} : {label} = " + (chosen.Length > 0 ? string.Join(", ", chosen.Select(Path.GetFileName))
                : $"{string.Join(", ", (fallback ?? Array.Empty<string>()).Select(Path.GetFileName))} (par défaut)"));
            return chosen.Length > 0 ? chosen : fallback;
        }

        private static Transform BuildVisual(Spec spec, Transform root, out Transform modelRoot)
        {
            modelRoot = null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);

            string modelPath = FindModel($"{ModelsRoot}/{spec.Folder}");
            if (modelPath == null)
            {
                Debug.Log($"[Monstres] Pas de modèle dans {ModelsRoot}/{spec.Folder} : silhouette provisoire pour {spec.Name}.");
                BuildPlaceholder(spec, visual);
                return visual;
            }

            SetupAnimations(modelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            model.transform.SetParent(visual, false);
            modelRoot = model.transform;
            CleanModel(spec, model);
            RebuildMaterials(spec, model);
            Debug.Log($"[Monstres] {spec.Name} : modèle {modelPath}");

            // animation: play the model's own clip(s) in a loop, unless the bones are driven by code
            // (SpiderLegs / CrawlPose). The author's clips can also carry scale keys that blow the model up.
            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            if (spec.Bones == BoneAnim.Xeno && clips.Length > 0)
            {
                // one state per clip, named after the clip ("...|run1" -> "run1"): XenoAnimator picks them by name
                string ctrlPath = $"{OutFolder}/Generated/{spec.Folder}_Auto.controller";
                var ctrl = ReuseController(ctrlPath);
                var sm = ctrl.layers[0].stateMachine;
                foreach (var c in clips)
                {
                    string shortName = c.name.Substring(c.name.LastIndexOf('|') + 1);
                    var st = sm.AddState(shortName);
                    st.motion = c;
                    if (shortName == "idle") sm.defaultState = st;
                }
                var animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = ctrl;
                animator.applyRootMotion = false;
                Debug.Log($"[Monstres] {spec.Name} : animations " + string.Join(", ", clips.Select(c => c.name.Substring(c.name.LastIndexOf('|') + 1))));
            }
            else if (spec.Bones != BoneAnim.None)
            {
                foreach (var a in model.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                Debug.Log($"[Monstres] {spec.Name} : animation procédurale ({spec.Bones}), clips du modèle ignorés ({clips.Length})");
            }
            else if (clips.Length > 0)
            {
                string ctrlPath = $"{OutFolder}/Generated/{spec.Folder}_Auto.controller";
                var ctrl = ReuseController(ctrlPath);
                for (int i = 0; i < clips.Length; i++) ctrl.AddMotion(clips[i]);
                EditorUtility.SetDirty(ctrl);
                var animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = ctrl;
                animator.applyRootMotion = false;
            }

            // size + put on the floor, centred (real mesh size: skinned bounds are often wrong in FBX from Sketchfab)
            if (MeshBounds(model, out var b))
            {
                float current = spec.FitMode == Fit.Height ? b.size.y : Mathf.Max(b.size.x, b.size.z);
                if (current > 0.0001f) model.transform.localScale *= spec.Size / current;
                MeshBounds(model, out b);
                Vector3 offset = new Vector3(b.center.x - root.position.x, b.min.y - root.position.y, b.center.z - root.position.z);
                model.transform.position -= offset;
                MeshBounds(model, out b);
                Debug.Log($"[Monstres] {spec.Name} : taille finale {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m");
            }
            return visual;
        }

        /// <summary>Removes what is not the monster: cameras, lights, and props of the author's scene (floor plane, cube...).</summary>
        private static void CleanModel(Spec spec, GameObject model)
        {
            foreach (var c in model.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (var l in model.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);
            bool rigged = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0;
            foreach (var mr in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = RigUtil.Norm(mr.name);
                bool prop = n.StartsWith("plane") || n.StartsWith("cube") || n.Contains("floor") || n.Contains("ground") || n.Contains("backdrop");
                if (rigged && prop)
                {
                    Debug.Log($"[Monstres] {spec.Name} : objet « {mr.name} » retiré (décor du fichier, pas le monstre).");
                    mr.gameObject.SetActive(false);
                }
            }
            Debug.Log($"[Monstres] {spec.Name} : maillages = " + string.Join(", ",
                model.GetComponentsInChildren<Renderer>(false).Select(r => $"{r.name} ({(r is SkinnedMeshRenderer ? "squelette" : "rigide")})")));
        }

        // ---------------- materials ----------------

        private enum TexKind { None, Base, Normal, Emissive }

        private static TexKind KindOf(string texPath)
        {
            // words of the file name: "Skin_ZSphere_2-NM_u0_v0" -> skin, zsphere, 2, nm, u0, v0
            var words = System.Text.RegularExpressions.Regex.Split(Path.GetFileNameWithoutExtension(texPath).ToLowerInvariant(), "[^a-z0-9]+")
                .Where(w => w.Length > 0).ToList();
            bool Any(params string[] keys) => words.Any(w => keys.Any(k => w == k || (k.Length > 3 && w.Contains(k))));

            if (Any("normal", "nrm", "nm", "nor", "bump", "n")) return TexKind.Normal;
            // packed maps that are not colours (even when named "..._BaseColor_metallicRoughness")
            if (Any("metallic", "roughness", "smoothness", "occlusion", "ao", "specular", "orm", "mask")) return TexKind.None;
            if (Any("emissive", "emission", "emit", "glow")) return TexKind.Emissive;
            // ZBrush / Substance colour names: TM (texture map), CV is cavity, not colour
            if (Any("basecolor", "albedo", "albedotransparency", "diffuse", "color", "colour", "col", "diff", "tm", "base", "basemap"))
                return TexKind.Base;
            return TexKind.None; // AO, cavity, roughness, metallic, subsurface... and unknown names
        }

        /// <summary>
        /// Rebuilds clean URP Lit materials for the monster from the textures found next to the model
        /// (Sketchfab FBX often come with wrong materials: normal map used as colour = bluish, or emission on = glowing).
        /// Colour texture -> Base Map, normal map -> Normal Map, never any emission (a monster must not glow in the dark).
        /// </summary>
        private static void RebuildMaterials(Spec spec, GameObject model)
        {
            string folder = $"{ModelsRoot}/{spec.Folder}";
            var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            var byKind = textures.GroupBy(KindOf).ToDictionary(g => g.Key, g => g.ToList());
            List<string> Of(TexKind k) => byKind.TryGetValue(k, out var l) ? l : new List<string>();

            // normal maps must be imported as normal maps
            foreach (var t in Of(TexKind.Normal))
                if (AssetImporter.GetAtPath(t) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }

            Debug.Log($"[Monstres] {spec.Name} : textures trouvées : couleur={Of(TexKind.Base).Count}, normal={Of(TexKind.Normal).Count}, " +
                      $"émission={Of(TexKind.Emissive).Count} (ignorée) ; " + string.Join(", ", textures.Select(Path.GetFileName)));

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var made = new Dictionary<string, Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var orig = mats[i];
                    string key = orig != null ? orig.name : "Default";
                    if (!made.TryGetValue(key, out var mat))
                    {
                        mat = MakeMaterial(spec, shader, orig, key, Pick(Of(TexKind.Base), key), Pick(Of(TexKind.Normal), key));
                        made[key] = mat;
                    }
                    mats[i] = mat;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Same controller asset (same GUID) emptied, or a new one: re-creating it would break older scenes.</summary>
        private static AnimatorController ReuseController(string path)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ctrl == null) return AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
            sm.defaultState = null;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>The texture whose name matches the material name, else the only / first one.</summary>
        private static string Pick(List<string> paths, string materialName)
        {
            if (paths.Count == 0) return null;
            string m = RigUtil.Norm(materialName).Replace("material", "").Replace("mat", "");
            if (m.Length >= 2)
            {
                var match = paths.FirstOrDefault(p => RigUtil.Norm(Path.GetFileNameWithoutExtension(p)).Contains(m));
                if (match != null) return match;
            }
            return paths[0];
        }

        private static Material MakeMaterial(Spec spec, Shader shader, Material orig, string key, string basePath, string normalPath)
        {
            string safe = new string(key.Where(char.IsLetterOrDigit).ToArray());
            string path = $"{OutFolder}/Generated/{spec.Folder}_{safe}.mat";
            // keep the same asset (same GUID) when it already exists: deleting / re-creating it would break every
            // scene and prefab built before (floors, test scenes, dancers) -> pink monsters
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = mat == null;
            if (isNew) mat = new Material(shader);
            else
            {
                mat.shader = shader;
                mat.shaderKeywords = new string[0];
                mat.SetTexture("_BaseMap", null);
                mat.SetTexture("_BumpMap", null);
            }

            Color color = basePath != null ? Color.white : spec.SkinColor;
            color.a = 1f;
            mat.SetColor("_BaseColor", color);
            mat.color = color;

            // only a real colour texture (the FBX material often points to the wrong one, e.g. the normal map)
            var baseTex = basePath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(basePath) : null;
            if (baseTex != null) { mat.SetTexture("_BaseMap", baseTex); mat.mainTexture = baseTex; }

            var normal = normalPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) : null;
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }

            mat.SetFloat("_Metallic", 0f);
            // wet / glossy skin shows the relief under the lights (no emission: it never glows by itself)
            mat.SetFloat("_Smoothness", spec.Smoothness);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            if (isNew) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            Debug.Log($"[Monstres] {spec.Name} : matériau {key} -> couleur={(baseTex != null ? baseTex.name : "aucune (couleur unie)")}, " +
                      $"normal={(normal != null ? normal.name : "aucune")}");
            return mat;
        }

        /// <summary>World bounds of the real vertices (skinned meshes baked in their current pose).</summary>
        private static bool MeshBounds(GameObject go, out Bounds bounds)
        {
            Bounds acc = default;
            bool any = false;
            void Add(Vector3 p)
            {
                if (!any) { acc = new Bounds(p, Vector3.zero); any = true; }
                else acc.Encapsulate(p);
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                foreach (var v in RigUtil.SkinnedVertices(smr, out _)) Add(v);
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (var v in mf.sharedMesh.vertices) Add(mf.transform.TransformPoint(v));
            }
            bounds = acc;
            return any;
        }

        private static string FindModel(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            var guids = AssetDatabase.FindAssets("t:Model", new[] { folder });
            return guids.Length == 0 ? null : AssetDatabase.GUIDToAssetPath(guids[0]);
        }

        /// <summary>
        /// Model import: no cameras / lights (some FBX contain the author's camera and lights: the camera took over
        /// the view and the lights made the monster glow), and every animation clip loops.
        /// </summary>
        private static void SetupAnimations(string modelPath)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;
            if (importer.importCameras || importer.importLights)
            {
                importer.importCameras = false;
                importer.importLights = false;
                importer.SaveAndReimport();
            }
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            if (clips.Length == 0 || clips.All(c => c.loopTime)) return;
            foreach (var c in clips) c.loopTime = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static void BuildPlaceholder(Spec spec, Transform visual)
        {
            var body = MaterialAsset("Placeholder_" + spec.Folder, spec.PlaceholderColor);
            var eyes = MaterialAsset("Yeux", Color.black, new Color(2f, 0.1f, 0.05f));
            float h = spec.FitMode == Fit.Height ? spec.Size : 0.7f;
            float w = spec.FitMode == Fit.Length ? spec.Size : 0.5f;

            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Corps (provisoire)";
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());
            torso.transform.SetParent(visual, false);
            if (spec.FitMode == Fit.Length)
            {
                torso.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                torso.transform.localScale = new Vector3(0.6f, w / 2f, 0.4f);
                torso.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            }
            else
            {
                torso.transform.localScale = new Vector3(w, h / 2f, w * 0.7f);
                torso.transform.localPosition = new Vector3(0f, h / 2f, 0f);
            }
            torso.GetComponent<Renderer>().sharedMaterial = body;

            float eyeY = spec.FitMode == Fit.Length ? 0.5f : h * 0.88f;
            float eyeZ = spec.FitMode == Fit.Length ? w / 2f - 0.1f : w * 0.32f;
            for (int i = -1; i <= 1; i += 2)
            {
                var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                e.name = "Oeil";
                UnityEngine.Object.DestroyImmediate(e.GetComponent<Collider>());
                e.transform.SetParent(visual, false);
                e.transform.localScale = Vector3.one * 0.07f;
                e.transform.localPosition = new Vector3(i * 0.09f, eyeY, eyeZ);
                e.GetComponent<Renderer>().sharedMaterial = eyes;
            }
        }

        // ---------------- helpers ----------------

        private static Material MaterialAsset(string matName, Color color, Color? emission = null)
        {
            string path = $"{OutFolder}/Generated/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }

        private static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogWarning($"Champ {field} introuvable sur {target}"); return; }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(UnityEngine.Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetClips(UnityEngine.Object target, string field, string[] paths)
        {
            var clips = (paths ?? Array.Empty<string>())
                .Select(p =>
                {
                    var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                    if (c == null) Debug.LogWarning("Son introuvable : " + p);
                    return c;
                })
                .Where(c => c != null).ToArray();
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            prop.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
