using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Manoir sur 5 niveaux, une scène par niveau : Manor_Basement, Manor_GroundFloor, Manor_FirstFloor, Manor_SecondFloor, Manor_Attic.
    /// Même emprise partout (x -10..10, z 0..18), couloir central x -1,25..1,25.
    /// Escalier DÉCORATIF au même endroit à chaque niveau (couloir, contre le mur est, x -0,13..1,12, z 11,32..14,68) :
    /// volée montante vers le nord, volée descendante juste en dessous (vers le sud). Aucune transition de scène :
    /// chaque extrémité se perd dans le noir (cage noire) et est fermée par un mur invisible.
    /// Repères vides Spawn_FromBelow / Spawn_FromAbove pour brancher plus tard les transitions.
    /// Le rez-de-chaussée (scène d'Ilaina) n'est que complété : trémies, escaliers, cage, déplacement d'un cadre et d'une lumière, radio.
    /// </summary>
    public static partial class ManorFloors
    {
        public const string SceneDir = "Assets/_Project/Scenes/";
        public const string Ground = SceneDir + "Manor_GroundFloor.unity";
        public const string Basement = SceneDir + "Manor_Basement.unity";
        public const string First = SceneDir + "Manor_FirstFloor.unity";
        public const string Second = SceneDir + "Manor_SecondFloor.unity";
        public const string Attic = SceneDir + "Manor_Attic.unity";

        const string MatDir = "Assets/_Project/Materials/ManorFloors";
        const string MeshDir = MatDir + "/Generated";
        const string PrefabDir = "Assets/_Project/Prefabs/Manor";
        const string ManoirMat = "Assets/_Project/Materials/Manoir/";
        const string TP = "Assets/ThirdParty/";
        const string DoorPrefab = TP + "FpsHorrorKit/Prefabs/Doors/GothicDoor.prefab";

        // dimensions (identiques au rez-de-chaussée)
        const float H = 2.6f;          // hauteur sous plafond
        const float T = 0.2f;          // épaisseur des murs
        const float Lambris = 0.9f;    // hauteur du soubassement
        const float Face = T / 2 + 0.03f;
        const float Story = 2.7f;      // d'un étage à l'autre (plafond + dalle 0,10)
        const float HCave = 2.2f;      // sous-sol

        // escalier
        public const float SX0 = -0.13f, SX1 = 1.12f;   // emprise en x (limon ouest -> mur est)
        public const float SZ0 = 11.32f, SZ1 = 14.68f;  // volée d'étage (15 x 0,18 m, giron 0,24 m)
        const float Tread = 0.24f;
        const int StoryRisers = 15;
        const int CaveRisers = 13;                       // 13 x 0,177 = 2,30 (sous-sol -> rez-de-chaussée)
        const float CaveZ0 = SZ1 - (CaveRisers - 1) * Tread; // 11,80
        const float StepX0 = -0.08f;                     // bord des marches (après le limon)

        static readonly StringBuilder rep = new StringBuilder();
        static Transform root, grpMeubles, grpObjets, grpPortes, grpLumieres, grpEscalier, grpInvisibles;
        static string sceneTag;
        static MessageUI messageUI;
        static float doorScale, doorYaw, openW, openH;

        // ================================================================== menus
        [MenuItem("Last Light/Manoir étages/1. Escaliers du rez-de-chaussée")]
        public static void BuildGround()
        {
            Begin("GroundFloor");
            var scene = EditorSceneManager.OpenScene(Ground, OpenSceneMode.Single);
            root = GameObject.Find("Manoir").transform;
            var old = root.Find("Escalier"); if (old != null) Object.DestroyImmediate(old.gameObject); // seulement ce que ce script a créé
            grpEscalier = Group("Escalier");
            grpInvisibles = Group("Escalier/Murs_Invisibles");
            grpMeubles = root.Find("Meubles"); grpObjets = root.Find("Objets_Attrapables"); grpLumieres = root.Find("Lumieres");

            // trémies : on remplace le maillage du plafond et du sol (mêmes objets, mêmes bornes pour la mini-carte)
            DefineShellBuffers();
            CeilingWithHole(H, -10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, SZ0, SZ1, "plafond");
            FloorWithHole(-10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, CaveZ0, SZ1, "parquet");
            ReplaceMesh(root.Find("Plafond"), "plafond");
            ReplaceMesh(root.Find("Sol_Parquet"), "parquet");

            StairsUp(H);
            StairsDown(-(HCave + 0.1f), CaveRisers, CaveZ0);
            FlushTo(grpEscalier);
            Spawns(true, true);

            // ce qui gênait l'escalier
            var cadre = grpMeubles.Find("hanging_picture_frame_c");
            if (cadre != null && cadre.position.x > 1f && Mathf.Abs(cadre.position.z - 13f) < 0.5f) { cadre.position += new Vector3(0, 0, 9.0f - cadre.position.z); rep.AppendLine("Cadre du mur est du couloir déplacé de z 13 à z 9 (l'escalier passe devant)."); }
            var lum = grpLumieres.Find("Lumiere_Couloir");
            if (lum != null && Mathf.Abs(lum.position.x) < 0.1f) { lum.position = new Vector3(-0.6f, lum.position.y, lum.position.z); rep.AppendLine("Lumière du couloir décalée vers l'ouest (x -0,6) : elle était au-dessus de la volée."); }

            Radio();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            End();
        }

        [MenuItem("Last Light/Manoir étages/2. Construire les 4 autres niveaux")]
        public static void BuildOthers()
        {
            MakePrefabs();
            BuildBasement();
            BuildFirst();
            BuildSecond();
            BuildAttic();
            AddToBuild();
        }

        [MenuItem("Last Light/Manoir étages/3. Ajouter les 5 scènes au Build")]
        public static void AddToBuild()
        {
            var list = EditorBuildSettings.scenes.ToList();
            foreach (var p in new[] { Ground, Basement, First, Second, Attic })
                if (!list.Any(s => s.path == p)) list.Add(new EditorBuildSettingsScene(p, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ================================================================== cadre commun
        static void Begin(string tag)
        {
            rep.Clear(); sceneTag = tag;
            Directory.CreateDirectory(MeshDir); Directory.CreateDirectory(PrefabDir);
            bufs.Clear();
            MakeMaterials();
            rep.AppendLine("# " + tag);
        }

        static void End()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText($"Logs/manor_{sceneTag}.txt", rep.ToString());
            Debug.Log($"[Manoir étages] {sceneTag} : terminé (rapport Logs/manor_{sceneTag}.txt)");
        }

        static Transform Group(string path)
        {
            Transform parent = root;
            foreach (var n in path.Split('/'))
            {
                var t = parent.Find(n);
                if (t == null) { t = new GameObject(n).transform; t.SetParent(parent, false); }
                parent = t;
            }
            return parent;
        }

        /// <summary>
        /// Nouvelle scène : copie depuis le rez-de-chaussée des objets « système » (joueurs, XR, UI, volume, lampe, ambiance)
        /// par duplication éditeur (les liens entre eux et avec les prefabs sont conservés), puis ajoute un repère Manoir vide.
        /// </summary>
        static Scene NewLevel(string path, Vector3 spawn, float yaw)
        {
            var ground = EditorSceneManager.OpenScene(Ground, OpenSceneMode.Single);
            // réglages d'ambiance (propres à chaque scène)
            var amb = RenderSettings.ambientLight; var fogC = RenderSettings.fogColor; float fogD = RenderSettings.fogDensity; bool fog = RenderSettings.fog; var fogM = RenderSettings.fogMode;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            string[] names = { "SceneLoader", "XR Interaction Manager", "Messages", "Global Volume", "XR Origin (XR Rig)", "Joueur", "Flashlight", "GameManager", "Ambiance manoir", "GameOverScreen" };
            var src = ground.GetRootGameObjects().Where(g => names.Contains(g.name)).ToArray();
            Selection.objects = src;
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            var dups = Selection.gameObjects.Where(g => g.transform.parent == null).ToArray();
            foreach (var d in dups)
            {
                SceneManager.MoveGameObjectToScene(d, scene);
                var orig = src.FirstOrDefault(s => d.name.StartsWith(s.name));
                if (orig != null) d.name = orig.name;
            }
            Selection.objects = new Object[0];
            rep.AppendLine($"Copiés depuis le rez-de-chaussée : {string.Join(", ", dups.Select(d => d.name))}");
            EditorSceneManager.CloseScene(ground, true); // fermée sans enregistrer
            SceneManager.SetActiveScene(scene);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = amb;
            RenderSettings.fog = fog; RenderSettings.fogMode = fogM; RenderSettings.fogColor = fogC; RenderSettings.fogDensity = fogD;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = null; RenderSettings.reflectionIntensity = 0f;

            // le gestionnaire du rez-de-chaussée sans la carte ni l'objectif (propres aux reliques du rez-de-chaussée)
            var gm = GameObject.Find("GameManager");
            if (gm != null)
            {
                foreach (var c in gm.GetComponents<MonoBehaviour>())
                    if (c != null && (c.GetType().Name == "GameHUD" || c.GetType().Name == "ManorGoal")) Object.DestroyImmediate(c);
            }

            foreach (var n in new[] { "XR Origin (XR Rig)", "Joueur" })
            {
                var g = GameObject.Find(n);
                if (g != null) g.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0, yaw, 0));
            }
            var msg = GameObject.Find("Messages");
            messageUI = msg != null ? msg.GetComponent<MessageUI>() : null;

            root = new GameObject("Manoir").transform;
            grpMeubles = Group("Meubles"); grpObjets = Group("Objets_Attrapables"); grpPortes = Group("Portes");
            grpLumieres = Group("Lumieres"); grpEscalier = Group("Escalier"); grpInvisibles = Group("Escalier/Murs_Invisibles");
            MeasureDoor();
            EditorSceneManager.SaveScene(scene, path);
            return scene;
        }

        static void SaveLevel(Scene scene)
        {
            Validate();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            End();
        }

        // ================================================================== géométrie : boîtes quelconques fusionnées par matériau
        class Buf { public Material mat; public float tile; public bool collide; public string name; public readonly List<Vector3[]> hex = new List<Vector3[]>(); }
        static readonly Dictionary<string, Buf> bufs = new Dictionary<string, Buf>();

        static void Def(string key, string name, Material m, float tile, bool collide) => bufs[key] = new Buf { name = name, mat = m, tile = tile, collide = collide };

        static Vector3[] Corners(Vector3 c, Vector3 s, Quaternion r)
        {
            var h = s / 2; var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = c + r * new Vector3((i & 1) != 0 ? h.x : -h.x, (i & 2) != 0 ? h.y : -h.y, (i & 4) != 0 ? h.z : -h.z);
            return v;
        }
        static void Box(string key, Vector3 c, Vector3 s) => bufs[key].hex.Add(Corners(c, s, Quaternion.identity));
        static void RBox(string key, Vector3 c, Vector3 s, Quaternion r) => bufs[key].hex.Add(Corners(c, s, r));
        static void MinMax(string key, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            if (x1 - x0 < 0.001f || y1 - y0 < 0.001f || z1 - z0 < 0.001f) return;
            Box(key, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, y1 - y0, z1 - z0));
        }

        /// <summary>Panneau vertical (x0..x1) dont le bas et le haut sont deux segments en (z, y) : limons, cloison sous l'escalier.</summary>
        static void SlopedPanel(string key, float x0, float x1, float za, float zb, float yBotA, float yBotB, float yTopA, float yTopB)
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) != 0 ? x1 : x0; bool top = (i & 2) != 0; bool b = (i & 4) != 0;
                v[i] = new Vector3(x, top ? (b ? yTopB : yTopA) : (b ? yBotB : yBotA), b ? zb : za);
            }
            bufs[key].hex.Add(v);
        }

        static readonly int[][] FaceIdx = { new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 } };

        static Mesh BuildMesh(Buf b, string meshName)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (var hx in b.hex)
            {
                Vector3 hc = Vector3.zero; foreach (var p in hx) hc += p; hc /= 8f;
                foreach (var f in FaceIdx)
                {
                    Vector3 p0 = hx[f[0]], p1 = hx[f[1]], p2 = hx[f[2]], p3 = hx[f[3]];
                    Vector3 nn = Vector3.Cross(p2 - p0, p3 - p1);
                    if (nn.sqrMagnitude < 1e-8f) continue; // face dégénérée (triangle)
                    nn.Normalize();
                    Vector3 fc = (p0 + p1 + p2 + p3) / 4f;
                    if (Vector3.Dot(nn, fc - hc) < 0) nn = -nn;
                    int i0 = v.Count;
                    foreach (var p in new[] { p0, p1, p2, p3 })
                    {
                        v.Add(p); n.Add(nn);
                        float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
                        uv.Add((ax >= ay && ax >= az ? new Vector2(p.z, p.y) : ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) * b.tile);
                    }
                    Tri(tri, v, nn, i0, i0 + 1, i0 + 2); Tri(tri, v, nn, i0, i0 + 2, i0 + 3);
                }
            }
            string path = $"{MeshDir}/{sceneTag}_{meshName}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = meshName;
            mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void Tri(List<int> tri, List<Vector3> v, Vector3 n, int a, int b, int c)
        {
            Vector3 cr = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (cr.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(cr, n) >= 0) { tri.Add(a); tri.Add(b); tri.Add(c); } else { tri.Add(a); tri.Add(c); tri.Add(b); }
        }

        /// <summary>Crée un objet par tampon non vide (enfant de parent), puis vide les tampons.</summary>
        static void FlushTo(Transform parent, params string[] only)
        {
            foreach (var kv in bufs.ToList())
            {
                var b = kv.Value;
                if (b.hex.Count == 0 || (only.Length > 0 && !only.Contains(kv.Key))) continue;
                var mesh = BuildMesh(b, b.name);
                var old = parent.Find(b.name); if (old != null) Object.DestroyImmediate(old.gameObject);
                var go = new GameObject(b.name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = b.mat;
                if (b.collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                SetStatic(go);
                b.hex.Clear();
            }
        }

        static void ReplaceMesh(Transform target, string key)
        {
            var b = bufs[key];
            var mesh = BuildMesh(b, b.name);
            target.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mc = target.GetComponent<MeshCollider>(); if (mc != null) mc.sharedMesh = mesh;
            b.hex.Clear();
            rep.AppendLine($"{target.name} : maillage remplacé par {b.name} (trémie pour l'escalier).");
        }

        static void SetStatic(GameObject go) =>
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);

        // ================================================================== coque : murs, sols, plafonds
        static void DefineShellBuffers()
        {
            Def("papier", "Murs_PapierPeint", matPapier, 1f / 1.2f, true);
            Def("lambris", "Murs_Lambris", matLambris, 1f, true);
            Def("parquet", "Sol_Parquet", matParquet, 0.5f, true);
            Def("plafond", "Plafond", matPlafond, 0.4f, true);
            Def("noir", "Cage_Noire", matNoir, 1f, true);
            Def("marche", "Marches", matMarche, 1f / 1.5f, false);
            Def("bois", "Limons_Contremarches", matBoisSombre, 1f, false);
            Def("rampe", "Rampes_Balustres", matRampe, 1f, false);
            Def("soffite", "Sous_Face", matPlafond, 0.4f, false);
            Def("cloisonP", "Cloison_PapierPeint", matPapier, 1f / 1.2f, true);
            Def("cloisonL", "Cloison_Lambris", matLambris, 1f, true);
        }

        struct Op { public float at; public Op(float a) { at = a; } }

        /// <summary>Mur le long de X (z constant) avec des ouvertures de porte, comme au rez-de-chaussée.</summary>
        static void WallX(float z, float x0, float x1, params float[] doors) =>
            Segments(x0, x1, doors, (a, b, y0, y1, th) => new Vector3((a + b) / 2, (y0 + y1) / 2, z), (a, b, y0, y1, th) => new Vector3(b - a, y1 - y0, th));

        static void WallZ(float x, float z0, float z1, params float[] doors) =>
            Segments(z0, z1, doors, (a, b, y0, y1, th) => new Vector3(x, (y0 + y1) / 2, (a + b) / 2), (a, b, y0, y1, th) => new Vector3(th, y1 - y0, b - a));

        delegate Vector3 Fn(float a, float b, float y0, float y1, float th);
        static string wallUp = "papier", wallLow = "lambris"; static float wallH = H;

        static void Segments(float s, float e, float[] doors, Fn center, Fn size)
        {
            float cur = s - T / 2;
            foreach (var at in doors.OrderBy(q => q))
            {
                float a = at - openW / 2, b = at + openW / 2;
                Solid(cur, a, center, size);
                Box(wallUp, center(a, b, openH, wallH, T), size(a, b, openH, wallH, T)); // linteau
                cur = b;
            }
            Solid(cur, e + T / 2, center, size);
        }

        static void Solid(float a, float b, Fn center, Fn size)
        {
            if (b - a < 0.01f) return;
            if (wallLow != null)
            {
                Box(wallLow, center(a, b, 0, Lambris, T + 0.06f), size(a, b, 0, Lambris, T + 0.06f));
                Box(wallUp, center(a, b, Lambris, wallH, T), size(a, b, Lambris, wallH, T));
            }
            else Box(wallUp, center(a, b, 0, wallH, T), size(a, b, 0, wallH, T));
        }

        /// <summary>Dalle horizontale (y0..y0+0,1) percée d'une trémie rectangulaire.</summary>
        static void SlabWithHole(string key, float y0, float x0, float x1, float z0, float z1, float hx0, float hx1, float hz0, float hz1)
        {
            float y1 = y0 + 0.1f;
            MinMax(key, x0, y0, z0, x1, y1, hz0);
            MinMax(key, x0, y0, hz1, x1, y1, z1);
            MinMax(key, x0, y0, hz0, hx0, y1, hz1);
            MinMax(key, hx1, y0, hz0, x1, y1, hz1);
        }
        static void CeilingWithHole(float h, float x0, float x1, float z0, float z1, float hx0, float hx1, float hz0, float hz1, string key) => SlabWithHole(key, h, x0, x1, z0, z1, hx0, hx1, hz0, hz1);
        static void FloorWithHole(float x0, float x1, float z0, float z1, float hx0, float hx1, float hz0, float hz1, string key) => SlabWithHole(key, -0.1f, x0, x1, z0, z1, hx0, hx1, hz0, hz1);

        // ================================================================== escaliers
        /// <summary>
        /// Volée droite montant vers +z : n contremarches de « rise », giron Tread, de (zB, yB) à (zB + (n-1)·giron, yB + n·rise).
        /// Visuel seul (marches sans collider) + rampe invisible (BoxCollider incliné) sur la ligne des nez de marche.
        /// </summary>
        static void Flight(string tag, float zB, float yB, int n, float rise, bool limonOuest, bool garde, bool mainCouranteEst, bool mainCouranteOuest)
        {
            float t = Tread, zTop = zB + (n - 1) * t, yTop = yB + n * rise, k = rise / t;
            float Line(float z) => yB + rise + (z - zB) * k;  // ligne des nez de marche
            float zA = zB - t;                                 // la ligne coupe le sol bas ici

            for (int i = 0; i < n - 1; i++)
            {
                float top = yB + (i + 1) * rise, z0 = zB + i * t;
                MinMax("marche", StepX0, top - 0.035f, z0 - 0.025f, SX1, top, z0 + t);   // marche (avec nez)
                MinMax("bois", StepX0, top - rise, z0, SX1, top - 0.035f, z0 + 0.025f);  // contremarche
            }
            MinMax("bois", StepX0, yTop - rise, zTop - 0.025f, SX1, yTop - 0.1f, zTop);  // dernière contremarche (sous la dalle)
            // sous-face (plâtre) parallèle à la volée
            SlopedPanel("soffite", StepX0, SX1, zA + 0.2f / k, zTop, yB - 0.03f, yTop - 0.23f, yB, yTop - 0.2f);

            if (limonOuest)
            {
                SlopedPanel("bois", SX0, StepX0, zA, zTop, yB, yTop - 0.3f, yB + 0.06f, yTop + 0.06f);
                SlopedPanel("bois", SX1 - 0.03f, SX1, zA, zTop, yB, yTop - 0.3f, yB + 0.04f, yTop + 0.04f); // limon contre le mur
            }
            if (garde)
            {
                // balustres (2 par marche), poteaux en bas et en haut, main courante inclinée
                const float bx = -0.105f, s = 0.035f;
                for (int i = 0; i < n - 1; i++)
                    foreach (var f in new[] { 0.3f, 0.75f })
                    {
                        float z = zB + i * t + f * t;
                        MinMax("rampe", bx - s / 2, Line(z) + 0.06f, z - s / 2, bx + s / 2, Line(z) + 0.86f, z + s / 2);
                    }
                MinMax("rampe", bx - 0.05f, yB, zB - 0.12f, bx + 0.05f, yB + 1.05f, zB - 0.02f);           // poteau de départ
                MinMax("rampe", bx - 0.05f, yTop - 0.3f, zTop - 0.05f, bx + 0.05f, yTop + 1.0f, zTop + 0.05f); // poteau d'arrivée
                SlopedPanel("rampe", bx - 0.03f, bx + 0.03f, zB - 0.07f, zTop, Line(zB - 0.07f) + 0.86f, yTop + 0.86f, Line(zB - 0.07f) + 0.92f, yTop + 0.92f);
                AddSlopedGuard(tag + "_Garde_Ouest", -0.115f, zA, yB, zTop, yTop);
            }
            if (mainCouranteEst) WallRail(SX1 - 0.06f, zB, zTop, Line);
            if (mainCouranteOuest) WallRail(SX0 + 0.06f - 0.02f, zB, zTop, Line);

            // rampe de marche invisible : le joueur glisse dessus comme sur les marches
            var ramp = new GameObject(tag + "_Rampe_Invisible");
            ramp.transform.SetParent(grpInvisibles, false);
            float len = Mathf.Sqrt((zTop - zA) * (zTop - zA) + (yTop - yB) * (yTop - yB)), ang = Mathf.Atan2(yTop - yB, zTop - zA) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(-ang, 0, 0);
            const float th = 0.3f;
            ramp.transform.SetPositionAndRotation(new Vector3((SX0 + SX1) / 2, (yB + yTop) / 2, (zA + zTop) / 2) - rot * Vector3.up * (th / 2), rot);
            ramp.AddComponent<BoxCollider>().size = new Vector3(SX1 - SX0, th, len);
            rep.AppendLine($"Volée {tag} : {n} contremarches de {rise * 100:F1} cm, giron {t * 100:F0} cm, de (z {zB:F2}, y {yB:F2}) à (z {zTop:F2}, y {yTop:F2}), pente {ang:F1}°, largeur libre {SX1 - StepX0:F2} m");
        }

        static void WallRail(float x, float zB, float zTop, System.Func<float, float> line)
        {
            SlopedPanel("rampe", x - 0.025f, x + 0.025f, zB, zTop, line(zB) + 0.84f, line(zTop) + 0.84f, line(zB) + 0.89f, line(zTop) + 0.89f);
            for (float z = zB + 0.3f; z < zTop; z += 1.1f)
                MinMax("rampe", x - 0.01f, line(z) + 0.78f, z - 0.015f, x + 0.04f + (x > 0.5f ? 0.03f : -0.03f), line(z) + 0.84f, z + 0.015f);
        }

        static void AddSlopedGuard(string name, float x, float zA, float yB, float zTop, float yTop)
        {
            var g = new GameObject(name); g.transform.SetParent(grpInvisibles, false);
            float len = Mathf.Sqrt((zTop - zA) * (zTop - zA) + (yTop - yB) * (yTop - yB)), ang = Mathf.Atan2(yTop - yB, zTop - zA) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(-ang, 0, 0);
            g.transform.SetPositionAndRotation(new Vector3(x, (yB + yTop) / 2, (zA + zTop) / 2) + rot * Vector3.up * 0.9f, rot);
            // the bottom end is cut so that the tilted box does not stick out at the foot of the stairs
            // (its top corner went ~1 m into the corridor, at head height: you had to walk around it)
            float cut = Mathf.Min(len * 0.5f, 1.7f * Mathf.Tan(ang * Mathf.Deg2Rad));
            var box = g.AddComponent<BoxCollider>();
            box.size = new Vector3(0.04f, 1.6f, len - cut);
            box.center = new Vector3(0f, 0f, cut / 2f);
        }

        static void Invisible(string name, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            var g = new GameObject(name); g.transform.SetParent(grpInvisibles, false);
            g.transform.position = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
            g.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
        }

        /// <summary>Volée montante du niveau (vers le niveau supérieur) : s'enfonce dans une cage noire au-dessus du plafond.</summary>
        static void StairsUp(float ceilingH)
        {
            Flight("Montee", SZ0, 0f, StoryRisers, Story / StoryRisers, true, true, true, false);
            // cloison sous la volée, côté couloir (cache la volée descendante et empêche de passer dessous)
            float k = (Story / StoryRisers) / Tread, lineB = Story / StoryRisers;
            float Under(float z) => lineB + (z - SZ0) * k - 0.30f;
            float zs = SZ0 + (0.30f - lineB) / k, z09 = SZ0 + (Lambris + 0.30f - lineB) / k;
            const float cx0 = -0.15f, cx1 = -0.09f;
            SlopedPanel("cloisonL", cx0, cx1, zs, z09, 0, 0, 0, Lambris);
            SlopedPanel("cloisonL", cx0, cx1, z09, SZ1, 0, 0, Lambris, Lambris);
            SlopedPanel("cloisonP", cx0, cx1, z09, SZ1, Lambris, Lambris, Lambris, Under(SZ1));
            // cage noire au-dessus du plafond, fermée en haut
            float y0 = ceilingH, y1 = ceilingH + 3.4f;
            MinMax("noir", SX0 - 0.05f, y0, SZ0, SX0, y1, SZ1);
            MinMax("noir", SX1, y0, SZ0, SX1 + 0.05f, y1, SZ1);
            MinMax("noir", SX0 - 0.05f, y0, SZ0 - 0.05f, SX1 + 0.05f, y1, SZ0);
            MinMax("noir", SX0 - 0.05f, y0, SZ1, SX1 + 0.05f, y1, SZ1 + 0.05f);
            MinMax("noir", SX0 - 0.05f, y1, SZ0 - 0.05f, SX1 + 0.05f, y1 + 0.05f, SZ1 + 0.05f);
            // mur invisible : on monte jusqu'à avoir la tête dans le noir, pas plus loin
            Invisible("Fin_Montee", SX0, 1.55f, 13.55f, SX1, ceilingH + 3.4f, 13.65f); // bas à 1,55 : laisse passer la tête de celui qui descend dessous
            rep.AppendLine($"Montée : cloison sous la volée x {cx0}..{cx1}, cage noire au-dessus de y {y0:F2}, mur invisible à z 13,6 (bas à 1,55).");
        }

        /// <summary>Volée descendante (vers le niveau inférieur) : arrive à y 0 en z SZ1, descend vers le sud dans une cage noire.</summary>
        static void StairsDown(float drop, int n, float zB)
        {
            float rise = -drop / n;
            Flight("Descente", zB, drop, n, rise, false, false, true, false);
            float bottom = drop - 0.6f;
            // cage noire sous le sol (côtés, fond, extrémité sud et dessous du palier nord)
            MinMax("noir", SX0 - 0.05f, bottom, zB, SX0, -0.1f, SZ1);
            MinMax("noir", SX1, bottom, zB, SX1 + 0.05f, -0.1f, SZ1);
            MinMax("noir", SX0 - 0.05f, bottom, zB - 0.05f, SX1 + 0.05f, -0.1f, zB);
            MinMax("noir", SX0 - 0.05f, bottom, SZ1, SX1 + 0.05f, -0.1f, SZ1 + 0.05f);
            MinMax("noir", SX0 - 0.05f, bottom - 0.05f, zB - 0.05f, SX1 + 0.05f, bottom, SZ1 + 0.05f);
            // mur invisible collé au fond de la cage, sous la volée montante (haut à -0,15 : le pied de la montée passe au-dessus)
            Invisible("Fin_Descente", SX0, drop - 0.5f, zB - 0.1f, SX1, -0.15f, zB);
            rep.AppendLine($"Descente : cage noire jusqu'à y {bottom:F2}, mur invisible au fond de la cage (z {zB:F2}).");
        }

        static void Spawns(bool fromBelow, bool fromAbove)
        {
            var g = Group("Spawns");
            if (fromBelow) { var s = new GameObject("Spawn_FromBelow").transform; s.SetParent(g, false); s.SetPositionAndRotation(new Vector3(0.5f, 0, 15.2f), Quaternion.Euler(0, 0, 0)); }
            if (fromAbove) { var s = new GameObject("Spawn_FromAbove").transform; s.SetParent(g, false); s.SetPositionAndRotation(new Vector3(0.5f, 0, 10.85f), Quaternion.Euler(0, 180, 0)); }
            rep.AppendLine($"Repères : {(fromBelow ? "Spawn_FromBelow (0,5 ; 0 ; 15,2) regard nord " : "")}{(fromAbove ? "Spawn_FromAbove (0,5 ; 0 ; 10,85) regard sud" : "")}");
        }

        // ================================================================== radio (rez-de-chaussée)
        static void Radio()
        {
            if (GameObject.Find("Radio") != null) { rep.AppendLine("Radio déjà présente : inchangée."); return; }
            // la console du bout du couloir (il y en a une autre dans le salon)
            Transform console = null;
            foreach (Transform t in grpMeubles)
                if (t.name == "ClassicConsole" && Mathf.Abs(t.position.x) < 1.3f && t.position.z > 16f) console = t;
            var type = System.Type.GetType("RadioInteractive, Assembly-CSharp");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TP + "AK STUDIO ART/Radio/Prefabs/Radio.prefab");
            if (console == null || type == null || prefab == null) { rep.AppendLine("ÉCHEC radio : console, script RadioInteractive ou prefab introuvable."); return; }
            var radio = (GameObject)PrefabUtility.InstantiatePrefab(prefab, grpObjets);
            radio.name = "Radio";
            radio.transform.rotation = console.rotation;
            var cb = BoundsOf(console.gameObject);
            SetBottomCenter(radio, new Vector3(cb.center.x - 0.33f, cb.max.y + 0.003f, cb.center.z));
            if (radio.GetComponentInChildren<Collider>() == null) radio.AddComponent<BoxCollider>();
            radio.AddComponent<XRSimpleInteractable>();
            var clips = new[] { "Creepy Part 1", "Creepy Part 2", "Creepy Part 3" };
            var vols = new[] { 1f, 0.2f, 0.1f };
            var builtIn = radio.GetComponentInChildren<AudioSource>(true); // piste fournie par le prefab : devient la piste 1 (comme l'ancienne radio)
            for (int i = 0; i < clips.Length; i++)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(TP + "Audio/" + clips[i] + ".mp3");
                AudioSource s;
                if (i == 0 && builtIn != null) s = builtIn;
                else { s = new GameObject("Piste_" + (i + 1)).AddComponent<AudioSource>(); s.transform.SetParent(radio.transform, false); }
                s.clip = c; s.volume = vols[i]; s.loop = true; s.playOnAwake = false;
                s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 1.1f; s.maxDistance = 12f;
            }
            radio.AddComponent(type); // remplit sa liste avec les sons enfants (Reset)
            rep.AppendLine($"Radio posée sur la console du couloir @ {radio.transform.position:F2} (3 pistes « Creepy », 3D).");
        }

        // ================================================================== portes (même modèle et même script que le rez-de-chaussée)
        static void MeasureDoor()
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefab));
            var frame = inst.transform.Find("Door_Frame");
            var fb = BoundsOf(frame != null ? frame.gameObject : inst);
            doorYaw = fb.size.z > fb.size.x ? 90f : 0f;
            float fw = Mathf.Max(fb.size.x, fb.size.z), fh = fb.size.y;
            doorScale = 2.25f / fh;
            openW = fw * doorScale - 0.1f;
            openH = Mathf.Min(fh * doorScale - 0.05f, H - 0.25f);
            Object.DestroyImmediate(inst);
        }

        static Door SpawnDoor(string name, Vector3 pos, float yaw)
        {
            var go = new GameObject(name); go.transform.SetParent(grpPortes, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefab), go.transform);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Strip(inst);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            inst.transform.localRotation = Quaternion.Euler(0, doorYaw, 0);
            inst.transform.localScale = Vector3.one * doorScale;
            var leaf = inst.transform.Find("Door"); var frame = inst.transform.Find("Door_Frame");
            var fb = BoundsOf(frame != null ? frame.gameObject : inst);
            inst.transform.position += new Vector3(-fb.center.x, -fb.min.y, -fb.center.z);
            var lb = BoundsOf(leaf.gameObject);
            var hinge = new GameObject("Charniere").transform; hinge.SetParent(go.transform, false);
            hinge.localPosition = new Vector3(lb.min.x, 0, lb.center.z);
            leaf.SetParent(hinge, true);
            var bc = leaf.gameObject.AddComponent<BoxCollider>();
            bc.center = leaf.InverseTransformPoint(lb.center);
            var sz = leaf.InverseTransformVector(lb.size); bc.size = new Vector3(Mathf.Abs(sz.x), Mathf.Abs(sz.y), Mathf.Abs(sz.z));
            leaf.gameObject.AddComponent<XRSimpleInteractable>();
            var door = go.AddComponent<Door>();
            var so = new SerializedObject(door);
            so.FindProperty("hinge").objectReferenceValue = hinge;
            so.FindProperty("locked").boolValue = false;
            so.FindProperty("messageUI").objectReferenceValue = messageUI;
            so.FindProperty("openSound").objectReferenceValue = DoorAudio(hinge, "Son_Ouverture", ManoirSons.Grincement, 0.9f);
            so.FindProperty("closeSound").objectReferenceValue = DoorAudio(hinge, "Son_Fermeture", ManoirSons.Fermeture, 1f);
            so.FindProperty("lockedSound").objectReferenceValue = DoorAudio(hinge, "Son_Verrouillee", ManoirSons.Verrouillee, 1f);
            so.ApplyModifiedPropertiesWithoutUndo(); // pas de scène à charger
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            doorSpots.Add(pos);
            rep.AppendLine($"  Porte {name} @ ({pos.x:F2}, {pos.z:F2}) yaw {yaw}");
            return door;
        }

        static AudioSource DoorAudio(Transform hinge, string n, AudioClip clip, float volume)
        {
            var t = new GameObject(n).transform; t.SetParent(hinge.parent, false);
            t.localPosition = hinge.localPosition + Vector3.up * 1.1f;
            var a = t.gameObject.AddComponent<AudioSource>();
            a.clip = clip; a.volume = volume; a.playOnAwake = false;
            a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 1f; a.maxDistance = 15f;
            a.pitch = Random.Range(0.92f, 1.08f);
            return a;
        }

        static readonly List<Vector3> doorSpots = new List<Vector3>();

        // ================================================================== meubles
        /// <summary>Raccourcis : K: FpsHorrorKit, F: Furniture, Z: ZNS3D, A: Asset pack for horror game, M: nos prefabs simples.</summary>
        static string Resolve(string key)
        {
            if (key.StartsWith("K:")) return TP + "FpsHorrorKit/Prefabs/" + key.Substring(2) + ".prefab";
            if (key.StartsWith("F:")) return TP + "Furniture/Prefabs/" + key.Substring(2) + ".prefab";
            if (key.StartsWith("Z:")) return TP + "ZNS3D/Prefabs/" + key.Substring(2) + ".prefab";
            if (key.StartsWith("A:")) return TP + "Asset pack for horror game/Prefabs/" + key.Substring(2) + ".prefab";
            if (key.StartsWith("M:")) return PrefabDir + "/" + key.Substring(2) + ".prefab";
            return key;
        }

        static GameObject Spawn(string key, Transform parent, float yaw)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Resolve(key));
            if (src == null) { rep.AppendLine("  INTROUVABLE : " + key); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            Strip(go);
            return go;
        }

        static void Strip(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Namespace != null && mb.GetType().Namespace.StartsWith("FpsHorrorKit")) Object.DestroyImmediate(mb);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        }

        static void MakeStatic(GameObject go)
        {
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            if (go.GetComponentInChildren<Collider>(true) == null)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) SetStatic(t.gameObject);
        }

        static void MakeGrabbable(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb0 in go.GetComponentsInChildren<Rigidbody>(true)) if (rb0.gameObject != go) Object.DestroyImmediate(rb0);
            var keep = go.transform.rotation; go.transform.rotation = Quaternion.identity;
            var b = BoundsOf(go);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = go.transform.InverseTransformPoint(b.center);
            var s = go.transform.lossyScale; bc.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
            go.transform.rotation = keep;
            var rb = go.GetComponent<Rigidbody>(); if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false; rb.useGravity = true; rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            go.AddComponent<XRGrabInteractable>().useDynamicAttach = true;
        }

        /// <summary>Meuble posé au sol, centré en (x, z).</summary>
        static GameObject Center(string key, float x, float z, float yaw, float scale = 1f)
        {
            var go = Spawn(key, grpMeubles, yaw); if (go == null) return null;
            if (scale != 1f) go.transform.localScale *= scale;
            MakeStatic(go);
            SetBottomCenter(go, new Vector3(x, 0.002f, z));
            Placed(go);
            return go;
        }

        /// <summary>Contre un mur : side = côté du mur (N : mur au nord, le meuble regarde vers le sud). off = distance ligne de mur -> face.</summary>
        static GameObject AgainstWall(string key, char side, float line, float along, bool grab = false, float off = Face, float scale = 1f)
        {
            float yaw = side == 'N' ? 180 : side == 'S' ? 0 : side == 'E' ? 270 : 90;
            var go = Spawn(key, grab ? grpObjets : grpMeubles, yaw); if (go == null) return null;
            if (scale != 1f) go.transform.localScale *= scale;
            var b = BoundsOf(go);
            float depth = side == 'N' || side == 'S' ? b.size.z : b.size.x;
            float d = off + depth / 2 + 0.02f;
            Vector3 p = side == 'N' ? new Vector3(along, 0, line - d) : side == 'S' ? new Vector3(along, 0, line + d)
                      : side == 'E' ? new Vector3(line - d, 0, along) : new Vector3(line + d, 0, along);
            SetBottomCenter(go, p + Vector3.up * 0.002f);
            if (grab) MakeGrabbable(go); else { MakeStatic(go); Placed(go); }
            return go;
        }

        static GameObject On(string key, GameObject support, float dx, float dz, bool grab, float yawOff = 0f)
        {
            if (support == null) return null;
            var go = Spawn(key, grab ? grpObjets : grpMeubles, 0); if (go == null) return null;
            if (grab) MakeGrabbable(go); else MakeStatic(go);
            go.transform.rotation = support.transform.rotation * Quaternion.Euler(0, yawOff, 0);
            var sb = BoundsOf(support);
            SetBottomCenter(go, new Vector3(sb.center.x, sb.max.y + 0.005f, sb.center.z) + support.transform.right * dx + support.transform.forward * dz);
            return go;
        }

        static GameObject Hang(string key, char side, float line, float along, float height, float scale = 1f)
        {
            float yaw = side == 'N' ? 180 : side == 'S' ? 0 : side == 'E' ? 270 : 90;
            var go = Spawn(key, grpMeubles, yaw); if (go == null) return null;
            if (scale != 1f) go.transform.localScale *= scale;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var b = BoundsOf(go);
            float depth = side == 'N' || side == 'S' ? b.size.z : b.size.x;
            float width = side == 'N' || side == 'S' ? b.size.x : b.size.z;
            if (depth > width) { go.transform.Rotate(0, 90, 0, Space.World); b = BoundsOf(go); depth = width; } // objet modélisé dans l'autre sens (rideau)
            float off = T / 2 + 0.012f + depth / 2;
            Vector3 p = side == 'N' ? new Vector3(along, height, line - off) : side == 'S' ? new Vector3(along, height, line + off)
                      : side == 'E' ? new Vector3(line - off, height, along) : new Vector3(line + off, height, along);
            go.transform.position += p - b.center;
            return go;
        }

        static readonly List<GameObject> placed = new List<GameObject>();
        static void Placed(GameObject go) { placed.Add(go); }

        static void SetBottomCenter(GameObject go, Vector3 p)
        {
            var b = BoundsOf(go);
            go.transform.position += p - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        public static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static Light PointLight(string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject("Lumiere_" + name); go.transform.SetParent(grpLumieres, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = col; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }
        static readonly Color Warm = new Color(1f, 0.7f, 0.42f);

        // ================================================================== captures de contrôle (Logs/*.png)
        /// <summary>Capture depuis (p) vers (l). bright = éclairage d'appoint sans brouillard (pour juger la géométrie).</summary>
        public static void Shot(string name, float px, float py, float pz, float lx, float ly, float lz, bool bright, float fov = 75f)
        {
            var cam = new GameObject("TmpCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0f, 0.25f); // violet = vide
            cam.fieldOfView = fov; cam.nearClipPlane = 0.03f;
            var amb = RenderSettings.ambientLight; bool fog = RenderSettings.fog;
            if (bright) { RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f); RenderSettings.fog = false; }
            try
            {
                cam.transform.position = new Vector3(px, py, pz); cam.transform.LookAt(new Vector3(lx, ly, lz));
                VillaDeco.Shot(cam, "Logs/" + name + ".png", 960, 600);
            }
            finally
            {
                RenderSettings.ambientLight = amb; RenderSettings.fog = fog;
                Object.DestroyImmediate(cam.gameObject);
            }
        }

        /// <summary>Plan vu de dessus : caméra orthographique placée juste sous le plafond (coupe horizontale à hauteur y), éclairage plat.</summary>
        public static void Plan(string name, float y)
        {
            var hidden = new List<GameObject>();
            var cam = new GameObject("TmpCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0f, 0.25f);
            cam.orthographic = true; cam.orthographicSize = 9.6f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 20f;
            cam.transform.SetPositionAndRotation(new Vector3(0, y, 9), Quaternion.Euler(90, 0, 0));
            var amb = RenderSettings.ambientLight; bool fog = RenderSettings.fog;
            RenderSettings.ambientLight = new Color(0.7f, 0.7f, 0.7f); RenderSettings.fog = false;
            try { VillaDeco.Shot(cam, "Logs/" + name + ".png", 1100, 1000); }
            finally
            {
                RenderSettings.ambientLight = amb; RenderSettings.fog = fog;
                Object.DestroyImmediate(cam.gameObject);
                foreach (var g in hidden) g.SetActive(true);
            }
        }

        // ================================================================== contrôles automatiques (rapport)
        static void Validate()
        {
            rep.AppendLine("## Contrôles");
            // 1. meubles qui se chevauchent (boîtes englobantes, tolérance 3 cm)
            var items = placed.Where(p => p != null).Select(p => (go: p, b: BoundsOf(p))).ToList();
            int over = 0;
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                {
                    var a = items[i].b; var b = items[j].b;
                    float ox = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
                    float oz = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
                    float oy = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
                    if (ox > 0.03f && oz > 0.03f && oy > 0.03f) { over++; rep.AppendLine($"  CHEVAUCHEMENT {items[i].go.name} / {items[j].go.name} ({ox:F2} x {oz:F2})"); }
                }
            // 2. meubles dans l'escalier ou devant une porte (1 m de chaque côté)
            var stair = new Bounds(new Vector3((SX0 + SX1) / 2 - 0.05f, 1, 13.2f), new Vector3(SX1 - SX0 + 0.1f, 6, 5.0f));
            foreach (var it in items)
            {
                if (it.b.Intersects(stair)) rep.AppendLine($"  DANS L'ESCALIER : {it.go.name}");
                foreach (var d in doorSpots)
                {
                    var zone = new Bounds(d + Vector3.up, new Vector3(openW + 0.2f, 2f, openW + 0.2f));
                    if (it.b.Intersects(zone)) rep.AppendLine($"  DEVANT UNE PORTE ({d.x:F1}, {d.z:F1}) : {it.go.name}");
                }
            }
            // 3. trous dans le sol : rayons verticaux tous les 25 cm (hors trémie)
            Physics.SyncTransforms();
            int miss = 0, n = 0;
            for (float x = -9.8f; x <= 9.8f; x += 0.25f)
                for (float z = 0.2f; z <= 17.8f; z += 0.25f)
                {
                    if (x > SX0 - 0.06f && x < SX1 + 0.06f && z > SZ0 - 0.6f && z < SZ1 + 0.06f) continue;
                    n++;
                    if (!Physics.Raycast(new Vector3(x, 1.0f, z), Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore)) miss++;
                }
            // 4. murs extérieurs : un rayon horizontal vers l'extérieur doit toucher un collider avant la limite
            int fuite = 0;
            for (float a = 0.5f; a < 18f; a += 0.5f)
            {
                if (!Physics.Raycast(new Vector3(-9f, 1f, a), Vector3.left, 2f)) fuite++;
                if (!Physics.Raycast(new Vector3(9f, 1f, a), Vector3.right, 2f)) fuite++;
            }
            for (float a = -9.5f; a < 10f; a += 0.5f)
            {
                if (!Physics.Raycast(new Vector3(a, 1f, 1f), Vector3.back, 2f)) fuite++;
                if (!Physics.Raycast(new Vector3(a, 1f, 17f), Vector3.forward, 2f)) fuite++;
            }
            rep.AppendLine($"  {items.Count} meubles, {over} chevauchement(s) ; sol : {miss}/{n} points sans sol (hors trémie) ; murs extérieurs : {fuite} fuite(s)");
            placed.Clear(); doorSpots.Clear();
        }
    }
}
