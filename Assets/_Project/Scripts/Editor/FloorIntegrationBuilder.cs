using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Menu "Last Light > Intégration > Placer monstres, radio et tableaux dans les étages".
    /// For each manor floor (except the ground floor):
    ///  - computes the NavMesh of the floor (doors ignored) and saves it (Scenes/NavMesh/), loaded by BakedNavMesh;
    ///  - puts the floor's monster far from the arrival point (Floor 1 spider, Floor 2 Gollum, Attic shadow, Basement Xenomorph);
    ///  - hangs a framed, lit painting with its quiz on a free wall, on the way;
    ///  - basement: the radio (battery timer, linked to the Xenomorph). The old radio of the ground floor is removed.
    /// Everything is put under "LL_Integration" in each scene: running the menu again replaces it (move things by hand afterwards if needed).
    /// </summary>
    public static class FloorIntegrationBuilder
    {
        private const string ScenesDir = "Assets/_Project/Scenes/";
        private const string NavDir = "Assets/_Project/Scenes/NavMesh";
        private const string PaintDir = "Assets/_Project/Textures/Paintings";
        private const string RootName = "LL_Integration";
        private const string RadioPrefab = "Assets/ThirdParty/AK STUDIO ART/Radio/Prefabs/Radio.prefab";
        private const string RadioAudio = "Assets/ThirdParty/Audio/";
        private const float RadioBatterySeconds = 90f;

        private class Floor
        {
            public string Scene, Monster, Spawn;
            public int Painting;
            public float Far = 1f;    // where the monster stands: fraction of the longest walk from the arrival (1 = farthest room)
            public bool Corner;       // open floor (no rooms): in a far corner instead
            public bool Radio;
        }

        private static readonly Floor[] Floors =
        {
            // paintings (index in Paintings, -1 = none): ground floor Mona Lisa (see PaintingFloors), 1st The Scream, 2nd the Wanderer
            new Floor { Scene = "Manor_FirstFloor", Monster = "Spider", Spawn = "Spawn_FromBelow", Painting = 1 },
            new Floor { Scene = "Manor_SecondFloor", Monster = "Gollum", Spawn = "Spawn_FromBelow", Painting = 2 },
            new Floor { Scene = "Manor_Attic", Monster = "Shadow", Spawn = "Spawn_FromBelow", Painting = -1, Corner = true },
            new Floor { Scene = "Manor_Basement", Monster = "Xenomorph", Spawn = "Spawn_FromAbove", Painting = -1, Radio = true, Corner = true },
        };

        /// <summary>Which painting hangs on which floor (-1: none). Christ before Pilate is no longer used.</summary>
        private static readonly (string Scene, string Spawn, int Painting)[] PaintingFloors =
        {
            ("Manor_GroundFloor", "Spawn_FromBelow", 0),
            ("Manor_FirstFloor", "Spawn_FromBelow", 1),
            ("Manor_SecondFloor", "Spawn_FromBelow", 2),
            ("Manor_Attic", "Spawn_FromBelow", -1),
            ("Manor_Basement", "Spawn_FromAbove", -1),
        };

        private class Painting
        {
            public string File, Title, Painter, Country, Fact;
            public float Size;  // height (portrait) or width (wide)
            public bool Wide;
        }

        private static readonly Painting[] Paintings =
        {
            new Painting
            {
                File = "Joconde.jpg", Title = "Mona Lisa", Painter = "Leonardo da Vinci", Country = "France", Size = 1.0f,
                Fact = "Painted by Leonardo da Vinci between 1503 and 1519. Leonardo was Italian, but he took it to France when King Francis I invited him: " +
                       "it is in the Louvre in Paris, the most visited museum in the world. " +
                       "France is a country of Western Europe, between the Atlantic and the Mediterranean.\n" +
                       "University of the project in France: <b>Université Paris-Saclay</b>.",
            },
            new Painting
            {
                File = "LeCri.jpg", Title = "The Scream", Painter = "Edvard Munch", Country = "Norway", Size = 1.0f,
                Fact = "Painted by the Norwegian Edvard Munch in 1893, in Kristiania (today Oslo). There are several versions; " +
                       "this one is in the National Museum in Oslo. Norway is a country of Northern Europe, in Scandinavia, " +
                       "famous for its fjords and its northern lights.\n" +
                       "University of the project in Norway: <b>UiT The Arctic University of Norway</b> (Tromsø).",
            },
            new Painting
            {
                File = "Voyageur.jpg", Title = "Wanderer above the Sea of Fog", Painter = "Caspar David Friedrich", Country = "Germany", Size = 1.1f,
                Fact = "Painted by the German Caspar David Friedrich around 1818: it is the symbol of German Romanticism. " +
                       "It hangs in the Kunsthalle in Hamburg. Germany is a country of Central Europe, " +
                       "between the North Sea, the Baltic Sea and the Alps.\n" +
                       "Universities of the project in Germany: <b>University of Hamburg</b> and <b>LMU Munich</b>.",
            },
            new Painting
            {
                File = "ChristPilate.jpg", Title = "Christ before Pilate", Painter = "Mihály Munkácsy", Country = "Hungary", Size = 1.1f, Wide = true,
                Fact = "Painted by the Hungarian Mihály Munkácsy in 1881, in Paris. The canvas is huge (about 4 m x 6 m) " +
                       "and is in the Déri Museum in Debrecen. Hungary is a country of Central Europe, crossed by the Danube; " +
                       "its capital is Budapest.\n" +
                       "University of the project in Hungary: <b>University of Szeged</b>.",
            },
        };

        [MenuItem("Last Light/Intégration/Placer monstres, radio et tableaux dans les étages")]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            try
            {
                EnsureFolder(NavDir);
                PreparePaintingTextures(report);
                for (int i = 0; i < Floors.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("Intégration", Floors[i].Scene, (float)i / (Floors.Length + 1));
                    BuildFloor(Floors[i], report);
                }
                EditorUtility.DisplayProgressBar("Intégration", "Manor_GroundFloor (ancienne radio)", 0.95f);
                RemoveGroundRadio(report);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Intégration]\n" + report);
            EditorUtility.DisplayDialog("Intégration des étages", report.ToString(), "OK");
        }

        /// <summary>
        /// Moves only the Xenomorph of the basement to the farthest spot from the arrival (walking distance),
        /// without rebuilding anything else (monsters / paintings moved by hand stay where they are).
        /// </summary>
        [MenuItem("Last Light/Intégration/Éloigner le Xénomorphe (sous-sol)")]
        public static void MoveXenoFarther()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var floor = Floors.First(f => f.Monster == "Xenomorph");
            var scene = EditorSceneManager.OpenScene(ScenesDir + floor.Scene + ".unity", OpenSceneMode.Single);
            string msg;
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            var baked = root != null ? root.GetComponent<BakedNavMesh>() : null;
            var xeno = root != null ? root.GetComponentsInChildren<MonsterBase>(true).FirstOrDefault(m => m.name.Contains("Xeno")) : null;
            var spawn = FindInScene(scene, floor.Spawn) ?? FindInScene(scene, "Spawn_FromAbove");
            if (baked == null || baked.Data == null || xeno == null || spawn == null)
                msg = "ÉCHEC : il faut d'abord lancer « Placer monstres, radio et tableaux dans les étages » (Xénomorphe, NavMesh ou point d'arrivée introuvable).";
            else
            {
                var instance = NavMesh.AddNavMeshData(baked.Data);
                try
                {
                    if (!NavMesh.SamplePosition(spawn.position, out var start, 2f, NavMesh.AllAreas)) msg = "ÉCHEC : pas de NavMesh au point d'arrivée.";
                    else
                    {
                        var points = ReachablePoints(baked.Data.sourceBounds, start.position);
                        var far = points.Where(p => p.Clearance >= 0.6f).OrderByDescending(p => p.Length).FirstOrDefault()
                                  ?? points.OrderByDescending(p => p.Length).FirstOrDefault();
                        if (far == null) msg = "ÉCHEC : aucun point accessible.";
                        else
                        {
                            Undo.RecordObject(xeno.transform, "Éloigner le Xénomorphe");
                            float before = Vector3.Distance(xeno.transform.position, start.position);
                            xeno.transform.SetPositionAndRotation(far.Pos, Quaternion.LookRotation(Flat(start.position - far.Pos)));
                            EditorSceneManager.MarkSceneDirty(scene);
                            EditorSceneManager.SaveScene(scene);
                            msg = $"OK : Xénomorphe déplacé à {far.Pos:F1}, {far.Length:0} m de marche depuis l'arrivée " +
                                  $"(avant : {before:0.0} m à vol d'oiseau, maintenant : {Vector3.Distance(far.Pos, start.position):0.0} m).";
                        }
                    }
                }
                finally { instance.Remove(); }
            }
            Debug.Log("[Intégration] " + msg);
            EditorUtility.DisplayDialog("Xénomorphe", msg, "OK");
        }

        /// <summary>
        /// Paintings one floor lower: ground floor Mona Lisa, 1st floor The Scream, 2nd floor the Wanderer,
        /// none in the attic and the basement (Christ before Pilate removed). Only the paintings change.
        /// </summary>
        [MenuItem("Last Light/Intégration/Redistribuer les tableaux (RDC, 1er, 2e)")]
        public static void RedistributePaintings()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            EnsureFolder(NavDir);
            PreparePaintingTextures(report);
            foreach (var (sceneName, spawnName, index) in PaintingFloors)
            {
                string path = ScenesDir + sceneName + ".unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) { report.AppendLine($"ÉCHEC {sceneName} : scène introuvable."); continue; }
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

                // remove the old paintings of this floor
                int removed = 0;
                foreach (var quiz in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PaintingQuiz>(true)).ToArray())
                {
                    if (quiz == null) continue;
                    Transform t = quiz.transform;
                    while (t.parent != null && t.parent.name != RootName && !t.name.StartsWith("Tableau_")) t = t.parent;
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                }

                if (index >= 0)
                {
                    var painting = Paintings[index];
                    var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName) ?? new GameObject(RootName);
                    var spawn = FindInScene(scene, spawnName) ?? FindInScene(scene, "Spawn_FromBelow") ?? FindInScene(scene, "Spawn_FromAbove");
                    var baked = root.GetComponent<BakedNavMesh>();
                    var data = baked != null && baked.Data != null ? baked.Data : BakeNavMesh(scene, sceneName);
                    if (spawn == null || data == null) { report.AppendLine($"ÉCHEC {sceneName} : NavMesh ou point d'arrivée introuvable."); }
                    else
                    {
                        var instance = NavMesh.AddNavMeshData(data);
                        try
                        {
                            if (!NavMesh.SamplePosition(spawn.position, out var start, 2f, NavMesh.AllAreas))
                                report.AppendLine($"ÉCHEC {sceneName} : pas de NavMesh au point d'arrivée.");
                            else
                            {
                                var points = ReachablePoints(data.sourceBounds, start.position);
                                float max = points.Count > 0 ? points.Max(p => p.Length) : 0f;
                                if (points.Count > 0 && FindWall(points, max, out var wallPoint, out var normal, out var standPoint))
                                {
                                    var go = BuildPainting(painting, wallPoint, normal, FloorY(standPoint), root.transform);
                                    report.AppendLine($"OK {sceneName} : « {painting.Title} » à {go.transform.position:F1} ({removed} ancien(s) retiré(s)).");
                                }
                                else report.AppendLine($"ÉCHEC {sceneName} : aucun mur libre pour « {painting.Title} ».");
                            }
                        }
                        finally { instance.Remove(); }
                    }
                }
                else report.AppendLine($"OK {sceneName} : pas de tableau ({removed} retiré(s)).");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Tableaux]\n" + report);
            EditorUtility.DisplayDialog("Tableaux", report.ToString(), "OK");
        }

        /// <summary>
        /// Adds the painting (with its quiz) only on the floors that have none, without touching anything else
        /// (monsters, radio, NavMesh and objects moved by hand stay as they are).
        /// </summary>
        [MenuItem("Last Light/Intégration/Placer les tableaux manquants")]
        public static void PlaceMissingPaintings()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            PreparePaintingTextures(report);
            foreach (var floor in Floors)
            {
                var scene = EditorSceneManager.OpenScene(ScenesDir + floor.Scene + ".unity", OpenSceneMode.Single);
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
                if (root == null) { report.AppendLine($"ÉCHEC {floor.Scene} : pas de {RootName} (lancer d'abord « Placer monstres, radio et tableaux »)."); continue; }
                if (floor.Painting < 0) { report.AppendLine($"{floor.Scene} : pas de tableau à cet étage."); continue; }
                if (root.GetComponentInChildren<PaintingQuiz>(true) != null) { report.AppendLine($"{floor.Scene} : tableau déjà présent."); continue; }
                var baked = root.GetComponent<BakedNavMesh>();
                var spawn = FindInScene(scene, floor.Spawn) ?? FindInScene(scene, "Spawn_FromBelow") ?? FindInScene(scene, "Spawn_FromAbove");
                if (baked == null || baked.Data == null || spawn == null) { report.AppendLine($"ÉCHEC {floor.Scene} : NavMesh ou point d'arrivée introuvable."); continue; }
                var instance = NavMesh.AddNavMeshData(baked.Data);
                try
                {
                    if (!NavMesh.SamplePosition(spawn.position, out var start, 2f, NavMesh.AllAreas)) { report.AppendLine($"ÉCHEC {floor.Scene} : pas de NavMesh au point d'arrivée."); continue; }
                    var points = ReachablePoints(baked.Data.sourceBounds, start.position);
                    if (points.Count == 0) { report.AppendLine($"ÉCHEC {floor.Scene} : aucun point accessible."); continue; }
                    float max = points.Max(p => p.Length);
                    var painting = Paintings[floor.Painting];
                    if (FindWall(points, max, out var wallPoint, out var normal, out var standPoint))
                    {
                        var go = BuildPainting(painting, wallPoint, normal, FloorY(standPoint), root.transform);
                        report.AppendLine($"OK {floor.Scene} : tableau « {painting.Title} » à {go.transform.position:F1}.");
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                    }
                    else report.AppendLine($"ÉCHEC {floor.Scene} : aucun mur libre trouvé pour « {painting.Title} ».");
                }
                finally { instance.Remove(); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Intégration]\n" + report);
            EditorUtility.DisplayDialog("Tableaux", report.ToString(), "OK");
        }

        /// <summary>
        /// Where the monster waits: the farthest walk from the arrival (so: the farthest room), with room around it.
        /// Open floors (attic, basement): among the farthest spots, the one closest to the walls (a far corner).
        /// </summary>
        private static Spot MonsterSpot(List<Spot> points, float max, Floor floor)
        {
            var roomy = points.Where(p => p.Clearance >= 0.6f).ToList();
            if (floor.Corner)
            {
                var far = points.Where(p => p.Length >= 0.85f * max && p.Clearance >= 0.15f).ToList();
                var corner = far.OrderBy(p => p.Clearance).ThenByDescending(p => p.Length).FirstOrDefault();
                if (corner != null) return corner;
            }
            return Best(roomy, p => Mathf.Abs(p.Length - floor.Far * max)) ?? Best(points, p => Mathf.Abs(p.Length - floor.Far * max));
        }

        /// <summary>
        /// Moves only the monster of each floor to its far spot (farthest room; far corner in the attic and the basement),
        /// with the NavMesh already in the scene. Nothing else changes (paintings, radio, objects moved by hand).
        /// </summary>
        [MenuItem("Last Light/Intégration/Éloigner les monstres (tous les étages)")]
        public static void MoveAllMonstersFarther()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            foreach (var floor in Floors) report.AppendLine(MoveMonster(floor));
            Debug.Log("[Intégration]\n" + report);
            EditorUtility.DisplayDialog("Monstres", report.ToString(), "OK");
        }

        private static string MoveMonster(Floor floor)
        {
            var scene = EditorSceneManager.OpenScene(ScenesDir + floor.Scene + ".unity", OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            var baked = root != null ? root.GetComponent<BakedNavMesh>() : null;
            var monster = root != null ? root.GetComponentsInChildren<MonsterBase>(true).FirstOrDefault() : null;
            var spawn = FindInScene(scene, floor.Spawn) ?? FindInScene(scene, "Spawn_FromBelow") ?? FindInScene(scene, "Spawn_FromAbove");
            if (baked == null || baked.Data == null || monster == null || spawn == null)
                return $"ÉCHEC {floor.Scene} : monstre, NavMesh ou point d'arrivée introuvable (lancer d'abord « Placer monstres, radio et tableaux »).";
            var instance = NavMesh.AddNavMeshData(baked.Data);
            try
            {
                if (!NavMesh.SamplePosition(spawn.position, out var start, 2f, NavMesh.AllAreas)) return $"ÉCHEC {floor.Scene} : pas de NavMesh au point d'arrivée.";
                var points = ReachablePoints(baked.Data.sourceBounds, start.position);
                if (points.Count == 0) return $"ÉCHEC {floor.Scene} : aucun point accessible.";
                var spot = MonsterSpot(points, points.Max(p => p.Length), floor);
                Undo.RecordObject(monster.transform, "Éloigner le monstre");
                monster.transform.SetPositionAndRotation(spot.Pos, Quaternion.LookRotation(Flat(start.position - spot.Pos)));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return $"OK {floor.Scene} : {monster.name} à {spot.Length:0} m de marche de l'arrivée{(floor.Corner ? " (coin)" : "")}.";
            }
            finally { instance.Remove(); }
        }

        // ---------------- one floor ----------------

        private static void BuildFloor(Floor floor, StringBuilder report)
        {
            string path = ScenesDir + floor.Scene + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) { report.AppendLine($"ÉCHEC {floor.Scene} : scène introuvable."); return; }
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName).ToArray()) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            var spawn = FindInScene(scene, floor.Spawn) ?? FindInScene(scene, "Spawn_FromBelow") ?? FindInScene(scene, "Spawn_FromAbove");
            if (spawn == null) { report.AppendLine($"ÉCHEC {floor.Scene} : pas de point Spawn_From..."); return; }

            var data = BakeNavMesh(scene, floor.Scene);
            var baked = root.AddComponent<BakedNavMesh>();
            baked.Data = data;
            EditorUtility.SetDirty(baked);

            var instance = NavMesh.AddNavMeshData(data);
            try
            {
                if (!NavMesh.SamplePosition(spawn.position, out var start, 2f, NavMesh.AllAreas))
                {
                    report.AppendLine($"ÉCHEC {floor.Scene} : pas de NavMesh au point d'arrivée.");
                    return;
                }
                var points = ReachablePoints(data.sourceBounds, start.position);
                if (points.Count < 10) { report.AppendLine($"ÉCHEC {floor.Scene} : trop peu de sol accessible ({points.Count} points)."); return; }
                float max = points.Max(p => p.Length);

                // monster: far from the arrival (about 3/4 of the longest walk; the Xenomorph: as far as possible), with room around it
                var monsterSpot = MonsterSpot(points, max, floor);
                Vector3 look = Flat(start.position - monsterSpot.Pos);
                var monster = MonsterTestSceneBuilder.BuildMonsterFor(floor.Monster, monsterSpot.Pos, Quaternion.LookRotation(look));
                if (monster != null)
                {
                    monster.transform.SetParent(root.transform, true);
                    report.AppendLine($"{floor.Scene} : {monster.name} à {monsterSpot.Pos:F1} ({monsterSpot.Length:0} m de marche depuis l'arrivée).");
                }

                // painting: on a free wall, on the way (about 1/3 of the longest walk)
                var painting = floor.Painting >= 0 ? Paintings[floor.Painting] : null;
                if (painting == null) { }
                else if (FindWall(points, max, out var wallPoint, out var normal, out var standPoint))
                {
                    var go = BuildPainting(painting, wallPoint, normal, FloorY(standPoint), root.transform);
                    report.AppendLine($"{floor.Scene} : tableau « {painting.Title} » à {go.transform.position:F1}.");
                }
                else report.AppendLine($"ÉCHEC {floor.Scene} : aucun mur libre trouvé pour « {painting.Title} ».");

                // basement radio: half way, near a wall, away from the monster
                if (floor.Radio)
                {
                    var radioSpot = Best(points.Where(p => p.Clearance > 0.3f && p.Clearance < 0.9f && (p.Pos - monsterSpot.Pos).magnitude > 4f),
                                        p => Mathf.Abs(p.Length - 0.45f * max))
                                    ?? Best(points, p => Mathf.Abs(p.Length - 0.45f * max));
                    var radio = BuildRadio(radioSpot.Pos, root.transform);
                    if (radio != null) report.AppendLine($"{floor.Scene} : radio à {radio.transform.position:F1} (batterie {RadioBatterySeconds:0} s).");
                    else report.AppendLine($"ÉCHEC {floor.Scene} : prefab de la radio introuvable ({RadioPrefab}).");
                }
            }
            finally
            {
                instance.Remove();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------------- NavMesh ----------------

        private static NavMeshData BakeNavMesh(Scene scene, string sceneName)
        {
            var colliders = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider>(true))
                .Where(c => c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger).ToList();

            // things that move or that the player takes: not obstacles (monsters go through doorways, even closed doors)
            var ignored = new HashSet<Collider>();
            void Ignore<T>() where T : Component
            {
                foreach (var g in scene.GetRootGameObjects())
                    foreach (var c in g.GetComponentsInChildren<T>(true))
                        foreach (var col in c.GetComponentsInChildren<Collider>(true)) ignored.Add(col);
            }
            Ignore<Door>();
            Ignore<Openable>();
            Ignore<Collectible>();
            Ignore<KeyItem>();
            Ignore<Flashlight>();
            Ignore<Rigidbody>();
            Ignore<CharacterController>();
            Ignore<Unity.XR.CoreUtils.XROrigin>();

            var bounds = new Bounds();
            bool first = true;
            foreach (var c in colliders)
            {
                if (ignored.Contains(c)) continue;
                if (first) { bounds = c.bounds; first = false; }
                else bounds.Encapsulate(c.bounds);
            }
            bounds.Expand(1f);

            var sources = new List<NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && (c.isTrigger || ignored.Contains(c) || c.gameObject.scene != scene));

            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.3f;  // doorways of the manor are narrow
            settings.agentHeight = 1.7f;
            settings.agentClimb = 0.3f;
            settings.agentSlope = 45f;
            settings.minRegionArea = 0.5f;

            var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            data.name = "NavMesh_" + sceneName;
            string assetPath = $"{NavDir}/NavMesh_{sceneName}.asset";
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(data, assetPath);
            return data;
        }

        private class Spot
        {
            public Vector3 Pos;
            public float Length;     // walking distance from the arrival
            public float Clearance;  // distance to the nearest wall / obstacle
        }

        private static List<Spot> ReachablePoints(Bounds area, Vector3 start)
        {
            var list = new List<Spot>();
            var path = new NavMeshPath();
            const float step = 0.75f;
            for (float x = area.min.x; x <= area.max.x; x += step)
                for (float z = area.min.z; z <= area.max.z; z += step)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, start.y + 0.3f, z), out var hit, 0.6f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - start.y) > 0.6f) continue; // same storey only (not the stairs)
                    if (!NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float len = 0f;
                    for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas);
                    list.Add(new Spot { Pos = hit.position, Length = len, Clearance = edge.distance });
                }
            return list;
        }

        private static Spot Best(IEnumerable<Spot> spots, System.Func<Spot, float> cost)
        {
            Spot best = null;
            float bestCost = float.MaxValue;
            foreach (var s in spots)
            {
                float c = cost(s);
                if (c < bestCost) { bestCost = c; best = s; }
            }
            return best;
        }

        // ---------------- painting ----------------

        private static bool FindWall(List<Spot> points, float max, out Vector3 wallPoint, out Vector3 normal, out Vector3 standPoint)
        {
            wallPoint = normal = standPoint = Vector3.zero;
            float target = 0.35f * max;
            // first on the way (15-65 % of the longest walk), then anywhere if no wall fits there
            var ordered = points.Where(p => p.Length >= Mathf.Max(3f, 0.15f * max) && p.Length <= 0.65f * max)
                .OrderBy(p => Mathf.Abs(p.Length - target))
                .Concat(points.Where(p => p.Length >= 2f && (p.Length < Mathf.Max(3f, 0.15f * max) || p.Length > 0.65f * max))
                    .OrderBy(p => Mathf.Abs(p.Length - target)))
                .ToList();
            // pass 1: frame centre at 1.55 m, wide flat wall; pass 2 (low ceiling, e.g. the 2.2 m basement): 1.4 m, smaller wall
            foreach (var pass in new[] { (eyeH: 1.55f, halfW: 0.9f, halfH: 0.6f, box: new Vector3(1f, 0.65f, 0.3f)),
                                         (eyeH: 1.40f, halfW: 0.6f, halfH: 0.4f, box: new Vector3(0.65f, 0.45f, 0.25f)) })
            foreach (var p in ordered)
            {
                Vector3 eye = p.Pos + Vector3.up * pass.eyeH;
                for (int d = 0; d < 8; d++)
                {
                    Vector3 dir = Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward;
                    if (!Physics.Raycast(eye, dir, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.distance < 0.6f || Mathf.Abs(hit.normal.y) > 0.15f || IsMovable(hit.collider)) continue;
                    Vector3 n = Flat(hit.normal);
                    if (!FlatFreeWall(hit.point, n, pass.halfW, pass.halfH, pass.box)) continue;
                    wallPoint = hit.point;
                    normal = n;
                    standPoint = p.Pos;
                    return true;
                }
            }
            return false;
        }

        // the wall is flat over the whole frame (no door, no corner) and nothing stands in front of it
        private static bool FlatFreeWall(Vector3 point, Vector3 n, float halfW, float halfH, Vector3 box)
        {
            Vector3 right = Vector3.Cross(Vector3.up, n);
            foreach (float a in new[] { -halfW, 0f, halfW })
                foreach (float b in new[] { -halfH, halfH })
                {
                    Vector3 from = point + n * 0.3f + right * a + Vector3.up * b;
                    if (!Physics.Raycast(from, -n, out var h, 0.45f, ~0, QueryTriggerInteraction.Ignore)) return false;
                    if (Vector3.Dot(h.normal, n) < 0.95f || Mathf.Abs(h.distance - 0.3f) > 0.04f || IsMovable(h.collider)) return false;
                }
            var rot = Quaternion.LookRotation(n);
            return !Physics.CheckBox(point + n * 0.4f, box, rot, ~0, QueryTriggerInteraction.Ignore);
        }

        private static bool IsMovable(Collider c) =>
            c.GetComponentInParent<Door>() != null || c.GetComponentInParent<Openable>() != null ||
            c.attachedRigidbody != null || c.GetComponentInParent<XRBaseInteractable>() != null;

        private static GameObject BuildPainting(Painting p, Vector3 wallPoint, Vector3 normal, float floorY, Transform parent)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PaintDir}/{p.File}");
            float aspect = tex != null ? (float)tex.width / tex.height : 0.7f;
            float w, h;
            if (p.Wide) { w = p.Size; h = w / aspect; }
            else { h = p.Size; w = h * aspect; }
            const float frame = 0.08f;

            var root = new GameObject("Tableau_" + p.Title);
            root.transform.SetParent(parent, false);
            Vector3 center = new Vector3(wallPoint.x, Mathf.Clamp(wallPoint.y, floorY + 1.3f, floorY + 1.6f), wallPoint.z) + normal * 0.035f;
            root.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-normal)); // +Z into the wall

            // the canvas (a Quad shows its face towards -Z: the room)
            var canvasGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            canvasGo.name = "Toile";
            Object.DestroyImmediate(canvasGo.GetComponent<Collider>());
            canvasGo.transform.SetParent(root.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            canvasGo.transform.localScale = new Vector3(w, h, 1f);
            canvasGo.GetComponent<Renderer>().sharedMaterial = CanvasMaterial(p, tex);

            // gilded frame
            var frameMat = FrameMaterial();
            void Bar(string n, Vector3 pos, Vector3 size)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = n;
                Object.DestroyImmediate(bar.GetComponent<Collider>());
                bar.transform.SetParent(root.transform, false);
                bar.transform.localPosition = pos;
                bar.transform.localScale = size;
                bar.GetComponent<Renderer>().sharedMaterial = frameMat;
            }
            Bar("Cadre_Haut", new Vector3(0f, h / 2f + frame / 2f, -0.02f), new Vector3(w + 2f * frame, frame, 0.06f));
            Bar("Cadre_Bas", new Vector3(0f, -h / 2f - frame / 2f, -0.02f), new Vector3(w + 2f * frame, frame, 0.06f));
            Bar("Cadre_Gauche", new Vector3(-w / 2f - frame / 2f, 0f, -0.02f), new Vector3(frame, h, 0.06f));
            Bar("Cadre_Droite", new Vector3(w / 2f + frame / 2f, 0f, -0.02f), new Vector3(frame, h, 0.06f));

            // to interact (VR grip near it / PC E)
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, -0.04f);
            box.size = new Vector3(w + 2f * frame, h + 2f * frame, 0.1f);
            root.AddComponent<XRSimpleInteractable>();
            var quiz = root.AddComponent<PaintingQuiz>();
            var so = new SerializedObject(quiz);
            so.FindProperty("paintingTitle").stringValue = p.Title;
            so.FindProperty("painter").stringValue = p.Painter;
            so.FindProperty("country").stringValue = p.Country;
            so.FindProperty("funFact").stringValue = p.Fact;
            so.ApplyModifiedPropertiesWithoutUndo();

            // a warm spot light from above, to make it stand out in the dark
            var lightGo = new GameObject("Eclairage_Tableau");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, h / 2f + 0.45f, -0.75f);
            lightGo.transform.rotation = Quaternion.LookRotation(root.transform.position - lightGo.transform.position);
            var spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 70f;
            spot.innerSpotAngle = 40f;
            spot.range = 3.5f;
            spot.intensity = 3f;
            spot.color = new Color(1f, 0.85f, 0.65f);
            spot.shadows = LightShadows.None;
            return root;
        }

        private static Material CanvasMaterial(Painting p, Texture2D tex)
        {
            string path = $"{PaintDir}/Mat_{System.IO.Path.GetFileNameWithoutExtension(p.File)}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.25f);
            // a little glow so it is readable even with the flashlight off
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", new Color(0.3f, 0.28f, 0.25f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material FrameMaterial()
        {
            string path = $"{PaintDir}/Mat_Cadre_Dore.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.55f, 0.38f, 0.14f));
            mat.SetFloat("_Metallic", 0.75f);
            mat.SetFloat("_Smoothness", 0.5f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void PreparePaintingTextures(StringBuilder report)
        {
            foreach (var p in Paintings)
            {
                string path = $"{PaintDir}/{p.File}";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) { report.AppendLine($"Image manquante : {path}"); continue; }
                if (importer.maxTextureSize != 2048 || importer.npotScale != TextureImporterNPOTScale.None)
                {
                    importer.maxTextureSize = 2048;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
            }
        }

        // ---------------- radio ----------------

        private static GameObject BuildRadio(Vector3 navPoint, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RadioPrefab);
            if (prefab == null) return null;
            var radio = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            radio.name = "Radio_Xenomorphe";
            NavMesh.FindClosestEdge(navPoint, out var edge, NavMesh.AllAreas);
            Vector3 toRoom = edge.distance > 0.01f ? Flat(navPoint - edge.position) : Vector3.forward;
            radio.transform.rotation = Quaternion.LookRotation(toRoom);
            SetBottom(radio, new Vector3(navPoint.x, FloorY(navPoint), navPoint.z));
            if (radio.GetComponentInChildren<Collider>() == null) radio.AddComponent<BoxCollider>();

            // 3 "Creepy" tracks, 3D (same as the old radio of the ground floor)
            var clips = new[] { "Creepy Part 1", "Creepy Part 2", "Creepy Part 3" };
            var vols = new[] { 1f, 0.6f, 0.6f };
            var builtIn = radio.GetComponentInChildren<AudioSource>(true);
            var sources = new List<AudioSource>();
            for (int i = 0; i < clips.Length; i++)
            {
                AudioSource s;
                if (i == 0 && builtIn != null) s = builtIn;
                else
                {
                    s = new GameObject("Piste_" + (i + 1)).AddComponent<AudioSource>();
                    s.transform.SetParent(radio.transform, false);
                }
                s.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RadioAudio + clips[i] + ".mp3");
                s.volume = vols[i];
                s.loop = true;
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 1.5f;
                s.maxDistance = 18f;
                sources.Add(s);
            }

            // small red glow while it plays
            var glowGo = new GameObject("Lueur_Radio");
            glowGo.transform.SetParent(radio.transform, false);
            glowGo.transform.localPosition = Vector3.up * 0.6f;
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.35f, 0.2f);
            glow.intensity = 1.5f;
            glow.range = 3f;
            glow.shadows = LightShadows.None;

            if (radio.GetComponent<XRSimpleInteractable>() == null) radio.AddComponent<XRSimpleInteractable>();
            var lure = radio.AddComponent<LureObject>();
            var lso = new SerializedObject(lure);
            lso.FindProperty("lifetime").floatValue = RadioBatterySeconds;
            lso.FindProperty("cooldown").floatValue = 0f;
            lso.FindProperty("controlledByRadio").boolValue = true;
            lso.FindProperty("singleUse").boolValue = true;
            lso.FindProperty("glow").objectReferenceValue = glow;
            lso.ApplyModifiedPropertiesWithoutUndo();

            var ri = radio.AddComponent<RadioInteractive>();
            var rso = new SerializedObject(ri);
            var arr = rso.FindProperty("sources");
            arr.arraySize = sources.Count;
            for (int i = 0; i < sources.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = sources[i];
            rso.ApplyModifiedPropertiesWithoutUndo();
            return radio;
        }

        private static void RemoveGroundRadio(StringBuilder report)
        {
            string path = ScenesDir + "Manor_GroundFloor.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int removed = 0;
            foreach (var g in scene.GetRootGameObjects())
                foreach (var r in g.GetComponentsInChildren<RadioInteractive>(true))
                {
                    if (r == null) continue;
                    var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
                    Object.DestroyImmediate(go);
                    removed++;
                }
            if (removed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            report.AppendLine(removed > 0 ? "Manor_GroundFloor : ancienne radio retirée (elle est maintenant au sous-sol)."
                                          : "Manor_GroundFloor : pas de radio à retirer.");
        }

        // ---------------- helpers ----------------

        private static Transform FindInScene(Scene scene, string name)
        {
            foreach (var g in scene.GetRootGameObjects())
                foreach (var t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized;
        }

        // the real floor height under a NavMesh point
        private static float FloorY(Vector3 p)
        {
            return Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y : p.y;
        }

        private static void SetBottom(GameObject go, Vector3 bottomCenter)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { go.transform.position = bottomCenter; return; }
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            go.transform.position += new Vector3(bottomCenter.x - b.center.x, bottomCenter.y - b.min.y, bottomCenter.z - b.center.z);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
